using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace Qingzhou {
    // One meter per run. The first cumulative counter already includes resumed bytes.
    internal sealed class Transfer {
        readonly Dictionary<string,long> high=new Dictionary<string,long>();
        readonly Queue<Tuple<double,long>> samples=new Queue<Tuple<double,long>>();
        readonly Stopwatch clock=Stopwatch.StartNew();
        double started=-1;
        int errors;
        long total;
        volatile bool processing;
        public bool Processing=>processing;
        internal volatile bool NetworkDone;
        long currentBytes;
        public int Threads;
        public double Rate {get;private set;}
        public long Total {get{lock(high)return total;}}
        public int TakeErrors()=>Interlocked.Exchange(ref errors,0);
        public bool Retried {get;private set;}
        public void Retry(){Retried=true;Interlocked.Increment(ref errors);}
        public void Add(string id,long bytes,double time=-1) {
            if(bytes<0)return;
            lock(high){
                double now=time<0?clock.Elapsed.TotalSeconds:time;
                processing=false;currentBytes=bytes;
                if(started<0)started=now;
                if(high.TryGetValue(id,out long prev)) {
                    if(bytes<=prev)return;
                    total+=bytes-prev;
                    samples.Enqueue(Tuple.Create(now,bytes-prev));
                }
                high[id]=bytes;
            }
        }
        public void FinishStream(){lock(high){processing=true;Rate=0;samples.Clear();started=-1;}}
        public double Sample(double time=-1){
            lock(high){
                double now=time<0?clock.Elapsed.TotalSeconds:time;
                while(samples.Count>0 && samples.Peek().Item1<=now-10)samples.Dequeue();
                return Rate=Processing || started<0 ? 0 : samples.Sum(x=>x.Item2)/Math.Max(1,Math.Min(10,now-started));
            }
        }
        public static string Format(double rate)=>rate>=1048576 ? $"{rate/1048576:0.00} MiB/s" : $"{rate/1024:0} KiB/s";
        public string Describe(double percent) {
            double rate=Rate;
            string speed=Format(rate);
            if(rate<1 || percent<=0 || percent>=100)return speed;
            double secs=Interlocked.Read(ref currentBytes)*(100-percent)/percent/rate;
            if(secs<1 || secs>86400)return speed;
            var left=TimeSpan.FromSeconds(secs);
            return speed+"  ·  剩余 "+left.ToString(secs>=3600?@"hh\:mm\:ss":@"mm\:ss");
        }
        public bool ParseAria(string line,out double percent) {
            percent=-1;
            var m=Regex.Match(line,@"\[#([a-zA-Z0-9]+)\s+(\d+)B?/(\d+)B?\s*\((\d+)%\)");
            if(!m.Success || !long.TryParse(m.Groups[2].Value,out long bytes))return false;
            percent=int.Parse(m.Groups[4].Value);
            if(percent<100 && bytes>0)Add("aria:"+m.Groups[1].Value,bytes);
            return true;
        }
    }

    // Back off new work on the affected site only. Existing downloads keep
    // yt-dlp's own retry policy. No URLs or response data are persisted.
    internal static class SitePacing {
        static readonly Dictionary<string,DateTime> until=new Dictionary<string,DateTime>();
        static readonly HashSet<string> healthy=new HashSet<string>();
        internal static string Key(string link){
            string host=new Uri(link).IdnHost.ToLowerInvariant().TrimEnd('.');
            if(host=="youtu.be")return "youtube.com";
            if(host=="b23.tv")return "bilibili.com";
            return SiteCookies.Site(host)??host;
        }
        internal static bool Fast(string link){
            lock(until)return healthy.Contains(Key(link));
        }
        internal static void Finished(string link,bool clean){
            string key=Key(link);
            lock(until){
                if(!clean){healthy.Remove(key);return;}
                if(until.TryGetValue(key,out var resume)){
                    if(resume<=DateTime.UtcNow)until.Remove(key);
                }else healthy.Add(key);
            }
        }
        internal static bool Waiting(string link,bool includeRecovery=false){
            lock(until){
                if(until.Count==0)return false;
                string key=Key(link);
                if(!until.TryGetValue(key,out var time))return false;
                if(time>DateTime.UtcNow)return true;
                if(time.AddMinutes(2)>DateTime.UtcNow)return includeRecovery;
                until.Remove(key);
                return false;
            }
        }
        internal static void Observe(string link,string line){
            if(string.IsNullOrEmpty(line) || !line.Contains("429") ||
               !Regex.IsMatch(line,@"(?:HTTP(?: Error|/\d(?:\.\d)?)?|status[=:]?)\s*429\b|\b429 Too Many Requests\b",RegexOptions.IgnoreCase))return;
            int seconds=30;
            var delay=Regex.Match(line,@"Retry-After[:= ]+(\d+)",RegexOptions.IgnoreCase);
            if(delay.Success && int.TryParse(delay.Groups[1].Value,out int retry))seconds=Math.Max(seconds,retry);
            var time=DateTime.UtcNow.AddSeconds(seconds);
            string key=Key(link);
            lock(until){
                healthy.Remove(key);
                if(!until.TryGetValue(key,out var old) || old<time)until[key]=time;
            }
        }
    }

    // Limits affect new child processes only. Never interrupt an active transfer.
    internal sealed class Scheduler {
        static readonly int[] levels={8,12,16,24,32};
        public int Slots {get;private set;}
        public int Threads {get;private set;}
        public bool Auto {get;private set;}
        int cap, max, elapsed, errors, stable, slow;
        double previous, sum;
        public void Reset(Config c){
            Slots=cap=c.Workers();Threads=max=c.Threads();Auto=c.Adaptive && c.Turbo;
            errors=stable=slow=elapsed=0;previous=sum=0;
        }
        public bool Tick(double bps,int retries,bool measuring) {
            if(!Auto)return false;
            errors+=retries;
            if(!measuring && retries==0 && errors==0)return false;
            sum+=bps;
            if(++elapsed<10)return false;
            double avg=sum/elapsed;sum=0;elapsed=0;
            slow=previous>65536 && avg<previous*.60?slow+1:0;
            int old=Slots,threads=Threads;
            if(errors>=2 || slow>=2){
                if(Slots>1)Slots--;
                if(Threads>8)Threads=levels.Last(v=>v<Threads);
                slow=stable=0; previous=0;
            } else {
                if(errors==0 && avg>0 && slow==0)stable++;else stable=0;
                if(stable>=2){
                    if(Slots<cap)Slots++;
                    else if(Threads<max)Threads=Math.Min(max,levels.First(v=>v>Threads));
                    stable=0;
                }
                if(slow==0)previous=avg;
            }
            errors=0;
            return old!=Slots || threads!=Threads;
        }
    }

    internal static class Media {
        public static string Hash(string path,CancellationToken token) {
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan))
            using(var sha=SHA256.Create()){
                byte[] buffer=new byte[1024*1024];int n;
                while((n=f.Read(buffer,0,buffer.Length))>0){
                    token.ThrowIfCancellationRequested();
                    sha.TransformBlock(buffer,0,n,null,0);
                }
                sha.TransformFinalBlock(Array.Empty<byte>(),0,0);
                return BitConverter.ToString(sha.Hash).Replace("-","");
            }
        }
        public class Track {
            public string codec_type {get;set;}
            public int width {get;set;}
            public string nb_read_packets {get;set;}
            public string duration {get;set;}
            public Dictionary<string,int> disposition {get;set;}
        }
        public class Metadata {
            public Track[] streams {get;set;}
            public Dictionary<string,string> format {get;set;}
        }
        static double Seconds(string value)=>double.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out double n)&&n>0?n:0;
        static bool HasPackets(Track t)=>long.TryParse(t.nb_read_packets,out var n) && n>0;
        public static string Verify(string path,double expected,bool audio,CancellationToken token,bool audioOnly=false,bool requirePoster=false) {
            token.ThrowIfCancellationRequested();
            if(!File.Exists(path) || new FileInfo(path).Length<=0)throw new InvalidDataException("完整性校验失败，找不到有效成品。");
            var si=new ProcessStartInfo(Path.Combine(Files.Tools,"ffprobe.exe"),
                "-v error -count_packets -show_entries stream=codec_type,width,nb_read_packets,duration:stream_disposition=attached_pic:format=duration -of json -i \""+Path.GetFullPath(path)+"\""){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true
            };
            using(var p=Process.Start(si))
            using(token.Register(()=>{try{if(!p.HasExited)p.Kill();}catch{}})){
                var output=p.StandardOutput.ReadToEndAsync();
                int faults=0;p.ErrorDataReceived+=(s,e)=>{if(!string.IsNullOrWhiteSpace(e.Data))Interlocked.Increment(ref faults);};
                p.BeginErrorReadLine();
                if(!p.WaitForExit(600000)){try{p.Kill();}catch{}throw new IOException("完整性校验超时，文件已保留。");}
                p.WaitForExit();token.ThrowIfCancellationRequested();
                if(p.ExitCode!=0 || faults>0)throw new InvalidDataException("完整性校验失败，媒体数据损坏或无法读取。");
                var meta=Files.Json().Deserialize<Metadata>(output.GetAwaiter().GetResult());
                if(requirePoster && !meta.streams.Any(t=>t.disposition!=null && t.disposition.TryGetValue("attached_pic",out int attached) && attached==1))
                    throw new InvalidDataException("文件未包含网页封面。");
                var video=meta.streams?.FirstOrDefault(t=>t.codec_type=="video" && t.width>0 && HasPackets(t) &&
                    (t.disposition==null || !t.disposition.TryGetValue("attached_pic",out int cover) || cover==0));
                var sound=meta.streams?.FirstOrDefault(t=>t.codec_type=="audio" && HasPackets(t));
                if(!audioOnly && video==null)throw new InvalidDataException("完整性校验失败，没有有效视频流。");
                if((audioOnly || audio) && sound==null)
                    throw new InvalidDataException("完整性校验失败，缺少预期的音轨。");
                double duration=Seconds((audioOnly?sound:video).duration);
                if(duration<=0 && meta.format!=null && meta.format.TryGetValue("duration",out var s))duration=Seconds(s);
                if(duration<=0 || (expected>0 && duration+Math.Max(1,expected*.02)<expected))
                    throw new InvalidDataException($"完整性校验失败，实际时长 {duration:0.0} 秒，预期 {expected:0.0} 秒。");
            }
            return Hash(path,token);
        }
    }
}

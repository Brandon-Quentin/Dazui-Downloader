using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

namespace Qingzhou {
    internal static class Files {
        public static readonly string Home = AppDomain.CurrentDomain.BaseDirectory;
        public static readonly string Tools = Path.Combine(Home, "工具");
        public static readonly string Data = Path.Combine(Home, "数据");
        public static readonly string Archive = Path.Combine(Data, "downloaded.txt");
        public static readonly string Temp = Path.Combine(Data, "临时");
        public static readonly string Settings = Path.Combine(Data, "设置.json");
        public static readonly string Queue = Path.Combine(Data, "队列.json");
        public static string Absolute(string path) => Path.GetFullPath(Path.Combine(Home, path));
        public static string Portable(string path) {
            string full = Absolute(path);
            if(full.TrimEnd('\\').Equals(Home.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase)) return ".";
            return full.StartsWith(Home, StringComparison.OrdinalIgnoreCase) ?
                (full.Length == Home.Length ? "." : full.Substring(Home.Length)) : full;
        }
        public static JavaScriptSerializer Json() => new JavaScriptSerializer { MaxJsonLength = 64000000 };
        public static T Read<T>(string file) where T : new() {
            if (!File.Exists(file)) return new T();
            return Json().Deserialize<T>(File.ReadAllText(file)) ?? throw new InvalidDataException(file);
        }
        [DllImport("kernel32.dll", CharSet=CharSet.Unicode,SetLastError=true)]
        static extern bool MoveFileEx(string source,string destination,int flags);
        public static void Save(string file, object obj) {
            string temp = file + ".tmp";
            File.WriteAllText(temp, Json().Serialize(obj), new UTF8Encoding(false));
            if(!MoveFileEx(temp,file,9)) throw new System.ComponentModel.Win32Exception();
        }
        public static void CleanTemp(string path) {
            if(!Path.GetDirectoryName(Path.GetFullPath(path)).Equals(Temp,StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(Path.GetFileName(path),@"^qz-[a-f0-9]{32}$")) return;
            for(int n=0;n<4;n++) {
                try {
                    if(!Directory.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0) return;
                    Directory.Delete(path,true);
                    return;
                } catch(IOException) {} catch(UnauthorizedAccessException) {}
                Thread.Sleep(120);
            }
        }
        public static void Initialize() {
            // Public previews may run before the first update check.
            System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
            Directory.CreateDirectory(Data);
            Directory.CreateDirectory(Temp);
            using (File.Open(Archive, FileMode.OpenOrCreate, FileAccess.Write, FileShare.Read)) {}
            foreach (var name in new[]{"yt-dlp.exe","aria2c.exe","ffmpeg.exe","ffprobe.exe"}) {
                if (!File.Exists(Path.Combine(Tools, name))) throw new FileNotFoundException("工具文件夹缺少 " + name);
            }
        }
    }

    public class Config {
        public string Folder {get;set;} = "下载";
        public bool Daily {get;set;} = true;
        public bool CopyPoster {get;set;}
        public bool MoveOnImport {get;set;} = true;
        public DownloadOptions Defaults {get;set;} = new DownloadOptions{Cover=true};
        public Config ForJob(Job job) {
            // Resume the same format and file name, including partial files from older versions.
            if(job.Options==null)
                job.Options=job.Folder!=null || !string.IsNullOrEmpty(job.WorkTag) || job.LastPercent>0
                    ? new DownloadOptions() : Defaults;
            var copy=(Config)MemberwiseClone();
            copy.Defaults=job.Options;
            return copy;
        }
        internal SiteCookies Cookies;
        internal bool QuickParse;
        // Missing SystemProxy in a legacy configuration means the user chose manual or direct.
        public static Config Fresh()=>new Config {SystemProxy=true};
        public static Config Load()=>File.Exists(Files.Settings)?Files.Read<Config>(Files.Settings):Fresh();
        public bool SystemProxy {get;set;}
        public Config WithProxy(bool auto,bool manual,string text){
            var copy=(Config)MemberwiseClone();
            copy.SystemProxy=auto;
            copy.UseProxy=!auto && manual;
            if(copy.UseProxy)copy.Proxy=ProxyRoute.Manual(text);
            return copy;
        }
        public bool UseProxy {get;set;}
        public string Proxy {get;set;} = "";
        public bool Safari {get;set;} = true;
        public bool SkipCheck {get;set;}
        public bool Turbo {get;set;}=true;
        public bool Adaptive {get;set;}=true;
        public int Parallel {get;set;}=3;
        public int Fragments {get;set;}=16;
        public int Workers() => Turbo?Math.Min(6,Math.Max(1,Parallel)):1;
        public int Threads() => Turbo?Math.Min(32,Math.Max(8,Fragments)):16;
        public static string Today => DateTime.Today.ToString("yyyyMMdd",CultureInfo.InvariantCulture);
        public string Destination(string day=null) {
            if(!Daily) return Files.Absolute(Folder);
            if(!DateTime.TryParseExact(day,"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out _))day=Today;
            return Path.Combine(Files.Absolute(Folder),day);
        }
    }

    public class Job {
        public DownloadOptions Options {get;set;}
        public bool RetryUnverified {get;set;}
        public long CompletedUtc {get;set;}
        public double LastPercent {get;set;}
        public string WorkTag {get;set;}
        public string AddedDay {get;set;}
        public string Url {get;set;}
        public string Title {get;set;}
        public string FileName {get;set;}
        public string Folder {get;set;}
        public string Error {get;set;}
        public string State {get;set;} = "待下载";
    }

    internal static class Links {
        static readonly Regex Url = new Regex(@"https?://[^\s<>""“”’《》【】。，、；｜]+",RegexOptions.IgnoreCase|RegexOptions.Compiled);
        public static IEnumerable<string> Parse(string input) {
            foreach (Match match in Url.Matches(input ?? "")) {
                string s = match.Value.TrimEnd('.',',',';', '\'', '！','？');
                if (s.EndsWith(")") && !s.Contains("(")) s=s.TrimEnd(')');
                if (s.EndsWith("）") && !s.Contains("（")) s=s.TrimEnd('）');
                if (s.EndsWith("]") && !s.Contains("[")) s=s.TrimEnd(']');
                if (s.Length < 16000 && Uri.TryCreate(s,UriKind.Absolute,out var u) &&
                    !string.IsNullOrEmpty(u.Host) && u.UserInfo.Length==0 && !s.Contains("\\") && !s.Any(char.IsControl))
                    yield return s;
            }
        }
        public static string TextFile(string path) {
            var f=new FileInfo(path);
            if (!f.Extension.Equals(".txt",StringComparison.OrdinalIgnoreCase) || f.Length>16*1024*1024)
                throw new InvalidDataException("请选择 16 MB 以内的 TXT 文件。");
            string contents;
            try {contents=File.ReadAllText(path,new UTF8Encoding(false,true));}
            catch (DecoderFallbackException) {contents=File.ReadAllText(path,Encoding.GetEncoding("GB18030"));}
            return string.Join("\n",contents.Split('\n').Where(l=>!Regex.IsMatch(l,@"^\s*[#;/]")));
        }
    }

    // One job object per active URL. All children, including aria2c and FFmpeg,
    // are stopped together, even when the window exits unexpectedly.
    sealed class ProcessGroup : IDisposable {
        [DllImport("kernel32.dll", SetLastError=true)] static extern IntPtr CreateJobObject(IntPtr a, string name);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool SetInformationJobObject(IntPtr h,int info,IntPtr data,int size);
        [DllImport("kernel32.dll", SetLastError=true)] static extern bool AssignProcessToJobObject(IntPtr h, IntPtr p);
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        IntPtr handle;
        public ProcessGroup() {
            handle=CreateJobObject(IntPtr.Zero,null);
            if(handle==IntPtr.Zero) throw new System.ComponentModel.Win32Exception();
            // JOBOBJECT_EXTENDED_LIMIT_INFORMATION, x64, LimitFlags offset 16.
            byte[] block=new byte[144]; block[17]=0x20;
            IntPtr ptr=Marshal.AllocHGlobal(block.Length);
            try {
                Marshal.Copy(block,0,ptr,block.Length);
                if (!SetInformationJobObject(handle,9,ptr,block.Length)) {
                    var ex=new System.ComponentModel.Win32Exception(); Dispose(); throw ex;
                }
            } finally {Marshal.FreeHGlobal(ptr);}
        }
        public void Attach(Process p) {
            if (!AssignProcessToJobObject(handle,p.Handle)) {
                var ex=new System.ComponentModel.Win32Exception();
                try {p.Kill();}catch{}
                throw ex;
            }
        }
        public void Dispose() {
            IntPtr old=Interlocked.Exchange(ref handle,IntPtr.Zero);
            if(old!=IntPtr.Zero) CloseHandle(old);
        }
    }

    internal class Result {
        public bool Skipped;
        public string FileName,Error,Title,Digest,ArchiveId;
        public double Duration;
        public int ExitCode;
    }

    internal static class Engine {
        static string Quote(string value) {
            return "\"" + Regex.Replace(value, "(\\\\*)\"","$1$1\\\"").TrimEnd('\\') +
                new string('\\',2*(value.Length-value.TrimEnd('\\').Length)) + "\"";
        }
        internal static bool PreferHls(string url) => IsPornHub(url);
        internal static bool IsPornHub(string url) {
            var host=new Uri(url).IdnHost.TrimEnd('.');
            // This site's direct MP4 may return HTTP 474 even when its HLS stream is available.
            return host.Equals("pornhub.com",StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith(".pornhub.com",StringComparison.OrdinalIgnoreCase);
        }
        internal static string FormatFor(string url) {
            const string original="b[protocol=https][acodec!=?none]/bv*+ba[acodec!=?none]/b[acodec!=?none]";
            return PreferHls(url)?"b[protocol^=m3u8][acodec!=?none]/bv[protocol^=m3u8]+ba[protocol^=m3u8][acodec!=?none]/"+original:original;
        }
        static ProcessStartInfo StartInfo(Config c,string folder,string temp,string url,string tag,int threads) {
            var options=c.Defaults;
            int connections=Math.Min(16,threads);
            string aria=$"aria2c:-x {connections} -s {connections} -k 1M --file-allocation=none --human-readable=false --summary-interval=1 --show-console-readout=true";
            if(c.SkipCheck) aria+=" --check-certificate=false";
            if(options.Get("Rate")!="off")aria+=" --max-download-limit="+options.Get("Rate");
            if(options.Get("Timeout")!="30")aria+=" --timeout="+options.Get("Timeout")+" --connect-timeout="+options.Get("Timeout");
            if(options.Get("Retries")!="10")aria+=" --max-tries="+(int.Parse(options.Get("Retries"),CultureInfo.InvariantCulture)+1);
            string browser=c.Cookies?.BrowserFor(url,c.SkipCheck);
            var args = new List<string> {
                "--ignore-config","--no-update","--no-cache-dir","--proxy",ProxyRoute.Resolve(c,url),
                "-o", Path.Combine(folder.Replace("%","%%"),tag+options.Template+".%(ext)s"),
                "--windows-filenames","--trim-filenames","200","--no-overwrites","--download-archive",Path.Combine(temp,"pending.txt"),
                "--concurrent-fragments",threads.ToString(CultureInfo.InvariantCulture),
                "--retries",options.Get("Retries"),"--fragment-retries",options.Get("Fragments"),"--file-access-retries",options.Get("Access"),
                "--retry-sleep","fragment:exp=2:60","--sleep-requests",!c.Turbo?"2":c.QuickParse?"0.25":"0.5",
                "--socket-timeout",options.Get("Timeout"),"--abort-on-unavailable-fragments","--abort-on-error","--no-playlist",
                "--ffmpeg-location",Files.Tools,"--encoding","utf-8","--no-color","--newline",
                "--print","before_dl:Q_EXPECT:%(duration)s",
                "--print","before_dl:Q_COVER:%(thumbnail)j",
                "--print","before_dl:Q_TITLE:%(title)j","--print","after_move:Q_FILE:%(filepath)j",
                "--progress-template","download:Q_STAT:%(progress._percent_str)s|%(progress.downloaded_bytes)s|%(progress.status)s|%(info.format_id)s",
                "--progress-delta","0.4","--no-simulate","--no-quiet","--progress","-a","-"
            };
            options.Append(args,url);
            if(options.Get("Mode")!="video")
                args.AddRange(new[]{"--print","after_filter:Q_ACODECS:%(formats.:.acodec)j"});
            if(browser!=null){
                // External downloaders can serialize the entire browser jar to a temporary file.
                args.AddRange(new[]{"--cookies-from-browser",browser,"--downloader","native"});
            }else{
                args.AddRange(new[]{"--downloader","m3u8:native","--downloader","http,dash:aria2c","--downloader-args",aria});
                string cookie=c.Cookies?.Prepare(url,temp,c.SkipCheck);
                if(cookie!=null)args.AddRange(new[]{"--cookies",cookie});
            }
            if(options.CanSubs && options.Get("Subs")!="off")
                args.AddRange(new[]{"-o","subtitle:"+Path.Combine(temp.Replace("%","%%"),"captions.%(ext)s")});
            // Use the extractor's own session and thumbnail selection. Keep the file in the job sandbox.
            if(!File.Exists(Path.Combine(temp,"cover.jpg")))
                args.AddRange(new[]{"--write-thumbnail","-o","thumbnail:"+Path.Combine(temp.Replace("%","%%"),"cover.%(ext)s")});
            if(!c.Turbo) args.AddRange(new[]{"--sleep-interval","3","--max-sleep-interval","10"});
            if(c.Safari) args.AddRange(new[]{"--impersonate","safari"});
            return YtProcess(args,temp);
        }
        static ProcessStartInfo YtProcess(List<string> args,string temp){
            var info = new ProcessStartInfo {
                FileName=Path.Combine(Files.Tools,"yt-dlp.exe"),Arguments=string.Join(" ",args.Select(Quote)),
                WorkingDirectory=Files.Tools,UseShellExecute=false,CreateNoWindow=true,
                RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true,
                StandardOutputEncoding=Encoding.UTF8,StandardErrorEncoding=Encoding.UTF8
            };
            info.EnvironmentVariables["PATH"]=Files.Tools+";"+Environment.SystemDirectory+";"+Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            info.EnvironmentVariables["TEMP"]=info.EnvironmentVariables["TMP"]=temp;
            info.EnvironmentVariables["PYTHONIOENCODING"]="utf-8";
            foreach(string key in info.EnvironmentVariables.Keys.Cast<string>().Where(k=>k.EndsWith("_PROXY",StringComparison.OrdinalIgnoreCase)).ToArray())
                info.EnvironmentVariables.Remove(key);
            return info;
        }

        // Explicit refresh of an existing item. No download archive, media, subtitles or post-processing.
        internal static (string url,byte[] bytes) PosterOnly(Config c,string url,CancellationToken cancel,IProgress<string> title=null,bool titleOnly=false){
            if(!Covers.Valid(url,out _))throw new ArgumentException();
            string temp=Path.Combine(Files.Temp,"qz-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try{
                var args=new List<string>{
                    "--ignore-config","--no-update","--no-cache-dir","--no-playlist","--playlist-end","1",
                    "--proxy",ProxyRoute.Resolve(c,url),"--socket-timeout","10","--retries","1","--extractor-retries","1",
                    "--skip-download",titleOnly?"--no-write-thumbnail":"--write-thumbnail","--ignore-no-formats-error","--encoding","utf-8",
                    "--print","before_dl:Q_TITLE:%(title)j","--print","before_dl:Q_COVER:%(thumbnail)j","-o","thumbnail:"+Path.Combine(temp.Replace("%","%%"),"cover.%(ext)s"),
                    "-a","-"
                };
                if(c.Safari)args.AddRange(new[]{"--impersonate","safari"});
                string browser=c.Cookies?.BrowserFor(url,c.SkipCheck);
                if(browser!=null)args.AddRange(new[]{"--cookies-from-browser",browser});
                else{
                    string cookie=c.Cookies?.Prepare(url,temp,c.SkipCheck);
                    if(cookie!=null)args.AddRange(new[]{"--cookies",cookie});
                }
                using(var stop=CancellationTokenSource.CreateLinkedTokenSource(cancel))
                using(var group=new ProcessGroup())
                using(var p=new Process{StartInfo=YtProcess(args,temp)}){
                    stop.CancelAfter(40000);
                    cancel.ThrowIfCancellationRequested();
                    p.Start();group.Attach(p);
                    using(stop.Token.Register(group.Dispose)){
                        string address=null;
                        p.OutputDataReceived+=(o,e)=>{
                            if(e.Data==null)return;
                            if(e.Data.StartsWith("Q_COVER:"))address=Unquote(e.Data.Substring(8));
                            if(e.Data.StartsWith("Q_TITLE:"))title?.Report(Unquote(e.Data.Substring(8)));
                        };
                        p.ErrorDataReceived+=(o,e)=>SitePacing.Observe(url,e.Data);
                        p.BeginOutputReadLine();p.BeginErrorReadLine();
                        p.StandardInput.WriteLine(new Uri(url).AbsoluteUri);
                        p.StandardInput.Close();p.WaitForExit();
                        stop.Token.ThrowIfCancellationRequested();
                        return (address,Covers.Staged(temp));
                    }
                }
            }finally{Files.CleanTemp(temp);}
        }

        static string Unquote(string s) {try{return Files.Json().Deserialize<string>(s);}catch{return s;}}
        public static Result Run(Config config,string url,string destination,string tag,CancellationToken cancel,
                                 Action<string,double,string> report,Transfer meter,bool retryUnverified=false,Action<string,byte[]> cover=null) {
            if(!string.IsNullOrEmpty(tag) && !Regex.IsMatch(tag,@"^qz-[a-f0-9]{12}-$"))
                throw new InvalidDataException("任务标识无效");
            string temp=Path.Combine(Files.Temp,"qz-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(temp);
            try {
                string archive=Path.Combine(temp,"pending.txt");
                if(retryUnverified)File.WriteAllText(archive,"");
                else using(var input=new FileStream(Files.Archive,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete))
                    using(var output=File.Create(archive))input.CopyTo(output);
                long offset=new FileInfo(archive).Length;
                bool reuse=!config.Defaults.AudioOnly && Covers.StageRecent(url,temp);
                var r=Download(config,url,destination,cancel,report,temp,tag,meter,reuse?null:cover);
                meter.FinishStream();
                if(!r.Skipped)SitePacing.Finished(url,r.Error==null && !meter.Retried);
                if(r.Error==null && !r.Skipped) {
                    meter.NetworkDone=true;
                    try {
                        r.Digest=EmbedPoster(r,tag,temp,config.Defaults,cancel,report);
                        if(r.Digest==null){
                            report(null,100,"正在校验");
                            r.Digest=Media.Verify(r.FileName,r.Duration,config.Defaults.Get("Mode")!="video",cancel,config.Defaults.AudioOnly);
                        }
                        using(var input=File.OpenRead(archive)){
                            input.Seek(offset,SeekOrigin.Begin);
                            using(var reader=new StreamReader(input))r.ArchiveId=reader.ReadToEnd().Trim();
                        }
                        if(r.ArchiveId.Contains("\n") || r.ArchiveId.Contains("\r"))throw new InvalidDataException("请使用单条视频链接。");
                    } catch(OperationCanceledException){throw;}
                    catch(Exception ex){r.Error="完整性校验未通过，原文件已保留。"+ex.Message;}
                }
                return r;
            }
            finally { Files.CleanTemp(temp); }
        }
        // Only modify a fresh, job-owned output. Verify the remux before replacing it.
        // A missing or malformed thumbnail must not turn a good video into a failed job.
        static string EmbedPoster(Result result,string tag,string temp,DownloadOptions options,
                                  CancellationToken cancel,Action<string,double,string> report){
            string source=result.FileName;
            if(!options.Cover || !options.CanCover || options.AudioOnly || string.IsNullOrEmpty(tag) ||
               !Path.GetFileName(source).StartsWith(tag,StringComparison.Ordinal))return null;
            string ext=Path.GetExtension(source).ToLowerInvariant();
            if(ext!=".mp4" && ext!=".m4v" && ext!=".mov" && ext!=".mkv")return null;
            string output=Path.Combine(Path.GetDirectoryName(source),tag+"poster-"+Guid.NewGuid().ToString("N")+ext);
            try{
                byte[] raw=Covers.Staged(temp);
                if(raw==null)return null;
                string root=Path.GetPathRoot(Path.GetFullPath(source));
                if(root.Length==3 && new DriveInfo(root).AvailableFreeSpace<new FileInfo(source).Length+32L*1024*1024)return null;
                byte[] jpg=Covers.Render(null,raw);
                if(jpg==null)return null;
                cancel.ThrowIfCancellationRequested();
                string art=Path.Combine(temp,"poster.jpg");
                File.WriteAllBytes(art,jpg);
                string attach=ext==".mkv" ?
                    "-map 0 -c copy -attach \""+art+"\" -metadata:s:t:0 mimetype=image/jpeg -metadata:s:t:0 filename=cover.jpg" :
                    "-i \""+art+"\" -map 0 -map 1:v:0 -c copy -disposition:v:1 attached_pic";
                var si=new ProcessStartInfo(Path.Combine(Files.Tools,"ffmpeg.exe"),
                    "-nostdin -v error -xerror -n -protocol_whitelist file -i \""+source+"\" "+attach+" \""+output+"\""){
                    UseShellExecute=false,CreateNoWindow=true
                };
                report(null,100,"正在嵌入网页封面");
                using(var group=new ProcessGroup())
                using(var p=Process.Start(si)){
                    group.Attach(p);
                    using(cancel.Register(group.Dispose))p.WaitForExit();
                    cancel.ThrowIfCancellationRequested();
                    if(p.ExitCode!=0)return null;
                }
                report(null,100,"正在校验");
                string digest=Media.Verify(output,result.Duration,options.Get("Mode")!="video",cancel,false,requirePoster:true);
                cancel.ThrowIfCancellationRequested();
                File.Replace(output,source,null);
                return digest;
            }catch(OperationCanceledException){throw;}
            catch(Exception){cancel.ThrowIfCancellationRequested();return null;}
            finally{
                try{File.Delete(output);}catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        // Called on the UI thread, once the worker has exited. Existing partial
        // downloads from earlier versions keep their original untagged paths.
        public static string Publish(string path,string tag) {
            if(string.IsNullOrEmpty(tag) || string.IsNullOrEmpty(path) || !File.Exists(path))return path;
            string name=Path.GetFileName(path);
            if(!name.StartsWith(tag,StringComparison.Ordinal))return path;
            name=name.Substring(tag.Length);
            string dir=Path.GetDirectoryName(path), target=Path.Combine(dir,name);
            string stem=Path.GetFileNameWithoutExtension(name), ext=Path.GetExtension(name);
            for(int n=2; File.Exists(target) || File.Exists(target+".part") || Directory.Exists(target); n++)
                target=Path.Combine(dir,stem+" ("+n+")"+ext);
            try {File.Move(path,target);return target;}
            catch(IOException){return path;}
            catch(UnauthorizedAccessException){return path;}
        }
        static Result Download(Config config,string url,string destination,CancellationToken cancel,
                                 Action<string,double,string> report,string temp,string tag,Transfer meter,Action<string,byte[]> cover) {
            var r=new Result();
            string last="", error="", httpStatus="";
            bool silent=false,receivedPoster=false;
            bool nativePoster=cover!=null;
            object gate=new object();
            DataReceivedEventHandler parse=(o,e)=>{
                var s=e.Data?.Trim();
                if(string.IsNullOrEmpty(s) || cancel.IsCancellationRequested) return;
                lock(gate) {
                    if(s.StartsWith("Q_COVER:")){
                        // yt-dlp moves the thumbnail to its final template only after postprocessing.
                        byte[] bytes=nativePoster?(Covers.Staged(temp) ??
                            (string.IsNullOrEmpty(tag)?null:Covers.Staged(destination,tag))):null;
                        receivedPoster=bytes!=null;
                        cover?.Invoke(Unquote(s.Substring(8)),bytes);
                        return;
                    }
                    last=s;
                    SitePacing.Observe(url,s);
                    if(s.Contains("status=") || s.Contains("HTTP Error ")) {
                        var status=Regex.Match(s,@"(?:\bstatus=|HTTP Error )([45]\d\d)\b");
                        if(status.Success)httpStatus=status.Groups[1].Value;
                    }
                    if(s.IndexOf("retrying",StringComparison.OrdinalIgnoreCase)>=0 || s.Contains("HTTP Error 429"))meter.Retry();
                    if(s.StartsWith("Q_ACODECS:")){
                        try {
                            var codecs=Files.Json().Deserialize<string[]>(s.Substring("Q_ACODECS:".Length));
                            silent=codecs!=null && codecs.Length>0 && codecs.All(x=>x=="none");
                        } catch(ArgumentException){} catch(InvalidOperationException){}
                    } else if(s.StartsWith("Q_EXPECT:")){
                        double.TryParse(s.Substring(9),NumberStyles.Float,CultureInfo.InvariantCulture,out r.Duration);
                    } else if (s.StartsWith("Q_TITLE:")) {
                        r.Title=Unquote(s.Substring(8)); report(r.Title,0,"准备下载");
                    } else if (s.StartsWith("Q_FILE:")) {
                        r.FileName=Unquote(s.Substring(7));
                    } else if (s.StartsWith("Q_STAT:")) {
                        string[] p=s.Substring(7).Split('|');
                        double percent;
                        if(p.Length==4 && double.TryParse(p[0].Trim().TrimEnd('%'),NumberStyles.Float,CultureInfo.InvariantCulture,out percent)) {
                            if(p[2]=="downloading" && long.TryParse(p[1],out long bytes) && bytes>0)meter.Add("native:"+p[3],bytes);
                            if(p[2]=="finished")meter.FinishStream();
                            report(null,percent,percent>=100?"正在处理":"下载中");
                        }
                    } else if(s.Contains("has already been recorded in the archive") ||
                              (s.Contains("has already been downloaded") && !s.Contains(".part-Frag"))) {
                        r.Skipped=true;
                    } else if(s.StartsWith("ERROR:") || s.Contains("ERROR: [")) {
                        error=s;
                    } else if(s.Contains("[Merger]") || s.Contains("[Fixup") || s.Contains("[VideoRemuxer]")) {
                        report(null,100,"正在合并");
                    } else if(s.Contains("Sleeping") || s.Contains("sleeping")) {
                        report(null,-1,"间隔等待中");
                    } else if(s.Contains("[download] Destination:")) {
                        report(null,-1,"正在下载");
                    } else if(s.Contains("DL:")) {
                        if(meter.ParseAria(s,out var progress))report(null,progress,"下载中");
                    }
                }
            };
            cancel.ThrowIfCancellationRequested();
            Directory.CreateDirectory(destination);
            using(var group=new ProcessGroup())
            using(var p=new Process {StartInfo=StartInfo(config,destination,temp,url,tag,meter.Threads)}) {
                cancel.ThrowIfCancellationRequested();
                p.OutputDataReceived+=parse; p.ErrorDataReceived+=parse;
                p.Start(); group.Attach(p);
                using(cancel.Register(group.Dispose)) {
                    p.BeginOutputReadLine(); p.BeginErrorReadLine();
                    // The clipboard value is never interpolated into shell commands.
                    string encoded=Regex.Replace(url,@"[^\x00-\x7F]+",m=>Uri.EscapeDataString(m.Value));
                    var data=Encoding.ASCII.GetBytes(encoded+"\n");
                    try {p.StandardInput.BaseStream.Write(data,0,data.Length);p.StandardInput.Close();}
                    catch(IOException) {}
                    p.WaitForExit();
                    r.ExitCode=p.ExitCode;
                }
            }
            cancel.ThrowIfCancellationRequested();
            if(nativePoster && !receivedPoster && Covers.Staged(temp) is byte[] finalPoster)
                cover(null,finalPoster);
            // A cached fragment is not a skipped video. An after_move event for
            // this job's own tagged file confirms a full output was produced.
            if(r.Skipped && r.ExitCode==0 && !string.IsNullOrEmpty(tag) && File.Exists(r.FileName)
               && Path.GetFileName(r.FileName).StartsWith(tag,StringComparison.Ordinal))r.Skipped=false;
            if (r.ExitCode!=0 || error!="" || (!r.Skipped && !File.Exists(r.FileName))) {
                r.Error=error!=""?error:last.StartsWith("Q_") || last==""?"未检测到完整的下载文件，请检查链接和代理。":last;
                if(httpStatus!="" && r.Error.Contains("aria2c exited")) r.Error="HTTP "+httpStatus+"  ·  "+r.Error;
                if(silent && Failure.Format(r.Error))r.Error=Failure.Silent;
                if(config.Cookies!=null && r.Error!=Failure.Silent)
                    r.Error=Failure.Format(r.Error)?"Requested format is not available":Failure.SafePrefix+Failure.Describe(r.Error);
                else r.Error=Regex.Replace(r.Error,@"https?://\S+","[链接]");
                if(r.Error.Length>1600) r.Error=r.Error.Substring(0,1600);
            }
            return r;
        }
    }
}

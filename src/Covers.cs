using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Qingzhou {
    internal partial class Row {
        BitmapSource cover;
        bool loadingCover,removedFromQueue,checkedCache;
        public void ForgetCover(){
            removedFromQueue=true;
            Covers.Forget(Url);
        }
        public void RestoreCover(){removedFromQueue=false;}
        string attemptedFile;
        Uri poster;
        Config route;

        // WPF asks for this only when a row is realized, including recycled containers.
        public BitmapSource CoverImage {
            get {
                if(!removedFromQueue && cover==null && ((!checkedCache && State!="待下载") ||
                    (Done && Data.FileName!=null && attemptedFile!=Data.FileName)))LoadCover();
                return cover;
            }
        }
        public void RequestCover(string url,Config config){
            if(removedFromQueue || cover!=null || !Covers.Valid(url,out var uri))return;
            poster=uri;route=config;
            LoadCover();
        }
        async void LoadCover(){
            if(loadingCover)return;
            loadingCover=true;checkedCache=true;
            var uri=poster;
            var config=route;
            poster=null;route=null;
            string file=Done?Data.FileName:null;
            attemptedFile=file;
            try{
                var image=await Covers.Load(Url,file,uri,config);
                if(removedFromQueue){Covers.Forget(Url);return;}
                if(image!=null){
                    cover=image;
                    PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(CoverImage)));
                }
            }catch(Exception){ /* A missing preview must never change a job's status. */ }
            finally{loadingCover=false;}
            if(cover==null && (poster!=null || (Done && Data.FileName!=null && attemptedFile!=Data.FileName)))LoadCover();
        }
    }

    internal static class Covers {
        static readonly SemaphoreSlim slots=new SemaphoreSlim(2);
        static readonly string dir=Path.Combine(Files.Data,"封面");
        const int limit=4*1024*1024;

        internal static bool Valid(string url,out Uri uri){
            return Uri.TryCreate(url,UriKind.Absolute,out uri) && uri.Scheme=="https" &&
                uri.HostNameType==UriHostNameType.Dns && uri.IsDefaultPort && uri.UserInfo.Length==0 &&
                uri.Host.Contains(".") && !uri.IsLoopback && !uri.Host.EndsWith(".local",StringComparison.OrdinalIgnoreCase);
        }
        static string Cache(string link){
            using(var sha=SHA256.Create()){
                var key=sha.ComputeHash(Encoding.UTF8.GetBytes(History.Key(link)));
                return Path.Combine(dir,BitConverter.ToString(key).Replace("-","")+".jpg");
            }
        }
        internal static void Forget(string link){
            try{File.Delete(Cache(link));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static BitmapImage Decode(byte[] bytes){
            using(var stream=new MemoryStream(bytes)){
                var image=new BitmapImage();
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                image.StreamSource=stream;
                image.DecodePixelWidth=192;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }
        internal static async Task<BitmapImage> Load(string link,string file,Uri uri,Config config){
            await slots.WaitAsync().ConfigureAwait(false);
            try{
                return await Task.Run(()=>{
                    string path=Cache(link);
                    try{
                        if(File.Exists(path) && new FileInfo(path).Length<128*1024)return Decode(File.ReadAllBytes(path));
                    }catch(Exception){ /* Rebuild damaged cache entries. */ }
                    byte[] jpg=null;
                    if(uri!=null){
                        try{jpg=Render(null,Fetch(uri,config));}catch(Exception){}
                    }
                    if(jpg==null && file!=null && File.Exists(Files.Absolute(file)))
                        jpg=Render(Files.Absolute(file),null);
                    if(jpg==null)return null;
                    var image=Decode(jpg);
                    try{
                        Directory.CreateDirectory(dir);
                        File.WriteAllBytes(path,jpg);
                    }catch(IOException){}catch(UnauthorizedAccessException){}
                    return image;
                }).ConfigureAwait(false);
            }finally{slots.Release();}
        }

        // Do not pass browser cookies, signed URLs or credentials to the decoder or the queue.
        static byte[] Fetch(Uri uri,Config config){
            var req=WebRequest.CreateHttp(uri);
            string proxy=ProxyRoute.Resolve(config,uri.AbsoluteUri);
            req.Proxy=proxy.Length==0?null:new WebProxy(proxy);
            req.AllowAutoRedirect=false;
            req.Timeout=req.ReadWriteTimeout=6000;
            req.UserAgent="Mozilla/5.0";
            using(var timeout=new CancellationTokenSource(10000))
            using(timeout.Token.Register(req.Abort))
            using(var reply=(HttpWebResponse)req.GetResponse()){
                if(reply.StatusCode!=HttpStatusCode.OK || reply.ContentLength>limit ||
                    !reply.ContentType.StartsWith("image/",StringComparison.OrdinalIgnoreCase))return null;
                using(var input=reply.GetResponseStream())
                using(var buffer=new MemoryStream()){
                    byte[] block=new byte[16384];
                    int count;
                    while((count=input.Read(block,0,block.Length))>0){
                        if(buffer.Length+count>limit)return null;
                        buffer.Write(block,0,count);
                    }
                    return buffer.ToArray();
                }
            }
        }
        internal static byte[] Render(string file,byte[] picture){
            if(file==null && picture==null)return null;
            string input=file==null?"-protocol_whitelist pipe -f image2pipe -i pipe:0":
                "-protocol_whitelist file -i \""+file+"\"";
            var info=new ProcessStartInfo(Path.Combine(Files.Tools,"ffmpeg.exe"),
                "-nostdin -loglevel quiet -threads 1 "+input+" -an -sn -frames:v 1 -vf "+
                "scale=192:108:force_original_aspect_ratio=increase,crop=192:108,setsar=1"+
                (file==null?"":",thumbnail=12")+" -threads 1 -c:v mjpeg -q:v 4 -f image2pipe pipe:1"){
                UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true
            };
            using(var process=Process.Start(info))
            using(var timeout=new CancellationTokenSource(8000))
            using(timeout.Token.Register(()=>{try{if(!process.HasExited)process.Kill();}catch{}}))
            using(var buffer=new MemoryStream()){
                var read=process.StandardOutput.BaseStream.CopyToAsync(buffer);
                using(var stdin=process.StandardInput.BaseStream){
                    if(picture!=null)stdin.Write(picture,0,picture.Length);
                }
                process.WaitForExit();
                read.GetAwaiter().GetResult();
                return process.ExitCode==0 && buffer.Length>0?buffer.ToArray():null;
            }
        }
    }
}

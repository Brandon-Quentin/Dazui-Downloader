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
    internal partial class Program {
        bool updatingCovers;
        static bool SupportsPoster(Row r)=>r.State=="已完成" && Covers.Valid(r.Url,out _);
        async void RefreshPosters(Row[] selected){
            if(updatingCovers)return;
            var button=Btn("RefreshPosters");
            updatingCovers=true;
            button.IsEnabled=false;
            int ok=0,total=0;
            var token=lifetime.Token;
            try{
                foreach(var r in selected){
                    if(token.IsCancellationRequested)return;
                    if(!rows.Contains(r) || !SupportsPoster(r))continue;
                    button.Content=$"更新封面 {++total}/{selected.Length}";
                    var cfg=config;
                    try{
                        var result=await Task.Run(()=>Engine.PosterOnly(cfg,r.Url,token),token);
                        if(token.IsCancellationRequested || !rows.Contains(r))continue;
                        var uri=Covers.Valid(result.url,out var u)?u:null;
                        var image=await Covers.Load(r.Url,null,uri,cfg,result.bytes,true);
                        if(!rows.Contains(r)){Covers.Forget(r.Url);continue;}
                        if(image!=null){r.SetOriginal(image);ok++;}
                    }catch(Exception){ /* Preserve the existing frame on network or decoding errors. */ }
                    if(total<selected.Length)await Task.Delay(800,token);
                }
                Tell($"原站封面已更新 {ok}/{total} 项"+(ok<total?"，其余保留原预览":""),ok<total);
            }catch(OperationCanceledException){}
            finally{
                updatingCovers=false;
                button.Content="更新封面";button.IsEnabled=true;
            }
        }
    }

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
        byte[] staged;
        bool original;
        internal void SetOriginal(BitmapSource image){
            original=true;
            cover=image;
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(CoverImage)));
        }
        Config route;

        // WPF asks for this only when a row is realized, including recycled containers.
        public BitmapSource CoverImage {
            get {
                if(!removedFromQueue && cover==null && ((!checkedCache && State!="待下载") ||
                    (Done && Data.FileName!=null && attemptedFile!=Data.FileName)))LoadCover();
                return cover;
            }
        }
        public void RequestCover(string url,Config config,byte[] picture=null){
            if(removedFromQueue || original)return;
            if(!Covers.Valid(url,out var uri)){
                if(picture==null)return;
                uri=null;
            }
            staged=picture;poster=uri;route=config;
            LoadCover();
        }
        async void LoadCover(){
            if(loadingCover)return;
            loadingCover=true;checkedCache=true;
            var picture=staged;staged=null;
            var uri=poster;
            var config=route;
            poster=null;route=null;
            string file=Done?Data.FileName:null;
            attemptedFile=file;
            try{
                var image=await Covers.Load(Url,file,uri,config,picture);
                if(removedFromQueue){Covers.Forget(Url);return;}
                if(image!=null && !original){
                    cover=image;
                    PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(CoverImage)));
                }
            }catch(Exception){ /* A missing preview must never change a job's status. */ }
            finally{loadingCover=false;}
            if(poster!=null || staged!=null || (cover==null && Done && Data.FileName!=null && attemptedFile!=Data.FileName))LoadCover();
        }
    }

    // Owned by the tooltip template. The recycled list row only retains the small bitmap.
    public sealed class CoverPreview : System.Windows.Controls.Border {
        int generation;
        System.Windows.Window owner;
        public CoverPreview(){
            Loaded+=(s,e)=>{
                var target=(TemplatedParent as System.Windows.Controls.ToolTip)?.PlacementTarget;
                if(target!=null)owner=System.Windows.Window.GetWindow(target);
                if(owner!=null){
                    owner.SizeChanged+=Resize;
                    owner.DpiChanged+=DpiChangedOnOwner;
                }
                InvalidateMeasure();
                ShowPreview();
            };
            DataContextChanged+=(s,e)=>{if(IsLoaded)ShowPreview();};
            Unloaded+=(s,e)=>{
                if(owner!=null){
                    owner.SizeChanged-=Resize;
                    owner.DpiChanged-=DpiChangedOnOwner;
                    owner=null;
                }
                generation++;Background=null;
            };
        }
        void Resize(object sender,System.Windows.SizeChangedEventArgs e)=>InvalidateMeasure();
        void DpiChangedOnOwner(object sender,System.Windows.DpiChangedEventArgs e)=>InvalidateMeasure();
        internal static System.Windows.Size Fit(double w,double h){
            double unit=Math.Max(1,Math.Min(48,Math.Floor(Math.Min(w*.48/16,h*.54/9))));
            return new System.Windows.Size(16*unit,9*unit);
        }
        protected override System.Windows.Size MeasureOverride(System.Windows.Size available){
            var target=(TemplatedParent as System.Windows.Controls.ToolTip)?.PlacementTarget;
            var window=owner ?? (target==null?null:System.Windows.Window.GetWindow(target));
            double w=System.Windows.SystemParameters.WorkArea.Width,h=System.Windows.SystemParameters.WorkArea.Height;
            if(window!=null && System.Windows.PresentationSource.FromVisual(window)!=null){
                var dpi=System.Windows.Media.VisualTreeHelper.GetDpi(window);
                var center=window.PointToScreen(new System.Windows.Point(window.ActualWidth/2,window.ActualHeight/2));
                var area=System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)center.X,(int)center.Y)).WorkingArea;
                w=Math.Min(window.ActualWidth,area.Width/dpi.DpiScaleX);
                h=Math.Min(window.ActualHeight,area.Height/dpi.DpiScaleY);
            }
            return Fit(w,h);
        }
        async void ShowPreview(){
            int current=++generation;
            Background=null;
            if(!(DataContext is Row row) || row.CoverImage==null)return;
            var fallback=row.CoverImage;
            Display(fallback);
            var image=await Task.Run(()=>Covers.Preview(row.Url));
            if(current==generation && IsLoaded && DataContext==row && image!=null &&
               (image.PixelWidth>=fallback.PixelWidth || image.PixelHeight>=fallback.PixelHeight))Display(image);
        }
        void Display(BitmapSource image){
            Background=new System.Windows.Media.ImageBrush(image){Stretch=System.Windows.Media.Stretch.Uniform};
        }
    }

    internal static class Covers {
        static readonly SemaphoreSlim slots=new SemaphoreSlim(2);
        static readonly string dir=Path.Combine(Files.Data,"封面");
        const int limit=8*1024*1024;

        internal static bool Valid(string url,out Uri uri){
            return Uri.TryCreate(url,UriKind.Absolute,out uri) && uri.Scheme=="https" &&
                uri.HostNameType==UriHostNameType.Dns && uri.IsDefaultPort && uri.UserInfo.Length==0 &&
                uri.Host.Contains(".") && !uri.IsLoopback && !uri.Host.EndsWith(".local",StringComparison.OrdinalIgnoreCase);
        }
        static string Cache(string link,string suffix=""){
            using(var sha=SHA256.Create()){
                var key=sha.ComputeHash(Encoding.UTF8.GetBytes(History.Key(link)));
                return Path.Combine(dir,BitConverter.ToString(key).Replace("-","")+suffix+".jpg");
            }
        }
        internal static void Forget(string link){
            foreach(string suffix in new[]{"",".site",".frame"})
                try{File.Delete(Cache(link,suffix));}catch(IOException){}catch(UnauthorizedAccessException){}
        }
        static BitmapImage Decode(byte[] bytes,int width=192){
            using(var stream=new MemoryStream(bytes)){
                var image=new BitmapImage();
                image.BeginInit();
                image.CacheOption=BitmapCacheOption.OnLoad;
                image.StreamSource=stream;
                image.DecodePixelWidth=width;
                image.EndInit();
                image.Freeze();
                return image;
            }
        }
        internal static byte[] Staged(string temp,string tag=null){
            try{
                if(tag!=null && !System.Text.RegularExpressions.Regex.IsMatch(tag,"^qz-[0-9a-f]{12}-$"))return null;
                foreach(string path in Directory.EnumerateFiles(temp,tag==null?"cover.*":tag+"*")){
                    if(tag!=null && !System.Text.RegularExpressions.Regex.IsMatch(Path.GetExtension(path).ToLowerInvariant(),
                        @"^\.(jpg|jpeg|png|webp|avif)$"))continue;
                    var info=new FileInfo(path);
                    if(info.Length>0 && info.Length<=limit && (info.Attributes&FileAttributes.ReparsePoint)==0 &&
                        !path.EndsWith(".part",StringComparison.OrdinalIgnoreCase))return File.ReadAllBytes(path);
                }
            }catch(IOException){}catch(UnauthorizedAccessException){}
            return null;
        }
        internal static BitmapImage Preview(string link){
            return Cached(Cache(link,".site"),0) ?? Cached(Cache(link,".frame"),0) ?? Cached(Cache(link),0);
        }
        static BitmapImage Cached(string path,int width=192){
            try{
                if(File.Exists(path) && new FileInfo(path).Length<=limit)return Decode(File.ReadAllBytes(path),width);
            }catch(Exception){ /* Rebuild damaged cache entries. */ }
            return null;
        }
        static void SavePicture(string path,byte[] jpg){
            Directory.CreateDirectory(dir);
            string temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try{
                File.WriteAllBytes(temp,jpg);
                if(File.Exists(path))File.Replace(temp,path,null);
                else File.Move(temp,path);
            }finally{File.Delete(temp);}
        }
        internal static async Task<BitmapImage> Load(string link,string file,Uri uri,Config config,byte[] picture=null,bool refresh=false){
            await slots.WaitAsync().ConfigureAwait(false);
            try{
                return await Task.Run(()=>{
                    bool ph=Engine.IsPornHub(link);
                    string path=Cache(link,".site");
                    // A real download can upgrade artwork created by the old 192px cache.
                    var cached=Cached(path);
                    if(!refresh && cached!=null && picture==null && uri==null)return cached;
                    byte[] jpg=null;
                    if(picture!=null)try{jpg=Render(null,picture);}catch(Exception){}
                    if(jpg==null && uri!=null){
                        try{jpg=Render(null,Fetch(uri,config,ph));}catch(Exception){}
                    }
                    if(jpg==null){
                        if(refresh)return null;
                        if(cached!=null)return cached;
                        path=Cache(link,".frame");
                        if(Cached(path) is BitmapImage frame)return frame;
                        if(!ph && Cached(Cache(link)) is BitmapImage legacy)return legacy;
                        if(file!=null && File.Exists(Files.Absolute(file))){
                            jpg=Render(Files.Absolute(file),null,0,true);
                            if(ph && jpg==null)jpg=Render(Files.Absolute(file),null,30);
                            if(jpg==null)jpg=Render(Files.Absolute(file),null);
                        }
                        if(jpg==null)return ph?Cached(Cache(link)):null;
                    }
                    if(cached!=null){
                        var previous=Cached(path,0);
                        var next=Decode(jpg,0);
                        if(previous!=null && next.PixelWidth*next.PixelHeight<previous.PixelWidth*previous.PixelHeight)
                            return refresh?null:cached;
                    }
                    var image=Decode(jpg);
                    try{
                        SavePicture(path,jpg);

                        if(path.EndsWith(".site.jpg")){
                            File.Delete(Cache(link));
                            File.Delete(Cache(link,".frame"));
                        }
                    }catch(IOException){if(refresh)return null;}catch(UnauthorizedAccessException){if(refresh)return null;}
                    return image;
                }).ConfigureAwait(false);
            }finally{slots.Release();}
        }

        // Do not pass browser cookies, signed URLs or credentials to the decoder or the queue.
        static byte[] Fetch(Uri uri,Config config,bool ph){
            if(ph && !uri.IdnHost.EndsWith(".phncdn.com",StringComparison.OrdinalIgnoreCase))return null;
            var req=WebRequest.CreateHttp(uri);
            string proxy=ProxyRoute.Resolve(config,uri.AbsoluteUri);
            req.Proxy=proxy.Length==0?null:new WebProxy(proxy);
            req.AllowAutoRedirect=false;
            req.Timeout=req.ReadWriteTimeout=6000;
            req.UserAgent="Mozilla/5.0";
            if(ph){
                req.Referer="https://www.pornhub.com/";
                req.Headers["Origin"]="https://www.pornhub.com";
                req.Accept="image/jpeg,image/webp,image/png,image/avif;q=0.8";
            }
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
        internal static byte[] Render(string file,byte[] picture,int seek=0,bool embedded=false){
            if(file==null && picture==null)return null;
            // Preserve JPEG artwork at its original quality when it already fits the preview cache.
            if(picture!=null && picture.Length>=4 && picture.Length<=limit &&
                picture[0]==0xff && picture[1]==0xd8 && picture[2]==0xff){
                using(var inputStream=new MemoryStream(picture)){
                    var frame=BitmapFrame.Create(inputStream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                    if(frame.PixelWidth<=2560 && frame.PixelHeight<=2560 && frame.PixelWidth>1 && frame.PixelHeight>1)
                        return picture;
                }
            }
            // Some .jpg URLs actually serve AVIF (ISO BMFF). image2pipe cannot demux it.
            bool avif=picture!=null && picture.Length>=12 && Encoding.ASCII.GetString(picture,4,7)=="ftypavi";
            string input=file==null?"-protocol_whitelist pipe -f "+(avif?"mov":"image2pipe")+" -i pipe:0":
                (seek>0?"-ss "+seek+" ":"")+"-protocol_whitelist file -i \""+file+"\"";
            var info=new ProcessStartInfo(Path.Combine(Files.Tools,"ffmpeg.exe"),
                "-nostdin -loglevel quiet -threads 1 "+input+(embedded?" -map 0:v:disp:attached_pic":"")+" -an -sn -frames:v 1 -vf "+
                "scale='min(iw,2560)':'min(ih,2560)':force_original_aspect_ratio=decrease:force_divisible_by=2:flags=lanczos,setsar=1"+
                (file==null || embedded?"":",thumbnail=12")+" -threads 1 -c:v mjpeg -q:v 2 -f image2pipe pipe:1"){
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
                return process.ExitCode==0 && buffer.Length>0 && buffer.Length<=limit?buffer.ToArray():null;
            }
        }
    }
}

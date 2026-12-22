using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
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
        // Imported rows start on first binding. An opted-in clipboard preview
        // may start sooner, with no file writes, cookies or extractor process.
        static readonly SemaphoreSlim lookups=new SemaphoreSlim(2);
        Config previewRoute;
        Action previewUpdated;
        CancellationToken lifetime;
        CancellationTokenSource lookup;
        internal void PreparePreview(Config route,CancellationToken token,Action updated){
            if(removedFromQueue || HasCopyPreview || !Covers.CanPreview(Url))return;
            previewRoute=new Config{SystemProxy=route.SystemProxy,UseProxy=route.UseProxy,Proxy=route.Proxy,Safari=route.Safari};
            previewUpdated=updated;
            lifetime=token;
            checkedCache=false;
        }
        // A copied preview lives outside the serialized job, including after paste.
        bool fromCopy,copyOnly;
        string copyTitle;
        internal bool HasCopyPreview=>lookup!=null || cover!=null || copiedImage!=null;
        byte[] copiedImage;
        internal void StartCopy(Config cfg,CancellationToken token){
            PreparePreview(cfg,token,null);
            if(previewRoute==null)return;
            fromCopy=copyOnly=true;checkedCache=true;
            ReadPoster();
        }
        internal void AcceptCopy(Action updated){
            copyOnly=false;previewUpdated=updated;
        }
        internal void SetTitle(string title){
            if(fromCopy)copyTitle=title;
            else Data.Title=title;
        }
        internal void CommitCopy(Config cfg){
            if(!fromCopy)return;
            fromCopy=false;
            if(!string.IsNullOrWhiteSpace(copyTitle))Data.Title=copyTitle;
            if(copiedImage!=null)RequestCover(null,cfg,copiedImage);
            copyTitle=null;copiedImage=null;
        }
        internal void ReleaseCopy(){
            if(!fromCopy)return;
            StopPreview();
            copyTitle=null;copiedImage=null;cover=null;
        }
        internal void StopPreview(){
            previewRoute=null;
            lookup?.Cancel();
        }
        async void ReadPoster(){
            var cfg=previewRoute;
            previewRoute=null;
            using(var cancel=CancellationTokenSource.CreateLinkedTokenSource(lifetime)){
                lookup=cancel;
                var token=cancel.Token;
                try{
                    bool Current()=>!token.IsCancellationRequested && !removedFromQueue && State=="待下载";
                    var title=new Progress<string>(value=>{
                        if(!Current() || !string.IsNullOrWhiteSpace(Data.Title ?? copyTitle) || string.IsNullOrWhiteSpace(value))return;
                        SetTitle(value);
                        PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Name)));
                        previewUpdated?.Invoke();
                    });
                    // A local browser hit needs neither a network slot nor an extractor process.
                    if(fromCopy){
                        var picture=await BrowserPreview.Lookup(Url,title,token);
                        if(!Current())return;
                        if(picture!=null){
                            var thumb=await Task.Run(()=>Covers.BrowserImage(picture),token);
                            if(!Current())return;
                            if(thumb!=null){
                                cover=thumb;
                                PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(CoverImage)));
                                if(thumb.PixelWidth>=640){copiedImage=picture;return;}
                                // Small list thumbnails render immediately but do not replace site artwork.
                            }
                        }
                    }
                    await lookups.WaitAsync(token);
                    try{
                        if(SitePacing.Waiting(Url,true))return;
                        cancel.CancelAfter(16000);
                        string id=Covers.YouTubeId(new Uri(Url));
                        string link=Url;
                        // Start the CDN request on the same worker, even during a busy paste animation.
                        bool direct=(cover==null || fromCopy) && Engine.IsPornHub(link);
                        var page=Task.Run(()=>{
                            var uri=Covers.PageInfo(cfg,link,token,title);
                            token.ThrowIfCancellationRequested();
                            var picture=direct?Covers.FastImage(cfg,link,uri,token):null;
                            return (uri,picture);
                        },token);
                        byte[] bytes=null;
                        if(id!=null && cover==null){
                            var art=new Uri("https://i.ytimg.com/vi/"+id+"/maxresdefault.jpg");
                            bytes=await Task.Run(()=>Covers.FastImage(cfg,Url,art,token),token);
                            if(Current() && bytes!=null)RequestCover(null,cfg,bytes);
                        }
                        var (image,directBytes)=await page;
                        if(!Current() || SitePacing.Waiting(Url,true))return;
                        if(direct && cover!=null){
                            if(directBytes!=null)RequestCover(null,cfg,directBytes);
                            return;
                        }
                        if(bytes!=null || cover!=null){
                            if(string.IsNullOrWhiteSpace(Data.Title))
                                await Task.Run(()=>Engine.PosterOnly(cfg,Url,token,title,true),token);
                            return;
                        }
                        if(image==null && id!=null)image=new Uri("https://i.ytimg.com/vi/"+id+"/hqdefault.jpg");
                        bytes=direct?directBytes:await Task.Run(()=>Covers.FastImage(cfg,link,image,token),token);
                        if(!Current() || SitePacing.Waiting(Url,true))return;
                        if(copyOnly && bytes==null)return;
                        if(bytes!=null){RequestCover(null,cfg,bytes);return;}
                        var result=await Task.Run(()=>Engine.PosterOnly(cfg,Url,token,title),token);
                        if(Current() && cover==null)RequestCover(result.url,cfg,result.bytes);
                    }finally{lookups.Release();}
                }catch(Exception){ /* Preview errors never fail the download. */ }
                finally{lookup=null;}
            }
        }

        public void ForgetCover(){
            removedFromQueue=true;
            StopPreview();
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
                if(!removedFromQueue && cover==null && (!checkedCache ||
                    (Done && Data.FileName!=null && attemptedFile!=Data.FileName)))LoadCover();
                return cover;
            }
        }
        public void RequestCover(string url,Config config,byte[] picture=null){
            if(removedFromQueue || original)return;
            if(fromCopy){
                if(picture!=null || copiedImage==null)ShowCopiedImage(picture,url,config);
                return;
            }
            if(!Covers.Valid(url,out var uri)){
                if(picture==null)return;
                uri=null;
            }
            staged=picture;poster=uri;route=config;
            LoadCover();
        }
        async void ShowCopiedImage(byte[] bytes,string url,Config cfg){
            if(bytes==null){
                if(!Covers.Valid(url,out var uri))return;
                var token=lookup?.Token ?? lifetime;
                try{bytes=await Task.Run(()=>Covers.FastImage(cfg,Url,uri,token),token);}
                catch(OperationCanceledException){return;}
                if(bytes==null || token.IsCancellationRequested || !fromCopy || copiedImage!=null)return;
            }
            copiedImage=bytes;
            var thumb=await Task.Run(()=>Covers.MemoryPreview(bytes));
            if(removedFromQueue || original || copiedImage!=bytes || thumb==null)return;
            cover=thumb;
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(CoverImage)));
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
            else if(previewRoute!=null && State=="待下载" && (cover==null || string.IsNullOrWhiteSpace(Data.Title)))ReadPoster();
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

        internal static bool CanPreview(string url){
            if(!Valid(url,out var uri))return false;
            string host=uri.IdnHost.ToLowerInvariant();
            return SiteCookies.Site(host)!=null || host=="youtu.be" || host=="b23.tv";
        }
        internal static string YouTubeId(Uri uri){
            string host=uri.IdnHost.ToLowerInvariant();
            string path=uri.AbsolutePath;
            string id=null;
            if(host=="youtu.be")id=path.Trim('/');
            else if(host=="youtube.com" || host.EndsWith(".youtube.com",StringComparison.Ordinal)){
                if(path=="/watch")id=System.Text.RegularExpressions.Regex.Match(uri.Query,@"[?&]v=([^&]+)").Groups[1].Value;
                else id=System.Text.RegularExpressions.Regex.Match(path,@"^/(?:shorts|live|embed)/([^/]+)/?$").Groups[1].Value;
            }
            return id!=null && System.Text.RegularExpressions.Regex.IsMatch(id,@"^[a-zA-Z0-9_-]{11}$")?id:null;
        }
        // Only public page headers on known sites, no cookies, no browser session.
        // Keep page data and signed image URLs out of persistent settings.
        static readonly Regex metaTags=new Regex(@"<meta\s+[^>]{1,8192}>",RegexOptions.IgnoreCase);
        static readonly Regex attrs=new Regex(@"(?:^|\s)(property|name|content)\s*=\s*(?:""([^""]*)""|'([^']*)'|([^\s>]+))",RegexOptions.IgnoreCase);
        internal static (string name,string image) ParseHead(string html){
            string name=null,image=null;
            foreach(Match tag in metaTags.Matches(html)){
                string key=null,value=null;
                foreach(Match a in attrs.Matches(tag.Value)){
                    string v=a.Groups[2].Value+a.Groups[3].Value+a.Groups[4].Value;
                    if(a.Groups[1].Value.Equals("content",StringComparison.OrdinalIgnoreCase))value=WebUtility.HtmlDecode(v).Trim();
                    else key=v.ToLowerInvariant();
                }
                if(string.IsNullOrEmpty(value))continue;
                if(key=="og:title" || (key=="twitter:title" && name==null))name=value;
                if(key=="og:image" || (key=="twitter:image" && image==null))image=value;
                if(name!=null && image!=null)break;
            }
            if(name==null && image!=null){
                var t=Regex.Match(html,@"<title\b[^>]*>([^<]{1,1024})</title>",RegexOptions.IgnoreCase);
                if(t.Success)name=WebUtility.HtmlDecode(t.Groups[1].Value);
            }
            if(name!=null){
                name=Regex.Replace(name,@"\s+"," ").Trim();
                name=Regex.Replace(name,@"(?:\s+-\s+(?:YouTube|Pornhub(?:\.com)?)|_哔哩哔哩_bilibili)$","",RegexOptions.IgnoreCase);
                if(name.Length>500 || name.Length==0)name=null;
            }
            return (name,image);
        }
        internal static bool TrustedPoster(Uri page,Uri art){
            if(!Valid(art.AbsoluteUri,out _))return false;
            string host=art.IdnHost.ToLowerInvariant();
            if(page.IdnHost==host)return true;
            foreach(string cdn in new[]{".phncdn.com",".hdslb.com",".bilivideo.com",".ytimg.com",".twimg.com",
                ".vimeocdn.com",".sinaimg.cn",".dmcdn.net",".cdninstagram.com",".douyinpic.com",".tiktokcdn.com"})
                if(host.EndsWith(cdn,StringComparison.Ordinal))return true;
            return false;
        }
        // The site's inline styles often push OG tags well beyond 96 KiB.
        // Scan only complete tags, carry a split tag over, and publish the title
        // before waiting for the rest of the header or opening the CDN connection.
        internal static Uri ReadPornHubHead(TextReader input,Uri page,IProgress<string> title,CancellationToken token){
            var data=new char[8192];
            string tail="";
            bool named=false;
            Uri poster=null;
            for(int total=0;total<256*1024;){
                token.ThrowIfCancellationRequested();
                int n=input.Read(data,0,total==0?1536:Math.Min(data.Length,256*1024-total));
                if(n==0)break;
                total+=n;
                string part=tail+new string(data,0,n);
                int end=part.IndexOf("</head>",StringComparison.OrdinalIgnoreCase);
                if(end>=0)part=part.Substring(0,end);
                if(!named){
                    var match=Regex.Match(part,@"<title\b[^>]*>\s*([^<]{1,1024}?)\s+[-|–]\s+Pornhub(?:\.com)?\s*</title>",RegexOptions.IgnoreCase);
                    if(match.Success){
                        string name=Regex.Replace(WebUtility.HtmlDecode(match.Groups[1].Value),@"\s+"," ").Trim();
                        if(name.Length>0 && name.Length<=500){title.Report(name);named=true;}
                    }
                }
                if(part.IndexOf("<meta",StringComparison.OrdinalIgnoreCase)>=0){
                    var info=ParseHead(part);
                    if(!named && info.name!=null){title.Report(info.name);named=true;}
                    if(!string.IsNullOrEmpty(info.image) && Uri.TryCreate(page,info.image,out var art) &&
                       Valid(art.AbsoluteUri,out _) && art.IdnHost.EndsWith(".phncdn.com",StringComparison.OrdinalIgnoreCase))
                        poster=art;
                }
                if(named && poster!=null)return poster;
                if(end>=0)break;
                int start=part.LastIndexOf('<');
                if(start>=0 && part.Length-start<=8192 &&
                    (part.IndexOf('>',start)<0 || part.IndexOf("<title",start,StringComparison.OrdinalIgnoreCase)==start))
                    tail=part.Substring(start);
                else tail=part.Substring(Math.Max(0,part.Length-1100));
            }
            return named?poster:null;
        }
        internal static Uri PageInfo(Config cfg,string link,CancellationToken token,IProgress<string> title){
            Uri page=new Uri(link);
            string youtube=YouTubeId(page);
            if(youtube!=null)
                page=new Uri("https://www.youtube.com/oembed?format=json&url="+Uri.EscapeDataString("https://www.youtube.com/watch?v="+youtube));
            using(var stop=CancellationTokenSource.CreateLinkedTokenSource(token)){
                stop.CancelAfter(Engine.IsPornHub(link)?4200:2600);
                try{
                    for(int i=0;i<3;i++){
                        if(!CanPreview(page.AbsoluteUri) || SitePacing.Waiting(page.AbsoluteUri,true))break;
                        var req=WebRequest.CreateHttp(page);
                        string proxy=ProxyRoute.Resolve(cfg,page.AbsoluteUri);
                        req.Proxy=proxy.Length==0?null:new WebProxy(proxy);
                        req.AllowAutoRedirect=false;
                        req.UserAgent="Mozilla/5.0";
                        req.Accept=youtube==null?"text/html":"application/json";
                        req.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
                        req.Timeout=req.ReadWriteTimeout=2500;
                        using(stop.Token.Register(req.Abort))
                        using(var response=(HttpWebResponse)req.GetResponse()){
                            if((int)response.StatusCode>=300 && (int)response.StatusCode<400 &&
                               Uri.TryCreate(page,response.Headers["Location"],out var redirected)){
                                page=redirected;continue;
                            }
                            if(response.StatusCode!=HttpStatusCode.OK)break;
                            if(youtube!=null && response.ContentType.StartsWith("application/json",StringComparison.OrdinalIgnoreCase)){
                                using(var input=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
                                    var buffer=new char[16384];
                                    int n=input.ReadBlock(buffer,0,buffer.Length);
                                    var metadata=Files.Json().Deserialize<System.Collections.Generic.Dictionary<string,object>>(new string(buffer,0,n));
                                    if(metadata!=null && metadata.TryGetValue("title",out var value) && value is string name && name.Length<=500)
                                        title.Report(name);
                                }
                                return null;
                            }
                            if(!response.ContentType.StartsWith("text/html",StringComparison.OrdinalIgnoreCase))break;
                            using(var reader=new StreamReader(response.GetResponseStream(),Encoding.UTF8)){
                                if(Engine.IsPornHub(page.AbsoluteUri))return ReadPornHubHead(reader,page,title,stop.Token);
                                char[] data=new char[98304];
                                int length=0;
                                while(length<data.Length){
                                    int n=reader.Read(data,length,Math.Min(8192,data.Length-length));
                                    if(n==0)break;
                                    length+=n;
                                    string text=new string(data,0,length);
                                    int end=text.IndexOf("</head>",StringComparison.OrdinalIgnoreCase);
                                    if(end<0 && text.IndexOf("og:image",StringComparison.OrdinalIgnoreCase)<0)continue;
                                    var info=ParseHead(end<0?text:text.Substring(0,end));
                                    if(info.name!=null && (info.image!=null || end>=0)){
                                        title.Report(info.name);
                                        if(!string.IsNullOrWhiteSpace(info.image) && Uri.TryCreate(page,info.image,out var art) && TrustedPoster(page,art))return art;
                                        return null;
                                    }
                                    if(end>=0)break;
                                }
                            }
                            break;
                        }
                    }
                }catch(WebException ex){
                    using(var reply=ex.Response as HttpWebResponse)
                        if((int?)reply?.StatusCode==429)SitePacing.Observe(link,"HTTP 429 Retry-After: "+reply.Headers["Retry-After"]);
                }catch(OperationCanceledException){token.ThrowIfCancellationRequested();}
                catch(IOException){}catch(ArgumentException){}catch(InvalidOperationException){}
            }
            return null;
        }
        internal static byte[] FastImage(Config cfg,string link,Uri art,CancellationToken token){
            if(art==null || SitePacing.Waiting(link,true))return null;
            try{
                var bytes=Fetch(art,cfg,Engine.IsPornHub(link),token);
                if(bytes!=null && bytes.Length>128){
                    if(bytes[0]==0xff){
                        using(var stream=new MemoryStream(bytes)){
                            var frame=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                            if(frame.PixelWidth<240)return null;
                        }
                    }
                    return bytes;
                }
            }catch(WebException e){
                using(var reply=e.Response as HttpWebResponse)
                    if((int?)reply?.StatusCode==429)SitePacing.Observe(link,"HTTP 429 Retry-After: "+reply.Headers["Retry-After"]);
            }catch(Exception){token.ThrowIfCancellationRequested();}
            return null;
        }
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
        internal static BitmapImage BrowserImage(byte[] bytes){
            try{
                using(var stream=new MemoryStream(bytes)){
                    var frame=BitmapFrame.Create(stream,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                    if(frame.PixelWidth<144 || frame.PixelHeight<80 || frame.PixelWidth>1280 || frame.PixelHeight>1280)return null;
                    return Decode(bytes,Math.Min(frame.PixelWidth,640));
                }
            }catch(Exception){return null;}
        }
        internal static BitmapImage MemoryPreview(byte[] bytes){
            try{return Decode(bytes,640);}catch(Exception){return null;}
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
        internal static bool StageRecent(string link,string temp){
            try{
                var file=new FileInfo(Cache(link,".site"));
                if(!file.Exists || file.Length>limit || file.LastWriteTimeUtc<DateTime.UtcNow.AddMinutes(-30))return false;
                var data=File.ReadAllBytes(file.FullName);
                using(var input=new MemoryStream(data)){
                    var frame=BitmapFrame.Create(input,BitmapCreateOptions.IgnoreColorProfile,BitmapCacheOption.None);
                    if(Math.Max(frame.PixelWidth,frame.PixelHeight)<720)return false;
                }
                File.WriteAllBytes(Path.Combine(temp,"cover.jpg"),data);
                return true;
            }catch(Exception){return false;}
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
        static byte[] Fetch(Uri uri,Config config,bool ph,CancellationToken token=default(CancellationToken)){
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
            using(token.Register(req.Abort))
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

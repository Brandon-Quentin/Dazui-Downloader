using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;

namespace Qingzhou {
    internal sealed class AppUpdate {
        const string Repo="Brandon-Quentin/Dazui-Downloader";
        const string Releases="https://github.com/"+Repo+"/releases/";
        const string Api="https://api.github.com/repos/"+Repo+"/releases/latest";
        const string Installer="Dazui-Downloader-Setup.exe";
        const int Limit=32*1024*1024;
        public const string Page=Releases+"latest";
        public Version Version {get;private set;}
        public bool Newer=>Version>new Version(Release.Version);
        public bool Available=>digest!=null && Newer;
        string digest;
        int size;
        public sealed class Asset {
            public string name {get;set;}
            public string state {get;set;}
            public string digest {get;set;}
            public long size {get;set;}
        }
        public sealed class Published {
            public string tag_name {get;set;}
            public bool prerelease {get;set;}
            public bool draft {get;set;}
            public Asset[] assets {get;set;}
        }
        internal static AppUpdate Parse(string json){
            var r=Files.Json().Deserialize<Published>(json);
            if(r==null || r.draft || r.prerelease || !System.Version.TryParse(r.tag_name?.TrimStart('v'),out var version)
               || version.Build<0 || version.Revision>=0 || r.tag_name!="v"+version)
                throw new InvalidDataException("正式版本信息无效。");
            var update=new AppUpdate{Version=version};
            var asset=r.assets?.SingleOrDefault(a=>a.name==Installer && a.state=="uploaded");
            if(asset!=null && asset.size>0 && asset.size<=Limit && asset.digest!=null &&
               asset.digest.Length==71 && asset.digest.StartsWith("sha256:",StringComparison.Ordinal) &&
               asset.digest.Skip(7).All(Uri.IsHexDigit)){
                update.digest=asset.digest.Substring(7);update.size=(int)asset.size;
            }
            return update;
        }
        // Only send the public release request. Files, cookies and task URLs stay local.
        static void Fetch(string url,Config cfg,Stream output,int limit,CancellationToken token,Action<int> progress=null){
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            var uri=new Uri(url);
            for(int hop=0;hop<5;hop++){
                token.ThrowIfCancellationRequested();
                if(uri.Scheme!="https" || !uri.IsDefaultPort || uri.UserInfo.Length!=0 ||
                   !(uri.Host=="api.github.com" || uri.Host=="github.com" || uri.Host=="release-assets.githubusercontent.com" || uri.Host=="objects.githubusercontent.com"))
                    throw new InvalidDataException("更新地址无效。");
                var req=(HttpWebRequest)WebRequest.Create(uri);
                req.UserAgent="Dazui-Downloader/"+Release.Version;
                req.AllowAutoRedirect=false;
                req.Timeout=req.ReadWriteTimeout=15000;
                req.Proxy=cfg.SystemProxy?WebRequest.GetSystemWebProxy():(cfg.UseProxy?new WebProxy(ProxyRoute.Manual(cfg.Proxy)):null);
                using(token.Register(req.Abort))
                using(var response=(HttpWebResponse)req.GetResponse()){
                    int status=(int)response.StatusCode;
                    if(status>=300 && status<400 && response.Headers["Location"]!=null){
                        uri=new Uri(uri,response.Headers["Location"]);continue;
                    }
                    if(status!=200 || response.ContentLength>limit)throw new InvalidDataException("发布文件大小异常。");
                    using(var input=response.GetResponseStream()){
                        byte[] buffer=new byte[65536];int read,total=0;
                        while((read=input.Read(buffer,0,buffer.Length))>0){
                            token.ThrowIfCancellationRequested();
                            if((total+=read)>limit)throw new InvalidDataException("发布文件超出限制。");
                            output.Write(buffer,0,read);progress?.Invoke((int)(100L*total/limit));
                        }
                    }
                    return;
                }
            }
            throw new InvalidDataException("下载重定向异常。");
        }
        public static AppUpdate Latest(Config cfg,CancellationToken token){
            using(var output=new MemoryStream()){
                Fetch(Api,cfg,output,2*1024*1024,token);
                return Parse(Encoding.UTF8.GetString(output.ToArray()));
            }
        }
        public string Download(Config cfg,CancellationToken token,Action<int> progress){
            if(!Available)throw new InvalidOperationException();
            string folder=Path.Combine(Files.Temp,"qz-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            string path=Path.Combine(folder,Installer);
            try{
                using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None))
                    Fetch(Releases+"download/v"+Version+"/"+Installer,cfg,stream,size,token,progress);
                token.ThrowIfCancellationRequested();
                using(var stream=File.OpenRead(path))Verify(stream);
                return path;
            }catch{Files.CleanTemp(folder);throw;}
        }
        internal void Verify(FileStream file){
            using(var sha=SHA256.Create()){
                if(file.Length!=size || !BitConverter.ToString(sha.ComputeHash(file)).Replace("-","").Equals(digest,StringComparison.OrdinalIgnoreCase)
                   || AssemblyName.GetAssemblyName(file.Name).Version.ToString(3)!=Version.ToString())
                    throw new InvalidDataException("安装包校验失败。");
            }
        }
        public void Start(string path){
            if(!Available)throw new InvalidOperationException();
            using(var file=File.OpenRead(path)){
                Verify(file);
                using(var process=Process.Start(new ProcessStartInfo(path,"--update"){UseShellExecute=false,WorkingDirectory=Files.Home}))
                    if(process==null)throw new IOException();
            }
        }
    }

    internal partial class Program {
        AppUpdate latest;
        bool checking;
        string updateError,stagedInstaller;
        CancellationTokenSource updateTransfer;
        void SetupUpdates(){
            win.Loaded+=(s,e)=>CheckLatest();
            Click("Updates",OpenUpdates);Click("NewVersion",OpenUpdates);
            Click("CheckRelease",CheckLatest);
            Click("OpenRelease",()=>{
                try{Process.Start(new ProcessStartInfo(AppUpdate.Page){UseShellExecute=true});}
                catch{Warn("无法打开浏览器，请访问 "+AppUpdate.Page);}
            });
            Click("InstallRelease",InstallUpdate);
        }
        void OpenUpdates(){
            OpenModal(false);Show("InfoBody",false);Show("UpdateBody",true);
            Get<ScrollViewer>("DialogScroll").ScrollToHome();
            Label("ModalTitle").Text="软件更新";
            if(latest==null && !checking)CheckLatest();else DisplayUpdate();
        }
        void DisplayUpdate(){
            bool active=updateTransfer!=null,ready=stagedInstaller!=null,newer=latest?.Newer==true;
            Show("NewVersion",newer);
            if(newer)Btn("NewVersion").Content="更新至 v"+latest.Version;
            Btn("CheckRelease").IsEnabled=!checking && !active && !ready;
            Btn("InstallRelease").Content=active?"取消下载":ready?"重启并安装":"软件内更新";
            Btn("InstallRelease").IsEnabled=!checking && latest?.Available==true;
            Show("ReleaseProgress",active);
            var box=Get<Border>("ReleaseNotice");
            var title=Label("ReleaseTitle");var note=Label("ReleaseNote");box.Tag="Info";
            if(checking){title.Text="正在检查更新";note.Text="正在查询 GitHub 上的最新正式版…";}
            else if(active){title.Text="正在下载 v"+latest.Version;note.Text="下载完成后将自动核对文件大小、SHA-256 和版本号。";}
            else if(updateError!=null){box.Tag="Attention";title.Text="更新未完成";note.Text=updateError;}
            else if(ready){box.Tag="Ready";title.Text="v"+latest.Version+" 校验通过";note.Text="点击「重启并安装」后自动备份旧版并重新打开软件。";}
            else if(newer){title.Text="发现新版本 v"+latest.Version;note.Text=latest.Available?
                "可在软件内下载更新，安装前会再次确认。":"暂无可校验的安装包，请前往 GitHub 查看发布详情。";}
            else if(latest!=null){box.Tag="Ready";title.Text="暂无可用更新";note.Text="GitHub 最新正式版为 v"+latest.Version+"。每次启动都会自动检查。";}
        }
        async void CheckLatest(){
            if(checking || updateTransfer!=null || stagedInstaller!=null)return;
            checking=true;latest=null;updateError=null;DisplayUpdate();
            var cfg=config;
            try{latest=await Task.Run(()=>AppUpdate.Latest(cfg,lifetime.Token));}
            catch{updateError="无法获取 GitHub 版本信息。请检查网络或代理，也可直接前往 GitHub。";}
            finally{checking=false;if(!lifetime.IsCancellationRequested)DisplayUpdate();}
        }
        async void InstallUpdate(){
            if(updateTransfer!=null){updateTransfer.Cancel();return;}
            if(latest?.Available!=true || checking)return;
            if(stagedInstaller!=null){
                if(Busy || pausingAll || deleting || closing){Warn("请先暂停全部下载，等待任务停止后再安装。");return;}
                SaveQueue();if(savingFailed)return;
                try{latest.Start(stagedInstaller);win.Close();}
                catch{stagedInstaller=null;updateError="安装包已变化或无法启动，请重新下载。";DisplayUpdate();}
                return;
            }
            using(var source=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token)){
                var bar=Get<ProgressBar>("ReleaseProgress");bar.Value=0;
                var cfg=config;updateTransfer=source;updateError=null;DisplayUpdate();
                try{
                    stagedInstaller=await Task.Run(()=>latest.Download(cfg,source.Token,
                        pct=>win.Dispatcher.BeginInvoke(new Action(()=>{if(updateTransfer==source)bar.Value=pct;}))));
                }catch(InvalidDataException){updateError="安装包未通过校验，已停止更新。可重试或前往 GitHub。";}
                catch{if(!source.IsCancellationRequested)updateError="下载失败，请检查网络、代理和软件目录的写入权限。";}
                finally{updateTransfer=null;if(!lifetime.IsCancellationRequested)DisplayUpdate();}
            }
        }
    }
}

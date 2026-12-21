using System;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

namespace Qingzhou {
    internal static partial class Setup {
        const string App="大嘴下载器.exe";
        static Stream Resource(string name)=>typeof(Setup).Assembly.GetManifestResourceStream(name);
        static string Digest(string path){
            using(var sha=SHA256.Create())
            using(var f=File.OpenRead(path))return BitConverter.ToString(sha.ComputeHash(f)).Replace("-","");
        }
        static void CheckDirectory(string path){
            Directory.CreateDirectory(path);
            if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException("请选择普通文件夹。");
        }
#if !OFFLINE
        static async Task Fetch(string file,string url,string hash,Action<int,string> report,int start,int span,CancellationToken token){
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            using(var client=new WebClient()){
                client.Headers[HttpRequestHeader.UserAgent]="Dazui-Setup/"+Release.Version;
                client.DownloadProgressChanged+=(s,e)=>report(start+span*e.ProgressPercentage/100,"获取组件  ·  "+Path.GetFileName(url));
                using(token.Register(client.CancelAsync)){
                    token.ThrowIfCancellationRequested();
                    await client.DownloadFileTaskAsync(new Uri(url),file).ConfigureAwait(false);
                }
            }
            token.ThrowIfCancellationRequested();
            report(start+span,"正在校验 "+Path.GetFileName(url));
            if(!Digest(file).Equals(hash,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("组件 SHA-256 校验失败。");
        }
#endif
        internal static async Task Install(string target,Action<int,string> report,CancellationToken token){
            target=Path.GetFullPath(target);
            if(target.TrimEnd('\\').Equals(Path.GetPathRoot(target).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
                throw new IOException("请为软件选择独立文件夹。");
            string exe=Path.Combine(target,App),tools=Path.Combine(target,"工具");
            CheckDirectory(target);
            if(!File.Exists(exe) && Directory.EnumerateFileSystemEntries(target).Any() &&
               !Directory.EnumerateFileSystemEntries(target).All(p=>Path.GetFileName(p)=="工具" || p==Assembly.GetExecutingAssembly().Location))
                throw new IOException("请选择空文件夹，或选择已有大嘴下载器.exe 的目录进行升级。");
            if(File.Exists(Path.Combine(target,"数据","运行.lock")))throw new IOException("请先关闭大嘴下载器后重试。");
            string stage=Path.Combine(target,".setup-"+Guid.NewGuid().ToString("N"));
            CheckDirectory(stage);
            string[] required={"yt-dlp.exe","aria2c.exe","ffmpeg.exe","ffprobe.exe"};
            try{
                bool Need(string name)=>!File.Exists(Path.Combine(tools,name));
#if OFFLINE
                required=required.Concat(new[]{"deno.exe","LICENSE.txt","THIRD_PARTY.md","NOTICES.md"}).ToArray();
                await Task.Run(()=>UnpackOffline(stage,required,report,token),token).ConfigureAwait(false);
#else
                void Extract(string archive,string prefix,string name) {
                    using(var input=File.OpenRead(Path.Combine(stage,archive)))
                    using(var package=new ZipArchive(input,ZipArchiveMode.Read)){
                        var entry=package.GetEntry(prefix+name);
                        if(entry==null)throw new InvalidDataException("组件压缩包缺少 "+name);
                        using(var content=entry.Open())
                        using(var destination=File.Open(Path.Combine(stage,name),FileMode.CreateNew,FileAccess.Write))
                            content.CopyTo(destination);
                    }
                }
                if(Need(required[0]))await Fetch(Path.Combine(stage,required[0]),
                    "https://github.com/yt-dlp/yt-dlp/releases/download/2026.08.19/yt-dlp.exe",
                    "66674953FE251B89F4D08C5F0E35E0728679BD67AB3D7D05C0562AF101DD3E7A",report,1,16,token);
                if(Need(required[1])){
                    await Fetch(Path.Combine(stage,"aria.zip"),
                        "https://github.com/aria2/aria2/releases/download/release-1.37.0/aria2-1.37.0-win-64bit-build1.zip",
                        "67D015301EEF0B612191212D564C5BB0A14B5B9C4796B76454276A4D28D9B288",report,18,4,token);
                    Extract("aria.zip","aria2-1.37.0-win-64bit-build1/",required[1]);
                }
                if(Need(required[2]) || Need(required[3])){
                    await Fetch(Path.Combine(stage,"ffmpeg.zip"),
                        "https://github.com/GyanD/codexffmpeg/releases/download/8.1.1/ffmpeg-8.1.1-essentials_build.zip",
                        "6F58CE889F59C311410F7D2B18895B33C03456463486F3B1EBC93D97A0F54541",report,23,70,token);
                    foreach(var name in required.Skip(2).Where(Need))
                        Extract("ffmpeg.zip","ffmpeg-8.1.1-essentials_build/bin/",name);
                }
#endif
                string staged=Path.Combine(stage,App);
                using(var src=Resource("Downloader.exe"))
                using(var output=File.Create(staged))src.CopyTo(output);
                if(AssemblyName.GetAssemblyName(staged).Version.ToString(3)!=Release.Version)throw new IOException("主程序版本不符。");
                token.ThrowIfCancellationRequested();
                report(96,"正在安装主程序");
                CheckDirectory(tools);
                if(File.Exists(Path.Combine(target,"数据","运行.lock")))throw new IOException("请先关闭大嘴下载器后重试。");
                foreach(string name in required.Where(Need)) File.Move(Path.Combine(stage,name),Path.Combine(tools,name));
                if(File.Exists(exe)){
                    if(File.Exists(Path.Combine(target,"数据","运行.lock")))throw new IOException("请退出大嘴下载器。");
                    string backup=Path.Combine(target,"历史版本");CheckDirectory(backup);
                    string old; int i=1;
                    do{old=Path.Combine(backup,$"大嘴下载器_{DateTime.Today:yyyy-MM-dd}_{i++:00}.exe");}while(File.Exists(old));
                    File.Replace(staged,exe,old);
                } else File.Move(staged,exe);
                report(100,"安装完成");
            }finally{
                // Remove only known files created in this unique staging directory.
                foreach(var name in required.Concat(new[]{App,"aria.zip","ffmpeg.zip"})){
                    try{File.Delete(Path.Combine(stage,name));}catch(IOException){}
                }
                try{Directory.Delete(stage,false);}catch(IOException){}
            }
        }

        internal static string UpgradeTarget(string folder){
            var stage=new DirectoryInfo(folder);
            if(!System.Text.RegularExpressions.Regex.IsMatch(stage.Name,@"^qz-[a-f0-9]{32}$") ||
                stage.Parent?.Name!="临时" || stage.Parent.Parent?.Name!="数据" || stage.Parent.Parent.Parent==null)
                throw new IOException("升级目录无效。");
            var target=stage.Parent.Parent.Parent;
            foreach(var dir in new[]{stage,stage.Parent,stage.Parent.Parent,target})
                if((dir.Attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("请选择普通软件目录。");
            var path=Path.Combine(target.FullName,App);
            if(!File.Exists(path) || (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0 ||
               AssemblyName.GetAssemblyName(path).Version>=new Version(Release.Version+".0"))
                throw new IOException("当前版本已更新或原程序不可用。");
            return target.FullName;
        }
        static void ApplyUpdate(){
            try{
                string target=UpgradeTarget(AppDomain.CurrentDomain.BaseDirectory);
                string gate=Path.Combine(target,"数据","运行.lock");
                for(int n=0;n<150 && File.Exists(gate);n++)Thread.Sleep(100);
                if(File.Exists(gate))throw new IOException("请先退出运行中的大嘴下载器。");
                Thread.Sleep(300);
                Install(target,(pct,message)=>{},CancellationToken.None).GetAwaiter().GetResult();
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(target,App)){
                    WorkingDirectory=target,UseShellExecute=false
                });
            }catch(Exception ex){
                MessageBox.Show(ex.GetBaseException().Message+"\n请重新打开大嘴下载器，或从 GitHub 下载正式版。","升级未完成",MessageBoxButton.OK,MessageBoxImage.Warning);
            }
        }
        [STAThread] static void Main(string[] args){
            if(args.Length==1 && args[0]=="--update"){ApplyUpdate();return;}
            var app=new Application();
            Window w;using(var input=Resource("Setup.xaml"))w=(Window)XamlReader.Load(input);
            T Find<T>(string id) where T:FrameworkElement=>(T)w.FindName(id);
            using(var stream=Resource("logo.png")){
                var img=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
                Find<Image>("Brand").Source=img;
            }
            var dir=Find<TextBox>("Directory");
            var browse=Find<Button>("Browse");var install=Find<Button>("Install");
            var status=Find<TextBlock>("State");var progress=Find<ProgressBar>("Progress");
            var run=Find<CheckBox>("Run");
            Find<TextBlock>("Build").Text="安装向导    /    v"+Release.Version+"    ·    Windows x64";
            w.Title="大嘴下载器  v"+Release.Version+"  安装向导";
#if OFFLINE
            Find<TextBlock>("Build").Text="完整离线版    /    v"+Release.Version+"    ·    Windows x64";
            w.Title="大嘴下载器  v"+Release.Version+"  完整离线安装";
            Find<TextBlock>("InstallInfo").Text="安装无需联网，已包含 yt-dlp、aria2、FFmpeg、ffprobe 和 Deno。选择原软件目录可保留已有组件、队列、历史、设置和下载文件。";
            install.Content="离线安装";
#endif
            string home=AppDomain.CurrentDomain.BaseDirectory;
            dir.Text=File.Exists(Path.Combine(home,App))?home:Path.Combine(home,"大嘴下载器");
            browse.Click+=(s,e)=>{
                using(var pick=new Forms.FolderBrowserDialog{Description="选择空目录或现有大嘴下载器目录",SelectedPath=dir.Text}){
                    if(pick.ShowDialog()==Forms.DialogResult.OK)dir.Text=pick.SelectedPath;
                }
            };
            CancellationTokenSource cts=null;
            bool cancel=false;
            w.Closing+=(s,e)=>{if(cts!=null){e.Cancel=true;cancel=true;cts.Cancel();status.Text="正在取消…";}};
            install.Click+=async(s,e)=>{
                string target=dir.Text.Trim().Trim('"');
                if(!Path.IsPathRooted(target)){status.Text="请填写完整目录。";return;}
                dir.IsEnabled=browse.IsEnabled=install.IsEnabled=false;
                progress.Value=0;install.Content="正在安装";status.Text="正在准备组件…";
                cts=new CancellationTokenSource();
                bool success=false;
                try{
                    await Task.Run(()=>Install(target,(pct,text)=>w.Dispatcher.Invoke(()=>{
                        if(pct>=progress.Value){progress.Value=pct;status.Text=text;}
                    }),cts.Token));
                    success=true;
                }catch(Exception ex){
                    if(!cancel)MessageBox.Show(w,ex.GetBaseException().Message+"\n请检查安装路径、可用空间和安装包完整性。","安装未完成",MessageBoxButton.OK,MessageBoxImage.Warning);
                    install.Content="重新安装";status.Text="安装未完成，现有数据已保留。";
                    dir.IsEnabled=browse.IsEnabled=install.IsEnabled=true;
                }finally{cts.Dispose();cts=null;}
                if(success && !cancel){
                    if(run.IsChecked==true){
                        try{System.Diagnostics.Process.Start(Path.Combine(target,App));}
                        catch(Exception err){MessageBox.Show(w,"安装已完成，请手动打开大嘴下载器。\n"+err.Message);}
                    }else MessageBox.Show(w,"安装已完成。\n"+target,"大嘴下载器");
                }
                if(success || cancel)w.Close();
            };
            app.Run(w);
        }
    }
}

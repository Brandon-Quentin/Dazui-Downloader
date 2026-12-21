using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Qingzhou {
    internal enum ProxyStatus { Checking, Detected, Direct, Manual, Unavailable, Error }
    internal static class ProxyRoute {
        static bool Valid(Uri address)=>address!=null && address.IsAbsoluteUri &&
            address.Scheme=="http" && address.Port>0 && address.Host.Length>0 &&
            address.UserInfo.Length==0 && address.PathAndQuery=="/" && address.Fragment.Length==0;
        public static string Manual(string text) {
            text=(text??"").Trim();
            if(text.Length>0 && text.All(char.IsDigit)){
                if(!ushort.TryParse(text,out var port) || port==0)
                    throw new InvalidDataException("端口号应为 1 到 65535 之间的整数。请核对代理软件中的混合端口或 HTTP 端口。");
                text=IPAddress.Loopback.ToString()+":"+port;
            }
            if(!text.Contains("://"))text="http://"+text;
            if(text.Any(char.IsWhiteSpace) || text.IndexOfAny(new[]{'@','\\','"','?' ,'#'})>=0 ||
               !Uri.TryCreate(text,UriKind.Absolute,out var u) || !Valid(u))
                throw new InvalidDataException("请填写本机端口号或完整的 HTTP 代理地址，不要包含账号、密码或路径。");
            return u.GetLeftPart(UriPartial.Authority);
        }
        // Evaluate Windows rules for the origin only. Do not pass access tokens or URL paths to a PAC script.
        internal static string SystemAddress(string url,IWebProxy resolver) {
            var page=new Uri(url);
            var origin=new UriBuilder(page.Scheme,page.IdnHost,page.Port).Uri;
            var proxy=resolver.GetProxy(origin);
            if(proxy==null || proxy==origin)return "";
            if(!Valid(proxy))throw new InvalidDataException(Failure.SafePrefix+"系统代理类型不支持。请在「代理设置与教程」中填写 HTTP 代理。");
            return proxy.GetLeftPart(UriPartial.Authority);
        }
        public static string Resolve(Config c,string url) {
            if(!c.SystemProxy)return c.UseProxy?Manual(c.Proxy):"";
            try{return SystemAddress(url,WebRequest.GetSystemWebProxy());}
            catch(InvalidDataException){throw;}
            catch(Exception){throw new InvalidDataException(Failure.SafePrefix+"无法读取系统代理。请在「代理设置与教程」选择手动设置或直连。");}
        }
        internal static (ProxyStatus status,string detail) Preview(string url) {
            try {
                string address=Resolve(Config.Fresh(),url);
                if(address.Length==0)return (ProxyStatus.Direct,"Windows 对该地址使用直连。不同网站可能使用不同的连接方式。");
                Uri proxy=new Uri(address);
                if(proxy.IsLoopback){
                    using(var client=new TcpClient(proxy.HostNameType==UriHostNameType.IPv6?AddressFamily.InterNetworkV6:AddressFamily.InterNetwork)){
                        try {
                            var attempt=client.ConnectAsync(proxy.DnsSafeHost,proxy.Port);
                            if(!attempt.Wait(1500) || !client.Connected)return (ProxyStatus.Unavailable,"请打开代理软件，再点「重新检测」。");
                        } catch(Exception){return (ProxyStatus.Unavailable,"请打开代理软件并检查端口，再点「重新检测」。");}
                    }
                    return (ProxyStatus.Detected,"本机代理端口可连接。各网站的连接方式由 Windows 规则决定。");
                }
                return (ProxyStatus.Detected,"已读取 Windows 代理规则，未测试目标网站。");
            } catch(Exception e){return (ProxyStatus.Error,Failure.Describe(e.Message));}
        }
    }

    internal partial class Program {
        int proxyRequest,homeProxyRequest;
        bool guideOnly,showTutorial;
        void OpenSettings(bool guide){
            OpenModal(true);
            Get<ScrollViewer>("DialogScroll").ScrollToHome();
            Show("SettingsTabs",!guide);Show("SavePanel",!guide);Show("DownloadPanel",!guide);
            Get<RadioButton>(guide?"NetworkPage":"GeneralPage").IsChecked=true;
            ChangeSettingsPage();
            guideOnly=guide;showTutorial=false;
            Show("Defaults",!guide);
            Show("SaveProxy",guide);
            Label("ModalTitle").Text=guide?"代理设置与教程":"下载设置";
            Fill(config);
        }
        void ChangeSettingsPage(){
            bool general=Get<RadioButton>("GeneralPage").IsChecked==true;
            Show("LocationPanel",general);
            Show("ConnectionPanel",!general);
            Get<ScrollViewer>("DialogScroll").ScrollToHome();
        }
        void SetupProxy(){
            foreach(string name in new[]{"GeneralPage","NetworkPage"})
                Get<RadioButton>(name).Checked+=(s,e)=>ChangeSettingsPage();
            foreach(string key in new[]{"ProxyAuto","ProxyManual","ProxyDirect"})
                Get<RadioButton>(key).Click+=(s,e)=>UpdateProxy();
            Click("RefreshProxy",UpdateProxy);
            Click("ExpandGuide",()=>{showTutorial=true;Show("ProxyTutorial",true);Show("ExpandGuide",false);});
            win.Loaded+=(s,e)=>RefreshHomeProxy();
            bool returning=false;
            win.Deactivated+=(s,e)=>returning=true;
            win.Activated+=(s,e)=>{
                if(!returning || !win.IsLoaded)return;
                returning=false;
                if(!Modal)RefreshHomeProxy();
                else if(Get<StackPanel>("ConfigBody").IsVisible && Get<RadioButton>("ProxyAuto").IsChecked==true)UpdateProxy();
            };
            Click("SaveProxy",()=>{
                if(config.SystemProxy && Get<RadioButton>("ProxyAuto").IsChecked==true){CloseModal();return;}
                try{
                    var copy=config.WithProxy(Get<RadioButton>("ProxyAuto").IsChecked==true,
                        Get<RadioButton>("ProxyManual").IsChecked==true,Box("ProxyBox").Text);
                    Files.Save(Files.Settings,copy);config=copy;
                    UpdatePath();CloseModal();RefreshHomeProxy();
                    Tell(Busy?"代理设置已保存，正在下载的任务保持原连接":"代理设置已保存，可直接重试失败任务");
                } catch(Exception ex){Warn("无法保存代理设置\n"+ex.Message);}
            });
        }
        Task<(ProxyStatus status,string detail)> CheckSystemProxy(){
            string url=rows.FirstOrDefault(r=>r.State=="失败")?.Url??rows.FirstOrDefault()?.Url;
            return Task.Run(()=>ProxyRoute.Preview(url??"https://example.com/"));
        }
        async void RefreshHomeProxy(){
            int id=++homeProxyRequest;
            if(!config.SystemProxy){
                ShowProxyStatus(true,config.UseProxy?ProxyStatus.Manual:ProxyStatus.Direct,null);
                return;
            }
            var result=await CheckSystemProxy();
            if(id==homeProxyRequest && !lifetime.IsCancellationRequested)
                ShowProxyStatus(true,result.status,result.detail);
        }
        async void UpdateProxy(){
            int id=++proxyRequest;
            bool auto=Get<RadioButton>("ProxyAuto").IsChecked==true;
            bool manual=Get<RadioButton>("ProxyManual").IsChecked==true;
            Show("ProxyInput",manual);Show("RefreshProxy",auto);
            Btn("SaveProxy").Content=auto && config.SystemProxy?"完成":"保存代理设置";
            if(!auto){
                ShowProxyStatus(false,manual?ProxyStatus.Manual:ProxyStatus.Direct,null);
                return;
            }
            ShowProxyStatus(false,ProxyStatus.Checking,null);
            var result=await CheckSystemProxy();
            if(id!=proxyRequest || lifetime.IsCancellationRequested)return;
            ShowProxyStatus(false,result.status,result.detail);
            if(config.SystemProxy){
                homeProxyRequest++;
                ShowProxyStatus(true,result.status,result.detail);
            }
        }
        void ShowProxyStatus(bool home,ProxyStatus status,string detail){
            string title,hint,tone="Info";
            switch(status){
                case ProxyStatus.Detected:
                    if(config.SystemProxy){
                        tone="Ready";title="已识别系统代理";
                        hint=home?"无需设置，可直接下载。":"无需设置，保持代理软件运行即可。";
                    }else{
                        tone="Attention";title="已识别系统代理，待保存";
                        hint=guideOnly?"点击「保存代理设置」后生效，无需填写端口。":"点击下方「保存设置」后生效，无需填写端口。";
                    }
                    break;
                case ProxyStatus.Direct:
                    title=home?"当前使用直连":(Get<RadioButton>("ProxyAuto").IsChecked==true?"系统对该地址使用直连":"直连");
                    hint=home?"需要代理？请查看教程。":"能直接访问网站时无需代理。需要代理时，先在代理软件中开启「系统代理」。";
                    break;
                case ProxyStatus.Manual:
                    title=home?"已手动设置代理":"手动设置";
                    hint=home?"请保持代理软件运行。":"代理软件在这台电脑上时，只需填端口号。也可填写完整的 HTTP 代理地址。";
                    break;
                case ProxyStatus.Unavailable:
                    tone="Attention";title="本机代理端口无响应";
                    hint=home?"请启动代理软件后重新检测。":detail;
                    break;
                case ProxyStatus.Error:
                    tone="Attention";title="无法使用系统代理";
                    hint=home?"请按下方教程检查端口。":detail;
                    break;
                default:
                    title="正在检测系统代理";hint="正在读取 Windows 代理设置…";
                    break;
            }
            var card=Get<Border>(home?"HomeProxy":"ProxyNotice");
            card.Tag=tone;card.ToolTip=detail;
            Label(home?"HomeProxyTitle":"ProxyTitle").Text=title;
            Label(home?"HomeProxyHint":"ProxyState").Text=hint;
            if(!home){
                bool open=showTutorial || (guideOnly && status!=ProxyStatus.Detected && status!=ProxyStatus.Checking);
                Show("ProxyTutorial",open);Show("ExpandGuide",!open);
            }
        }
    }
}

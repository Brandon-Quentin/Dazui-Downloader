using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Qingzhou {
    internal static class ProxyRoute {
        static bool Valid(Uri address)=>address!=null && address.IsAbsoluteUri &&
            address.Scheme=="http" && address.Port>0 && address.Host.Length>0 &&
            address.UserInfo.Length==0 && address.PathAndQuery=="/" && address.Fragment.Length==0;
        public static string Manual(string text) {
            text=(text??"").Trim();
            if(!text.Contains("://"))text="http://"+text;
            if(text.Any(char.IsWhiteSpace) || text.IndexOfAny(new[]{'@','\\','"','?' ,'#'})>=0 ||
               !Uri.TryCreate(text,UriKind.Absolute,out var u) || !Valid(u))
                throw new InvalidDataException("请填写 HTTP 代理地址和端口，不要包含账号、密码或路径。");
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
        internal static string Preview(string url) {
            try {
                string address=Resolve(Config.Fresh(),url);
                if(address.Length==0)return "Windows 对该地址使用直连。需要代理时请检查系统设置。";
                Uri proxy=new Uri(address);
                if(proxy.IsLoopback){
                    using(var client=new TcpClient(proxy.HostNameType==UriHostNameType.IPv6?AddressFamily.InterNetworkV6:AddressFamily.InterNetwork)){
                        try {
                            var attempt=client.ConnectAsync(proxy.DnsSafeHost,proxy.Port);
                            if(!attempt.Wait(1500) || !client.Connected)return "本机代理端口无响应。请先启动代理客户端，再重新检测。";
                        } catch(Exception){return "本机代理端口无响应。请检查客户端和端口。";}
                    }
                    return "已识别系统代理，本机端口可连接。";
                }
                return "已识别系统代理。下载时按 Windows 规则选择连接方式。";
            } catch(Exception e){return Failure.Describe(e.Message);}
        }
    }

    internal partial class Program {
        int proxyRequest;
        void OpenSettings(bool guide){
            OpenModal(true);
            Get<ScrollViewer>("DialogScroll").ScrollToHome();
            Show("LocationPanel",!guide);Show("DownloadPanel",!guide);
            Show("Defaults",!guide);Show("ProxyTutorial",guide);Show("ExpandGuide",!guide);
            Show("SaveProxy",guide);
            Label("ModalTitle").Text=guide?"代理设置与教程":"下载设置    v"+Release.Version;
            Fill(config);
        }
        void SetupProxy(){
            foreach(string key in new[]{"ProxyAuto","ProxyManual","ProxyDirect"})
                Get<RadioButton>(key).Click+=(s,e)=>UpdateProxy();
            Click("RefreshProxy",UpdateProxy);
            Click("ExpandGuide",()=>{Show("ProxyTutorial",true);Show("ExpandGuide",false);});
            Click("SaveProxy",()=>{
                try{
                    var copy=config.WithProxy(Get<RadioButton>("ProxyAuto").IsChecked==true,
                        Get<RadioButton>("ProxyManual").IsChecked==true,Box("ProxyBox").Text);
                    Files.Save(Files.Settings,copy);config=copy;
                    UpdatePath();CloseModal();
                    Tell(Busy?"代理设置已保存，正在下载的任务保持原连接":"代理设置已保存，可直接重试失败任务");
                } catch(Exception ex){Warn("无法保存代理设置\n"+ex.Message);}
            });
        }
        async void UpdateProxy(){
            int id=++proxyRequest;
            bool auto=Get<RadioButton>("ProxyAuto").IsChecked==true;
            bool manual=Get<RadioButton>("ProxyManual").IsChecked==true;
            Show("ProxyInput",manual);Show("RefreshProxy",auto);
            var state=Label("ProxyState");
            if(!auto){
                state.Text=manual?"填写 HTTP 或混合端口对应的地址，例如 localhost:8080。":"所有新任务均直接连接，不使用系统代理。";
                state.ToolTip=null;return;
            }
            string url=rows.FirstOrDefault(r=>r.State=="失败")?.Url??rows.FirstOrDefault()?.Url;
            state.ToolTip=url==null?"按示例 HTTPS 地址检查 Windows 路由，不访问示例网站。":"预览第一条失败任务或首条任务的站点规则。不同站点可能不同。";
            state.Text="正在读取 Windows 代理设置…";
            string result=await Task.Run(()=>ProxyRoute.Preview(url??"https://example.com/"));
            if(id==proxyRequest)state.Text=result;
        }
    }
}

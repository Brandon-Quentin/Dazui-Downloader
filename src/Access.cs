using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Qingzhou {
    // Session only. Browser mode delegates to yt-dlp at download time and never exports a cookie jar.
    internal sealed class SiteCookies {
        static readonly string[] Sites={"bilibili.com","youtube.com","youku.com","vimeo.com","dailymotion.com",
            "nicovideo.jp","douyin.com","tiktok.com","weibo.com","weibo.cn","x.com","twitter.com",
            "instagram.com","reddit.com","twitch.tv","pornhub.com"};
        readonly Dictionary<string,List<string>> groups=new Dictionary<string,List<string>>();
        public int Count=>groups.Count;
        public string Browser {get;private set;}
        public static SiteCookies FromBrowser(string name) {
            if(name!="Edge" && name!="Chrome" && name!="Firefox")throw new ArgumentException("请选择支持的浏览器。");
            return new SiteCookies {Browser=name};
        }
        public string BrowserFor(string url,bool skipCheck) {
            if(Browser==null)return null;
            var uri=new Uri(url);
            if(Site(uri.IdnHost)==null)return null;
            RequireSecure(uri,skipCheck);
            return Browser.ToLowerInvariant();
        }
        static void RequireSecure(Uri uri,bool skipCheck){
            if(uri.Scheme!="https" || !uri.IsDefaultPort || !string.IsNullOrEmpty(uri.UserInfo) || skipCheck)
                throw new InvalidDataException("使用 Cookie 需要标准 HTTPS 链接，并且必须开启证书校验。");
        }
        internal static string Site(string host) {
            host=host.ToLowerInvariant().TrimEnd('.');
            return Sites.FirstOrDefault(s=>host==s || host.EndsWith("."+s,StringComparison.Ordinal));
        }
        static bool Alive(string field)=>long.TryParse(field,NumberStyles.None,CultureInfo.InvariantCulture,out long t)
            && (t==0 || (t>DateTimeOffset.UtcNow.ToUnixTimeSeconds() && t<=253402300799L));
        public static SiteCookies Load(string path) {
            var data=new SiteCookies();
            using(var file=File.OpenRead(path)){
                if(file.Length>8*1024*1024)throw new InvalidDataException("文件过大，请仅导出所需网站的 Cookie。");
                using(var input=new StreamReader(file,Encoding.UTF8,true)){
                    string header=input.ReadLine()?.Trim();
                    if(header!="# Netscape HTTP Cookie File" && header!="# HTTP Cookie File")
                        throw new InvalidDataException("请选择 Netscape 格式的 cookies.txt 文件。");
                    string line;
                    while((line=input.ReadLine())!=null){
                        if(line.StartsWith("#HttpOnly_",StringComparison.Ordinal))line=line.Substring(10);
                        if(line.Length==0 || line[0]=='#')continue;
                        string[] f=line.Split('\t');
                        if(f.Length!=7 || f.Any(x=>x.Any(char.IsControl)) || !f[2].StartsWith("/") || f[5]==""
                           || (f[3]!="TRUE" && f[3]!="FALSE") || !Alive(f[4]))continue;
                        string host=f[0].StartsWith(".")?f[0].Substring(1):f[0];
                        if(!Regex.IsMatch(host,@"^[a-zA-Z0-9-]+(\.[a-zA-Z0-9-]+)+$") ||
                           f[1]!=(host==f[0]?"FALSE":"TRUE"))continue;
                        var site=Site(host);
                        if(site==null)continue;
                        f[3]="TRUE"; // Never send imported session data over plain HTTP.
                        if(!data.groups.TryGetValue(site,out var list))data.groups.Add(site,list=new List<string>());
                        list.Add(string.Join("\t",f));
                    }
                }
            }
            if(data.Count==0)throw new InvalidDataException("未找到适用网站的有效 Cookie，请检查域名和过期时间。");
            return data;
        }
        public string Prepare(string url,string temp,bool skipCheck) {
            var uri=new Uri(url);
            var site=Site(uri.IdnHost);
            if(site==null || !groups.TryGetValue(site,out var list))return null;
            RequireSecure(uri,skipCheck);
            var lines=list.Where(l=>Alive(l.Split('\t')[4])).ToList();
            if(lines.Count==0)throw new InvalidDataException("Cookie 已过期，请重新导入。");
            string file=Path.Combine(temp,"session.txt");
            using(var output=new StreamWriter(new FileStream(file,FileMode.CreateNew,FileAccess.Write,FileShare.None),new UTF8Encoding(false))){
                output.WriteLine("# Netscape HTTP Cookie File");
                foreach(string line in lines)output.WriteLine(line);
            }
            return file;
        }
    }

    internal static class Failure {
        public const string SafePrefix="[站点] ";
        public const string Silent="未发现可用音轨，已在传输前停止。";
        public static bool Format(string s)=>s.IndexOf("requested format is not available",StringComparison.OrdinalIgnoreCase)>=0;
        public static string Describe(string error) {
            if(error!=null && error.StartsWith(SafePrefix,StringComparison.Ordinal))return error.Substring(SafePrefix.Length);
            string s=(error??"").ToLowerInvariant();
            bool Has(params string[] keys)=>keys.Any(k=>s.Contains(k));
            bool Http(string code)=>Regex.IsMatch(s,@"\bhttp(?: error)?\s+"+code+@"\b");
            if(Has("未发现可用音轨","缺少预期的音轨"))return "没有可用音轨。需要无声画面时，请将下载内容改为「仅视频」后重试。";
            if(Has("完整性校验"))return "文件校验失败。请查看详情并重新下载。";
            if(Has("使用 cookie 需要","cookie 已过期"))return error;
            if(Has("geo-restrict","geo restrict","not available from your location","not available in your country","not available in your region","not available in your location","not available from your country","地区限制"))return "地区限制。该视频在当前地区不可用。";
            if(Has("drm protected","drm-protected","protected by drm"))return "版权保护。此版本不支持下载 DRM 加密内容。";
            if(Has("could not copy","database is locked","permission denied") && Has("cookie","browser"))
                return "浏览器正在占用登录数据。请完全退出该浏览器后重试，或切换浏览器。";
            if(Has("could not find","could not locate","no such file") && Has("cookie","browser profile"))
                return "未找到浏览器登录数据。请确认已在该浏览器中登录，或更换来源。";
            if(Has("failed to decrypt","could not decrypt","dpapi","app-bound","app bound","decrypt cookie"))
                return "浏览器保护了登录数据。可改用 Firefox 或手动导入本站 Cookie。";
            if(Has("fresh cookies","cookies are required","cookies needed","cookies required","cookie has expired"))return "需要有效的 Cookie。请在设置中选择已登录的浏览器或导入本站文件。";
            if(Has("-6004","已限制播放","account suspended"))return "网站限制播放。请在原站确认该视频是否仍可访问。";
            if(Has("private video","members-only","premium only","subscriber-only","paid content"))return "访问受限。请确认账号有观看权限。";
            if(Has("login","log in","sign in","logged-in","logged in","authentication is required","requires authentication","unauthorized") || Http("401"))return "需要登录验证。请确认账号有权限，再在设置中选择已登录的浏览器。";
            if(Has("empty media response"))return "网站未返回媒体。请先在原站检查视频和登录状态。";
            if(Has("unsupported url"))return "暂不支持此链接。请使用单个视频的播放页。";
            if(Has("video is unavailable","video unavailable","not found.","has been removed","has been deleted","does not exist") || Http("404") || Http("410"))return "链接失效或视频不可用。请核对原始播放页。";
            if(Has("proxy","代理"))return "代理连接失败。打开「代理设置与教程」检查客户端和端口。";
            if(Has("certificate","ssl error"))return "证书校验失败。请检查系统时间和网络连接。";
            if(Has("timed out","timeout","超时","curl: (28)"))return "连接超时。请检查网络，或打开「代理设置与教程」后重试。";
            if(Has("failed to connect","unable to connect","network is unreachable","connection reset","connection refused","resolve host","getaddrinfo","name resolution","network error"))return "网络连接失败。请检查网络和「代理设置与教程」。";
            if(Http("429"))return "请求过于频繁。请降低并发并稍后重试。";
            if(Http("403") || Http("474"))return "网站拒绝媒体请求。请检查链接有效期和访问权限。";
            if(Format(s) || Has("no video formats found"))return "没有匹配格式。请放宽画质限制或更换下载内容。";
            if(Has("aria2c exited"))return "传输失败。请检查网络并重试。";
            return "下载失败。请查看任务详情。";
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Qingzhou {
    // Only enumerated keys reach the command line. Missing or obsolete choices use the first entry.
    public sealed class DownloadOptions {
        public Dictionary<string,string> Values {get;set;} = new Dictionary<string,string>();
        public bool Metadata {get;set;}
        public bool Chapters {get;set;}
        public bool Cover {get;set;}
        internal static readonly Dictionary<string,string[]> Choices=new Dictionary<string,string[]> {
            {"Mode",new[]{"av=视频和音频","video=仅视频（独立视频流）","audio=仅音频"}},
            {"Strategy",new[]{"auto=智能选择","best=最高画质","single=音画合一优先","split=独立音视频优先","small=较小文件优先"}},
            {"Resolution",new[]{"auto=自动","max=最高","4320=4320p  ·  8K","2880=2880p  ·  5K","2160=2160p  ·  4K","1440=1440p  ·  2K","1080=1080p  ·  全高清","900=900p","720=720p  ·  高清","576=576p","540=540p","480=480p","360=360p","270=270p","240=240p","144=144p"}},
            {"Match",new[]{"limit=不超过所选高度","prefer=优先所选清晰度","exact=仅指定高度"}},
            {"Container",new[]{"auto=自动（合并为 MP4）","mp4=MP4","mkv=MKV","webm=WebM","mov=MOV","flv=FLV","avi=AVI"}},
            {"Fps",new[]{"auto=不限","max=最高","240","144","120","100","90","60","50","48","30","25","24"}},
            {"SourceQuality",new[]{"auto=自动","max=最高"}},
            {"VideoCodec",new[]{"auto=自动","h264=H.264 / AVC","h265=H.265 / HEVC","av1=AV1","vp9=VP9","vp8=VP8"}},
            {"Range",new[]{"auto=自动","SDR=SDR","HDR=HDR（全部）","HDR10=HDR10","HDR10+=HDR10+","HLG=HLG","DV=Dolby Vision"}},
            {"Language",new[]{"auto=网站默认","zh=中文","zh-Hans=简体中文","zh-Hant=繁体中文","yue=粤语","en=英语","ja=日语","ko=韩语","fr=法语","de=德语","es=西班牙语","pt=葡萄牙语","it=意大利语","ru=俄语","ar=阿拉伯语","hi=印地语","th=泰语","vi=越南语","id=印尼语"}},
            {"AudioCodec",new[]{"auto=自动","aac=AAC","opus=Opus","mp3=MP3","vorbis=Vorbis","flac=FLAC","ac3=AC-3","eac3=E-AC-3"}},
            {"AudioFormat",new[]{"best=自动（原音质优先）","mp3=MP3","m4a=M4A","aac=AAC","flac=FLAC","opus=Opus","wav=WAV","alac=ALAC","vorbis=Vorbis"}},
            {"Quality",new[]{"auto=自动","0=最高质量 VBR","2=高质量 VBR","5=标准 VBR","8=较小文件 VBR","320K=320 kbps","256K=256 kbps","192K=192 kbps","160K=160 kbps","128K=128 kbps","96K=96 kbps","64K=64 kbps"}},
            {"Subs",new[]{"off=不嵌入","manual=人工字幕","both=人工和自动字幕","auto=仅自动字幕"}},
            {"SubLang",new[]{"zh.*=中文（全部）","zh-Hans.*,zh-CN.*,zh-SG.*=简体中文","zh-Hant.*,zh-TW.*,zh-HK.*=繁体中文","zh.*,en.*=中文和英文","en.*=英语","ja.*=日语","ko.*=韩语","fr.*=法语","es.*=西班牙语","de.*=德语","ru.*=俄语","pt.*=葡萄牙语","it.*=意大利语","ar.*=阿拉伯语","th.*=泰语","vi.*=越南语","all,-live_chat=全部语言（排除聊天）"}},
            {"Naming",new[]{"title=视频标题","id=标题 + 视频 ID","author=作者 + 标题","published=发布日期 + 标题","site=网站 + 标题","res=标题 + 清晰度","only=视频 ID"}},
            {"Rate",new[]{"off=不限速","512K=512 KiB/s","1M=1 MiB/s","2M=2 MiB/s","5M=5 MiB/s","10M=10 MiB/s","20M=20 MiB/s","30M=30 MiB/s","50M=50 MiB/s","100M=100 MiB/s"}},
            {"Retries",new[]{"10","0","1","3","5","15","20","30","50","100"}},
            {"Fragments",new[]{"20","0","1","3","5","10","15","30","50","100"}},
            {"Access",new[]{"5","0","1","3","10","15","20","30"}},
            {"Timeout",new[]{"30","5","10","15","20","45","60","90","120","180","300"}}
        };
        internal static string Code(string item)=>item.Split('=')[0];
        internal static string Caption(string item)=>item.Substring(item.IndexOf('=')+1);
        internal string Get(string key) {
            var choices=Choices[key];
            if(Values!=null && Values.TryGetValue(key,out string value) && choices.Any(t=>Code(t)==value))return value;
            return Code(choices[0]);
        }
        internal bool AudioOnly=>Get("Mode")=="audio";
        internal bool FixedResolution=>Get("Resolution")!="auto" && Get("Resolution")!="max";
        internal bool MaxAudio=>Get("Mode")!="video" && Get("SourceQuality")=="max";
        internal string Summary {
            get {
                if(AudioOnly)return MaxAudio?"最高音质":Get("AudioFormat")=="best"?"仅音频":Get("AudioFormat").ToUpperInvariant();
                string size=Get("Resolution");
                if(size=="max")return "最高分辨率";
                if(size!="auto")return size+"p";
                if(Get("Fps")=="max")return "最高帧率";
                if(MaxAudio)return "最高音质";
                if(Get("Mode")=="video")return "仅视频";
                if(Get("Container")!="auto")return Get("Container").ToUpperInvariant();
                if(Get("Strategy")=="best")return "最佳";
                return (Values!=null && Values.Count>0) || !Cover || Chapters || Metadata?"自定义":"自动";
            }
        }

        internal string Template {
            get {
                const string title="%(title).150B";
                switch(Get("Naming")){
                    case "id":return title+" [%(id).32B]";
                    case "author":return "%(uploader,channel,creator).36B - "+title;
                    case "published":return "%(upload_date)s - "+title;
                    case "site":return "%(extractor_key).24B - "+title;
                    case "res":return AudioOnly?title:title+" [%(height)sp]";
                    case "only":return "%(id).150B";
                    default:return title;
                }
            }
        }
        internal bool CanSubs=>!AudioOnly && new[]{"auto","mp4","mkv","webm"}.Contains(Get("Container"));
        internal bool CanCover=>AudioOnly?new[]{"best","mp3","m4a","flac","opus","vorbis","alac"}.Contains(Get("AudioFormat")):
            new[]{"auto","mp4","mkv","mov"}.Contains(Get("Container"));

        // Filters for hard limits are applied to every video fallback. Codec, language and HDR are preferences.
        internal string Selector(string url) {
            string mode=Get("Mode"), strategy=Get("Strategy"), size=Get("Resolution"), fps=Get("Fps");
            string container=Get("Container"), video="",audio="",preferVideo="",preferAudio="",language="";
            if(FixedResolution && Get("Match")!="prefer")video+="[height"+(Get("Match")=="limit"?"<=":"=")+size+"]";
            if(fps!="auto" && fps!="max")video+="[fps<="+fps+"]";
            if(!AudioOnly && container=="webm"){
                video+="[vcodec~='^(?:vp0?[89]|av0?1)']";audio+="[acodec~='^(?:opus|vorbis)']";
            }
            if(mode!="video"){
                string ac=Get("AudioCodec");
                if(ac!="auto")preferAudio="[acodec~='^"+(ac=="aac"?"(?:mp4a|aac)":ac)+"']";
                if(Get("Language")!="auto")language="[language^="+Get("Language")+"]";
            }
            string vc=Get("VideoCodec"), range=Get("Range");
            if(vc!="auto"){
                string pattern=vc=="h264"?"(?:avc|h264)":vc=="h265"?"(?:hev|hvc|hevc|h265)":vc=="av1"?"av0?1":vc=="vp9"?"vp0?9":"vp0?8";
                preferVideo="[vcodec~='^"+pattern+"']";
            }
            string hdr=range=="auto"?"":range=="HDR"?"[dynamic_range!=SDR]":"[dynamic_range='"+range+"']";
            // yt-dlp can treat a video-only stream as "best" on a silent page.
            // Keep unknown codecs eligible for direct URLs, then verify the actual audio packets.
            var audioFilters=new[]{language+preferAudio,language,preferAudio,""}.Distinct().Select(f=>f+"[acodec!=?none]").ToArray();
            var audioStreams=audioFilters.Select(f=>"ba"+audio+f).ToArray();
            if(AudioOnly)return string.Join("/",audioFilters.SelectMany(f=>new[]{"ba"+f,"b"+f}));
            var videos=new[]{preferVideo+hdr,preferVideo,hdr,""}.Distinct().ToArray();
            if(mode=="video")return string.Join("/",videos.Select(f=>"bv"+video+f));
            // A direct-file shortcut can hide better streams before sorting takes place.
            bool highest=size=="max" || fps=="max" || MaxAudio;
            bool custom=highest || video!="" || videos.Length>1 || audioFilters.Length>1 || size!="auto";
            if(!custom && strategy=="auto")return Engine.FormatFor(url);
            var variants=new List<string>();
            bool hls=!highest && strategy=="auto" && Engine.PreferHls(url);
            foreach(string pref in videos){
                string part=video+pref;
                if(hls){
                    const string filter="[protocol^=m3u8]";
                    string track=audio+audioFilters[0]+filter;
                    variants.Add("b"+part+track+"/bv"+part+filter+"+ba"+track);
                }
                // A muxed stream can also be the best video. Avoid adding a second audio track.
                string single=string.Join("/",audioFilters.Select(f=>"b"+part+audio+f));
                string separate="bv"+part+"+("+string.Join("/",audioStreams)+")";
                if(strategy=="single")variants.Add(single+"/"+separate);
                else if(strategy=="split" || audioFilters.Length>1 || container=="webm" || (MaxAudio && size!="max" && fps!="max"))
                    variants.Add(separate+"/"+single);
                else variants.Add("bv*"+part+"+ba"+audioFilters[0]+"/b"+part+audioFilters[0]);
            }
            return string.Join("/",variants);
        }

        internal void Append(List<string> args,string url) {
            args.AddRange(new[]{"-f",Selector(url)});
            var order=new List<string>();
            if(!AudioOnly){
                if(Get("Resolution")=="max")order.Add("res");
                else if(FixedResolution && Get("Match")=="prefer")order.Add("res:"+Get("Resolution"));
                if(Get("Fps")=="max")order.Add("fps");
            }
            if(MaxAudio){
                // At equal video quality, let a separate audio stream compete instead of keeping a muxed low-bitrate track.
                if(!AudioOnly && (Get("Resolution")=="max" || Get("Fps")=="max"))order.Add("+hasaud");
                order.AddRange(new[]{"abr","asr"});
            }
            if(!AudioOnly && Get("Strategy")=="small"){
                order.AddRange(new[]{"+size","+br"});
                if(!order.Any(k=>k.StartsWith("res")))order.Add("+res");
            }
            if(order.Count!=0)args.AddRange(new[]{"--format-sort-force","-S",string.Join(",",order)});
            if(AudioOnly){
                args.AddRange(new[]{"-x","--audio-format",Get("AudioFormat")});
                if(Get("Quality")!="auto" && new[]{"mp3","m4a","aac","opus","vorbis"}.Contains(Get("AudioFormat")))
                    args.AddRange(new[]{"--audio-quality",Get("Quality")});
            }else{
                string ext=Get("Container");
                if(ext=="auto"){
                    if(Get("Subs")!="off")ext="mkv";
                    else args.AddRange(new[]{"--merge-output-format","mp4"});
                }
                if(ext!="auto")args.AddRange(new[]{"--merge-output-format",ext,"--remux-video",ext});
                string sub=Get("Subs");
                if(CanSubs && sub!="off"){
                    args.AddRange(new[]{"--embed-subs","--sub-langs",Get("SubLang")});
                    if(sub=="auto" || sub=="both")args.Add("--write-auto-subs");
                    if(sub=="both")args.Add("--write-subs");
                    if(sub=="auto")args.Add("--no-write-subs");
                    if(ext=="webm")args.AddRange(new[]{"--convert-subs","vtt"});
                }
            }
            if(AudioOnly && Cover && CanCover)args.Add("--embed-thumbnail");
            if(Metadata)args.Add("--embed-metadata");
            if(Metadata || Chapters)args.AddRange(new[]{Chapters?"--embed-chapters":"--no-embed-chapters","--no-embed-info-json"});
            if(Get("Rate")!="off")args.AddRange(new[]{"--limit-rate",Get("Rate")});
        }
    }

    internal partial class Program {
        ComboBox Pick(string key)=>Get<ComboBox>("Pick"+key);
        void DisplayOptions(){
            Btn("Options").Content="下载参数  ·  "+config.Defaults.Summary;
        }
        void SetupOptions(){
            foreach(var item in DownloadOptions.Choices){
                var combo=Pick(item.Key);
                foreach(var choice in item.Value)
                    combo.Items.Add(new ComboBoxItem{Content=DownloadOptions.Caption(choice),Tag=DownloadOptions.Code(choice)});
                combo.SelectedIndex=0;
            }
            foreach(var key in new[]{"Mode","Resolution","Match","Fps","SourceQuality","Container","AudioFormat","Subs"})
                Pick(key).SelectionChanged+=(s,e)=>RefreshOptions();
            foreach(var id in new[]{"Video","Sound","Files"}){
                Get<RadioButton>(id+"Page").Checked+=(s,e)=>SelectPage(id);
            }
            Click("Options",()=>{
                SetMainEnabled(false);
                Show("ConfigBody",false);Show("InfoBody",false);
                Label("ModalTitle").Text="默认下载参数";
                Get<RadioButton>("VideoPage").IsChecked=true;
                LoadOptions(config.Defaults);
                Show("OptionsBody",true);Show("Overlay",true);
                Btn("Dismiss").Focus();
            });
            Click("ResetOptions",()=>LoadOptions(new DownloadOptions{Cover=true}));
            Click("SaveOptions",()=>{
                var before=config.Defaults;
                config.Defaults=ReadOptions();
                try{Files.Save(Files.Settings,config);}
                catch(Exception ex){config.Defaults=before;Warn("无法保存下载参数\n"+ex.Message);return;}
                DisplayOptions();CloseModal();Tell("下载参数已保存，未开始的任务将使用新参数");
            });
            DisplayOptions();
        }
        void SelectPage(string id){
            foreach(var page in new[]{"Video","Sound","Files"})Show(page+"Options",page==id);
            RefreshOptions();
        }
        void LoadOptions(DownloadOptions d){
            foreach(var item in DownloadOptions.Choices)
                Pick(item.Key).SelectedIndex=Array.FindIndex(item.Value,v=>DownloadOptions.Code(v)==d.Get(item.Key));
            Check("AddMetadata").IsChecked=d.Metadata;
            Check("AddChapters").IsChecked=d.Chapters;
            Check("AddCover").IsChecked=d.Cover;
            RefreshOptions();
        }
        DownloadOptions ReadOptions(){
            var d=new DownloadOptions{Metadata=Check("AddMetadata").IsChecked==true,
                Chapters=Check("AddChapters").IsChecked==true,Cover=Check("AddCover").IsChecked==true};
            foreach(var key in DownloadOptions.Choices.Keys)
                if(Pick(key).SelectedIndex>0)d.Values[key]=(string)((ComboBoxItem)Pick(key).SelectedItem).Tag;
            return d;
        }
        void RefreshOptions(){
            var d=ReadOptions();
            bool audio=d.AudioOnly, video=d.Get("Mode")=="video";
            foreach(string k in new[]{"Resolution","Fps","VideoCodec","Range","Container"})Pick(k).IsEnabled=!audio;
            Label("AudioCheck").Text=video?"仅下载独立视频流，成品将不含声音。":
                audio?"仅提取音轨。未检测到可用音轨时将停止下载。":"下载前检查音轨。来源信息不完整时，下载后会再次核验。";
            Pick("Strategy").IsEnabled=!audio && !video;
            Pick("Match").IsEnabled=!audio && d.FixedResolution;
            Pick("SourceQuality").IsEnabled=Pick("AudioCodec").IsEnabled=Pick("Language").IsEnabled=!video;
            Pick("AudioFormat").IsEnabled=audio;
            Pick("Quality").IsEnabled=audio && new[]{"mp3","m4a","aac","opus","vorbis"}.Contains(d.Get("AudioFormat"));
            Pick("Subs").IsEnabled=d.CanSubs;
            Pick("SubLang").IsEnabled=d.CanSubs && d.Get("Subs")!="off";
            Check("AddCover").IsEnabled=d.CanCover;
            Label("OptionsNote").Text=Get<RadioButton>("FilesPage").IsChecked==true
                ?"限速按单个任务计算。封面、章节和元数据取决于网站与文件格式。"
                :Get<RadioButton>("SoundPage").IsChecked==true
                ?(d.MaxAudio?"在可用音轨中优先选择高码率，码率相同时优先选择高采样率。转码音质单独设置。":
                  audio?"转码音质仅适用于有损音频。源音轨缺失时会尝试其他可用音轨。":
                  !d.CanSubs?"当前容器不支持内嵌字幕。请选择自动、MP4、MKV 或 WebM。":
                  "优先匹配音轨。缺少所选字幕时跳过字幕。自动容器嵌入字幕或封面时使用 MKV。")
                :audio?"仅音频时，请在「音轨与字幕」设置输出格式和转码音质。":
                 d.Get("Resolution")=="max" && d.Get("Fps")=="max"?"在符合条件的格式中先选最高分辨率，再选该分辨率下的最高帧率。":
                 d.Get("Resolution")=="max"?"优先选择符合条件的最高分辨率，不限制画面高度。仍遵守帧率上限。":
                 d.Get("Fps")=="max"?"在符合分辨率设置的格式中优先选择最高帧率。可用帧率取决于视频源。":
                 video?"仅视频需要网站提供独立视频流。分辨率按画面高度筛选。":
                 d.Get("Container")=="webm"?"WebM 需 VP8、VP9 或 AV1 视频与 Opus 或 Vorbis 音频。封装不转码。":
                 d.Get("Match")=="prefer" && d.Get("Resolution")!="auto"?"按画面短边优先匹配，缺少时优先较低清晰度。编码和动态范围为偏好。":
                 "高度和帧率上限严格筛选。编码和动态范围优先匹配。更换容器不会转换视频编码。";
        }
    }
}

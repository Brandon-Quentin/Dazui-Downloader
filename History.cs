using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Qingzhou {
    public sealed class SavedVideo {
        public string Url { get; set; }
        public string Title { get; set; }
        public string FileName { get; set; }
        public long Bytes { get; set; }
        public string DownloadedAt { get; set; }
        public string LastPasteDay { get; set; }
    }

    // Keep successful downloads independent of the visible task list and yt-dlp's ID archive.
    internal sealed class History {
        readonly Dictionary<string,SavedVideo> index=new Dictionary<string,SavedVideo>(StringComparer.Ordinal);
        static readonly string file=Path.Combine(Files.Data,"下载历史.json");

        public static string Key(string link) {
            var uri=new Uri(link);
            var host=uri.IdnHost.TrimEnd('.');
            if(host.Equals("pornhub.com",StringComparison.OrdinalIgnoreCase) ||
               host.EndsWith(".pornhub.com",StringComparison.OrdinalIgnoreCase)) {
                var key=Regex.Match(uri.Query,@"(?:^|[?&])viewkey=([a-zA-Z0-9_-]+)(?:&|$)");
                if(key.Success) return "pornhub:"+key.Groups[1].Value;
            }
            return uri.AbsoluteUri;
        }

        public void Load(IEnumerable<Job> queue) {
            foreach(var saved in Files.Read<List<SavedVideo>>(file)) index[Key(saved.Url)]=saved;
            bool changed=!File.Exists(file);
            foreach(var j in queue) {
                if(j.State!="已完成" || string.IsNullOrEmpty(j.FileName))continue;
                if(index.TryGetValue(Key(j.Url),out var known)) {
                    j.FileName=known.FileName;
                    j.Folder=Path.GetDirectoryName(known.FileName);
                } else if(File.Exists(Files.Absolute(j.FileName))) {
                    Remember(j,false); changed=true;
                }
            }
            if(changed) Save();
        }
        void Save() => Files.Save(file,index.Values.ToList());
        public void Remember(Job j,bool persist=true) {
            var info=new FileInfo(Files.Absolute(j.FileName));
            if(!info.Exists || info.Length<=0) throw new IOException("未找到完整视频，未写入下载历史。");
            index[Key(j.Url)]=new SavedVideo {
                Url=j.Url, Title=j.Title, FileName=Files.Portable(info.FullName), Bytes=info.Length,
                DownloadedAt=DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"), LastPasteDay=j.AddedDay
            };
            if(persist)Save();
        }

        public SavedVideo Reuse(string link,string folder,string day,out bool moved) {
            moved=false;
            if(!index.TryGetValue(Key(link),out var saved))return null;
            string path=Files.Absolute(saved.FileName);
            var info=new FileInfo(path);
            if(!info.Exists || info.Length!=saved.Bytes || saved.Bytes<=0)
                throw new IOException("历史文件找不到或大小已改变，未移动。原路径为 "+path);
            if(string.Equals(info.DirectoryName.TrimEnd('\\'),folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
                return saved;

            Directory.CreateDirectory(folder);
            string dest=Path.Combine(folder,info.Name);
            string stem=Path.GetFileNameWithoutExtension(info.Name);
            for(int i=2;File.Exists(dest) || Directory.Exists(dest);i++)
                dest=Path.Combine(folder,stem+" ("+i+")"+info.Extension);
            string previous=saved.FileName,previousDay=saved.LastPasteDay;
            string relative=Files.Portable(dest);
            File.Move(path,dest); // Never overwrite a different file.
            saved.FileName=relative;
            saved.LastPasteDay=day;
            try {Save();}
            catch {
                File.Move(dest,path);
                saved.FileName=previous;
                saved.LastPasteDay=previousDay;
                throw;
            }
            moved=true;
            return saved;
        }
    }
}

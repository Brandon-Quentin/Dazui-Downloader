using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Qingzhou {
    public sealed class SavedVideo {
        public string Url { get; set; }
        public string Title { get; set; }
        public string FileName { get; set; }
        public string Digest {get;set;}
        public string ArchiveId {get;set;}
        public long ModifiedUtc {get;set;}
        public long Bytes { get; set; }
        public string DownloadedAt { get; set; }
        public string LastPasteDay { get; set; }
        public bool AudioOnly {get;set;}
        public bool Deleted {get;set;}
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

        internal static long CompletionTime(SavedVideo saved) {
            return DateTime.TryParseExact(saved.DownloadedAt,"yyyy-MM-dd HH:mm:ss",
                System.Globalization.CultureInfo.InvariantCulture,System.Globalization.DateTimeStyles.AssumeLocal,
                out var time)?time.ToUniversalTime().Ticks:0;
        }
        public void Load(IEnumerable<Job> queue) {
            foreach(var saved in Files.Read<List<SavedVideo>>(file)) index[Key(saved.Url)]=saved;
            bool changed=!File.Exists(file);
            foreach(var j in queue) {
                if(j.State!="已完成" || string.IsNullOrEmpty(j.FileName))continue;
                if(index.TryGetValue(Key(j.Url),out var known)) {
                    if(j.CompletedUtc==0)j.CompletedUtc=CompletionTime(known);
                    j.FileName=known.FileName;
                    j.Folder=Path.GetDirectoryName(known.FileName);
                } else if(File.Exists(Files.Absolute(j.FileName))) {
                    if(j.CompletedUtc==0)j.CompletedUtc=File.GetCreationTimeUtc(Files.Absolute(j.FileName)).Ticks;
                    Remember(j,false); changed=true;
                }
            }
            if(changed)Save();
            try{CommitIds();}catch(IOException){}catch(UnauthorizedAccessException){}
        }

        // yt-dlp writes only to a task-local copy. Merge identifiers on the dispatcher
        // after a verified file and its history are durable. Replay on restart.
        public void CommitIds() {
            var required=index.Values.Select(s=>s.ArchiveId).Where(id=>!string.IsNullOrWhiteSpace(id) &&
                !id.Contains("\r") && !id.Contains("\n")).Distinct(StringComparer.Ordinal).ToList();
            if(required.Count==0)return;
            var existing=new HashSet<string>(File.ReadLines(Files.Archive),StringComparer.Ordinal);
            var missing=required.Where(id=>!existing.Contains(id)).ToArray();
            if(missing.Length==0)return;
            string tmp=Files.Archive+".tmp";
            string old=File.ReadAllText(Files.Archive);
            File.WriteAllText(tmp,old+(old.Length>0&&!old.EndsWith("\n")?"\n":"")+string.Join("\n",missing)+"\n",new UTF8Encoding(false));
            File.Replace(tmp,Files.Archive,null);
        }
        public IEnumerable<SavedVideo> Records=>index.Values;
        public SavedVideo Find(string link)=>index.TryGetValue(Key(link),out var s) && (!s.Deleted || Exists(s))?s:null;
        public bool WasDeleted(string link)=>index.TryGetValue(Key(link),out var s) && s.Deleted && !Exists(s);
        public void MarkDeleted(IEnumerable<SavedVideo> files){
            var items=files.Distinct().ToArray();
            if(items.Length==0)return;
            foreach(var item in items)item.Deleted=true;
            Save();
        }
        public static bool Exists(SavedVideo s) {
            if(s==null || s.Bytes<=0 || string.IsNullOrEmpty(s.FileName))return false;
            var info=new FileInfo(Files.Absolute(s.FileName));
            return info.Exists && info.Length==s.Bytes && (s.ModifiedUtc==0 || s.ModifiedUtc==info.LastWriteTimeUtc.Ticks);
        }
        public async Task FingerprintLegacy(CancellationToken token) {
            foreach(var item in index.Values.Where(s=>string.IsNullOrEmpty(s.Digest)).ToArray()){
                try {
                    if(!Exists(item))continue;
                    string file=item.FileName;
                    long stamp=File.GetLastWriteTimeUtc(Files.Absolute(file)).Ticks;
                    var hash=await Task.Run(()=>Media.Hash(Files.Absolute(file),token));
                    if(item.FileName==file && Find(item.Url)==item && Exists(item)){
                        if(File.GetLastWriteTimeUtc(Files.Absolute(file)).Ticks!=stamp)continue;
                        item.Digest=hash;item.ModifiedUtc=stamp;
                        Save();
                    }
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
        }
        // A filename or size alone is never sufficient for automatic reassociation.
        public static string Search(SavedVideo s,string root,CancellationToken token) {
            if(string.IsNullOrEmpty(s.Digest))return null;
            root=Files.Absolute(root);
            if(root.TrimEnd('\\').Equals(Path.GetPathRoot(root).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))return null;
            var pending=new Stack<string>(); pending.Push(root);
            string match=null;
            while(pending.Count>0){
                token.ThrowIfCancellationRequested();
                try{
                    var dir=new DirectoryInfo(pending.Pop());
                    if(!dir.Exists || (dir.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                    foreach(var sub in dir.GetDirectories())pending.Push(sub.FullName);
                    foreach(var f in dir.GetFiles()){
                        token.ThrowIfCancellationRequested();
                        if((f.Attributes&FileAttributes.ReparsePoint)!=0 || f.Length!=s.Bytes ||
                            f.Extension.Equals(".part",StringComparison.OrdinalIgnoreCase))continue;
                        try{
                            if(Media.Hash(f.FullName,token)!=s.Digest)continue;
                            if(match!=null)return null;
                            match=f.FullName;
                        }catch(IOException){}catch(UnauthorizedAccessException){}
                    }
                }catch(IOException){}catch(UnauthorizedAccessException){}
            }
            return match;
        }
        public void Reconnect(SavedVideo s,string path,string digest) {
            if(Find(s.Url)!=s || new FileInfo(path).Length!=s.Bytes || string.IsNullOrEmpty(digest) ||
               (!string.IsNullOrEmpty(s.Digest) && s.Digest!=digest))throw new IOException("文件指纹或大小不符，未更改记录。");
            if(index.Values.Any(x=>x!=s && Files.Absolute(x.FileName).Equals(path,StringComparison.OrdinalIgnoreCase)))
                throw new IOException("此文件已经关联其他链接。");
            string old=s.FileName,oldHash=s.Digest;
            long oldStamp=s.ModifiedUtc;s.ModifiedUtc=File.GetLastWriteTimeUtc(path).Ticks;
            s.FileName=Files.Portable(path);s.Digest=digest;
            try{Save();}catch{s.FileName=old;s.Digest=oldHash;s.ModifiedUtc=oldStamp;throw;}
        }
        void Save() => Files.Save(file,index.Values.ToList());
        public void Remember(Job j,bool persist=true,string digest=null,string archiveId=null) {
            var info=new FileInfo(Files.Absolute(j.FileName));
            if(!info.Exists || info.Length<=0) throw new IOException("未找到完整视频，未写入下载历史。");
            string key=Key(j.Url);
            var previous=Find(j.Url);
            var completed=persist || j.CompletedUtc==0?DateTime.UtcNow:new DateTime(j.CompletedUtc,DateTimeKind.Utc);
            j.CompletedUtc=completed.Ticks;
            index[key]=new SavedVideo {
                Digest=digest,ArchiveId=archiveId,ModifiedUtc=info.LastWriteTimeUtc.Ticks,AudioOnly=j.Options?.AudioOnly==true,
                Url=j.Url, Title=j.Title, FileName=Files.Portable(info.FullName), Bytes=info.Length,
                DownloadedAt=completed.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture), LastPasteDay=j.AddedDay
            };
            if(persist)try{Save();}catch{if(previous==null)index.Remove(key);else index[key]=previous;throw;}
        }

        public SavedVideo Reuse(string link,string folder,string day,bool moveOnImport,out bool moved) {
            moved=false;
            var saved=Find(link);
            if(saved==null)return null;
            string path=Files.Absolute(saved.FileName);
            var info=new FileInfo(path);
            if(!Exists(saved))
                throw new IOException("历史文件找不到或大小已改变，未移动。原路径为 "+path);
            if(!moveOnImport || string.Equals(info.DirectoryName.TrimEnd('\\'),folder.TrimEnd('\\'),StringComparison.OrdinalIgnoreCase))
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

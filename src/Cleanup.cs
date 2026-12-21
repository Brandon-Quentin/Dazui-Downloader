using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;

namespace Qingzhou {
    // A plan contains exact, pre-reviewed file names, never directories or wildcard deletes.
    internal sealed class DeletePlan {
        internal sealed class Entry {
            internal string Path;
            internal long Bytes, Stamp;
            internal SavedVideo Saved;
            internal void Check(){
                var f=new FileInfo(Path);
                if(!f.Exists || f.Length!=Bytes || f.LastWriteTimeUtc.Ticks!=Stamp ||
                    (f.Attributes&FileAttributes.ReparsePoint)!=0 || !Plain(f.Directory))
                    throw new IOException("文件已变化，请重新检查。");
            }
        }
        static readonly StringComparer Names=StringComparer.OrdinalIgnoreCase;
        static readonly Regex Tag=new Regex(@"^qz-[0-9a-f]{12}-$",RegexOptions.CultureInvariant);
        static readonly Regex Partial=new Regex(@"\.(?:part(?:-Frag[0-9]+(?:\.part)?)?|ytdl|aria2|part\.aria2|temp\.(?:mp4|mkv|webm)|f[\w-]+\.(?:mp4|m4a|webm|opus|mkv|mp3|ts))$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        static readonly Regex MediaFile=new Regex(@"\.(?:mp4|m4[av]|mov|webm|mkv|avi|flv|ts|mp3|aac|flac|wav|opus|ogg|oga|mka|alac|m4s|3gp|mpeg|mpg|wmv|asf|wma)$",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);
        internal readonly Row[] Rows;
        internal readonly List<Entry> FilesToDelete=new List<Entry>();
        internal readonly bool Orphans;
        readonly HashSet<string> otherTags=new HashSet<string>(Names);
        readonly HashSet<string> protectedFiles=new HashSet<string>(Names);
        readonly Dictionary<string,HashSet<string>> folders=new Dictionary<string,HashSet<string>>(Names);
        readonly Dictionary<string,SavedVideo> completed=new Dictionary<string,SavedVideo>(Names);
        readonly string root;
        static bool Plain(DirectoryInfo dir){
            for(;dir!=null;dir=dir.Parent)
                if(!dir.Exists || (dir.Attributes&FileAttributes.ReparsePoint)!=0)return false;
            return true;
        }
        internal DeletePlan(Row[] selected,IEnumerable<Row> queue,History history,Config config) {
            Rows=selected;Orphans=Rows.Length==0;
            root=Files.Absolute(config.Folder);
            var targets=new HashSet<Row>(Rows);
            foreach(var row in queue.Where(r=>!targets.Contains(r))){
                if(!string.IsNullOrEmpty(row.Data.WorkTag))otherTags.Add(row.Data.WorkTag);
                if(!string.IsNullOrEmpty(row.Data.FileName))protectedFiles.Add(Files.Absolute(row.Data.FileName));
            }
            foreach(var row in selected){
                var j=row.Data;
                if(!row.Removable || j.State=="排队中")throw new IOException("请等待任务暂停后再试。");
                if(row.Done && !string.IsNullOrEmpty(j.FileName)){
                    string path=Files.Absolute(j.FileName);
                    var s=history.Find(j.Url);
                    if(s==null || !Names.Equals(Files.Absolute(s.FileName),path) || protectedFiles.Contains(path) ||
                        !MediaFile.IsMatch(path) || completed.ContainsKey(path))
                        throw new IOException("文件归属不明确或被其他任务引用，已保留。");
                    completed.Add(path,s);
                }
                if(j.Folder==null || !Tag.IsMatch(j.WorkTag??"") || otherTags.Contains(j.WorkTag))continue;
                string dir=Files.Absolute(j.Folder);
                if(!folders.TryGetValue(dir,out var tags))folders.Add(dir,tags=new HashSet<string>(Names));
                tags.Add(j.WorkTag);
            }
            foreach(var saved in history.Records.Where(x=>!x.Deleted && !string.IsNullOrEmpty(x.FileName))){
                string path=Files.Absolute(saved.FileName);
                if(completed.TryGetValue(path,out var owner) && owner!=saved)
                    throw new IOException("多个历史记录引用同一文件，已保留。");
                protectedFiles.Add(path);
            }
        }
        void Include(FileInfo file,SavedVideo saved=null){
            var entry=new Entry{Path=file.FullName,Bytes=file.Length,Stamp=file.LastWriteTimeUtc.Ticks,Saved=saved};
            entry.Check();FilesToDelete.Add(entry);
        }
        void ScanFolder(DirectoryInfo dir,HashSet<string> tags){
            if(!Plain(dir))return;
            foreach(var file in dir.EnumerateFiles("qz-*",SearchOption.TopDirectoryOnly)){
                if(file.Name.Length<=16 || protectedFiles.Contains(file.FullName) ||
                   (file.Attributes&FileAttributes.ReparsePoint)!=0)continue;
                string prefix=file.Name.Substring(0,16);
                if(!Tag.IsMatch(prefix) || otherTags.Contains(prefix) || (tags!=null && !tags.Contains(prefix)))continue;
                if(Partial.IsMatch(file.Name) || (MediaFile.IsMatch(file.Name) &&
                    (File.Exists(file.FullName+".aria2") || (!Orphans && !completed.ContainsKey(file.FullName)))))Include(file);
            }
        }
        internal void Scan(){
            foreach(var pair in completed){
                var file=new FileInfo(pair.Key);
                if(!file.Exists)continue;
                if(!History.Exists(pair.Value) || string.IsNullOrEmpty(pair.Value.Digest))
                    throw new IOException("文件已变化或尚未完成指纹检查，请稍后重新核对。");
                Include(file,pair.Value);
            }
            if(!Orphans){
                foreach(var folder in folders)ScanFolder(new DirectoryInfo(folder.Key),folder.Value);
                return;
            }
            var dir=new DirectoryInfo(root);
            if(!Plain(dir))return;
            ScanFolder(dir,null);
            foreach(var day in dir.EnumerateDirectories())
                if(Regex.IsMatch(day.Name,@"^[0-9]{8}$"))ScanFolder(day,null);
        }
        internal void Verify(CancellationToken cancel){
            foreach(var file in FilesToDelete){
                cancel.ThrowIfCancellationRequested();
                file.Check();
                if(file.Saved!=null && !Names.Equals(Media.Hash(file.Path,cancel),file.Saved.Digest))
                    throw new IOException("文件内容已变化，已取消删除。");
            }
        }
        [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
        struct ShellOperation {
            internal IntPtr owner;
            internal uint operation;
            [MarshalAs(UnmanagedType.LPWStr)] internal string paths;
            internal IntPtr to;
            internal ushort flags;
            [MarshalAs(UnmanagedType.Bool)] internal bool aborted;
            internal IntPtr mappings,title;
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
        static extern int SHFileOperationW(ref ShellOperation operation);
        internal void Apply(IntPtr owner,bool permanent){
            foreach(var f in FilesToDelete)f.Check();
            if(permanent){
                foreach(var f in FilesToDelete){f.Check();File.Delete(f.Path);}
            } else if(FilesToDelete.Count>0){
                if(FilesToDelete.Any(f=>f.Path.Length>=260 || f.Path.StartsWith(@"\\")))
                    throw new IOException("网络路径或超长路径无法可靠使用回收站，请手动处理。");
                // FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_WANTNUKEWARNING | FOF_NORECURSION
                var op=new ShellOperation{owner=owner,operation=3,flags=0x40|0x10|0x4000|0x1000,
                    paths=string.Join("\0",FilesToDelete.Select(f=>f.Path))+"\0\0"};
                if(SHFileOperationW(ref op)!=0 || op.aborted)
                    throw new IOException("操作取消或未全部完成。请检查文件占用及回收站。");
            }
            if(FilesToDelete.Any(f=>File.Exists(f.Path)))throw new IOException("仍有文件未处理，任务已保留。");
        }
        internal static string Size(long n)=>n>=1073741824?$"{n/1073741824.0:0.00} GiB":n>=1048576?$"{n/1048576.0:0.0} MiB":$"{n/1024.0:0.0} KiB";
    }

    internal partial class Program {
        DeletePlan deletion;
        bool deleting;
        void SetupCleanup(){
            Click("DeleteChosen",()=>{var a=Chosen().ToArray();if(a.Length>0)ShowDelete(a);});
            Click("Orphans",()=>ShowDelete(new Row[0]));
            Click("CancelDelete",CloseModal);
            Click("RemoveOnly",()=>{
                if(deletion==null || deleting)return;
                var group=deletion.Rows;CloseModal();RemoveRows(group.Contains);
            });
            Check("Permanent").Click+=(s,e)=>DeleteHint();
            Click("DoDelete",ApplyDelete);
        }
        void DeleteHint(){
            bool permanent=Check("Permanent").IsChecked==true;
            Btn("DoDelete").Content=permanent?"永久删除":"移至回收站";
            Label("DeleteTip").Text=permanent?"文件将立即从磁盘删除，无法撤销。请核对上方清单。":"可在回收站还原文件。清空回收站后才会释放磁盘空间。";
        }
        async void ShowDelete(Row[] selected){
            if(Modal || closing || selected.Any(r=>!rows.Contains(r)))return;
            if(selected.Any(r=>active.ContainsKey(r) || pending.Contains(r))){
                if(MessageBox.Show(win,"先暂停所选任务并查看文件清单？取消删除后仍会保持暂停。","暂停所选任务",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
                foreach(var r in selected)if(pending.Remove(r))r.Set("已暂停");
                foreach(var r in selected)if(active.ContainsKey(r))PauseOne(r);
                SaveQueue();Update();
            }
            SetMainEnabled(false);
            Show("ConfigBody",false);Show("InfoBody",false);Show("Overlay",true);Show("DeleteBody",true);
            Get<ScrollViewer>("DialogScroll").ScrollToHome();
            Label("ModalTitle").Text=selected.Length==0?"清理残留分片":"删除任务和文件";
            Label("DeleteScope").Text=selected.Length==0?"检查当前下载目录和日期子目录。保留已完成的文件及队列中所有任务的分片。":"仅移出列表会保留文件。删除文件会同时移除所选任务，保留下载历史，原链接可重新下载。";
            Label("DeleteSummary").Text="正在核对文件…";
            Btn("CancelDelete").Focus();
            Show("RemoveOnly",selected.Length>0);Btn("RemoveOnly").IsEnabled=false;
            Show("DoDelete",false);Show("Permanent",false);Show("DeleteFiles",false);
            Check("Permanent").IsChecked=false;
            Label("DeleteTip").Text="";
            int request=++deleteRequest;
            try {
                while(selected.Any(active.ContainsKey)){
                    await Task.Delay(120);
                    if(request!=deleteRequest || !Modal || closing || lifetime.IsCancellationRequested)return;
                }
                var plan=new DeletePlan(selected,rows,history,config);
                deletion=plan;
                Btn("RemoveOnly").IsEnabled=true;
                await Task.Run(plan.Scan);
                if(deletion!=plan || request!=deleteRequest)return;
                int count=plan.FilesToDelete.Count;
                string tasks=plan.Orphans?"":selected.Length+" 项任务  ·  ";
                if(count==0){
                    Label("DeleteSummary").Text=tasks+(plan.Orphans?"未发现可清理的残留分片":"没有可安全删除的关联文件");
                    return;
                }
                Label("DeleteSummary").Text=tasks+count+" 个文件  ·  "+DeletePlan.Size(plan.FilesToDelete.Sum(f=>f.Bytes));
                Box("DeleteFiles").Text=string.Join(Environment.NewLine,plan.FilesToDelete.Select(f=>DeletePlan.Size(f.Bytes)+"    "+Files.Portable(f.Path)));
                Box("DeleteFiles").ScrollToHome();
                Show("DeleteFiles",true);Show("DoDelete",true);Show("Permanent",true);DeleteHint();
            }catch(Exception ex){if(request==deleteRequest && Modal)Label("DeleteSummary").Text=ex.Message;}
        }
        int deleteRequest;
        async void ApplyDelete(){
            var plan=deletion;
            if(deleting || plan==null || plan.FilesToDelete.Count==0)return;
            bool permanent=Check("Permanent").IsChecked==true;
            if(permanent && MessageBox.Show(win,"确认永久删除清单中的 "+plan.FilesToDelete.Count+" 个文件？此操作无法撤销。","永久删除",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
            deleting=true;Get<StackPanel>("DeleteBody").IsEnabled=Btn("Dismiss").IsEnabled=false;
            Label("DeleteTip").Text="正在核验文件，请稍候…";
            string error=null;
            try{
                await Task.Run(()=>plan.Verify(lifetime.Token));
                if(plan.Rows.Any(r=>!rows.Contains(r)||active.ContainsKey(r)||pending.Contains(r)))throw new IOException("任务状态已变化，请重试。");
                plan.Apply(new WindowInteropHelper(win).Handle,permanent);
            }catch(Exception ex){error=ex.Message;}
            finally{
                deleting=false;Get<StackPanel>("DeleteBody").IsEnabled=Btn("Dismiss").IsEnabled=true;
                CloseModal();
            }
            try{
                history.MarkDeleted(plan.FilesToDelete.Where(f=>f.Saved!=null && !File.Exists(f.Path)).Select(f=>f.Saved));
            }catch(Exception ex){Warn("历史更新未完成，任务仍保留。\n"+ex.Message);return;}
            if(error!=null){Warn(error);return;}
            foreach(var r in plan.Rows){r.ForgetCover();rows.Remove(r);}
            if(plan.Rows.Length>0)SaveQueue();
            if(plan.Orphans){removed.Clear();Show("Undo",false);}
            Update();
            Tell((permanent?"已永久删除 ":"已请求移至回收站 ")+plan.FilesToDelete.Count+" 个文件，保留下载历史");
        }
    }
}

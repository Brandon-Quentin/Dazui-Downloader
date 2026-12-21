using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Microsoft.Win32;

namespace Qingzhou {
    internal partial class Program {
        readonly CancellationTokenSource lifetime=new CancellationTokenSource();
        internal sealed class Entry {
            public string Url {get;set;}
            public string Kind {get;set;}
            public string Display {get;set;}
            public bool Apply=>Kind=="新增" || Kind=="更新" || Kind=="已下载";
            public string Ink=>Kind=="无效" || Kind=="待找回"?"#BD5442":Apply?"#397912":"#758078";
            public Visibility Recovery=>Kind=="待找回"?Visibility.Visible:Visibility.Collapsed;
        }
        List<Entry> previewItems;
        string reviewText,reviewDay;
        bool clearText,afterStart;
        CancellationTokenSource find;
        List<Entry> Classify(string text,string day) {
            var existing=rows.GroupBy(r=>History.Key(r.Url)).ToDictionary(g=>g.Key,g=>g.First());
            var seen=new HashSet<string>(StringComparer.Ordinal);
            var result=new List<Entry>();
            foreach(string line in (text??"").Split('\n')){
                if(string.IsNullOrWhiteSpace(line))continue;
                var links=Links.Parse(line).ToArray();
                if(links.Length==0){
                    result.Add(new Entry{Kind="无效",Display=line.Trim(),Url=line.Trim()});
                    continue;
                }
                foreach(var url in links){
                    string key=History.Key(url);
                    existing.TryGetValue(key,out Row row);
                    var known=history.Find(url);
                    string kind;
                    if(!seen.Add(key))kind="批内重复";
                    else if(row!=null && row.Tab==2)kind="已在队列";
                    else if(known!=null)kind=!History.Exists(known)?"待找回":config.MoveOnImport?"已下载":"保留原位";
                    else if(row==null)kind="新增";
                    else if(row.Tab==4 || (row.State=="待下载" && row.Data.AddedDay!=day))kind="更新";
                    else kind="已在队列";
                    result.Add(new Entry{Url=url,Kind=kind,Display=known?.Title??row?.Name??url});
                }
            }
            return result;
        }
        bool Review(string text,string day,bool force,bool silent){
            var items=Classify(text,day);
            if(items.Count==0 || (!force && items.Count==1 && items[0].Kind!="待找回"))return false;
            reviewText=text;reviewDay=day;previewItems=items;
            clearText=!silent && Input.Text==text;
            SetMainEnabled(false);
            Show("ConfigBody",false);Show("InfoBody",false);Show("ImportBody",true);Show("Overlay",true);
            RenderImport();Btn("Dismiss").Focus();
            return true;
        }
        void RenderImport(){
            Label("ModalTitle").Text="导入预检";
            Get<ListBox>("ReviewList").ItemsSource=previewItems;
            Label("Summary").Text=string.Join("    ",previewItems.GroupBy(x=>x.Kind).Select(g=>g.Key+" "+g.Count()));
            int n=previewItems.Count(x=>x.Apply);
            string day=config.Daily?reviewDay+" 目录":"当前目录";
            Label("ReviewHint").Text=previewItems.Any(x=>x.Kind=="已下载")?
                "已下载的原文件将移至"+day+"，原目录不留副本。同目录文件不动。":
                previewItems.Any(x=>x.Kind=="保留原位")?
                "已关闭重复导入时移动原文件。已下载的文件保留在原目录，不会重复下载。":
                "新增和更新的任务将加入"+day+"。重复、无效和待找回项将跳过。";
            Btn("AcceptImport").IsEnabled=n>0;
            Btn("AcceptImport").Content=(afterStart?"确认并开始":"确认导入")+"  "+n;
        }
        void ClearImport(){
            find?.Cancel();
            Show("ImportBody",false);Get<ListBox>("ReviewList").ItemsSource=null;
            previewItems=null;reviewText=reviewDay=null;clearText=afterStart=false;
        }
        void SetupImport(){
            Click("CancelImport",CloseModal);
            Click("AcceptImport",()=>{
                if(previewItems==null || find!=null)return;
                var fresh=Classify(reviewText,reviewDay);
                if(!fresh.Select(i=>i.Kind).SequenceEqual(previewItems.Select(i=>i.Kind))){
                    previewItems=fresh;RenderImport();
                    Label("ReviewHint").Text="队列或文件状态有变化，已更新清单。请再次核对后确认。";return;
                }
                string accepted=string.Join("\n",fresh.Where(i=>i.Apply).Select(i=>i.Url));
                string day=reviewDay;bool clear=clearText,start=afterStart;
                CloseModal();
                if(!Add(accepted,false,day,false,true))return;
                if(clear)Input.Clear();
                if(start)Enqueue(rows.Where(x=>x.State=="待下载" || x.State=="已暂停"));
            });
            Get<ListBox>("ReviewList").AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler(async(s,e)=>{
                if(e.OriginalSource is Button b && b.DataContext is Entry item && item.Kind=="待找回"){
                    await Recover(item.Url,true);
                }
            }));
        }
        async void RecoverFromRow(Row r){
            if(await Recover(r.Url,false))Locate(r);
        }
        async Task<bool> Recover(string url,bool reviewing) {
            if(find!=null)return false;
            var saved=history.Find(url);
            if(saved==null)return false;
            var cts=CancellationTokenSource.CreateLinkedTokenSource(lifetime.Token);
            find=cts;
            string original=saved.FileName;
            void Notify(string message){
                if(reviewing)Label("ReviewHint").Text=message;
                else Tell(message);
            }
            if(reviewing){
                Btn("AcceptImport").IsEnabled=false; Get<ListBox>("ReviewList").IsEnabled=false;
            }
            try{
                string root=config.Folder;
                Notify("正在搜索下载目录并核对文件指纹…");
                string path=History.Exists(saved)?Files.Absolute(original):
                    await Task.Run(()=>History.Search(saved,root,cts.Token));
                cts.Token.ThrowIfCancellationRequested();
                string digest=saved.Digest;
                if(path==null || (!reviewing && History.Exists(saved))){
                    var pick=new OpenFileDialog{Title="请选择原文件",Filter="媒体文件|*.mp4;*.webm;*.mkv;*.mov;*.flv;*.avi;*.m4v;*.ts;*.mp3;*.m4a;*.opus;*.ogg;*.aac;*.wav;*.flac|所有文件|*.*"};
                    if(pick.ShowDialog(win)!=true){Notify("已取消找回，原记录已保留。");return false;}
                    path=pick.FileName;
                    if(new FileInfo(path).Length!=saved.Bytes)throw new IOException("文件大小不符，未更改记录。");
                    Notify("正在校验所选文件…");
                    digest=await Task.Run(()=>Media.Verify(path,0,false,cts.Token,saved.AudioOnly));
                    cts.Token.ThrowIfCancellationRequested();
                    if(string.IsNullOrEmpty(saved.Digest) && MessageBox.Show(win,
                        "旧记录没有文件指纹。所选视频大小一致，请确认它是原文件。\n\n"+Path.GetFileName(path),
                        "确认关联",MessageBoxButton.YesNo,MessageBoxImage.Question)!=MessageBoxResult.Yes)return false;
                }
                if(saved.FileName!=original)throw new IOException("文件位置已更新，请重新查找。");
                history.Reconnect(saved,path,digest);
                foreach(var r in rows.Where(r=>r.Done && History.Key(r.Url)==History.Key(url))){
                    r.Data.FileName=saved.FileName;r.Data.Folder=Path.GetDirectoryName(saved.FileName);
                }
                SaveQueue();Update();
                if(reviewing)previewItems=Classify(reviewText,reviewDay);
                Notify("已找回原文件。");
                return true;
            }catch(OperationCanceledException){return false;}
            catch(Exception ex){if(!cts.IsCancellationRequested)Warn(ex.Message);return false;}
            finally{
                find=null;cts.Dispose();
                if(reviewing){
                    Get<ListBox>("ReviewList").IsEnabled=true;
                    if(previewItems!=null)RenderImport();
                }
            }
        }
    }
}

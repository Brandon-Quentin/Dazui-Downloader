using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Qingzhou {
    internal partial class Row : INotifyPropertyChanged {
        public readonly Job Data;
        public Row(Job item) {
            Data=item;
            value=Done?100:item.LastPercent;
        }
        public string Url => Data.Url;
        public string Name => string.IsNullOrEmpty(Data.Title) ? copyTitle ?? Uri.UnescapeDataString(Url.Replace("https://","").Replace("http://","")) : Data.Title;
        public long CompletedUtc => Data.CompletedUtc;
        public string Sub => Done && CompletedUtc>0 && CompletedUtc<=DateTime.MaxValue.Ticks ?
            new Uri(Url).Host+"   ·   "+new DateTime(CompletedUtc,DateTimeKind.Utc).ToLocalTime().ToString("MM月dd日 HH:mm")+" "+State : State=="失败" ? Program.Reason(Data.Error) :
            new Uri(Url).Host+(DateTime.TryParseExact(Data.AddedDay,"yyyyMMdd",System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None,out var day)?"   ·   "+day.ToString("MM月dd日"):"");
        public string State => Data.State;
        bool marked;
        public bool Marked {
            get=>marked;
            set{ if(marked==value)return;marked=value;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Marked))); }
        }
        public bool Removable => Tab!=2;
        public bool ActionEnabled => State!="暂停中";
        public bool CanStart => State=="待下载" || State=="已暂停" || State=="失败";
        public bool Done => State=="已完成" || State=="已跳过";
        public int Tab => Done?3:State=="失败"?4:State=="已暂停"?5:State=="下载中" || State=="暂停中"?2:1;
        double value;
        public string Speed {get;private set;}="";
        public string SpeedShort => Speed.Split('·')[0].Trim();
        public string Remaining {
            get{
                int split=Speed.IndexOf('·');
                return split<0?"":Speed.Substring(split+1).Trim();
            }
        }
        public Transfer Meter {get;set;}
        public double BytesPerSecond => Meter?.Rate??0;
        public bool Driving => State=="下载中" && value<100 && Meter?.Processing!=true && Meter?.NetworkDone!=true;
        public void RefreshSpeed(){
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(BytesPerSecond)));
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Driving)));
            if(State!="下载中" || Meter==null || Meter.Processing || (Speed!="下载中" && !Speed.Contains("/s")))return;
            Speed=Meter.Describe(value);
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs("Speed"));
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs("SpeedShort"));
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Remaining)));
        }
        public double Fraction => Math.Max(0,value)/100;
        public string Percent => value<0?"—":value.ToString("0.#")+"%";
        public string Ink => Done?"#B0DABD":Tab==4?"#FF9C86":Tab==5?"#F1F1F4":Tab==2?"#C8F379":"#DFE2E6";
        public string Bar => Tab==4?"#EA8376":Tab==2?"#C8F379":"#E0E1E5";
        public string Icon => Done?"\uE838":Tab==4?"\uE72C":CanStart?"\uE768":"\uE769";
        public string ActionText => Done?"定位":Tab==4?"重试":Tab==5?"继续":CanStart?"开始":"暂停";
        internal bool StartsQueue => State=="待下载" || State=="已暂停";
        public string HeroAction => StartsQueue?"全部开始":ActionText;
        public string HeroTip => StartsQueue?"开始所有待下载和已暂停的任务":Tip;
        public string Tip => Done?"打开所在文件夹":State=="排队中"?"暂停排队":ActionText+"此任务";
        public event PropertyChangedEventHandler PropertyChanged;
        public void Progress(double percent,string speed="",string title=null) {
            if(!string.IsNullOrWhiteSpace(title)) SetTitle(title);
            value=double.IsNaN(percent)?-1:Math.Max(-1,Math.Min(percent,100)); Speed=speed;
            if(value>=0 && value<100) Data.LastPercent=value;
            if(speed=="下载中" && Meter!=null && Meter.Rate>0)Speed=Meter.Describe(value);
            PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(""));
        }
        public void Set(string state,string message=null) {
            if(state!="待下载")StopPreview();
            Data.State=state; Data.Error=message;
            if(!Done)Data.CompletedUtc=0;
            else if(CompletedUtc==0)Data.CompletedUtc=DateTime.UtcNow.Ticks;
            double last=Data.LastPercent;
            Progress(Done?100:state=="下载中" && last<=0?-1:last,state=="下载中"?"正在解析":"");
        }
    }

    internal partial class Program {
        Window win;
        Config config;
        readonly ObservableCollection<Row> rows = new ObservableCollection<Row>();
        readonly History history=new History();
        System.ComponentModel.ICollectionView view;
        RadioButton[] tabs;
        int tab;
        readonly Dictionary<Row,CancellationTokenSource> active=new Dictionary<Row,CancellationTokenSource>();
        readonly List<Row> pending=new List<Row>();
        bool Busy => active.Count>0 || pending.Count>0;
        readonly Scheduler scheduler=new Scheduler();
        bool pausingAll;
        int done, skipped, failed;
        bool closing, savingFailed;
        Row detail;
        readonly DispatcherTimer clipboard=new DispatcherTimer { Interval=TimeSpan.FromMilliseconds(400) };
        readonly DispatcherTimer refresh=new DispatcherTimer {Interval=TimeSpan.FromMinutes(1)};
        readonly DispatcherTimer meter=new DispatcherTimer {Interval=TimeSpan.FromSeconds(1)};
        [DllImport("user32.dll")] static extern uint GetClipboardSequenceNumber();
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
        [DllImport("user32.dll")] static extern bool AddClipboardFormatListener(IntPtr hwnd);
        [DllImport("user32.dll")] static extern bool RemoveClipboardFormatListener(IntPtr hwnd);
        IntPtr clipboardWindow;
        uint lastClipboard;
        T Get<T>(string name) where T:FrameworkElement => (T)win.FindName(name);
        Button Btn(string name) => Get<Button>(name);
        TextBox Box(string name) => Get<TextBox>(name);
        CheckBox Check(string name) => Get<CheckBox>(name);
        TextBlock Label(string name) => Get<TextBlock>(name);
        TextBox Input => Box("Input");
        ListBox List => Get<ListBox>("Rows");
        bool Modal => Get<Grid>("Overlay").Visibility==Visibility.Visible;
        void Show(string key,bool visible) => Get<FrameworkElement>(key).Visibility=visible?Visibility.Visible:Visibility.Collapsed;
        void Click(string key,Action action) => Btn(key).Click+=(o,e)=>{AnimatePause((Button)o);action();};
        void Tell(string message,bool bad=false) {
            Label("Status").Text=message;
            Label("Status").ToolTip=message;
            Get<System.Windows.Shapes.Ellipse>("Dot").Fill=bad?Brushes.IndianRed:new SolidColorBrush(Color.FromRgb(25,180,135));
        }
        void Warn(string message) => MessageBox.Show(win,message,"大嘴下载器",MessageBoxButton.OK,MessageBoxImage.Warning);
        public static string Reason(string error) => Failure.Describe(error);
        static readonly string[] CookieBrowsers={"Edge","Chrome","Firefox"};
        SiteCookies pendingCookies;
        void PreviewCookies(SiteCookies value){
            pendingCookies=value;
            foreach(string name in CookieBrowsers)Get<RadioButton>("Use"+name).IsChecked=value?.Browser==name;
            Label("CookieState").Text=value==null?"未启用":value.Browser!=null?$"{value.Browser}  ·  下载时读取":$"文件  ·  {value.Count} 个站点";
            Label("CookieHint").Text=value?.Browser!=null
                ?"保存后，yt-dlp 会在下载时读取所选浏览器配置中的 Cookie，可能涉及多个网站。仅限本次运行，建议使用专用浏览器。"
                :"选择已登录的浏览器或导入本站文件，保存后仅本次运行有效。";
            Btn("ClearCookies").IsEnabled=value!=null;
        }
#if !TEST
        [STAThread] public static void Main() {
            string error="请确认同一目录下仅打开一个大嘴下载器，且软件文件夹可写。";
            try {
                Directory.CreateDirectory(Files.Data);
                using(var file=new FileStream(Path.Combine(Files.Data,"运行.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None,1,FileOptions.DeleteOnClose)) {
                    error="大嘴下载器初始化失败。";
                    Files.Initialize();
                    foreach(string folder in Directory.GetDirectories(Files.Temp,"qz-*"))Files.CleanTemp(folder);
                    var app=new Application();
                    var program=new Program();
                    program.Init();
                    error="大嘴下载器运行时发生错误。";
                    app.Run(program.win);
                }
            } catch (Exception ex) {
                MessageBox.Show(error+"\n\n"+ex.GetBaseException().Message,"大嘴下载器",MessageBoxButton.OK,MessageBoxImage.Error);
            }
        }
#endif
        void Init() {
            config=Config.Load();
            if(config.Defaults==null)config.Defaults=new DownloadOptions();
            scheduler.Reset(config);
            var legacyFiles=new List<Row>();
            foreach(var j in Files.Read<List<Job>>(Files.Queue)) {
                if(j.State=="下载中" || j.State=="暂停中" || j.State=="排队中") j.State="已暂停";
                if(string.IsNullOrEmpty(j.AddedDay)) {
                    var legacy=Regex.Match(j.Folder??"", @"(?:^|\\)(\d{8})(?:\\1)?$");
                    j.AddedDay=legacy.Success?legacy.Groups[1].Value:File.GetLastWriteTime(Files.Queue).ToString("yyyyMMdd");
                    if((j.State=="待下载" || j.State=="失败") && legacy.Success) j.Folder=null;
                }
                var row=new Row(j);
                rows.Add(row);
                if(j.State=="已跳过" && Regex.IsMatch(j.WorkTag??"", @"^qz-[a-f0-9]{12}-$") &&
                    !string.IsNullOrEmpty(j.FileName) && Path.GetFileName(j.FileName).StartsWith(j.WorkTag,StringComparison.Ordinal)
                    && File.Exists(Files.Absolute(j.FileName)))legacyFiles.Add(row);
            }
            history.Load(rows.Select(r=>r.Data));
            
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Main.xaml"))
                win=LoadInterface(stream);
            using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png"))
                Get<Image>("Brand").Source=System.Windows.Media.Imaging.BitmapFrame.Create(stream,
                    System.Windows.Media.Imaging.BitmapCreateOptions.None,System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            win.Loaded+=(s,e)=>BrowserPreview.Enable(config.CopyPoster);
            win.Loaded+=async(s,e)=>{
                try{
                    foreach(var r in legacyFiles){
                        string name=r.Data.FileName;
                        try{
                            var hash=await Task.Run(()=>Media.Verify(Files.Absolute(name),0,false,lifetime.Token,r.Data.Options?.AudioOnly==true));
                            if(!rows.Contains(r) || r.State!="已跳过" || name!=r.Data.FileName)continue;
                            history.Remember(r.Data,true,hash);r.Set("已完成");
                        }catch(OperationCanceledException){return;}
                        catch(Exception ex){
                            if(!rows.Contains(r) || r.State!="已跳过")continue;
                            r.Data.WorkTag=null;r.Data.Folder=null;r.Data.RetryUnverified=true;r.Set("失败","校验未通过，原文件已保留。"+ex.Message);
                        }
                        SaveQueue();Update();
                    }
                    await history.FingerprintLegacy(lifetime.Token);
                }catch(OperationCanceledException){}
                catch(Exception ex){Tell("历史检查未完成，"+ex.Message,true);}
            };
            win.SourceInitialized+=(s,e)=>{
                var handle=new WindowInteropHelper(win).Handle;
                HwndSource.FromHwnd(handle).AddHook(ClipboardMessage);
                ListenForCopies(config.CopyPoster);
                int round=2;
                DwmSetWindowAttribute(new WindowInteropHelper(win).Handle,33,ref round,sizeof(int));
            };
            var area=SystemParameters.WorkArea;
            win.MinHeight=Math.Min(win.MinHeight,area.Height);
            win.MinWidth=Math.Min(win.MinWidth,area.Width);
            win.Height=Math.Min(win.Height,area.Height);
            win.Width=Math.Min(win.Width,area.Width);
            view=System.Windows.Data.CollectionViewSource.GetDefaultView(rows);
            view.Filter=x=>Visible((Row)x);
            List.ItemsSource=view;
            tabs=new[]{"All","Waiting","Running","Done","Error","Paused"}.Select(Get<RadioButton>).ToArray();
            SetupWorkspace();
            // Compile the URL matcher off the UI thread before the first paste.
            _ = Task.Run(()=>Links.Parse(string.Empty).Any());
            ArmMotion();
            foreach(var b in tabs) b.Checked+=(s,e)=>{
                MarkVisible(false);
                tab=Array.IndexOf(tabs,s);selecting=false;
                if(tab==3 || view.SortDescriptions.Count>0)using(view.DeferRefresh()){
                    view.SortDescriptions.Clear();
                    if(tab==3)view.SortDescriptions.Add(new SortDescription(nameof(Row.CompletedUtc),ListSortDirection.Descending));
                }
                MarkTab(true);
                Motion.Arrive(List,8);
                Update();
                if(List.Items.Count>0)List.ScrollIntoView(List.Items[0]);
            };
            Click("Minimize",()=>win.WindowState=WindowState.Minimized);
            Click("Maximize",()=>win.WindowState=win.WindowState==WindowState.Maximized?WindowState.Normal:WindowState.Maximized);
            win.StateChanged+=(s,e)=>{
                bool max=win.WindowState==WindowState.Maximized;
                Btn("Maximize").Tag=max?"\uE923":"\uE922";
                Get<Grid>("Root").Margin=new Thickness(max?SystemParameters.WindowResizeBorderThickness.Left+SystemParameters.WindowNonClientFrameThickness.Left:0);
            };
            Click("Exit",win.Close);
            win.Closing+=OnClosing;
            previewSave.Tick+=(s,e)=>SaveQueue();
            win.Closed+=(s,e)=>{
                BrowserPreview.Enable(false);
                ListenForCopies(false);clipboard.Stop();refresh.Stop();meter.Stop();
                lifetime.Cancel();ClearCopiedPoster();
                foreach(var row in rows)row.ReleaseCopy();
                if(previewSave.IsEnabled)SaveQueue();
            };
            Click("Paste",()=>Paste(false));
            Click("EmptyPaste",()=>Paste(false,"EmptyPaste"));
            Click("EmptyImport",Import);
            Click("Import",Import);
            Click("Add",()=>{if(string.IsNullOrWhiteSpace(Input.Text)) Paste(false); else AddTyped();});
            Click("ClearInput",()=>Input.Clear());
            Input.TextChanged+=(s,e)=>{Show("Hint",Input.Text.Length==0);Show("ClearInput",Input.Text.Length>0);RefreshStart();};
            Input.AllowDrop=false;
            DataObject.AddPastingHandler(Input,(s,e)=>{
                if(!e.DataObject.GetDataPresent(DataFormats.UnicodeText))return;
                string content=e.DataObject.GetData(DataFormats.UnicodeText) as string;
                if(!Links.Parse(content).Any() && !(content??"").Contains("\n"))return;
                e.CancelCommand();
                Add(content);
            });
            win.PreviewKeyDown+=Keys;
            win.PreviewDragOver+=(s,e)=>{
                e.Effects=(!Modal && !photoStage.IsVisible && (e.Data.GetDataPresent(DataFormats.FileDrop)||e.Data.GetDataPresent(DataFormats.UnicodeText))) ? DragDropEffects.Copy:DragDropEffects.None;
                e.Handled=true;
            };
            win.PreviewDrop+=(s,e)=>{
                e.Handled=true;
                if(Modal || photoStage.IsVisible) return;
                if(e.Data.GetData(DataFormats.FileDrop) is string[] files) ImportFiles(files);
                else if(e.Data.GetData(DataFormats.UnicodeText) is string text) Add(text);
            };
            var move=Check("MoveOnImport");
            move.IsChecked=config.MoveOnImport;
            move.Click+=(s,e)=>{
                bool old=config.MoveOnImport;
                config.MoveOnImport=move.IsChecked==true;
                try{
                    Files.Save(Files.Settings,config);
                    Tell(config.MoveOnImport
                        ?"已开启，重复导入时移动原文件，原目录不留副本"
                        :"已关闭，重复导入时保留原文件，不会重复下载");
                }catch(Exception ex){
                    config.MoveOnImport=old;move.IsChecked=old;
                    Tell("开关未保存，已恢复原设置。"+ex.Message,true);
                }
            };
            ConfigureClipboard();
            Check("Monitor").Checked+=(s,e)=>{
                lastClipboard=GetClipboardSequenceNumber(); clipboard.Start(); Tell("正在监听新复制的链接，加入后请点击开始下载");
            };
            Check("Monitor").Unchecked+=(s,e)=>{ConfigureClipboard();Tell(config.CopyPoster?"自动入队已关闭，复制预取仍开启":"剪贴板监听已关闭");};
            clipboard.Tick+=(s,e)=>ReadClipboardChange();
            Click("OpenDir",()=>OpenFolder(config.Destination()));
            Click("Start",StartAll);
            Click("PauseAll",PauseAll);
            Click("RefreshPosters",()=>RefreshPosters(rows.Where(SupportsPoster).ToArray()));
            Click("Clear",()=>RemoveRows(r=>r.Done));
            Click("Retry",()=>Enqueue(rows.Where(x=>x.Tab==4)));
            List.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((s,e)=>{
                if(e.OriginalSource is CheckBox check && check.Name=="Choose"){UpdateSelection();return;}
                if(!(e.OriginalSource is Button b) || !(b.DataContext is Row item)) return;
                if(b.Name=="Act"){AnimatePause(b);Act(item);}
                else if(b.Name=="More") ShowMenu(item,b);
            }));
            List.PreviewMouseRightButtonUp+=(s,e)=>{
                if(ItemsControl.ContainerFromElement(List,e.OriginalSource as DependencyObject) is ListBoxItem li && li.DataContext is Row row) {
                    e.Handled=true; ShowMenu(row,li,true);
                }
            };
            List.PreviewMouseLeftButtonUp+=(s,e)=>{
                DependencyObject src=e.OriginalSource as DependencyObject;
                while(src!=null && src!=List){
                    if(src is ButtonBase) return;
                    if(src is ListBoxItem container && container.DataContext is Row r) {Details(r);return;}
                    src=src is Visual?VisualTreeHelper.GetParent(src):LogicalTreeHelper.GetParent(src);
                }
            };
            List.KeyDown+=(s,e)=>{
                if(!(List.SelectedItem is Row item) || e.OriginalSource is ButtonBase)return;
                if(e.Key==Key.Enter)Details(item);
                else if(e.Key==Key.Space){AnimatePause(RowButton(item));Act(item);}
                else if(e.Key==Key.C && Keyboard.Modifiers==ModifierKeys.Control)CopyLink(item);
                else return;
                e.Handled=true;
            };
            SetupDialogs();
            SetupUpdates();
            SetupCleanup();
            SetupOptions();
            SetupImport();
            meter.Tick+=(s,e)=>{
                double rate=0;int retries=0;bool measuring=false;
                foreach(var r in active.Keys){
                    rate+=r.Meter.Sample();retries+=r.Meter.TakeErrors();
                    measuring|=!r.Meter.Processing && r.Meter.Total>0;
                    r.RefreshSpeed();
                }
                Plot(rate);
                if(scheduler.Tick(rate,retries,measuring) || (waitingForSite && pending.Any(Ready)))Pump();
                else UpdateSpeed();
            };
            refresh.Tick+=(s,e)=>UpdatePath();
            refresh.Start();
            UpdatePath(); Update();
            Tell(rows.Count==0?"就绪":"已恢复 "+rows.Count+" 个任务");
        }
        string query="";
        readonly List<KeyValuePair<int,Row>> removed=new List<KeyValuePair<int,Row>>();
        readonly Queue<double> speeds=new Queue<double>();

        bool Matches(Row row) => query.Length==0 ||
            row.Name.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 ||
            row.Url.IndexOf(query,StringComparison.OrdinalIgnoreCase)>=0 || (row.Data.AddedDay??"").Contains(query);
        bool InTab(Row row) => tab==0 ? !row.Done : row.Tab==tab;
        bool Visible(Row row) => InTab(row) && Matches(row);
        IEnumerable<Row> Chosen() => rows.Where(r=>r.Marked && Visible(r));
        IEnumerable<Row> ActionTargets() {
            var chosen=Chosen().ToArray();
            return chosen.Length==0 && query.Length>0?rows.Where(Visible):chosen;
        }
        void MarkVisible(bool check) {
            foreach(var r in rows)r.Marked=check && Visible(r);
            UpdateSelection();
        }
        void UpdateSelection() {
            int n=Chosen().Count();
            var targets=ActionTargets().ToList();
            bool filtering=query.Length>0 && n==0;
            var all=Check("MarkAll");
            all.IsEnabled=!view.IsEmpty;
            all.IsChecked=n==0?false:n==List.Items.Count?true:(bool?)null;
            Show("BulkTools",n>0 || filtering);Show("NormalTools",n==0 && !filtering);
            RefreshBoard();
            Label("SelectedCount").Text=(filtering?"匹配 ":"已选 ")+targets.Count+" 项";
            Btn("Unmark").Content=filtering?"清空搜索":"取消选择";
            Btn("Unmark").ToolTip=Btn("Unmark").Content+"  Esc";
            Btn("CopyChosen").IsEnabled=targets.Count>0;
            Show("DeleteChosen",n>0);
            Btn("StartChosen").IsEnabled=!pausingAll && targets.Any(r=>r.CanStart);
            Btn("PauseChosen").IsEnabled=!pausingAll && targets.Any(r=>r.State=="下载中" || r.State=="排队中");
        }
        bool useList,selecting;
        System.Windows.Data.ListCollectionView cardView;
        Row feature;
        void StartAll(){
            if(!string.IsNullOrWhiteSpace(Input.Text) && !Input.IsVisible){Compose(true);Tell("输入框里还有未提交的链接，请先确认或清空。");return;}
            if(!string.IsNullOrWhiteSpace(Input.Text) && !AddTyped()){
                if(previewItems!=null){afterStart=true;RenderImport();}return;
            }
            tabs[0].IsChecked=true;
            Enqueue(rows.Where(x=>x.StartsQueue));
        }
        void RefreshStart(){
            Btn("Start").IsEnabled=!pausingAll && (!string.IsNullOrWhiteSpace(Input.Text) || rows.Any(r=>r.StartsQueue));
        }
        void Compose(bool open){
            Show("InputRow",open);
            if(open){
                Show("SearchPanel",false);
                Box("Search").Clear();
                Input.Focus();
            }else Btn("Compose").Focus();
            RefreshBoard();
        }
        void FindTasks(bool open){
            Show("SearchPanel",open);
            var search=Box("Search");
            if(open){
                Show("InputRow",false);
                search.Focus();search.SelectAll();
            }else{search.Clear();Btn("Find").Focus();}
            RefreshBoard();
        }
        void RefreshBoard(){
            if(view==null)return;
            var deck=Get<CardStrip>("Deck");
            var mast=Get<Grid>("Feature");
            var size=Get<Grid>("Root").RenderSize;
            double w=size.Width,h=size.Height;
            bool searching=Get<Border>("SearchPanel").Visibility==Visibility.Visible;
            bool editing=Get<DockPanel>("InputRow").Visibility==Visibility.Visible;
            bool selection=selecting || Get<DockPanel>("BulkTools").Visibility==Visibility.Visible;
            bool gallery=tab==0 && !useList && !searching && !selection && !editing;
            int count=List.Items.Count;
            bool show=gallery && count!=0;
            if(editing || searching || selection)HideResult();
            Show("MarkAll",!gallery);
            Show("ViewMode",tab==0 && !searching && !editing && count>0 && !selecting);
            Show("SelectMode",tab==0 && count>0 && !searching && !editing && !useList);
            Btn("SelectMode").Content=selecting?"退出多选":"多选";
            Btn("ViewMode").Content=gallery?"列表":"封面";
            Btn("ViewMode").Tag=gallery?"\uE8FD":"\uE91B";
            Show("Rows",!gallery);
            Show("Feature",show);
            Show("Deck",show && count>1);
            Show("Section",!selection);
            Show("Count",!selection);
            var height=(RowDefinition)win.FindName("MastHeight");
            // Reserve the tool and status rows even at the minimum window size.
            double banner=Math.Max(304,Math.Min(h-322,h*.54));
            height.Height=new GridLength(!show?76:count==1?Math.Max(280,h-160):banner);
            Label("Section").Text=show && count>1?"其他任务":tab==0?"下载队列":tabs[tab].Content.ToString();
            Label("Count").Text=count>0?(show && count>1?count-1:count).ToString():"";
            if(!show){
                Show("Pager",false);mast.DataContext=null;
                if(deck.ItemsSource!=null)deck.ItemsSource=null;
                if(feature!=null && (!Visible(feature) || !rows.Contains(feature)))feature=null;
                return;
            }
            if(feature==null || !List.Items.Contains(feature)){
                feature=List.Items.Cast<Row>().FirstOrDefault(r=>r.Tab==2) ?? (Row)List.Items[count-1];
                deck.JumpToStart();
            }
            bool changed=mast.DataContext!=feature;
            mast.DataContext=feature;
            // Keep the cards the same size for short and long queues. A sliver of
            // the next card signals that more are available beyond the viewport.
            double available=Math.Max(1,w-Get<Grid>("Workspace").Margin.Left*2+16);
            int columns=Math.Max(3,(int)(available/268));
            bool overflow=count-1>columns;
            deck.Step=available/(columns+(overflow ? .17 : 0));
            deck.Tag=deck.Step;
            deck.Height=Math.Max(147,Math.Min((deck.Step-16)*.56+67,h-banner-147));
            Show("Pager",overflow);
            if(changed || cardView.Count!=count-1 || cardView.Cast<Row>().Any(r=>r.Done))
                cardView.Refresh();
            if(deck.ItemsSource==null)deck.ItemsSource=cardView;
        }
        void SetupBoard(){
            SetupBrakeCounter();
            cardView=new System.Windows.Data.ListCollectionView(rows);
            cardView.Filter=item=>item!=feature && !((Row)item).Done;
            var deck=Get<CardStrip>("Deck");
            deck.AddHandler(ScrollViewer.ScrollChangedEvent,new ScrollChangedEventHandler((s,e)=>{
                if(e.OriginalSource is ScrollViewer viewport){
                    if(viewport.HorizontalOffset>.5 && e.HorizontalChange!=0)arrival?.Stop();
                    Btn("Prev").IsEnabled=viewport.HorizontalOffset>.5;
                    Btn("Next").IsEnabled=viewport.HorizontalOffset<viewport.ScrollableWidth-.5;
                }
            }));
            deck.MouseLeftButtonUp+=(s,e)=>{
                if(ItemsControl.ContainerFromElement(deck,e.OriginalSource as DependencyObject) is ListBoxItem item && item.DataContext is Row r){
                    feature=r;RefreshBoard();e.Handled=true;
                }
            };
            deck.PreviewMouseRightButtonUp+=(s,e)=>{
                if(ItemsControl.ContainerFromElement(deck,e.OriginalSource as DependencyObject) is ListBoxItem item && item.DataContext is Row r){
                    ShowMenu(r,item,true);e.Handled=true;
                }
            };
            deck.KeyDown+=(s,e)=>{
                if(e.Key==Key.Enter && deck.SelectedItem is Row r && !(e.OriginalSource is ButtonBase)){
                    feature=r;RefreshBoard();e.Handled=true;
                }
            };
            deck.AddHandler(ButtonBase.ClickEvent,new RoutedEventHandler((s,e)=>{
                if(!(e.OriginalSource is Button b) || !(b.DataContext is Row r))return;
                if(b.Name=="CardAct"){AnimatePause(b);Act(r);}
                else if(b.Name=="CardMore")ShowMenu(r,b);
            }));
            Click("HeroAct",()=>{
                if(feature==null)return;
                if(feature.StartsQueue)StartAll();else Act(feature);
            });
            Click("HeroFolder",()=>{if(feature!=null)OpenTaskFolder(feature);});
            Click("HeroMore",()=>{if(feature!=null)ShowMenu(feature,Btn("HeroMore"));});
            Label("HeroTitle").MouseLeftButtonUp+=(s,e)=>{if(feature!=null)Details(feature);};
            Get<StackPanel>("Showcase").MouseRightButtonUp+=(s,e)=>{if(feature!=null)ShowMenu(feature,Btn("HeroMore"),true);};
            Click("Prev",()=>deck.Move(-1));
            Click("Next",()=>deck.Move(1));
            Click("Find",()=>FindTasks(!Get<Border>("SearchPanel").IsVisible));
            Click("Compose",()=>Compose(!Get<DockPanel>("InputRow").IsVisible));
            Click("CloseInput",()=>Compose(false));
            Click("ViewMode",()=>{useList=!useList;selecting=false;RefreshBoard();});
            Click("SelectMode",()=>{selecting=!selecting;RefreshBoard();});
        }
        void OpenTaskFolder(Row r){
            if(!string.IsNullOrEmpty(r.Data.FileName))Locate(r);
            else OpenFolder(r.Data.Folder!=null?Files.Absolute(r.Data.Folder):config.Destination(r.Data.AddedDay));
        }
        void SetupWorkspace() {
            SetupSurfaces();
            SetupBoard();
            Label("VersionLabel").Text="当前版本    v"+Release.Version+"    ·    Windows x64";
            Btn("Updates").ToolTip="当前版本 v"+Release.Version+"，检查更新或前往 GitHub";
            Get<Grid>("Root").SizeChanged+=(s,e)=>{
                bool narrow=e.NewSize.Width<1060,shortWindow=e.NewSize.Height<726;
                win.Tag=shortWindow?"Short":"Regular";
                Get<UniformGrid>("TabStrip").Tag=narrow?"Narrow":"Regular";
                Get<Border>("SearchPanel").Width=narrow?166:220;
                Show("SearchKey",!narrow && string.IsNullOrEmpty(Box("Search").Text));
                int side=narrow?20:40;
                Get<DockPanel>("Cockpit").Margin=new Thickness(side,0,8,0);
                Get<Grid>("Workspace").Margin=new Thickness(side,0,side,0);
                Get<Grid>("Backdrop").Margin=new Thickness(Math.Round(e.NewSize.Width*.295),0,0,0);
                Get<StackPanel>("Showcase").Width=Math.Min(720,e.NewSize.Width*.54);
                Get<StackPanel>("Showcase").Margin=new Thickness(side,0,0,0);
                Label("HeroTitle").FontSize=shortWindow?23:narrow?27:32;
                Label("HeroTitle").MaxHeight=shortWindow?66:narrow?78:94;
                Get<Viewbox>("EmptyArt").Height=shortWindow?68:94;
                Btn("Start").Content=narrow?null:"全部开始";
                Btn("PauseAll").Content=narrow?null:"全部暂停";
                Btn("Retry").Content=e.NewSize.Width<1150?null:"重试失败";
                Btn("Settings").Content=narrow?null:"设置";
                Btn("OpenDir").Content=narrow?null:"打开目录";
                Btn("ProxyGuide").Content=narrow?"代理教程":"代理设置与教程";
                Show("Dir",e.NewSize.Width>1240);
                Show("Graph",e.NewSize.Width>1120);
                RefreshBoard();
            };
            List.SizeChanged+=(s,e)=>List.Tag=e.NewSize.Width<780?"Compact":"Wide";
            var search=Box("Search");
            search.TextChanged+=(s,e)=>{
                query=search.Text.Trim();
                Show("SearchHint",search.Text.Length==0);
                Show("SearchKey",search.Text.Length==0 && win.ActualWidth>=1060);
                Show("ResetSearch",search.Text.Length!=0);
                MarkVisible(false);
                Update();
                if(!view.IsEmpty)List.ScrollIntoView(List.Items[0]);
            };
            Click("ResetSearch",()=>FindTasks(false));
            Check("MarkAll").Click+=(s,e)=>MarkVisible(rows.Any(r=>Visible(r) && !r.Marked));
            Click("Unmark",()=>{if(Chosen().Any()){selecting=false;MarkVisible(false);}else FindTasks(false);});
            Click("StartChosen",()=>{
                var targets=ActionTargets().Where(r=>r.CanStart).ToArray();
                if(targets.Length==0 || pausingAll || closing)return;
                MarkVisible(false);
                Enqueue(targets,true);
            });
            Click("PauseChosen",()=>{
                var targets=ActionTargets().Where(r=>r.State=="下载中" || r.State=="排队中").ToArray();
                if(targets.Length==0 || pausingAll)return;
                MarkVisible(false);
                foreach(var r in targets){
                    if(pending.Remove(r))r.Set("已暂停");
                    else if(active.TryGetValue(r,out var source)){
                        r.Set("暂停中");source.Cancel();
                    }
                }
                SaveQueue();Update();Tell("已请求暂停 "+targets.Length+" 项");
            });
            Click("CopyChosen",()=>{
                var urls=ActionTargets().Select(r=>r.Url).ToArray();
                if(urls.Length==0)return;
                try{
                    Clipboard.SetText(string.Join(Environment.NewLine,urls));
                    lastClipboard=GetClipboardSequenceNumber();
                    Tell("已复制 "+urls.Length+" 条链接");
                }catch{Warn("暂时无法写入剪贴板");}
            });
            Click("Undo",UndoRemoval);
        }
        // Only queue entries are removed. Keep one batch in memory, never restore a duplicate.
        void RemoveRows(Func<Row,bool> match) {
            var batch=rows.Select((r,i)=>new KeyValuePair<int,Row>(i,r))
                .Where(x=>x.Value.Removable && match(x.Value)).ToList();
            if(batch.Count==0)return;
            removed.Clear();removed.AddRange(batch);
            for(int i=batch.Count-1;i>=0;i--){
                var pair=batch[i];
                pending.Remove(pair.Value);pair.Value.Marked=false;
                if(pair.Value.State=="排队中")pair.Value.Set("已暂停");
                pair.Value.ForgetCover();
                rows.RemoveAt(pair.Key);
            }
            SaveQueue();Update();Show("Undo",true);
            Btn("Undo").ToolTip="恢复上次移除的 "+batch.Count+" 项  Ctrl+Z";
            Tell("已从列表移除 "+batch.Count+" 项，保留文件和下载历史");
        }
        void UndoRemoval() {
            if(removed.Count==0)return;
            var keys=new HashSet<string>(rows.Select(r=>History.Key(r.Url)),StringComparer.Ordinal);
            int count=0;
            foreach(var pair in removed)if(keys.Add(History.Key(pair.Value.Url))){
                pair.Value.RestoreCover();
                rows.Insert(Math.Min(pair.Key,rows.Count),pair.Value);count++;
            }
            int duplicates=removed.Count-count;
            removed.Clear();Show("Undo",false);
            if(count>0){SaveQueue();Update();}
            Tell("已恢复 "+count+" 项"+(duplicates>0?"，跳过已在队列的 "+duplicates+" 项":""));
        }
        void Plot(double rate) {
            if(speeds.Count==60)speeds.Dequeue();
            speeds.Enqueue(rate);
            double peak=Math.Max(1,speeds.Max());
            var points=new PointCollection();
            int i=60-speeds.Count;
            if(i>0){points.Add(new Point(0,43));points.Add(new Point((i-1)*150.0/59,43));}
            foreach(double v in speeds)points.Add(new Point(i++*150.0/59,43-v*40/peak));
            points.Freeze();
            Get<System.Windows.Shapes.Polyline>("RatePlot").Points=points;
            var area=new PointCollection(points){new Point(150,44),new Point(0,44)};
            area.Freeze();Get<System.Windows.Shapes.Polygon>("AreaPlot").Points=area;
        }
        void UpdateSpeed() {
            double rate=active.Keys.Sum(r=>r.BytesPerSecond);
            Label("TotalRate").Text=Transfer.Format(rate);
            Label("Mode").Text=config.Turbo?$"{(scheduler.Auto?"自适应":"固定")}  {scheduler.Slots}任务 × {scheduler.Threads}分片":"标准模式";
            if(!Busy && speeds.Count==0)Plot(0);
        }
        void Update() {
            // Refreshing an unchanged view recycles the button while its pedal is moving.
            int shown=0,errorsInQueue=0;
            bool refresh=false;
            int[] n=new int[tabs.Length];
            foreach(var r in rows) {
                if(r.Tab==4 && roundErrors.Contains(r))errorsInQueue++;
                bool match=Matches(r);
                if(match){n[r.Tab]++;if(!r.Done)n[0]++;}
                if(match && InTab(r)){
                    if(tab!=3 && !refresh && (shown>=List.Items.Count || List.Items[shown]!=r))refresh=true;
                    shown++;
                }else if(r.Marked)r.Marked=false;
            }
            if(refresh || shown!=List.Items.Count || (tab==3 && List.Items.Cast<Row>().Any(r=>!Visible(r))))view.Refresh();
            UpdateSelection();
            for(int i=0;i<tabs.Length;i++) tabs[i].DataContext=n[i].ToString();
            Show("Empty",n[tab]==0);
            Label("EmptyLine").Text=query.Length>0?"当前分类没有匹配的任务":new[]{n[3]>0?"当前任务已处理完毕，可前往「已完成」查看":"还没有下载任务","暂无待下载任务","暂无进行中的任务","还没有完成的任务","没有下载失败的任务","暂无暂停的任务"}[tab];
            Show("EmptyActions",tab==0 && query.Length==0 && n[tab]==0);
            Show("ColumnsHeader",n[tab]!=0);
            UpdateSpeed();
            Show("Start",tab!=3);
            Show("PauseAll",tab!=3);
            Show("Retry",tab!=3 && n[4]>0);
            Show("Clear",tab==3);
            Show("RefreshPosters",tab==3 && rows.Any(SupportsPoster));
            Btn("Clear").IsEnabled=rows.Any(r=>r.Done);
            Btn("Retry").IsEnabled=rows.Any(r=>r.Tab==4) && !pausingAll;
            foreach(var id in new[]{"Settings","ChangeDir"}){
                Btn(id).IsEnabled=!Busy;
                Btn(id).ToolTip=Busy?"请先暂停下载再修改设置":id=="Settings"?"下载设置":"更改保存位置";
            }
            if(roundErrors.Count>0){
                if(errorsInQueue!=roundErrors.Count && roundErrors.RemoveWhere(r=>r.Tab!=4 || !rows.Contains(r))>0 && resultTab==4)
                    ReportRound(summary);
                Btn("RetryRound").IsEnabled=!pausingAll;
            }
            RefreshStart();
            Btn("PauseAll").IsEnabled=Busy && !pausingAll;
            if(detail!=null && Modal)UpdateDetail(detail);
        }
        void UpdatePath() {
            string path=config.Destination();
            Label("Dir").Text=path;
            Label("Dir").ToolTip=path;
            Label("Network").Text=(config.Cookies==null?"":(config.Cookies.Browser??"Cookie 文件")+"  ·  ")+
                (config.SystemProxy?"跟随系统代理":config.UseProxy?"手动代理":"直连");
        }
        readonly DispatcherTimer previewSave=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(600)};
        void PreviewUpdated(){
            if(query.Length>0)Update();
            previewSave.Start();
        }
        void SaveQueue() {
            previewSave.Stop();
            try {
                Files.Save(Files.Queue,rows.Select(r=>r.Data).ToList());
                savingFailed=false;
            } catch(Exception ex) {
                if(!savingFailed) Warn("队列无法保存，退出后可能丢失本次修改。\n"+ex.Message);
                savingFailed=true;
            }
        }
        void Keys(object sender,KeyEventArgs e) {
            if(photoStage.IsVisible && !Modal && e.Key!=Key.System){
                if(e.Key==Key.Escape || e.Key==Key.Space || e.Key==Key.Enter)photoStage.ClosePhoto();
                e.Handled=true;return;
            }
            if(Modal) { if(e.Key==Key.Escape) {CloseModal();e.Handled=true;}return; }
            var search=Box("Search");
            if(e.Key==Key.Escape){
                if(Chosen().Any()){selecting=false;MarkVisible(false);}
                else if(Get<Border>("SearchPanel").IsVisible)FindTasks(false);
                else if(Get<DockPanel>("InputRow").IsVisible)Compose(false);
                else if(selecting){selecting=false;RefreshBoard();}
                else return;
                e.Handled=true;return;
            }
            if(e.Key==Key.Enter && Input.IsKeyboardFocusWithin && Keyboard.Modifiers==ModifierKeys.None){
                if(!string.IsNullOrWhiteSpace(Input.Text))AddTyped();
                e.Handled=true;return;
            }
            if(Keyboard.Modifiers!=ModifierKeys.Control)return;
            if(e.Key==Key.F){FindTasks(true);e.Handled=true;return;}
            if(e.Key==Key.N){Compose(true);e.Handled=true;return;}
            if(search.IsKeyboardFocusWithin && e.Key!=Key.O)return;
            if(!Input.IsKeyboardFocusWithin){
                if(e.Key==Key.A){MarkVisible(true);e.Handled=true;return;}
                if(e.Key==Key.Z && removed.Count>0){UndoRemoval();e.Handled=true;return;}
                if(e.Key==Key.C && Chosen().Any()){Btn("CopyChosen").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));e.Handled=true;return;}
            }
            if(e.Key==Key.V && !Input.IsKeyboardFocusWithin) Paste(false);
            else if(e.Key==Key.O) Import();
            else if(e.Key==Key.Enter) AddTyped();
            else return;
            e.Handled=true;
        }
        // One short-lived entry, kept separate from the queue until an explicit
        // import. Never send the copied query string or use account credentials.
        Row copiedPoster;
        DateTime copiedUntil;
        void ClearCopiedPoster(){
            copiedPoster?.ReleaseCopy();
            copiedPoster=null;
        }
        void ListenForCopies(bool enable){
            if(!enable && clipboardWindow!=IntPtr.Zero){
                RemoveClipboardFormatListener(clipboardWindow);
                clipboardWindow=IntPtr.Zero;
            }else if(enable && clipboardWindow==IntPtr.Zero){
                var handle=new WindowInteropHelper(win).Handle;
                if(handle!=IntPtr.Zero && AddClipboardFormatListener(handle))clipboardWindow=handle;
            }
        }
        IntPtr ClipboardMessage(IntPtr hwnd,int message,IntPtr wParam,IntPtr lParam,ref bool handled){
            const int WM_CLIPBOARDUPDATE=0x031D;
            // Leave the window procedure first. The timer retries locked or delayed clipboard data.
            if(message==WM_CLIPBOARDUPDATE && hwnd==clipboardWindow)
                win.Dispatcher.BeginInvoke(new Action(ReadClipboardChange),DispatcherPriority.Normal);
            return IntPtr.Zero;
        }
        void ReadClipboardChange(){
            if(!clipboard.IsEnabled || lifetime.IsCancellationRequested)return;
            if(copiedPoster!=null && DateTime.UtcNow>=copiedUntil)ClearCopiedPoster();
            uint n=GetClipboardSequenceNumber();
            if(n==lastClipboard || n==0 || Modal)return;
            if(Check("Monitor").IsChecked==true){
                if(!Paste(true))return;
            }else if(config.CopyPoster){
                try{PreviewCopy(Clipboard.GetText());}catch(Exception){return;}
            }
            lastClipboard=n;
        }
        void ConfigureClipboard(){
            if(win.IsLoaded)BrowserPreview.Enable(config.CopyPoster);
            ListenForCopies(config.CopyPoster);
            ClearCopiedPoster();
            lastClipboard=GetClipboardSequenceNumber();
            clipboard.Interval=TimeSpan.FromMilliseconds(config.CopyPoster?150:400);
            clipboard.IsEnabled=config.CopyPoster || Check("Monitor").IsChecked==true;
        }
        void PreviewCopy(string value){
            var canonical=CopyLink(value);
            if(canonical!=null && copiedPoster!=null && copiedUntil>DateTime.UtcNow &&
               History.Key(copiedPoster.Url)==History.Key(canonical) && copiedPoster.HasCopyPreview)return;
            ClearCopiedPoster();
            if(canonical==null)return;
            copiedUntil=DateTime.UtcNow.AddSeconds(90);
            copiedPoster=new Row(new Job{Url=canonical,State="待下载"});
            copiedPoster.StartCopy(config,lifetime.Token);
        }
        string CopyLink(string value){
            if(!config.CopyPoster || string.IsNullOrWhiteSpace(value) || value.Length>4096)return null;
            string link=value.Trim();
            if(link.Any(char.IsWhiteSpace) || !Covers.Valid(link,out var uri) ||
               !Regex.IsMatch(uri.IdnHost,@"^(?:(?:www|m|[a-z]{2})\.)?pornhub\.com$",RegexOptions.IgnoreCase) ||
               uri.AbsolutePath!="/view_video.php" || SitePacing.Waiting(link,true))return null;
            string key=History.Key(link);
            if(!Regex.IsMatch(key,@"^pornhub:[A-Za-z0-9_-]{6,32}$") || rows.Any(r=>History.Key(r.Url)==key))return null;
            return uri.GetLeftPart(UriPartial.Path)+"?viewkey="+key.Substring(8);
        }
        Row NewWaitingRow(string link,string key,string day,bool silent){
            Row row=null;
            if(copiedPoster!=null && config.CopyPoster && copiedUntil>DateTime.UtcNow && History.Key(copiedPoster.Url)==key){
                row=copiedPoster;copiedPoster=null;
                row.AcceptCopy(()=>{if(query.Length>0)Update();});
            }
            if(row==null)row=new Row(new Job{Url=link,State="待下载"});
            row.Data.Url=link;row.Data.AddedDay=day;row.Data.RetryUnverified=history.WasDeleted(link);
            if(!silent)row.PreparePreview(config,lifetime.Token,PreviewUpdated);
            return row;
        }
        bool Paste(bool auto,string origin="Paste") {
            try {
                string value=Clipboard.GetText();
                if(config.CopyPoster)PreviewCopy(value);
                if(!auto || Regex.IsMatch(value,@"^\s*https?://",RegexOptions.IgnoreCase)) Add(value,auto,origin:origin);
                return true;
            } catch(Exception) {
                if(!auto)Tell("暂时无法读取剪贴板，请重试",true);
                return false;
            }
        }
        void Import() {
            var dlg=new OpenFileDialog{Title="导入视频链接",Filter="文本文件 (*.txt)|*.txt",Multiselect=true,CheckFileExists=true};
            if(dlg.ShowDialog(win)==true) ImportFiles(dlg.FileNames);
        }
        void ImportFiles(string[] paths) {
            try {Add(string.Join("\n",paths.Select(Links.TextFile)),false,null,true);}
            catch(Exception ex){Warn("导入失败\n"+ex.Message);}
        }
        bool AddTyped() {
            bool ok=Add(Input.Text,origin:"Add");
            if(ok)Input.Clear();
            return ok;
        }
        bool Add(string text,bool silent=false,string date=null,bool preview=false,bool confirmed=false,string origin="Paste") {
            if(!confirmed && Review(text,date??Config.Today,preview,silent))return false;
            string day=date??Config.Today;
            string folder=config.Destination(day);
            var lookup=rows.GroupBy(r=>History.Key(r.Url)).ToDictionary(g=>g.Key,g=>g.First());
            var seen=new HashSet<string>(StringComparer.Ordinal);
            int count=0,dupes=0,moved=0,present=0,kept=0,problems=0;
            string issue=null;
            var root=Get<Grid>("Root");
            var button=Btn(origin);
            var start=!silent && button.IsVisible ? new Rect(button.TranslatePoint(new Point(),root),button.RenderSize) : Rect.Empty;
            Row firstAdded=null;
            foreach(string s in Links.Parse(text)) {
                string key=History.Key(s);
                if(!seen.Add(key)){dupes++;continue;}
                lookup.TryGetValue(key,out var row);
                if(row!=null && row.Tab==2){dupes++;continue;}
                try {
                    var known=history.Reuse(s,folder,day,config.MoveOnImport,out bool relocated);
                    if(known!=null) {
                        if(!config.MoveOnImport){kept++;continue;}
                        if(row==null) {
                            row=new Row(new Job{Url=s});
                            rows.Add(row);
                        }
                        if(!row.Done || row.CompletedUtc==0)row.Data.CompletedUtc=History.CompletionTime(known);
                        row.Data.FileName=known.FileName;
                        row.Data.Folder=Files.Portable(folder);
                        row.Data.AddedDay=day;
                        row.Data.Title=known.Title;
                        row.Set("已完成");
                        if(relocated)moved++;else present++;
                        continue;
                    }
                } catch(Exception ex) {
                    problems++;
                    issue=ex.Message;
                    continue;
                }
                if(row!=null) {
                    if(row.Tab==4 || row.State=="待下载" && row.Data.AddedDay!=day) {
                        row.Data.AddedDay=day;row.Data.Folder=null;row.Set("待下载");
                        if(!silent)row.PreparePreview(config,lifetime.Token,PreviewUpdated);
                        rows.Move(rows.IndexOf(row),count++);
                        if(firstAdded==null)firstAdded=row;
                    }else dupes++;
                    continue;
                }
                row=NewWaitingRow(s,key,day,silent);
                rows.Insert(count++,row);
                if(firstAdded==null)firstAdded=row;
            }
            if(seen.Count==0) {
                if(!silent){Compose(true);Tell("未识别到链接，请粘贴以 http:// 或 https:// 开头的网址",true);}
                return false;
            }
            if(count+moved+present>0) {
                if(!silent){
                    selecting=false;
                    Box("Search").Clear();Show("SearchPanel",false);
                    if(Input.Text==text || Input.Text.Length==0)Show("InputRow",false);
                    tabs[count>0?0:3].IsChecked=true;
                    if(firstAdded!=null){
                        if(Chosen().Any())MarkVisible(false);
                        if(feature==firstAdded)feature=null;
                        Get<CardStrip>("Deck").JumpToStart();
                    }
                }
                Update();SaveQueue();
                if(!silent && firstAdded!=null)ShowArrival(firstAdded,start);
            }
            var notes=new List<string>();
            if(count>0) notes.Add("已加入 "+count+" 项"+(Busy?"，可单独开始":""));
            if(moved>0) notes.Add("已移至"+(config.Daily?day:"当前")+"目录 "+moved+" 项");
            if(kept>0) notes.Add("已下载 "+kept+" 项，保留原位，不重复下载");
            if(present>0) notes.Add("当前目录已有 "+present+" 项");
            if(dupes>0) notes.Add("队列重复 "+dupes+" 项");
            if(problems>0) notes.Add(problems+" 项未移动，"+issue);
            Tell(string.Join("  ·  ",notes),problems>0);
            if(!silent && seen.Count>1 && count+moved>0 && resultTab!=4){
                string outcome=count>0?"已加入 "+count+" 项":"";
                if(moved>0)outcome+=(count>0?"  ·  ":"")+"已移动 "+moved+" 项";
                ShowResult(count>0?0:3,outcome);
            }
            return problems==0;
        }
        void Act(Row r) {
            if(!rows.Contains(r) || !r.ActionEnabled)return;
            if(r.Done){Locate(r);return;}
            if(pausingAll)return;
            if(r.CanStart)Enqueue(new[]{r},true);
            else PauseOne(r);
        }
        void CopyLink(Row r) {
            try {
                Clipboard.SetText(r.Url);lastClipboard=GetClipboardSequenceNumber();
                Tell("链接已复制");
                if(Modal)Btn("Copy").Content="已复制";
            } catch{Warn("暂时无法写入剪贴板");}
        }
        void ShowMenu(Row r,FrameworkElement anchor,bool atMouse=false) {
            var menu=new ContextMenu{PlacementTarget=anchor,Placement=atMouse?PlacementMode.MousePoint:PlacementMode.Bottom,
                FontFamily=win.FontFamily,FontSize=13,MinWidth=192,Style=(Style)win.FindResource("RoundMenu")};
            void Option(string caption,string symbol,Action click,bool enabled=true) {
                var item=new MenuItem{Header=caption,IsEnabled=enabled,Style=(Style)win.FindResource("RoundOption"),
                    Icon=symbol=="\uE769"?(object)new Brake{Width=28,Height=28}
                        :new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=symbol,FontSize=14}};
                if(item.Icon is Brake pedal){
                    item.MouseEnter+=(s,e)=>pedal.Touch=true;
                    item.MouseLeave+=(s,e)=>pedal.Touch=false;
                }
                item.Click+=(s,e)=>{
                    if(!rows.Contains(r))return;
                    if(item.Icon is Brake && r.Icon==symbol)AnimatePause(RowButton(r));
                    click();
                };
                menu.Items.Add(item);
            }
            if(r.Done && history.Find(r.Url)!=null)Option("找回历史文件","\uE721",()=>RecoverFromRow(r));
            if(!r.Done) {
                string before=r.State;
                Option(r.Tip,r.Icon,()=>{if(r.State==before)Act(r);},r.ActionEnabled && !pausingAll);
                if(r.State=="排队中")Option("移到队首","\uE74A",()=>{
                    if(!pending.Remove(r))return;
                    pending.Insert(0,r);Tell("此任务将在下一个空位开始");
                },pending.IndexOf(r)>0);
            }
            Option("任务详情","\uE946",()=>Details(r));
            Option("复制链接","\uE8C8",()=>CopyLink(r));
            Option("打开所在目录","\uE838",()=>OpenTaskFolder(r));
            menu.Items.Add(new Separator());
            Row[] selection=r.Marked?Chosen().ToArray():new[]{r};
            string suffix=selection.Length>1?"（"+selection.Length+" 项）":"";
            if(selection.All(SupportsPoster))
                Option("更新原站封面"+suffix,"\uE72C",()=>RefreshPosters(selection),!updatingCovers);
            Option("仅移出列表"+suffix,"\uE711",()=>RemoveRows(selection.Contains),selection.All(item=>item.Removable));
            Option("删除任务和文件"+suffix,"\uE74D",()=>ShowDelete(selection));
            menu.IsOpen=true;
        }

        // The dispatcher owns both collections. Only an explicit start action
        // schedules a row, and a stopped worker keeps its slot until it exits.
        void Enqueue(IEnumerable<Row> selection,bool priority=false) {
            if(pausingAll || closing)return;
            var list=selection.Where(r=>rows.Contains(r) && r.CanStart).Distinct().ToList();
            if(list.Count==0){Tell("没有新的待下载任务");return;}
            if(!Busy){
                if(resultTab>0)HideResult();
                roundErrors.Clear();
                done=skipped=failed=0;scheduler.Reset(config);
            }
            foreach(var r in list)r.Set("排队中");
            if(priority)pending.InsertRange(0,list);else pending.AddRange(list);
            Pump();
            if(priority && !waitingForSite && pending.Contains(list[0]))Tell("并行任务已满，此任务将在下一个空位开始");
        }
        bool waitingForSite;
        bool Ready(Row row){
            if(!SitePacing.Waiting(row.Url,true))return true;
            if(SitePacing.Waiting(row.Url))return false;
            string site=SitePacing.Key(row.Url);
            return !active.Keys.Any(r=>SitePacing.Key(r.Url)==site);
        }
        // Overlap one local verification/remux with the next download, never an extra network slot.
        bool CanLaunch()=>active.Count<scheduler.Slots || (scheduler.Auto && active.Count==scheduler.Slots &&
            active.Keys.Any(r=>r.Meter?.NetworkDone==true && r.State!="暂停中"));
        void Pump() {
            waitingForSite=false;
            while(!pausingAll && !closing && pending.Count>0 && CanLaunch()){
                int index=pending.FindIndex(Ready);
                if(index<0){waitingForSite=true;break;}
                var r=pending[index];pending.RemoveAt(index);
                if(!rows.Contains(r) || r.State!="排队中")continue;
                var source=new CancellationTokenSource();
                active.Add(r,source);
                r.Meter=new Transfer{Threads=SitePacing.Waiting(r.Url,true)?Math.Min(8,scheduler.Threads):scheduler.Threads};
                r.Set("下载中");
                RunOne(r,source);
            }
            if(Busy)meter.Start();else {meter.Stop();speeds.Clear();}
            SaveQueue();Update();
            if(waitingForSite)Tell($"站点限流，等待自动恢复    下载中 {active.Count}    排队中 {pending.Count}");
            else if(Busy)Tell(pausingAll?"正在暂停全部任务…":$"下载中 {active.Count}    排队中 {pending.Count}    完成 {done}    失败 {failed}");
        }
        void PauseOne(Row r) {
            if(pending.Remove(r)){
                r.Set("已暂停");Pump();Tell($"已暂停排队，另有 {pending.Count} 项排队中");return;
            }
            if(active.TryGetValue(r,out var source) && !source.IsCancellationRequested){
                r.Set("暂停中");source.Cancel();Update();
            }
        }
        void PauseAll() {
            if(!Busy || pausingAll)return;
            pausingAll=true;
            foreach(var r in pending)r.Set(r.Data.Folder==null?"待下载":"已暂停");
            pending.Clear();
            foreach(var pair in active.ToArray()){
                pair.Key.Set("暂停中");pair.Value.Cancel();
            }
            if(active.Count==0){
                pausingAll=false;Pump();Tell("已暂停全部任务");
                if(closing)win.Dispatcher.BeginInvoke(new Action(win.Close));
                return;
            }
            SaveQueue();Update();Tell("正在暂停全部任务…");
        }
        async void RunOne(Row r,CancellationTokenSource source) {
            var token=source.Token;
            try {
                var jobConfig=config.ForJob(r.Data);
                jobConfig.QuickParse=scheduler.Auto && active.Count==1 && pending.Count==0 && SitePacing.Fast(r.Url);
                if(r.Data.Folder==null && string.IsNullOrEmpty(r.Data.WorkTag))
                    r.Data.WorkTag="qz-"+Guid.NewGuid().ToString("N").Substring(0,12)+"-";
                string dest=r.Data.Folder==null?config.Destination(r.Data.AddedDay):Files.Absolute(r.Data.Folder);
                r.Data.Folder=Files.Portable(dest);
                Action<string,double,string> progress=(title,p,info)=>win.Dispatcher.BeginInvoke(new Action(()=>{
                    if(!token.IsCancellationRequested && active.TryGetValue(r,out var current) && current==source){
                        bool renamed=query.Length>0 && !string.IsNullOrWhiteSpace(title) && title!=r.Data.Title;
                        r.Progress(p<=0 && r.Data.LastPercent>0?r.Data.LastPercent:p,info,title);
                        if(r.Meter.NetworkDone && pending.Count>0 && !waitingForSite && CanLaunch())Pump();
                        else if(renamed)Update();
                    }
                }));
                var result=await Task.Run(()=>Engine.Run(jobConfig,r.Url,dest,r.Data.WorkTag,token,progress,r.Meter,r.Data.RetryUnverified,
                    (url,bytes)=>win.Dispatcher.BeginInvoke(new Action(()=>{
                        if(!token.IsCancellationRequested && rows.Contains(r))r.RequestCover(url,jobConfig,bytes);
                    }))));
                if(result.Title!=null)r.SetTitle(result.Title);
                if(result.Error==null && !result.Skipped)
                    result.FileName=Engine.Publish(result.FileName,r.Data.WorkTag);
                if(!string.IsNullOrEmpty(result.FileName))r.Data.FileName=Files.Portable(result.FileName);
                if(result.Error!=null){
                    if(r.Data.LastPercent==0 && (Failure.Format(result.Error) || result.Error==Failure.Silent)){
                        // No transfer started. A retry can use a less restrictive profile.
                        r.Data.Options=null;r.Data.WorkTag=null;r.Data.Folder=null;
                    }
                    if(result.Error.Contains("校验") && !string.IsNullOrEmpty(r.Data.WorkTag)){
                        r.Data.WorkTag=null;r.Data.Folder=null;r.Data.RetryUnverified=true;
                    }
                    r.Set("失败",result.Error);failed++;
                }
                else if(result.Skipped){r.Set("已跳过");skipped++;}
                else {
                    r.CommitCopy(jobConfig);
                    history.Remember(r.Data,true,result.Digest,result.ArchiveId);r.Data.RetryUnverified=false;
                    r.Set("已完成");done++;
                    try{history.CommitIds();}catch(Exception ex){Warn("下载历史已保存，去重记录将在下次启动时重试。\n"+ex.Message);}
                }
            } catch(Exception ex) {
                if(token.IsCancellationRequested)r.Set("已暂停");
                else {r.Set("失败",ex.Message);failed++;}
            } finally {
                active.Remove(r);source.Dispose();r.Meter=null;
                if(r.State=="失败")roundErrors.Add(r);
                bool wasPaused=pausingAll;
                if(active.Count==0)pausingAll=false;
                Pump();
                if(!closing && !wasPaused && r.State!="已暂停" && (!Busy || r.State=="失败"))
                    ReportRound(!Busy);
                if(!Busy){
                    Tell(wasPaused?"已暂停全部任务":r.State=="已暂停"?"任务已暂停，可单独继续":$"本轮结束    完成 {done}    跳过 {skipped}    失败 {failed}",failed>0);
                    if(closing)win.Close();
                }
            }
        }
        void OnClosing(object sender,CancelEventArgs e) {
            if(deleting){e.Cancel=true;return;}
            if(!Busy)return;
            e.Cancel=true;
            if(closing)return;
            if(MessageBox.Show(win,"下载仍在进行，是否暂停并退出？\n下次打开可从队列继续。","大嘴下载器",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes) {
                if(Busy){closing=true;PauseAll();}else e.Cancel=false;
            }
        }
        void OpenFolder(string path) {
            try {
                Directory.CreateDirectory(path);
                Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"\""+path+"\""){UseShellExecute=false});
            } catch(Exception ex) {Warn("无法打开目录\n"+ex.Message);}
        }
        void Locate(Row r) {
            try {
                if(r.Data.FileName!=null && File.Exists(Files.Absolute(r.Data.FileName))) {
                    Process.Start(new ProcessStartInfo(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows),"explorer.exe"),"/select,\""+Files.Absolute(r.Data.FileName)+"\""){UseShellExecute=false});
                } else if(history.Find(r.Url)!=null)RecoverFromRow(r);
                else if(r.State=="已跳过") Details(r);
                else if(r.Data.Folder!=null && Directory.Exists(Files.Absolute(r.Data.Folder))) OpenFolder(Files.Absolute(r.Data.Folder));
                else Tell("文件不存在或已被移动",true);
            } catch(Exception ex) {Warn(ex.Message);}
        }
        void CloseModal() {
            if(deleting)return;
            deletion=null;deleteRequest++;proxyRequest++;
            Show("UpdateBody",false);updateTransfer?.Cancel();
            pendingCookies=null;ClearImport();Show("OptionsBody",false);Show("DeleteBody",false);
            Show("Overlay",false);detail=null;SetMainEnabled(true);
        }
        void SetMainEnabled(bool value) {
            var root=Get<Grid>("Root");
            root.Children[0].IsEnabled=root.Children[1].IsEnabled=value;
        }
        void OpenModal(bool settings) {
            SetMainEnabled(false);
            Label("ModalTitle").Text=settings?"下载设置":"任务详情";
            Show("ConfigBody",settings);Show("InfoBody",!settings);Show("Overlay",true);
            Btn("Dismiss").Focus();
        }
        void Details(Row r) {
            detail=r;
            Btn("Copy").Content="复制链接";
            UpdateDetail(r);
            OpenModal(false);
        }
        void UpdateDetail(Row r) {
            Label("DetailName").Text=r.Name;
            Label("DetailState").Text=r.State+"    ·    "+new Uri(r.Url).Host;
            Box("DetailLink").Text=r.Url;
            string error=r.Data.Error;
            if(!string.IsNullOrEmpty(error)) {
                string summary=Reason(error);
                error=summary==error || error==Failure.Silent || error.StartsWith(Failure.SafePrefix)?summary:summary+"\n\n"+error;
            }
            Box("DetailMessage").Text=error??(r.State=="已跳过"?"去重记录中已有此视频，或本地已有同名文件。":
                (r.Data.FileName!=null?Files.Absolute(r.Data.FileName):r.Data.Folder!=null?Files.Absolute(r.Data.Folder):config.Destination(r.Data.AddedDay)));
            Btn("DetailAction").Content=r.State=="已跳过" && r.Data.FileName==null?"关闭":r.Tip;
            Btn("DetailAction").Tag=r.Icon=="\uE769"?r.Icon:null;
            Btn("DetailAction").IsEnabled=r.ActionEnabled && !pausingAll;
        }
        void SetupDialogs() {
            Click("Dismiss",CloseModal);
            Click("Copy",()=>CopyLink(detail));
            Click("DetailAction",()=>{
                Row r=detail; CloseModal();
                if(r.State!="已跳过" || r.Data.FileName!=null)Act(r);
            });
            Click("Settings",()=>OpenSettings(false));
            Click("ProxyGuide",()=>OpenSettings(true));
            Click("ChangeDir",()=>{OpenSettings(false);Box("PathBox").Focus();Box("PathBox").SelectAll();});
            Click("Defaults",()=>Fill(Config.Fresh()));
            SetupProxy();
            foreach(string name in CookieBrowsers)
                Get<RadioButton>("Use"+name).Click+=(s,e)=>PreviewCookies(SiteCookies.FromBrowser(name));
            Click("ClearCookies",()=>PreviewCookies(null));
            Click("ImportCookies",()=>{
                var picker=new OpenFileDialog{Title="导入本站 Cookie（Netscape 格式）",Filter="Cookie 文本文件|*.txt;*.cookies|所有文件|*.*"};
                if(picker.ShowDialog(win)!=true)return;
                try {PreviewCookies(SiteCookies.Load(picker.FileName));}
                catch(InvalidDataException ex){Warn(ex.Message);}
                catch(Exception){Warn("无法读取 Cookie 文件，请检查文件权限和格式。");}
            });
            Click("Save",()=>{
                try {
                    var c=ReadFields();
                    if(c.UseProxy)c.Proxy=ProxyRoute.Manual(c.Proxy);
                    if(c.Cookies!=null && c.SkipCheck)throw new InvalidDataException("使用 Cookie 时请关闭「跳过 aria2c 证书校验」。");
                    Directory.CreateDirectory(Files.Absolute(c.Folder));
                    Files.Save(Files.Settings,c);
                    bool change=c.Folder!=config.Folder || c.Daily!=config.Daily;
                    config=c;scheduler.Reset(c);ConfigureClipboard();
                    if(change) foreach(var r in rows.Where(x=>x.Tab==4 || x.Tab==1 || x.Tab==5)) r.Data.Folder=null;
                    SaveQueue(); UpdatePath(); UpdateSpeed(); CloseModal(); RefreshHomeProxy(); Tell("设置已保存");
                }catch(Exception ex){Warn("无法保存设置\n"+ex.Message);}
            });
            Click("Browse",()=>{
                try {
                    using(var picker=new System.Windows.Forms.FolderBrowserDialog()) {
                        picker.Description="选择视频保存目录";
                        try {picker.SelectedPath=Files.Absolute(ReadFields().Folder);} catch{}
                        if(picker.ShowDialog(new Owner(win))==System.Windows.Forms.DialogResult.OK)
                            Box("PathBox").Text=Files.Portable(picker.SelectedPath);
                    }
                }catch(Exception ex){Warn(ex.Message);}
            });
            Box("PathBox").TextChanged+=(s,e)=>Preview();
            Check("Daily").Click+=(s,e)=>Preview();
        }
        class Owner:System.Windows.Forms.IWin32Window {
            public IntPtr Handle { get; }
            public Owner(Window w){Handle=new WindowInteropHelper(w).Handle;}
        }
        Config ReadFields() {
            var folder=Box("PathBox").Text.Trim().Trim('"');
            if(string.IsNullOrEmpty(folder) || folder.IndexOfAny(new[]{'*','?','"','<','>','|'})>=0 ||
                (Path.IsPathRooted(folder) && !Regex.IsMatch(folder,@"^(?:[A-Za-z]:[\\/]|\\\\[^\\])")))
                throw new InvalidDataException("请填写有效的文件夹路径。");
            return new Config {Folder=Files.Portable(folder),Daily=Check("Daily").IsChecked==true,
                CopyPoster=Check("CopyPoster").IsChecked==true,MoveOnImport=config.MoveOnImport,Defaults=config.Defaults,Cookies=pendingCookies,
                SystemProxy=Get<RadioButton>("ProxyAuto").IsChecked==true,
                UseProxy=Get<RadioButton>("ProxyManual").IsChecked==true,
                Proxy=Get<RadioButton>("ProxyManual").IsChecked==true?Box("ProxyBox").Text.Trim():config.Proxy,
                Adaptive=Check("Adaptive").IsChecked==true,Turbo=Check("Turbo").IsChecked==true,Parallel=Get<ComboBox>("Workers").SelectedIndex+1,
                Fragments=Get<ComboBox>("Fragments").SelectedItem is ComboBoxItem chosen ? int.Parse(chosen.Content.ToString()):16,
                Safari=Check("Safari").IsChecked==true, SkipCheck=Check("SkipCheck").IsChecked==true};
        }
        void Preview() {
            try {
                var c=ReadFields();
                Label("Preview").Text=(Path.IsPathRooted(c.Folder)?"外部目录  ·  ":"随软件迁移  ·  ")+c.Destination();
            } catch {Label("Preview").Text="请输入有效的文件夹路径";}
        }
        void Fill(Config c) {
            PreviewCookies(c.Cookies);
            Check("Adaptive").IsChecked=c.Adaptive;
            Check("CopyPoster").IsChecked=c.CopyPoster;
            Check("Turbo").IsChecked=c.Turbo;
            Get<ComboBox>("Workers").SelectedIndex=Math.Max(0,Math.Min(5,c.Parallel-1));
            var index=Array.IndexOf(new[]{8,12,16,24,32},c.Fragments);
            Get<ComboBox>("Fragments").SelectedIndex=index<0?2:index;
            Box("PathBox").Text=c.Folder; Check("Daily").IsChecked=c.Daily;
            Box("ProxyBox").Text=c.Proxy;
            Get<RadioButton>(c.SystemProxy?"ProxyAuto":c.UseProxy?"ProxyManual":"ProxyDirect").IsChecked=true;
            UpdateProxy();
            Check("Safari").IsChecked=c.Safari;Check("SkipCheck").IsChecked=c.SkipCheck;
            Preview();
        }
    }
}

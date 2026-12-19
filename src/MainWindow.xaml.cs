using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Runtime.InteropServices;
namespace SlingNR;

public partial class MainWindow : Window {
 Settings cfg=Disk.Read<Settings>(Disk.Data("settings.json"))??new Settings();
 Catalog catalog=Catalog.Load();
 List<Game> games=[];
 Game? selected;
 Profile profile=new();
 Info? info;
 Sample? sample;
 Gpu gpu=new("Checking GPU…","—","—","—");
 bool loading=true,busy,ticking,refreshing,committing;
 CancellationTokenSource? cancel;
 int selection;
 readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromSeconds(4)};
 [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
 static SolidColorBrush Ink(string hex)=>(SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
 static void Dark(Window w){
  w.SourceInitialized+=(_,_)=>{int a=1;DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(w).Handle,20,ref a,4);};
 }
 public MainWindow(){
  InitializeComponent();Dark(this);Setup();
  StoreFilter.ItemsSource=Library.Stores;StoreFilter.SelectedIndex=0;
  Width=Math.Min(Width,SystemParameters.WorkArea.Width);Height=Math.Min(Height,SystemParameters.WorkArea.Height-8);
  Channel.ItemsSource=new[]{"Keep installed","Stable","Preview","Pinned set","Local snapshot"};
  Passes.ItemsSource=new[]{"1","2","3","4"};Resolution.ItemsSource=new[]{"1080p","1440p","1620p","Full"};
  Api.ItemsSource=new[]{"Auto","DX9","DX11","DX12","Vulkan"};Route.ItemsSource=new[]{"Auto","Feeder","Native DLSS"};
  Dashboard.IsEnabled=false;loading=false;
  timer.Tick+=async(_,_)=>await Tick();
  Closing+=(_,e)=>{if(committing||busy){e.Cancel=true;cancel?.Cancel();Say("Wait for the operation to finish before closing.");return;}timer.Stop();overlay?.Close();cfg.Save();};
  Loaded+=async(_,_)=>{ShowSync();timer.Start();gpu=await Task.Run(Gpu.Read);if(cfg.Refresh&&!Previewing&&(DateTime.Now-catalog.Checked).TotalMinutes>30)_=Update();await ScanAll();};
 }
 void Say(string msg){Message.Text=msg;Message.ToolTip=msg;}
 void ShowSync(){
  Sync.Text=refreshing?"Checking for updates…":catalog.Checked.Year<2000?"Check for updates":(catalog.Errors.Count>0?"Partial refresh":"Checked")+"   ·   "+catalog.Checked.ToString("MMM d, h:mm tt");
  Sync.ToolTip=string.Join("\n",catalog.Errors);
 }
 async Task Update(){
  if(refreshing||busy)return;
  refreshing=true;RefreshBtn.IsEnabled=false;ShowSync();
  try{catalog=await catalog.Refresh(default);if(!busy){Rows();Say(catalog.Errors.Count>0?"Some sources are unavailable. Open Sources for details.":"Release catalog refreshed. Game files are unchanged.");}}
  catch(Exception e){Say(e.Message);}
  finally{refreshing=false;RefreshBtn.IsEnabled=!busy;ShowSync();}
 }
 async void Refresh(object s,RoutedEventArgs e)=>await Update();
 async void Scan(object s,RoutedEventArgs e)=>await ScanAll();
 async Task ScanAll(bool showAll=false){
  if(busy)return;busy=true;Dashboard.IsEnabled=false;Query.IsEnabled=false;Say("Scanning installed games and store folders…");Games.IsEnabled=false;
  try{
   StoreFilter.IsEnabled=false;
   var list=await Task.Run(()=>Library.Scan(cfg));games=list;
   if(showAll){StoreFilter.SelectedIndex=0;Query.Clear();}
   Populate();
   if(games.Count==0)Say("Use Store folders to find an install or Add game for an EXE.");
   else Say($"{games.Count} games found. Confirm the selected executable before installing.");
  }finally{busy=false;Games.IsEnabled=Query.IsEnabled=StoreFilter.IsEnabled=true;Rows();}
 }
 void Populate(){
  var list=Library.Filter(games,StoreFilter.SelectedItem as string??"All stores",Query.Text);
  Total.Text=list.Count.ToString();Games.ItemsSource=list;Games.SelectedItem=list.FirstOrDefault(g=>g.Key==cfg.Last)??list.FirstOrDefault();
  if(list.Count==0){Dashboard.Visibility=Visibility.Hidden;selected=null;}else Dashboard.Visibility=Visibility.Visible;
 }
 void Filter(object s,TextChangedEventArgs e){if(!IsLoaded)return;Hint.Visibility=Query.Text.Length==0?Visibility.Visible:Visibility.Hidden;if(!busy)Populate();}
 void StoreChanged(object s,SelectionChangedEventArgs e){if(IsLoaded&&!busy)Populate();}
 void ClearFilters(object s,RoutedEventArgs e){if(busy)return;Query.Clear();StoreFilter.SelectedIndex=0;Populate();}
 async void SelectGame(object s,SelectionChangedEventArgs e){
  var token=++selection;overlay?.Hide();Page.ScrollToTop();selected=Games.SelectedItem as Game;var g=selected;
  Dashboard.IsEnabled=false;info=null;sample=null;
  if(g==null)return;cfg.Last=g.Key;TitleGame.Text=g.Name;TitleGame.ToolTip=g.Exe;GameDetails.Text="Inspecting "+g.Short;
  try{
   var p=cfg.Profiles.GetValueOrDefault(g.Key)??ReadProfile(g);
   var chosen=cfg.Presets.GetValueOrDefault(g.Key)??(g.HasMod||cfg.Profiles.ContainsKey(g.Key)?"Custom":"Auto Detect");
   if(chosen=="Auto Detect")p=Tuner(g).Adaptive?Tuner(g).Recommendation(p,gpu.Driver)??Tune.Preset(chosen,p,gpu.Name):Tune.Preset(chosen,p,gpu.Name);
   var i=await Task.Run(()=>Info.Probe(g,p));if(token!=selection)return;
   profile=p;info=i;loading=true;mode=chosen;failure=null;
   Hero.Background=Fallback();
   try{if(g.Art is string art){
    var path=Path.Combine(Path.GetDirectoryName(art)!,"library_hero.jpg");
    if(File.Exists(path)){var bmp=new System.Windows.Media.Imaging.BitmapImage();bmp.BeginInit();bmp.DecodePixelWidth=1100;bmp.UriSource=new Uri(path);bmp.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;bmp.EndInit();Hero.Background=new ImageBrush(bmp){Stretch=Stretch.UniformToFill};}
   }}catch{}
   Channel.SelectedItem=p.Channel;Passes.SelectedItem=p.Passes.ToString();Resolution.SelectedItem=p.Resolution;
   Api.SelectedItem=p.Api;Route.SelectedItem=p.Route;Helper.IsChecked=p.Helper||i.Bits==32;Helper.IsEnabled=i.Bits==64;
   loading=false;Dashboard.IsEnabled=true;Rows();ShowSample(null);await Tick();
  }catch(Exception ex){loading=false;GameDetails.Text=ex.Message;Say("Could not inspect this target. Choose another game executable.");}
 }
 static Profile ReadProfile(Game g){
  var host=File.Exists(Path.Combine(g.Dir,"dlss5-feed.addon32"))||File.Exists(Path.Combine(g.Dir,"dlss5-feed-helper.addon64"));
  var ini=new Ini(Path.Combine(g.Dir,host?"host64":"","ReShade.ini"));
  var v=Tune.Scale(ini.Get("RenoDX.DLSS5","NRResolutionScale"));
  int.TryParse(ini.Get("RenoDX.DLSS5","NRPasses"),out var n);
  return new(g.HasMod?"Keep installed":"Stable",n is >=1 and <=4?n:2,v==""?"1440p":v,"Auto",g.HasMod&&File.Exists(Path.Combine(g.Dir,"dlss5-feed.addon64"))?"Feeder":"Auto",host);
 }
 void Edited(object s,RoutedEventArgs e){
  if(loading||selected==null||info==null)return;
  profile=new((string)Channel.SelectedItem,Passes.SelectedIndex+1,(string)Resolution.SelectedItem,(string)Api.SelectedItem,(string)Route.SelectedItem,Helper.IsChecked==true&&info.Bits==64,s==Channel?null:profile.Versions);mode="Custom";
  info=Info.Probe(selected,profile);
  Rows();Say("Profile edited. Save stores preferences. Fix my game previews changes to the game folder.");
 }
 void SaveProfile(object s,RoutedEventArgs e){
  if(selected==null)return;cfg.Presets[selected.Key]=mode;cfg.Profiles[selected.Key]=profile;cfg.Save();Say("Profile saved. Game files are unchanged.");
 }
 void Rows(){
  if(selected is not Game g||info is not Info i)return;
  GameDetails.Text=$"{g.Store}    /    {g.Short}    /    {i.Bits}-bit    /    {i.Api}    /    {(i.Feeder(profile)?"Feeder":"Native DLSS")}{(i.Host?" + helper":"")}";
  GameDetails.ToolTip=i.Evidence+"\n"+g.Exe;
  Passes.IsEnabled=Resolution.IsEnabled=profile.Channel!="Local snapshot";
  ChannelName.Text=profile.Channel switch{"Pinned set"=>"Pinned","Preview"=>"Preview allowed",_=>"Stable releases"};
  Packages.Children.Clear();
  var host=i.Host?"host64":"";
  string H(string f)=>Path.Combine(g.Dir,host,f);
  void Row(string key,string f,string? alt=null){
   Asset a;try{a=Plan.Release(catalog,key,g,i,profile);}catch{a=catalog.Pick(key,"Stable") with {Version="Review choice"};}
   var installed=Disk.VersionOf(f);
   if(key=="RenoDX"&&installed.Contains("2026.1020.1459"))installed="10.8.0";
   if(key=="ReShade"&&installed.Split('.').Length>3)installed=string.Join('.',installed.Split('.').Take(3));
   else if(installed.EndsWith(".0")&&installed.Split('.').Length==4)installed=installed[..^2];
   var grid=new Grid{Height=37,ToolTip=f+"\n"+a.Url+"\nSHA-256   "+a.Hash};
   foreach(double n in new[]{1,1,.8})grid.ColumnDefinitions.Add(new(){Width=new GridLength(n,GridUnitType.Star)});
   void Col(string t,int n,string color){
    var b=new TextBlock{Text=t,Foreground=Ink(color),FontSize=13,TextTrimming=TextTrimming.CharacterEllipsis,HorizontalAlignment=n==2?HorizontalAlignment.Right:HorizontalAlignment.Left};
    Grid.SetColumn(b,n);grid.Children.Add(b);
   }
   Col(key,0,"#E3E7F1");Col(alt??installed,1,alt!=null?"#939FB0":installed=="Missing"?"#B4A7A0":"#C0CDDE");
   Col(a.Version,2,alt!=null||installed==a.Version?"#A1AFC4":"#7BB0FF");
   Packages.Children.Add(new Border{BorderThickness=new Thickness(0,1,0,0),BorderBrush=Ink("#293140"),Child=grid});
  }
  Row("ReShade",i.Api=="Vulkan"?Plan.VulkanPath(i.Bits):Path.Combine(g.Dir,"dxgi.dll"));
  Row("Feeder",Path.Combine(g.Dir,i.Bits==32?"dlss5-feed.addon32":i.Host?"dlss5-feed-helper.addon64":"dlss5-feed.addon64"),i.Feeder(profile)?null:"Not used");
  Row("RenoDX",File.Exists(H("renodx-neural.addon64"))?H("renodx-neural.addon64"):H("renodx-dlss5.addon64"));
  Row("DLSS NR",H("nvngx_dlssnr.dll"));
  Row("DLSS SR",H("nvngx_dlss.dll"),i.Feeder(profile)?null:"Game owned");
  if(i.Api=="DX9")Row("dgVoodoo",Path.Combine(g.Dir,"d3d9.dll"));
  Note.Text=profile.Channel switch{"Keep installed"=>"Preserve compatible files. Fetch missing or unsupported components from stable releases.","Stable"=>"Use the latest supported stable releases, including signed NVIDIA runtimes.","Preview"=>"Include newer prereleases if available. These can be less stable.","Pinned set"=>"Use the bundled version list. This freezes versions, not a performance guarantee.","Local snapshot"=>"Restore your saved local files, including pass count and resolution. Available versions show stable releases.",_=>""};
  if(Plan.Re2(g,i)&&profile.Channel!="Preview"&&profile.Channel!="Local snapshot"){
   ChannelName.Text="RE2 compatibility";
   Note.Text="ReShade 6.8.0 selected for RE2. Allow up to two minutes for the first shader build and keep RE2 focused.";
  }
  var problem=Plan.Guard(g,profile,i);
  Warning.Text=problem??i.Warnings.FirstOrDefault()??i.Evidence+". Review the installation plan before applying.";
  Warning.Foreground=Ink(problem!=null?"#F0BB86":"#B8C6DB");
  var paused=Plan.Paused(g);
  FixBtn.IsEnabled=!busy;RestoreBtn.IsEnabled=UndoBtn.IsEnabled=VanillaBtn.IsEnabled=Plan.Latest(g)!=null&&!busy;
  VanillaBtn.Content=paused?"Resume SlingNR":"Vanilla mode";
  GoodBtn.IsEnabled=Plan.GoodPath(g)!=null&&!paused&&!busy;
  LaunchBtn.IsEnabled=!busy;InstallBtn.IsEnabled=!paused&&!busy&&problem==null;
  UpdateLaunchButtons(g);
  RefreshEasy();
 }
 async Task Tick(){
  if(ticking||committing||busy)return;ticking=true;
  try{
   var g=selected;var i=info;
   var pair=await Task.Run(()=>(Gpu.Read(),g!=null&&i!=null?Sample.Read(g,i):null));
   gpu=pair.Item1;GpuName.Text=gpu.Name;Driver.Text=$"Driver {gpu.Driver}   •   GPU {gpu.Busy}";Vram.Text=gpu.Vram;
   if(!busy&&selected==g&&i==info&&g!=null&&pair.Item2 is Sample sm){
    sample=sm;ShowSample(sm);if(i!=null)await Observe(g,i,sm);
    if(sm.Live&&sm.Passes>0&&gpu.Driver!="—"&&i!=null){
     var id=g.Key+"-"+gpu.Driver+"-"+sm.Build+"-"+sm.Passes;
     if(!cfg.Good.TryGetValue(id,out var old)||DateTime.Now-old.When>TimeSpan.FromMinutes(3)){
      cfg.Good[id]=new(g.Name,gpu.Driver,sm.Build,sm.Resolution,sm.Passes,sm.Evals,DateTime.Now);cfg.Save();
     }
    }
   }
  }catch(Exception ex){Say(ex.Message);}finally{ticking=false;}
 }
 void ShowSample(Sample? sm){
  var ok=sm?.Live==true;Dot.Fill=Ink(ok?"#5DEBC5":sm?.State=="Check log"?"#FFAA79":"#ABA4C7");
  Status.Text=sm?.State??"Reading telemetry…";
  Signal.Text=sm?.Passes>0?$"{sm.Passes} pass{(sm.Passes==1?"":"es")}   /   RenoDX {sm.Build}":"Feature 18";
  Evals.Text=sm?.Evals>0?sm.Evals.ToString("N0"):"—";
  RateLabel.Text=sm?.State=="Last session"?"LAST ACTIVE FPS":"FRAME RATE";
  Fps.Text=sm?.Rate.Length>0?sm.Rate+" fps":"—";Size.Text=sm?.Resolution.Length>0?sm.Resolution.Replace("x","×"):"—";
  Reason.Text=sm?.Reason??"";Reason.ToolTip=Reason.Text;RefreshEasy();
 }
 void Add(object s,RoutedEventArgs e)=>Choose(false);
 void ChangeExe(object s,RoutedEventArgs e){
  if(selected?.IsXbox()==true){ManageFolders(this,new RoutedEventArgs());return;}
  Choose(true);
 }
 async void Choose(bool swap){
  if(busy)return;var old=selected;
  var dlg=new OpenFileDialog{Filter="Game executable|*.exe",Title="Choose the game executable",InitialDirectory=swap?old?.Base??"":""};
  if(dlg.ShowDialog(this)!=true)return;
  if(swap&&old!=null&&old.Store!="Manual"){
   if(!dlg.FileName.StartsWith(old.Base.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase)){Say("Choose an EXE inside this game folder or use Add executable.");return;}
   cfg.Overrides[Disk.Id(old.Base)]=dlg.FileName;
  }else{
   if(swap&&old!=null)cfg.Manual.RemoveAll(x=>x.Key==old.Key);
   cfg.Manual.Add(new Game(dlg.FileName,Path.GetFileNameWithoutExtension(dlg.FileName)));
  }
  cfg.Last=Disk.Id(dlg.FileName);cfg.Save();await ScanAll(true);
 }
 bool iAmProtected(Game g){
  if((info?.Protected==true||Info.ProtectedTarget(g))&&g.HasMod){Report("Protected game","This game may use anti-cheat. Restore any modded files before launching.");return true;}
  return false;
 }
 void Launch(object s,RoutedEventArgs e){
  if(selected is not Game g)return;
  failure=null;
  if(iAmProtected(g))return;
  if(Disk.Running(g)){Say("The game is already running.");return;}
  LaunchFromStore(g);
 }
 void Folder(object s,RoutedEventArgs e){if(selected!=null)Disk.Open(selected.Dir);}
 void Cancel(object s,RoutedEventArgs e)=>cancel?.Cancel();
 void Busy(bool value){
  busy=value;Nav.IsEnabled=!value;Dashboard.IsEnabled=Games.IsEnabled=Query.IsEnabled=StoreFilter.IsEnabled=!value;RefreshBtn.IsEnabled=!value&&!refreshing;
  Progress.Visibility=CancelBtn.Visibility=value?Visibility.Visible:Visibility.Collapsed;
  if(!value){cancel?.Dispose();cancel=null;Rows();}Animate(value);
 }
 void Evidence(object s,RoutedEventArgs e){
  if(selected==null||info==null)return;
  var log=Path.Combine(selected.Dir,info.Host?"host64":"","ReShade.log");
  Report("Neural rendering evidence",(sample?.Reason??"No session")+"\n\n"+(File.Exists(log)?"Log updated "+File.GetLastWriteTime(log):"No log")+"\n"+log+"\n\n"+sample?.Evidence+
   "\n\nLive verification requires the running process, a fresh log, successful NGX feature 18 evaluation and rising NR counters. Background throttling can interrupt processing. View the game for at least one minute before checking. FPS reflects the latest logged interval while running. Historical FPS uses the most recent interval with at least 100 evaluations when available. Passes follow the latest effective settings. Dimensions come from the last explicit successful evaluation. GPU memory is total device use.");
 }
 void History(object s,RoutedEventArgs e){
  var rows=cfg.Good.Values.OrderByDescending(x=>x.When).Select(p=>$"{p.Game}   •   {p.When:g}\nDriver {p.Driver}    RenoDX {p.Version}    {p.Passes} pass(es)\n{p.Resolution}    {p.Evals:N0} evaluations\n");
  Report("Compatibility history","LOCAL VERIFICATION\n"+(cfg.Good.Count==0?"No live results recorded by this copy yet. Keep the injector open while you play.":string.Join("\n",rows))+
   "\n\nRE2 DX12 COMPATIBILITY    /    2.0\nReShade 6.8.0 with Feeder 2.0, built-in motion, RenoDX 10.8.0 and signed NR 310.9.16. Three passes verified at 1440p input and 4K output. First-start display changes can leave the screen black for over a minute. Keep the game focused. Preview bypasses the ReShade pin.\n\nREFERENCE   /   RE2 Remake\nRTX 5080 · driver 621.47 · DX12 · RenoDX 10.8.0\nReShade 6.8.0 · Feeder 0.12.0 · Lumenite 3\nTwo passes, 2560×1440 → 3840×2160. Feature 18 verified. The previous custom NR 310.8.0 was not signature-valid and is not distributed here. The pinned set uses different components.\n\nSONS OF THE FOREST\nNative Unity DLSS and RenoDX 10.8.0 built-in DX11 bridge. The reference log reached 9,600 evaluations. Keep the original SR library and enable DLSS in game.\n\nCOMPATIBILITY NOTES\nFeeder's helper tests reported failures with RenoDX 4.7 on drivers 616.64 and 617.14. Use a modern consumer before considering driver changes. An RTX 50 GPU alone does not establish support. Native DLSS must be enabled for the native path.");
 }
 void Sources(object s,RoutedEventArgs e){
  string txt="Checked   "+Sync.Text+"\n\n"+string.Join("\n\n",new[]{"Feeder","RenoDX","DLSS NR","DLSS SR","ReShade","dgVoodoo"}.Select(id=>{
   var a=catalog.Pick(id,"Stable");var b=catalog.Pick(id,"Preview");return id+"    "+a.Version+(a!=b?"   /   Preview "+b.Version:"")+"\n"+a.Url+"\n"+a.Hash;}))+
   "\n\nFeeder from jlrouzies-fr. RenoDX and signed NVIDIA libraries via RankFTW's RHI release archive. ReShade from reshade.me. Shader includes from crosire/reshade-shaders (slim). DX9 translation from dege-diosg. No release scripts are run. Preview includes prereleases only when published more recently. Pinned set uses the build-time version list. No automatic game modifications.\n\n"+string.Join("\n",catalog.Errors);
  Report("Release sources",txt,null,("Cache",()=>{Directory.CreateDirectory(Disk.Data("cache"));Disk.Open(Disk.Data("cache"));}),("ReShade setup",()=>Disk.Open("https://reshade.me/#download")),("Feeder",()=>Disk.Open("https://github.com/jlrouzies-fr/DLSS5-Feeder/releases")));
 }
 async void Diagnostics(object s,RoutedEventArgs e){
  if(selected is not Game g||info is not Info i)return;
  var p=profile;var sm=sample;
  Say("Reading component versions and signatures…");
  string txt=await Task.Run(()=>{
   var h=i.Host?Path.Combine(g.Dir,"host64"):g.Dir;
   string f=Path.Combine(h,"nvngx_dlssnr.dll");
   return g.Name+"\n"+g.Exe+"\n"+i.Bits+"-bit   "+i.Api+"   "+i.Evidence+"\n"+gpu.Name+"   driver "+gpu.Driver+
   "\n\nCHECKS\n"+(Plan.Guard(g,p,i)??"Route available for review.")+"\n"+string.Join("\n",i.Warnings)+"\nNR signature   "+(!File.Exists(f)?"Missing":Trust.Signed(f,"NVIDIA Corporation")?"Valid NVIDIA signature":"Not verified. Choose Stable to replace.")+
   "\nReShade add-on exports   "+(Plan.Addon(i.Api=="Vulkan"?Plan.VulkanPath(i.Bits):Path.Combine(g.Dir,"dxgi.dll"))?"Present":"Missing")+
   "\nStack controls   "+(Plan.Stack(Path.Combine(h,"renodx-dlss5.addon64"))?"Present":"Missing")+
   "\n\nFILES\n"+string.Join("\n",new[]{g.Dir,h}.Distinct().SelectMany(d=>Directory.GetFiles(d)).Where(x=>Regex.IsMatch(Path.GetFileName(x),@"(?i)\.addon(32|64)$|^(nvngx.*|dxgi|d3d9|d3d11|d3d12|dinput8|winmm|version|OptiScaler)\.dll$")).Select(x=>Path.GetRelativePath(g.Dir,x)+"    "+Disk.VersionOf(x)))+
   "\n\nRUNTIME\n"+sm?.Reason+"\n"+sm?.Evidence+"\n\n"+string.Join("\n",Disk.Tail(Path.Combine(g.Dir,"dlss5-feed.log")).Split('\n').Where(l=>Regex.IsMatch(l,@"(?i)provider|failed|feature ready|frames:")).TakeLast(5))+
   "\n\nLOCAL SNAPSHOT\n"+(Plan.PinPath(g)??"None saved. Use Pin setup to save the current files.")+"\n\nLATEST BACKUP\n"+(Plan.Latest(g)??"No active backup");
  });
  Say("Diagnostics complete.");if(selected!=g||busy)return;Report("Diagnostics",txt,null,("Pin setup",()=>{if(!busy)Dispatcher.BeginInvoke(()=>PinSetup(g,p,i));}),("Backups",()=>{Directory.CreateDirectory(Plan.Vault(g));Disk.Open(Plan.Vault(g));}),("Export report",()=>{var d=new SaveFileDialog{FileName="SlingNR-diagnostics.txt",Filter="Text|*.txt"};if(d.ShowDialog()==true)File.WriteAllText(d.FileName,txt);}));
 }
 async void PinSetup(Game g,Profile p,Info i){
  if(busy||g!=selected)return;
  if(!Report("Save a local snapshot",g.Name+"\n\nSave the current managed components and settings to SlingData. This is a personal restore point, not a sign of successful processing. No saves or game executables are copied. Close the game first.\n\nTo restore it, choose Local snapshot then Fix my game. The latest snapshot is used.","Pin setup"))return;
  Busy(true);committing=true;CancelBtn.Visibility=Visibility.Collapsed;
  try{using var plan=new Plan(g,p,i);Say("Saving and checking files…");var text=g.Name+"  •  "+gpu.Name+"  •  driver "+gpu.Driver;
   await Task.Run(()=>plan.PinCurrent(text));Say("Saved. Choose Local snapshot to recover this setup.");}
  catch(Exception ex){Report("Cannot pin this setup",ex.Message);}finally{committing=false;Busy(false);}
 }
 bool Report(string title,string text,string? approve=null,params (string Label,Action Run)[] extra){
  var technical=title is "Planned changes" or "Diagnostics" or "Release sources" or "Neural rendering evidence" or "Compatibility history";
  var w=new Window{Title=title,Owner=OwnedWindows.Cast<Window>().LastOrDefault(x=>x.IsActive)??this,Width=Math.Min(710,ActualWidth-36),Height=Math.Min(620,ActualHeight-36),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#0D192C"),Foreground=Ink("#EFF4FF"),FontFamily=FontFamily,FontSize=14};
  Dark(w);var root=new DockPanel{Margin=new Thickness(23)};w.Content=root;
  var header=new DockPanel{Margin=new Thickness(0,0,0,14)};DockPanel.SetDock(header,Dock.Top);root.Children.Add(header);
  int face=Regex.IsMatch(title,"(?i)stop|reject|could not")?4:Regex.IsMatch(title,"(?i)repair|restore|undo|recover|what we found")?5:Regex.IsMatch(title,"(?i)attention|review this")?3:title=="Ready to install"?1:0;
  header.Children.Add(new Image{Source=Art.Face(face),Width=66,Height=66,Margin=new Thickness(0,0,15,0)});
  header.Children.Add(new TextBlock{Text=title,FontSize=23,TextWrapping=TextWrapping.Wrap,FontWeight=FontWeights.SemiBold,VerticalAlignment=VerticalAlignment.Center});
  var bar=new WrapPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,15,0,0)};DockPanel.SetDock(bar,Dock.Bottom);root.Children.Add(bar);
  void Btn(string label,Action action,bool accent=false){var b=new Button{Content=label,Margin=new Thickness(6,0,0,0),Style=(Style)FindResource(accent?"action":typeof(Button))};b.Click+=(_,_)=>action();bar.Children.Add(b);}
  foreach(var a in extra)Btn(a.Label,a.Run);
  Btn(approve==null?"Close":"Cancel",()=>w.DialogResult=false);if(approve!=null)Btn(approve,()=>w.DialogResult=true,true);
  root.Children.Add(new TextBox{Text=text,IsReadOnly=true,TextWrapping=TextWrapping.Wrap,Background=Ink("#091221"),Foreground=Ink("#D5E4F9"),BorderThickness=new Thickness(0),Padding=new Thickness(15),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,FontSize=technical?14:15,FontFamily=technical?new FontFamily("Consolas"):FontFamily});
  return w.ShowDialog()==true;
 }
}






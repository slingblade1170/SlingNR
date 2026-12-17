using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
namespace SlingNR;
public partial class MainWindow {
 Tune Tuner(Game g){
  if(!cfg.Tuning.TryGetValue(g.Key,out var t))cfg.Tuning[g.Key]=t=new Tune();
  return t;
 }
 Window PanelWindow(string title,out StackPanel body,out WrapPanel bar,int width=650,int height=530){
  var w=new Window{Title=title,Owner=this,Width=Math.Min(width,ActualWidth-34),Height=Math.Min(height,ActualHeight-28),WindowStartupLocation=WindowStartupLocation.CenterOwner,Background=Ink("#0C1626"),Foreground=Brushes.White,FontFamily=FontFamily,FontSize=14};
  Dark(w);var root=new DockPanel{Margin=new Thickness(22)};w.Content=root;
  bar=new WrapPanel{HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,14,0,0)};DockPanel.SetDock(bar,Dock.Bottom);root.Children.Add(bar);
  body=new StackPanel{Margin=new Thickness(0,0,10,0)};root.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  body.Children.Add(new TextBlock{Text=title,FontSize=24,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,0,0,15)});
  Act(bar,"Close",w.Close);return w;
 }
 Button Act(Panel row,string name,Action a,bool primary=false){
  var b=new Button{Content=name,Style=(Style)FindResource(primary?"action":typeof(Button)),Margin=new Thickness(7,4,0,0)};
  b.Click+=(_,_)=>a();row.Children.Add(b);return b;
 }
 static TextBlock Para(Panel row,string value){
  var t=new TextBlock{Text=value,TextWrapping=TextWrapping.Wrap,Foreground=Ink("#BED0E8"),Margin=new Thickness(0,0,0,12)};row.Children.Add(t);return t;
 }
 ComboBox Dropdown(Panel panel,string name,string[] options,string value){
  var row=new DockPanel();panel.Children.Add(row);row.Children.Add(new TextBlock{Text=name,Width=180,VerticalAlignment=VerticalAlignment.Center});
  var c=new ComboBox{Style=(Style)FindResource(typeof(ComboBox)),ItemsSource=options,SelectedItem=value};
  c.ItemContainerStyle=(Style)FindResource(typeof(ComboBoxItem));row.Children.Add(c);return c;
 }
 void Components(object s,RoutedEventArgs e){
  if(selected is not Game g||info is not Info i)return;
  var w=PanelWindow("Choose component versions",out var body,out var bar,665,565);
  Para(body,"Choose individual versions to upgrade or roll back. Default follows the release channel. Keep installed changes only your choices and missing requirements. Version changes wait for Apply & Play.");
  var edits=new Dictionary<string,ComboBox>();
  foreach(string id in Tune.Versions){
   if(id=="dgVoodoo"&&i.Api!="DX9"||id=="ReShade"&&i.Api=="Vulkan"||!i.Feeder(profile)&&(id=="DLSS SR"||id=="Feeder"))continue;
   var list=catalog.Items.Concat(Catalog.Seed).Where(a=>a.Id==id&&(!a.Preview||profile.Channel=="Preview")&&(id!="ReShade"||!Plan.Re2(g,i)||profile.Channel=="Preview"||a.Version=="6.8.0")).Select(a=>a.Version).Distinct().Prepend("Default").ToArray();
   edits[id]=Dropdown(body,id,list,profile.Versions?.GetValueOrDefault(id)??"Default");
  }
  Para(body,"Older builds may lack multipass controls or built-in motion. Incompatible packages are rejected during staging.");
  Act(bar,"Reset",()=>{foreach(var item in edits.Values)item.SelectedIndex=0;});
  Act(bar,"Use selection",()=>{
   var pins=edits.Where(x=>x.Value.SelectedIndex>0).ToDictionary(x=>x.Key,x=>(string)x.Value.SelectedItem);
   SetProfile(profile with{Channel=profile.Channel=="Local snapshot"?"Keep installed":profile.Channel,Versions=pins});w.Close();
  },true);w.ShowDialog();
 }
 void AutoTune(object s,RoutedEventArgs e){
  if(selected is not Game g)return;var t=Tuner(g);
  var w=PanelWindow("Auto Tune",out var body,out var bar,705,570);
  Para(body,"Play the same scene for at least two minutes per setting. SlingNR compares active intervals at the same output size, RenoDX build and driver. Leave the app open. Choose Test next to try another setting after exiting the game.");
  var fps=Dropdown(body,"Target frame rate",["30","40","45","60","75","90","120","144"],t.Target.ToString());
  var toggle=new CheckBox{Content="Adapt my next launch after a verified play session",IsChecked=t.Adaptive,Foreground=Brushes.White,Margin=new Thickness(0,3,0,15)};body.Children.Add(toggle);
  Para(body,"Adaptive mode stages a recommendation for review after you quit. No changes are made during gameplay.");
  var text=Para(body,"");var next=t.Recommendation(profile,gpu.Driver,true);
  var pick=Act(bar,"Use recommendation",()=>{if(t.Recommendation(profile,gpu.Driver) is Profile chosen)SetProfile(chosen);w.Close();Switch(0);});
  void Show(){
   t.Target=int.Parse((string)fps.SelectedItem);t.Adaptive=toggle.IsChecked==true;cfg.Save();
   var rows=t.Results(gpu.Driver).ToList();var rec=t.Recommendation(profile,gpu.Driver);
   text.Text=(rows.Count==0?"No verified intervals yet.":string.Join("\n",rows.Select(x=>$"{x.N} pass(es)    •    {x.Scale} at 4K    •    {x.Fps:F1} median FPS    •    {x.Count} sample(s)")))+
    "\n\n"+(rec==null?"Two qualifying intervals for a setting are needed.":$"Suggested trial    ·    {rec.Passes} pass(es)    ·    {rec.Resolution} at 4K. Results can vary by scene.")+
    (next==null?"\nAll test settings measured.":$"\nNext test    ·    {next.Passes} pass(es)    ·    {next.Resolution} at 4K");
   pick.IsEnabled=rec!=null;
  }
  fps.SelectionChanged+=(_,_)=>Show();toggle.Click+=(_,_)=>Show();Show();
  if(next!=null)Act(bar,"Test next",()=>{w.Close();SetProfile(next);_=Apply(true,false);},true);
  w.ShowDialog();
 }
 async void Support(object sender,RoutedEventArgs e){
  if(selected is not Game g||info is not Info i||busy)return;
  var d=new SaveFileDialog{Title="Save a private diagnostic summary",FileName="SlingNR-support-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+".zip",Filter="Support ZIP|*.zip"};
  if(d.ShowDialog(this)!=true)return;
  var p=profile;var device=gpu;Busy(true);CancelBtn.Visibility=Visibility.Collapsed;
  try{
   await Task.Run(()=>Doctor.Support(d.FileName,g,p,i,device,Sample.Read(g,i),Doctor.Inspect(g,p,i,device)));
   Report("Support ZIP created","Includes the Steam app ID, component and driver versions, GPU model, rendering settings, diagnostic codes and a summary of runtime counters. No raw log lines, user paths, saves, screenshots or binaries are included. Nothing was sent.\n\n"+d.FileName);
  }catch(Exception ex){Report("Could not save the ZIP",ex.Message+"\nChoose a new file name.");}finally{Busy(false);}
 }
 void Export(object sender,RoutedEventArgs e){
  if(selected is not Game g)return;
  if(profile.Channel=="Local snapshot"){Say("Choose a portable release channel first.");return;}
  var dialog=new SaveFileDialog{FileName="SlingNR-profile.json",Filter="SlingNR profile|*.json"};
  if(dialog.ShowDialog(this)!=true)return;
  var card=new Card(g.SteamId,profile);
  if(!card.Valid(g,catalog)){Say("Review component choices first.");return;}
  Disk.Save(dialog.FileName,card);Say("Profile saved. Only preferences and Steam ID are included.");
 }
 void ReviewCard(Card c){
  var p=c.Settings;
  if(Report("Review shared settings",$"Apply preferences to {selected?.Name}?\n\n{p.Api}   •   {p.Route}\n{p.Channel}   •   {p.Passes} pass(es)   •   {p.Resolution} at 4K\n"+(p.Helper?"Separate 64-bit host\n":"")+string.Join("\n",(p.Versions??new()).Select(x=>x.Key+"   "+x.Value))+"\n\nThese are suggestions. No game files change until you review a local installation plan.","Use preferences")){
   SetProfile(p);Switch(1);Say("Imported preferences. Review the selected game and settings.");
  }
 }
 void Import(object sender,RoutedEventArgs e){
  if(selected is not Game g)return;
  var d=new OpenFileDialog{Title="Choose a SlingNR profile",Filter="SlingNR profile|*.json"};
  if(d.ShowDialog(this)!=true)return;
  try{if(new FileInfo(d.FileName).Length>16384)throw new IOException("Profile too large.");ReviewCard(Card.Parse(File.ReadAllText(d.FileName),g,catalog));}catch(Exception ex){Report("Profile rejected",ex.Message);}
 }
 internal static (Version Version,bool Beta) LatestRelease(string json){
  using var doc=JsonDocument.Parse(json,new JsonDocumentOptions{MaxDepth=32});
  Version? best=null;
  bool beta=false;
  foreach(var release in doc.RootElement.EnumerateArray().Take(30)){
   if(release.ValueKind!=JsonValueKind.Object||
      !release.TryGetProperty("draft",out var draft)||draft.ValueKind!=JsonValueKind.False||
      !release.TryGetProperty("prerelease",out var flag)||flag.ValueKind is not (JsonValueKind.True or JsonValueKind.False)||
      !release.TryGetProperty("tag_name",out var tag)||tag.ValueKind!=JsonValueKind.String)continue;
   var m=Regex.Match(tag.GetString()!,@"\A[vV]?(\d+\.\d+\.\d+)(-[0-9A-Za-z.-]+)?\z");
   if(!m.Success||!Version.TryParse(m.Groups[1].Value,out var v))continue;
   bool preview=flag.GetBoolean()||m.Groups[2].Success;
   if(best==null||v>best||(v==best&&beta&&!preview)){best=v;beta=preview;}
  }
  return (best??throw new IOException("No public release found."),beta);
 }
 void Community(object sender,RoutedEventArgs e){
  if(selected is not Game g)return;
  var w=PanelWindow("Community & updates",out var body,out var bar,730,570);
  Para(body,"Local reference profiles come from test sessions. Shared results are reports from other players. Review their settings before use. No data is uploaded.");
  var cards=new List<Card>{
   new("883710",new Profile("Pinned set",3,"1440p","DX12","Feeder"),"RTX 5080","621.47","10.8.0",28.5,"Use ReShade 6.8.0. Keep the game focused during startup."),
   new("1326470",new Profile("Pinned set",2,"1440p","DX11","Native DLSS"),"RTX 5080","621.47","10.8.0",0,"Turn on the game's DLSS. Use the built-in bridge.")};
  var list=new StackPanel();body.Children.Add(list);
  void ShowCards(IEnumerable<Card> all,string source){
   var rows=all.Where(x=>x.SteamId!=""&&x.Valid(g,catalog)).ToArray();
   if(rows.Length==0)Para(list,source+"    •    No matching Steam profile.");
   foreach(var c in rows.Take(15)){
    var row=new DockPanel{Margin=new Thickness(0,7,0,12)};
    var b=Act(row,"Review",()=>{w.Close();ReviewCard(c);});DockPanel.SetDock(b,Dock.Right);
    Para(row,$"{source}   ·   {c.GPU}   ·   driver {c.Driver}   ·   RenoDX {c.Build}\n{c.Settings.Passes} pass(es) • {c.Settings.Resolution} at 4K"+(c.FPS>0?$" • {c.FPS:F1} FPS":"")+"\n"+c.Issue);
    list.Children.Add(row);
   }
  }
  ShowCards(cards,"Local");
  Para(body,"Optional GitHub repository  ·  owner/project\nUse a repository you trust. Check reads releases (including betas) and compatibility.json on main. No installers or remote code are run.");
  var repo=new TextBox{Text=string.IsNullOrWhiteSpace(cfg.Repository)?"slingblade1170/SlingNR":cfg.Repository,Padding=new Thickness(8),Background=Ink("#17294A"),Foreground=Brushes.White,CaretBrush=Brushes.White};body.Children.Add(repo);
  var label=Para(body,"");var source=new CancellationTokenSource();w.Closed+=(_,_)=>source.Cancel();
  var button=Act(bar,"Check GitHub",()=>{},true);
  button.Click+=async(_,_)=>{
   button.IsEnabled=false;
   try{
    string name=Card.Repo(repo.Text.Trim());cfg.Repository=name;cfg.Save();label.Text="Checking…";
    try{
     var json=await Web.Get("https://api.github.com/repos/"+name+"/releases?per_page=30",source.Token);
     var (v,beta)=LatestRelease(json);
     label.Text=(v>new Version(2,0,1)?"Newer release found  ":"Latest published release  ")+v+(beta?" (pre-release)":"");
     if(!source.IsCancellationRequested)Act(bar,"Releases",()=>Disk.Open("https://github.com/"+name+"/releases"));
    }catch{label.Text="No readable release found.";}
    var data=await Web.Get("https://raw.githubusercontent.com/"+name+"/main/compatibility.json",source.Token);
    if(data.Length>512000)throw new IOException("Catalog too large.");
    using var db=JsonDocument.Parse(data,new JsonDocumentOptions{MaxDepth=8});
    var remote=new List<Card>();
    foreach(var item in db.RootElement.EnumerateArray().Take(500)){try{remote.Add(Card.Parse(item.GetRawText(),g,catalog));}catch{}}
    ShowCards(remote,"Community");label.Text+="  •  Compatibility list checked.";
   }catch(Exception ex){label.Text+="  "+ex.Message;}finally{button.IsEnabled=true;}
  };w.ShowDialog();
 }
}

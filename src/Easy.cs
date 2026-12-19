using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
namespace SlingNR;
static class Art{
 static readonly BitmapImage Sheet=new(new Uri("pack://application:,,,/Reapers.png"));
 static readonly ImageSource[] Faces=Enumerable.Range(0,6).Select(index=>{
  var img=new CroppedBitmap(Sheet,new Int32Rect(new[]{26,530,1033}[index%3],index<3?11:527,472,472));
  var drawing=new GeometryDrawing(new ImageBrush(img),null,new EllipseGeometry(new Rect(0,0,472,472)));
  var face=new DrawingImage(drawing);face.Freeze();return (ImageSource)face;
 }).ToArray();
 public static ImageSource Face(int i)=>Faces[i];
 public static Window Splash(){
  var stack=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
  stack.Children.Add(new Image{Source=Face(0),Width=136,Height=136});
  stack.Children.Add(new TextBlock{Text="SlingNR",FontWeight=FontWeights.Bold,FontSize=33,Foreground=Brushes.White,HorizontalAlignment=HorizontalAlignment.Center});
  stack.Children.Add(new TextBlock{Text="R E A P E R    E D I T I O N",FontSize=12,Foreground=Brushes.LightSkyBlue,HorizontalAlignment=HorizontalAlignment.Center});
  return new Window{Content=stack,Background=new SolidColorBrush(Color.FromRgb(8,17,34)),ShowInTaskbar=false,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,Width=400,Height=300,WindowStartupLocation=WindowStartupLocation.CenterScreen};
 }
}
public partial class MainWindow{
 internal static bool Previewing;
 string mode="Auto Detect";
 string? failure;
 bool repairing;
 int page;
 readonly List<Button> choices=[];
 void Setup(){
  Logo.Source=Art.Face(0);Mood.Source=Art.Face(0);
  for(int k=0;k<Tune.Modes.Length;k++){
   var id=k;var name=Tune.Modes[id];
   var box=new StackPanel{HorizontalAlignment=HorizontalAlignment.Center};
   box.Children.Add(new TextBlock{FontFamily=new FontFamily("Segoe MDL2 Assets"),Text=new[]{"\uE945","\uE945","\uE9D9","\uE734","\uE8B2"}[id],FontSize=23,Foreground=Ink("#82B5FF"),HorizontalAlignment=HorizontalAlignment.Center,Margin=new Thickness(0,0,0,7)});
   if(id==0)((TextBlock)box.Children[0]).Text="\uE713";
   box.Children.Add(new TextBlock{Text=name,FontWeight=FontWeights.SemiBold,FontSize=14,HorizontalAlignment=HorizontalAlignment.Center});
   box.Children.Add(new TextBlock{Text=new[]{"Use my GPU","Higher FPS","Everyday play","More detail","Max detail"}[id],FontSize=12,Foreground=Ink("#A8BDDC"),Margin=new Thickness(0,3,0,0),HorizontalAlignment=HorizontalAlignment.Center});
   var btn=new Button{Content=box,Padding=new Thickness(2,13,2,13),Margin=new Thickness(id==0?0:5,0,id==4?0:5,0)};
   System.Windows.Automation.AutomationProperties.SetName(btn,name);
   btn.Click+=(_,_)=>{
    if(selected==null||busy)return;
    var p=Tune.Preset(name,profile with{Api="Auto",Route="Auto",Helper=false},gpu.Name);
    if(id==0&&Tuner(selected).Adaptive)p=Tuner(selected).Recommendation(p,gpu.Driver)??p;
    SetProfile(p,name);Say("Ready to review. No game files changed.");
   };choices.Add(btn);Choices.Children.Add(btn);
  }
  Switch(0);
 }
 void Tab(object s,RoutedEventArgs e)=>Switch(int.Parse((string)((Button)s).Tag));
 internal void Switch(int index){
  page=index;Page.ScrollToTop();var panels=new FrameworkElement[]{Easy,Advanced,ToolsPanel};
  for(int j=0;j<3;j++){
   var b=(Button)Nav.Children[j];bool on=index==j;
   b.Background=on?Ink("#183460"):Brushes.Transparent;b.Foreground=Ink(on?"#C8E2FF":"#A2B2CA");b.BorderBrush=on?Ink("#345FA0"):Brushes.Transparent;
   panels[j].Visibility=on?Visibility.Visible:Visibility.Collapsed;
  }
  if(!Previewing&&SystemParameters.ClientAreaAnimation)panels[index].BeginAnimation(OpacityProperty,new DoubleAnimation(.38,1,TimeSpan.FromMilliseconds(200)));
  RefreshEasy();
 }
 Brush Fallback(){
  var group=new DrawingGroup();using(var dc=group.Open()){
   dc.DrawRectangle(new LinearGradientBrush(Color.FromRgb(10,25,51),Color.FromRgb(23,66,151),2),null,new Rect(0,0,900,210));
   for(int k=0;k<9;k++)dc.DrawEllipse(null,new Pen(Ink("#3669B7"),1),new Point(732,108),120+k*24,120+k*24);
   dc.DrawImage(Art.Face(0),new Rect(623,-6,229,229));
  }
  group.ClipGeometry=new RectangleGeometry(new Rect(0,0,900,210));return new DrawingBrush(group){Stretch=Stretch.UniformToFill,AlignmentX=AlignmentX.Right};
 }
 void Animate(bool enabled){
  var face=enabled?repairing?5:1:0;Logo.Source=Art.Face(face);
  Logo.RenderTransformOrigin=new Point(.5,.5);var t=new ScaleTransform();Logo.RenderTransform=t;
  if(enabled&&SystemParameters.ClientAreaAnimation){
   var a=new DoubleAnimation(1,1.1,TimeSpan.FromMilliseconds(600)){AutoReverse=true,RepeatBehavior=RepeatBehavior.Forever};
   t.BeginAnimation(ScaleTransform.ScaleXProperty,a);t.BeginAnimation(ScaleTransform.ScaleYProperty,a);
  }RefreshEasy();
 }
 void SetProfile(Profile p,string label="Custom"){
  if(selected==null)return;
  info=Info.Probe(selected,p);profile=p;mode=label;loading=true;
  try{
   Channel.SelectedItem=p.Channel;Passes.SelectedItem=p.Passes.ToString();Resolution.SelectedItem=p.Resolution;Api.SelectedItem=p.Api;Route.SelectedItem=p.Route;
   Helper.IsChecked=p.Helper||info.Bits==32;Helper.IsEnabled=info.Bits==64;
  }finally{loading=false;}Rows();
 }
 void RefreshEasy(){
  if(selected is not Game g||info is not Info i)return;
  for(int k=0;k<choices.Count;k++){
   bool on=Tune.Modes[k]==mode;var btn=choices[k];btn.Background=Ink(on?"#153875":"#111E32");btn.BorderBrush=Ink(on?"#428DFF":"#273953");
  }
  var sm=sample;var paused=Plan.Paused(g);var guard=Plan.Guard(g,profile,i);
  var failed=failure!=null||sm?.State=="Check log";
  var risk=guard!=null||sm?.State is "Startup stalled" or "Last start incomplete"||i.Warnings.Any(w=>Regex.IsMatch(w,"framework|conflict|Duplicate|Multiple graphics|Provider 3|dinput8",RegexOptions.IgnoreCase));
  bool live=sm?.Live==true&&!i.Protected&&!paused;
  var status=paused?"Vanilla mode":i.Protected?"Protected game":live?"Verified working":failed?"Failed":risk?"Attention needed":sm?.Running==true?(sm.Evals==0?"Initializing":"Waiting for new frames"):g.HasMod?"Installed":"Not installed";
  Status.Text=status;Dot.Fill=Ink(live?"#43EBC3":failed?"#FF7485":risk?"#FFAD63":sm?.Running==true?"#FFDC69":g.HasMod&&!paused?"#549AFF":"#C3CDDE");
  Mood.Source=Art.Face(busy?repairing?5:1:failed?4:live?2:risk?3:0);
  var suffix=profile.Passes==1?"pass":"passes";
  var scale=profile.Resolution=="Full"?"Full resolution":profile.Resolution+" neural input at 4K";
  Suggestion.Text=paused?"Your previous files are active":guard!=null?"Review this game before installing":failure!=null?"Changes stopped":live?"Your game is processing frames":profile.Channel=="Local snapshot"?"Use your saved files and settings":$"{(mode=="Auto Detect"?"Recommended":mode)}   ·   {profile.Passes} {suffix}   ·   {scale}";
  Tip.Text=paused?"Use Resume SlingNR in Tools when you’re ready.":failure??guard??(live?"The game is reporting successful neural evaluations.":risk?"Use Fix My Game to review the problem and safe next steps.":g.IsXbox()?"Apply here, then start the game in Xbox and keep SlingNR open.":Plan.Re2(g,i)&&profile.Channel!="Preview"?"RE2 compatibility is on. Stay in the game while shaders build. The first start can take a few minutes.":i.Feeder(profile)?"SlingNR will supply the missing frame data and back up any files it changes.":"Enable DLSS in the game's graphics menu. SlingNR keeps the game's own upscaler.");
  if(page==0)GameDetails.Text=g.Store+"   /   "+(i.Api=="Unknown"?"Check graphics settings":i.Api.Replace("DX","DirectX "))+"   /   "+(i.Feeder(profile)?"Feeder":i.Api=="DX11"?"Native DLSS + bridge":"Native DLSS");
  else GameDetails.Text=$"{g.Store}   /   {g.Short}   /   {(i.Bits==0?"Check architecture":i.Bits+"-bit")}   /   {i.Api}   /   {(i.Feeder(profile)?"Feeder":"Native DLSS")}{(i.Host?" + helper":"")}";
  TelemetryTitle.Text=sm is {Running:false,Evals:>0}&&g.HasMod&&!paused?"Neural rendering   ·   Last session":"Neural rendering";
  if(sm==null||!g.HasMod||paused){
   Signal.Text="";Evals.Text=Fps.Text=Size.Text="—";RateLabel.Text="FRAME RATE";
   Reason.Text=paused?"SlingNR changes are paused.":!g.HasMod?"Install and launch the game to check whether neural rendering is working.":"Waiting for the game to report frame data.";
  }else{
   Signal.Text=(sm.Passes>0?$"{sm.Passes} pass{(sm.Passes==1?"":"es")}   /   RenoDX {sm.Build}":"Feature 18")+(sm.Cost==""?"":"   ·   "+sm.Cost+" ms");
   if(!sm.Running&&sm.State!="Last session")Reason.Text="Launch the game and keep it in focus while the first shaders compile.";
   if(sm.State=="Last session")Reason.Text="These readings are from a previous run. Launch the game to verify your settings.";
   Reason.ToolTip=Reason.Text;
  }
 }
 void Help(object s,RoutedEventArgs e){
  Report("Getting started","1    Pick an offline game that allows mods. Check the game name. Use Store folders for Epic, GOG, Xbox, Ubisoft or EA installs. Add game lets you choose an EXE.\n\n2    Use Auto Detect for a starting point. More detail uses more GPU time. The resolution labels assume 4K output and scale with your screen.\n\n3    Review the install plan. Steam, Epic and GOG offer integrated launch when available. Follow the on-screen prompt for other stores. Wait in the game while it loads. If it has its own DLSS setting, turn it on for Native mode.\n\n4    Leave SlingNR open and play for several minutes. Verified working requires a live game, a successful neural evaluation and a rising frame count. Historical readings stay separate.\n\nHaving trouble?\nFix My Game explains what failed. Use Tools for a support ZIP, a temporary return to the original files or a performance test. Restore Original Game undoes all changes tracked by this copy. Keep SlingData with the app. If the app won't open, run Emergency Restore.exe.\n\nNever use this with anti-cheat, online competitive games or an untrusted profile. Detection cannot identify every protected game.");
 }
}
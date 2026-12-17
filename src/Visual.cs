using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using Microsoft.Win32;
namespace SlingNR;
class Hud:Window{
 [DllImport("user32.dll")]static extern int GetWindowLong(IntPtr w,int n);
 [DllImport("user32.dll")]static extern int SetWindowLong(IntPtr w,int n,int value);
 [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
 [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr w,out uint id);
 readonly TextBlock text=new(){Foreground=Brushes.White,FontFamily=new FontFamily("Consolas"),FontSize=15,LineHeight=23};
 public Hud(){
  WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;ShowActivated=false;ShowInTaskbar=false;Topmost=true;
  AllowsTransparency=true;Background=Brushes.Transparent;IsHitTestVisible=false;Left=24;Top=35;
  SizeToContent=SizeToContent.WidthAndHeight;Content=new Border{Background=new SolidColorBrush(Color.FromArgb(221,8,19,38)),BorderBrush=Brushes.DodgerBlue,BorderThickness=new Thickness(3,0,0,0),CornerRadius=new CornerRadius(5),Padding=new Thickness(15,10,15,10),Child=text};
  SourceInitialized+=(_,_)=>{var h=new WindowInteropHelper(this).Handle;SetWindowLong(h,-20,GetWindowLong(h,-20)|0x20|0x08000000);};
 }
 public void Display(Game g,Sample s,Gpu gpu,bool blocked){
  GetWindowThreadProcessId(GetForegroundWindow(),out var pid);bool focus=false;
  try{using var p=Process.GetProcessById((int)pid);focus=string.Equals(p.MainModule?.FileName,g.Exe,StringComparison.OrdinalIgnoreCase);}catch{}
  if(blocked||!focus||!s.Running){Hide();return;}
  text.Text=$"SlingNR   •   {s.State}\n{(s.Rate==""?"—":s.Rate)} FPS   VRAM {gpu.Vram}\nNR {(s.Cost==""?"—":s.Cost)} ms   {s.Passes} pass(es)\n{s.Resolution}   {s.Evals:N0} evals";
  if(!IsVisible)Show();
 }
}
public partial class MainWindow{
 Hud? overlay;
 void Overlay(object sender,RoutedEventArgs e){
  if(overlay!=null){overlay.Close();overlay=null;OverlayBtn.Content="Show overlay";Say("Overlay off.");return;}
  if(info==null||info.Protected){Say("The overlay is disabled for protected games.");return;}
  overlay=new Hud();OverlayBtn.Content="Turn overlay off";Say("Overlay on for the selected game in borderless or windowed mode. Readings follow the game's log intervals.");
 }
 void Compare(object sender,RoutedEventArgs e){
  var w=new Window{Title="Before & after",Owner=this,Background=Ink("#081323"),Foreground=Brushes.White,Width=Math.Min(1100,ActualWidth-20),Height=Math.Min(740,ActualHeight-20),WindowStartupLocation=WindowStartupLocation.CenterOwner};Dark(w);
  var root=new DockPanel{Margin=new Thickness(20)};w.Content=root;
  var top=new DockPanel{Margin=new Thickness(0,0,0,14)};DockPanel.SetDock(top,Dock.Top);root.Children.Add(top);
  var caption=new TextBlock{Text="Use two shots of the same scene at the same resolution.\nTake the first with NR off, the second with it on.",VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
  var slider=new Slider{Minimum=0,Maximum=100,Value=50,Margin=new Thickness(0,15,0,0),IsEnabled=false};
  DockPanel.SetDock(slider,Dock.Bottom);root.Children.Add(slider);
  var canvas=new Grid{ClipToBounds=true};root.Children.Add(canvas);
  var after=new Image{Stretch=Stretch.Uniform};var before=new Image{Stretch=Stretch.Uniform};canvas.Children.Add(after);canvas.Children.Add(before);
  var line=new Border{Width=2,HorizontalAlignment=HorizontalAlignment.Left,Background=Brushes.White,Visibility=Visibility.Hidden};canvas.Children.Add(line);
  void Draw(){
   if(!slider.IsEnabled||before.Source is not BitmapSource src)return;
   var width=Math.Min(canvas.ActualWidth,canvas.ActualHeight*src.PixelWidth/src.PixelHeight);
   double x=(canvas.ActualWidth-width)/2+width*slider.Value/100;
   before.Clip=new RectangleGeometry(new Rect(0,0,x,canvas.ActualHeight));line.Margin=new Thickness(x,0,0,0);line.Visibility=Visibility.Visible;
  }
  slider.ValueChanged+=(_,_)=>Draw();canvas.SizeChanged+=(_,_)=>Draw();
  void Select(Image dest,Image other){
   var d=new OpenFileDialog{Title=dest==before?"Before • NR off":"After • NR on",Filter="Screenshots|*.png;*.jpg;*.jpeg;*.bmp",InitialDirectory=selected?.Dir??""};
   if(d.ShowDialog(w)!=true)return;
   try{
    using var f=File.OpenRead(d.FileName);var bmp=BitmapFrame.Create(f,BitmapCreateOptions.IgnoreImageCache,BitmapCacheOption.OnLoad);
    if(other.Source is BitmapSource alt&&(alt.PixelWidth!=bmp.PixelWidth||alt.PixelHeight!=bmp.PixelHeight)){caption.Text="Resolution mismatch. Select matching screenshots.";return;}
    dest.Source=bmp;slider.IsEnabled=other.Source!=null;caption.Text=slider.IsEnabled?"Before on the left   •   After on the right\nDrag the slider to compare.":"Choose the other screenshot.";Draw();
   }catch(Exception ex){caption.Text=ex.Message;}
  }
  Act(top,"Before",()=>Select(before,after));Act(top,"After",()=>Select(after,before));caption.Margin=new Thickness(14,0,0,0);top.Children.Add(caption);w.ShowDialog();
 }
}
#if DEBUG
using System.Windows.Media.Imaging;
namespace SlingNR;
static class Preview {
 public static void Attach(MainWindow w){
  w.ShowInTaskbar=false;w.ShowActivated=false;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-9000;w.Top=-9000;
  w.Loaded+=async(_,_)=>{
   try{
    for(int i=0;i<60&&!w.Dashboard.IsEnabled;i++)await Task.Delay(300);
    var re=w.Games.Items.OfType<Game>().FirstOrDefault(g=>g.SteamId=="883710");
    var sons=w.Games.Items.OfType<Game>().FirstOrDefault(g=>g.SteamId=="1326470");
    if(re!=null)w.Games.SelectedItem=re;
    await Task.Delay(900);
    void Save(string name){
     w.UpdateLayout();
     var r=new RenderTargetBitmap((int)w.ContentGrid().ActualWidth,(int)w.ContentGrid().ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
     r.Render((FrameworkElement)w.Content);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(r));
     using var file=File.Create(Path.Combine(AppContext.BaseDirectory,name+".png"));enc.Save(file);
    }
    Save("Screen");
    var b=(System.Windows.Controls.Button)w.Choices.Children[2];
    b.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));
    await Task.Delay(200);Save("Balanced");
    w.Switch(1);await Task.Delay(250);Save("Advanced");w.Switch(2);await Task.Delay(250);Save("Tools");
    if(sons!=null)w.Games.SelectedItem=sons;w.Switch(0);await Task.Delay(1200);Save("Sons");
    var trace=new List<string>();
    foreach(string label in new[]{"Choose versions","Auto Tune  ›","How to use SlingNR","Community & updates","Compare images","Restore Original Game","View evidence  ›","Compatibility history"}){
     var btn=Buttons(w).FirstOrDefault(u=>u.Content?.ToString()==label);
     if(btn==null||!btn.IsEnabled){trace.Add("Skipped "+label);continue;}
     var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(420)};
     tick.Tick+=(_,_)=>{
      tick.Stop();var modal=w.OwnedWindows.Cast<Window>().FirstOrDefault();
      if(modal==null){trace.Add("Missing "+label);return;}
      modal.UpdateLayout();var element=(FrameworkElement)modal.Content;
      var r=new RenderTargetBitmap((int)modal.ActualWidth,(int)modal.ActualHeight,96,96,System.Windows.Media.PixelFormats.Pbgra32);
      r.Render(modal);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(r));
      using var png=File.Create(Path.Combine(AppContext.BaseDirectory,"Dialog"+trace.Count+".png"));enc.Save(png);
      trace.Add("Opened "+modal.Title);modal.Close();
     };
     tick.Start();btn.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Button.ClickEvent));await Task.Delay(100);
    }
    File.WriteAllLines(Path.Combine(AppContext.BaseDirectory,"UiSmoke.txt"),trace);
    w.Width=955;w.Height=660;await Task.Delay(200);Save("Small");
   }catch(Exception ex){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"preview-error.txt"),ex.ToString());}finally{w.Close();}
  };
 }
 static IEnumerable<System.Windows.Controls.Button> Buttons(DependencyObject root){
  if(root is System.Windows.Controls.Button b)yield return b;
  foreach(var x in LogicalTreeHelper.GetChildren(root).OfType<DependencyObject>())
   foreach(var child in Buttons(x))yield return child;
 }
 static FrameworkElement ContentGrid(this MainWindow w)=>(FrameworkElement)w.Content;
}
#endif
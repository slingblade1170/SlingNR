global using System.IO;
global using System.Net.Http;
global using System.Text;
global using System.Text.RegularExpressions;
global using System.Text.Json;
global using System.Diagnostics;
global using System.Windows;
namespace SlingNR;
static class Program {
 [STAThread] public static int Main(string[] args){
  if(args.Length==1&&args[0]=="--self-test")return Tests.Run().GetAwaiter().GetResult();
  using var single=new Mutex(true,@"Local\SlingNR-1",out var first);
  if(!first){MessageBox.Show("Sling's DLSS5 Injector is already open.");return 1;}
  try{
   Directory.CreateDirectory(Disk.Home);Plan.NoLinks(Disk.Home);
   var app=new Application();
   app.DispatcherUnhandledException+=(_,e)=>{if(MainWindow.Previewing){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"preview-error.txt"),e.Exception.ToString());app.Shutdown(1);e.Handled=true;return;}MessageBox.Show(e.Exception.Message,"Sling's DLSS5 Injector");e.Handled=true;};
   MainWindow.Previewing=args.Contains("--preview");
   var window=new MainWindow();app.MainWindow=window;
   if(!MainWindow.Previewing){var splash=Art.Splash();splash.Show();window.ContentRendered+=(_,_)=>splash.Close();}
#if DEBUG
   if(args.Contains("--preview"))Preview.Attach(window);
#endif
   return app.Run(window);
  }catch(Exception e){if(MainWindow.Previewing){File.WriteAllText(Path.Combine(AppContext.BaseDirectory,"preview-error.txt"),e.ToString());return 1;}MessageBox.Show(e.ToString(),"Startup failed");return 1;}
 }
}





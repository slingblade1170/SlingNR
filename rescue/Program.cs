global using System.Net.Http;
global using System.Text;
global using System.Text.RegularExpressions;
global using System.Text.Json;
global using System.Diagnostics;
namespace SlingNR;
static class Rescue{
 static int Main(string[] args){
  var auto=args.Length==1&&args[0]=="--check";
  using var m=new Mutex(true,@"Local\SlingNR-1",out var first);
  try{
   Console.WriteLine("  SlingNR    /    Emergency Restore\n\n  Close SlingNR and your game before restoring.\n");
   if(!first)throw new Exception("Close SlingNR first.");
   var root=Disk.Data("backups");var games=new List<Game>();
   if(Directory.Exists(root))foreach(var folder in Directory.GetDirectories(root)){
    try{
     var path=Directory.GetDirectories(folder).OrderDescending().Select(d=>Path.Combine(d,"journal.json")).FirstOrDefault(f=>File.Exists(f)&&Disk.Read<Journal>(f)?.State is not ("restored" or "rolled back"));
     if(path==null)continue;
     var j=Disk.Read<Journal>(path)??throw new Exception("Unreadable journal.");
     var exe=j.Exe;
     if(string.IsNullOrEmpty(exe)){
      var matches=Directory.GetFiles(j.GamePath,"*.exe").Where(x=>!Regex.IsMatch(x,@"(?i)crash|unins|redist")).ToList();
      if(matches.Count==1)exe=Path.GetFileName(matches[0]);
      else if(!auto){Console.Write("  Older backup at "+j.GamePath+"\n  Type the game's EXE filename or press Enter to skip > ");exe=Console.ReadLine();}
     }
     if(string.IsNullOrEmpty(exe)||Path.GetFileName(exe)!=exe||!exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))throw new Exception("Missing game executable name.");
     var g=new Game(Path.Combine(j.GamePath,exe),exe);
     if(!XboxOblivion.Present(g))throw new Exception("Original executable is missing.");
     Plan.Validate(g,Path.GetDirectoryName(path)!);if(auto)Plan.Preflight(g,true);games.Add(g);
     Console.WriteLine($"  [{games.Count}]  {g.Exe}\n       {Plan.Active(g).Count()} restore point(s)");
    }catch(Exception x){Console.WriteLine("  Skipped "+folder+"  "+x.Message);if(auto)return 2;}
   }
   if(games.Count==0)Console.WriteLine("  No active backups found. Keep this tool beside the original SlingData folder.");
   if(auto||games.Count==0)return 0;
   Console.Write("\n  Choose the game number or press Enter to cancel > ");
   if(!int.TryParse(Console.ReadLine(),out int n)||n<1||n>games.Count)return 0;
   var game=games[n-1];Console.WriteLine("\n  "+game.Exe+"\n  Only SlingNR changes in this folder will be undone. Later settings are archived.");
   Console.Write("  Type RESTORE for the original files, or UNDO for only the last change > ");
   var answer=Console.ReadLine()?.Trim().ToUpperInvariant();if(answer is not ("RESTORE" or "UNDO"))return 0;
   try{Plan.Undo(game,answer=="RESTORE");}
   catch(Plan.ProxyReview review){
    Console.WriteLine(review.Message);
    Console.Write("  Type ARCHIVE to save this ReShade DLL and continue, or Enter to cancel > ");
    if(Console.ReadLine()?.Trim().ToUpperInvariant()!="ARCHIVE")return 0;
    Plan.Undo(game,true,review.Choice);
   }
   Console.WriteLine("  Restored and verified.");return 0;
  }catch(Exception ex){Console.WriteLine("  Restore stopped. "+ex.Message);return 1;}
  finally{if(!auto){Console.WriteLine("\n  Press Enter to close.");Console.ReadLine();}}
 }
}


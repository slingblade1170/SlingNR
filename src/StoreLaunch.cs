using Microsoft.Win32;

namespace SlingNR;

record LaunchPlan(string Label,ProcessStartInfo? Command,string Help=""){
 public bool External=>Command==null;
}

static class StoreLaunch {
 internal static bool Numeric(string? s)=>s!=null&&Regex.IsMatch(s,@"\A[0-9]{1,20}\z");
 internal static bool ValidPart(string? s)=>s!=null&&Regex.IsMatch(s,@"\A[A-Za-z0-9_-][A-Za-z0-9._-]{0,199}\z");
 internal static string? EpicUri(string id){
  var parts=id.Split(':');
  if(parts.Length is not (1 or 3)||!parts.All(ValidPart))return null;
  return "com.epicgames.launcher://apps/"+string.Join("%3A",parts)+"?action=launch&silent=true";
 }
 static bool Registered(string scheme){
  try{using var key=Registry.ClassesRoot.OpenSubKey(scheme+@"\shell\open\command");
   return !string.IsNullOrWhiteSpace(key?.GetValue("") as string);
  }catch(Exception ex)when(Library.BadRecord(ex)){return false;}
 }
 static string? Galaxy(){
  var dirs=new List<string>();
  foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64})try{
   using var machine=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view);
   using var paths=machine.OpenSubKey(@"SOFTWARE\GOG.com\GalaxyClient\paths");
   if(paths?.GetValue("client") is string client)dirs.Add(client);
  }catch(Exception ex)when(Library.BadRecord(ex)){}
  foreach(var path in new[]{Environment.SpecialFolder.ProgramFilesX86,Environment.SpecialFolder.ProgramFiles})
   dirs.Add(Path.Combine(Environment.GetFolderPath(path),"GOG Galaxy"));
  foreach(var folder in dirs)try{
   var path=folder.EndsWith(@"\GalaxyClient.exe",StringComparison.OrdinalIgnoreCase)?Path.GetDirectoryName(folder):folder;
   if(Library.RootOf(path) is string root&&Library.LocalPath(root,"GalaxyClient.exe") is string exe)return exe;
  }catch(Exception ex)when(Library.BadRecord(ex)){}
  return null;
 }
 internal static LaunchPlan Resolve(Game g,bool offline=false)=>Build(g,g.Store!=Library.Epic||Registered("com.epicgames.launcher"),
    g.Store==Library.Gog&&!offline?Galaxy():null);
 internal static LaunchPlan Build(Game g,bool epicReady,string? galaxy){
  static LaunchPlan Client(string label,string help)=>new(label,null,help);
  static LaunchPlan Protocol(string name,string uri)=>new(name,new ProcessStartInfo(uri){UseShellExecute=true});
  if(g.IsXbox())return Client("Xbox","Open the Xbox app and start the game there. Windows manages its executable.");
  if(g.Store==Library.Ubisoft)return Client("Ubisoft Connect","Start the game through Ubisoft Connect.");
  if(g.Store==Library.EA)return Client("EA app","Start the game through the EA app.");
  if(g.Store==Library.Epic){
   if(epicReady&&EpicUri(g.StoreId) is string uri)return Protocol("Epic Games",uri);
   return Client("Epic Games","Open the Epic Games Launcher and start the game there. SlingNR could not confirm a registered launcher and launch ID.");
  }
  if(g.Store=="Steam"&&Numeric(g.SteamId))return Protocol("Steam","steam://rungameid/"+g.SteamId);
  if(g.Store==Library.Gog){
   if(galaxy!=null&&Numeric(g.StoreId)){
    var command=new ProcessStartInfo(galaxy){UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(galaxy)!};
    command.ArgumentList.Add("/command=runGame");
    command.ArgumentList.Add("/gameId="+g.StoreId);
    command.ArgumentList.Add("/path="+g.Base);
    return new("GOG Galaxy",command);
   }
   if(g.NeedsClient)return Client("GOG","This game needs launch options. Use its original shortcut or GOG Galaxy.");
   var target=Library.LocalPath(g.Base,g.StartExe==""?g.Exe:g.StartExe);
   if(target==null)return Client("GOG","Check the installation, then use its GOG shortcut.");
   var work=g.WorkDir==""?Path.GetDirectoryName(target)!:g.WorkDir;
   if(!work.Equals(g.Base,StringComparison.OrdinalIgnoreCase)&&Library.LocalPath(g.Base,work,true)==null)
    return Client("GOG","The working directory changed. Rescan or use the game shortcut.");
   return new("GOG offline",new ProcessStartInfo(target){UseShellExecute=false,WorkingDirectory=work});
  }
  return new("Game",new ProcessStartInfo(g.Exe){UseShellExecute=true,WorkingDirectory=g.Dir});
 }
}

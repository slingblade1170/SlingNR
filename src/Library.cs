using Microsoft.Win32;
using System.Reflection.PortableExecutable;
using System.Security.Cryptography;
using System.Globalization;
namespace SlingNR;

record Game(string Exe,string Name,string Store="Manual",string SteamId="",string Root="",string StoreId="",string StartExe="",string WorkDir="",bool NeedsClient=false) {
 public string Badge=>Store switch{"Steam"=>"S","Epic"=>"E","GOG"=>"G","Xbox PC"=>"X","EA"=>"EA","Ubisoft"=>"U",_=>"+"};
 public string BadgeColor=>Store switch{"Steam"=>"#80CEFF","Epic"=>"#F4F7FF","GOG"=>"#DAA0FF","Xbox PC"=>"#8BE798","EA"=>"#FFAE98","Ubisoft"=>"#78E5E0",_=>"#B1BBD0"};
 public string BadgeFill=>Store switch{"Steam"=>"#103C60","Epic"=>"#344254","GOG"=>"#422559","Xbox PC"=>"#17452F","EA"=>"#552A2A","Ubisoft"=>"#11404D",_=>"#233349"};
 public string Dir=>Path.GetDirectoryName(Exe)!;
 public string Base=>Root.Length>0?Root:Dir;
 public string Key=>Disk.Id(Exe);
 public string Short=>Path.GetFileName(Exe);
 public bool HasMod=>File.Exists(Path.Combine(Dir,"dlss5-feed.addon64"))||File.Exists(Path.Combine(Dir,"dlss5-feed.addon32"))||File.Exists(Path.Combine(Dir,"renodx-dlss5.addon64"));
 public string Initials=>string.Concat(Regex.Matches(Name,@"\b[A-Za-z0-9]").Take(3).Select(m=>m.Value)).ToUpperInvariant();
 public string? Art{
  get{if(!Regex.IsMatch(SteamId,@"^\d+$"))return null;
   var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam","appcache","librarycache",SteamId);
   var cover=Path.Combine(dir,"library_600x900.jpg");
   return File.Exists(cover)&&new FileInfo(cover).Length>200?cover:null;
  }
 }
 public string Sub=>Store+"   /   "+Short;
}
record Profile(string Channel="Keep installed",int Passes=2,string Resolution="1440p",string Api="Auto",string Route="Auto",bool Helper=false, Dictionary<string,string>? Versions=null);
class Settings {
 public List<StoreFolder> Folders {get;set;}=[];
 public HashSet<string> OfflineGog {get;set;}=[];
 public List<Game> Manual {get;set;}=[];
 public Dictionary<string,Profile> Profiles {get;set;}=new();
 public Dictionary<string,string> Overrides {get;set;}=new();
 public string Last {get;set;}="";
 public bool Refresh {get;set;}=true;
 public Dictionary<string,Proof> Good {get;set;}=new();
 public Dictionary<string,Tune> Tuning {get;set;}=new();
 public Dictionary<string,string> Presets {get;set;}=new();
 public string Repository {get;set;}="";
 public void Save()=>Disk.Save(Disk.Data("settings.json"),this);
}
static class Disk {
 public static string Home=Path.Combine(AppContext.BaseDirectory,"SlingData");
 public static string Data(params string[] parts)=>Path.Combine(Home,Path.Combine(parts));
 public static string Id(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s.ToLowerInvariant())))[..20];
 public static string Hash(string path){using var f=File.OpenRead(path);return Convert.ToHexString(SHA256.HashData(f));}
 public static T? Read<T>(string path) {try{return JsonSerializer.Deserialize<T>(File.ReadAllText(path));}catch{return default;}}
 public static void Save<T>(string path,T obj) {
  Directory.CreateDirectory(Path.GetDirectoryName(path)!);
  var tmp=path+".tmp"; File.WriteAllText(tmp,JsonSerializer.Serialize(obj,new JsonSerializerOptions{WriteIndented=true})); File.Move(tmp,path,true);
 }
 public static string Tail(string path,int max=250000){
  try{using var fs=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.ReadWrite|FileShare.Delete);
   fs.Position=Math.Max(0,fs.Length-max); using var r=new StreamReader(fs);return r.ReadToEnd();
  }catch{return "";}
 }
 public static string VersionOf(string path){
  if(!File.Exists(path))return "Missing";
  try{var v=FileVersionInfo.GetVersionInfo(path);return (v.FileVersion??"Present").Replace(", ",".").Replace(',','.').Trim();}catch{return "Unknown";}
 }
 public static bool Running(Game g) {
  if(g.Short!="dlss5-feed-host64.exe"&&File.Exists(Path.Combine(g.Dir,"host64","dlss5-feed-host64.exe"))&&Running(new Game(Path.Combine(g.Dir,"host64","dlss5-feed-host64.exe"),"NGX host")))return true;
  foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(g.Exe))){
   using(p){if(g.IsXbox()||XboxOblivion.Listed(g))return true;try{if(string.Equals(p.MainModule?.FileName,g.Exe,StringComparison.OrdinalIgnoreCase))return true;}catch{return true;}}
  }return false;
 }
 public static void Open(string path)=>Process.Start(new ProcessStartInfo(path){UseShellExecute=true,WorkingDirectory=File.Exists(path)?Path.GetDirectoryName(path)!:""});
}
static partial class Library {
 const string Skip=@"(?i)(^|\\)(?:_CommonRedist|Engine\\Extras|Support|Redist|__Installer|host64|\.egstore|__support|_support|redist|EasyAntiCheat|BattlEye|CrashReport\w*|SlingData|_DLSS5_Backup)(\\|$)|(?:unins\d*|crashhandler\w*|UnityCrashHandler\w*|setup|vc_redist.*|dxsetup|dotnet|.*benchmark|.*installer|.*reporter|.*_server|.*updater|.*tool|.*config|.*anti.?cheat.*|start_protected_game|gamelaunchhelper|GalaxyClient|EpicGamesLauncher|UE[45]Editor|UnrealEditor|CrashReportClient.*|UnityCrashHandler.*|DXSETUP|EADesktop|EAappInstaller|UbisoftConnect|GOG Galaxy|GalaxyCommunication|vc_redist.*)\.exe$";
 static string Val(string s,string key)=>Regex.Match(s,"\""+key+"\"\\s+\"([^\"]+)\"",RegexOptions.IgnoreCase).Groups[1].Value.Replace(@"\\",@"\");
 static IEnumerable<string> Files(string path,string glob,bool recurse=false){
  try{return Directory.GetFiles(path,glob,new EnumerationOptions{RecurseSubdirectories=recurse,MaxRecursionDepth=6,IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System});}catch{return [];}
 }
 static string? Pick(string dir,string title){
  int Score(string e){
   var n=Path.GetFileNameWithoutExtension(e).ToLowerInvariant();
   int s=(int)Math.Min(new FileInfo(e).Length/1000000,80);
   if(n.Contains("shipping"))s+=150;
   if(n.Contains("launcher"))s-=140;
   if(n.Contains("editor")||n.Contains("helper")||n.Contains("dummy"))s-=100;
   if(Directory.Exists(Path.ChangeExtension(e,null)+"_Data"))s+=160;
   if(File.Exists(Path.Combine(Path.GetDirectoryName(e)!,"ReShade.ini")))s+=40;
   if(n==Path.GetFileName(dir).ToLowerInvariant()||title.StartsWith(n,StringComparison.OrdinalIgnoreCase))s+=60;
   if(Path.GetDirectoryName(e)==dir)s+=20;
   return s;
  }
  return Files(dir,"*.exe",true).Where(f=>!Regex.IsMatch(f,Skip)).OrderByDescending(Score).ThenBy(f=>f,StringComparer.OrdinalIgnoreCase).FirstOrDefault();
 }
 public static List<Game> Scan(Settings cfg){
  var games=new List<Game>();
  void Add(string path,string name,string store,string id="",string? hint=null){
   try{
    if(store=="Steam"&&id is "250820" or "228980")return;
    if(store=="Steam"&&Regex.IsMatch(name,@"(?i)^appid_\d+$"))name=Path.GetFileName(path);
    if(!Directory.Exists(path)||name.Length==0||Regex.IsMatch(name,"(?i)^Steam(works|VR| Controller)"))return;
    string? exe=cfg.Overrides.GetValueOrDefault(Disk.Id(path));
    if(!File.Exists(exe))exe=File.Exists(hint)?hint:Pick(path,name);
    if(exe!=null)games.Add(new(Path.GetFullPath(exe),Regex.Replace(name,@"\s+"," "),store,id,path));
   }catch{}
  }
  string? basePath=null;try{basePath=Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;}catch{}var steam=basePath??Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),"Steam");
  var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase){steam.Replace('/','\\')};
  foreach(Match m in Regex.Matches(Disk.Tail(Path.Combine(steam,"steamapps","libraryfolders.vdf")),"\"path\"\\s+\"([^\"]+)\""))roots.Add(m.Groups[1].Value.Replace(@"\\",@"\"));
  foreach(var root in roots)foreach(var f in Files(Path.Combine(root,"steamapps"),"appmanifest_*.acf")){
   var s=Disk.Tail(f);var d=Val(s,"installdir");if(d.Length>0)Add(Path.Combine(root,"steamapps","common",d),Val(s,"name"),"Steam",Val(s,"appid"));
  }
  return Combine(games.Concat(StoreGames(cfg)).Concat(cfg.Manual.Where(XboxOblivion.Present)));
 }
}
record Info(int Bits,string Api,string Evidence,bool Native,bool Protected,bool Host,string[] Warnings){
 public static int Arch(string file){
  using var f=File.OpenRead(file);using var pe=new PEReader(f);return pe.PEHeaders.CoffHeader.Machine switch{Machine.Amd64=>64,Machine.I386=>32,_=>0};
 }
 static string Imports(string file){
  try{
   using var fs=File.OpenRead(file);using var pe=new PEReader(fs);
   var h=pe.PEHeaders.PEHeader!;var d=h.ImportTableDirectory;if(d.RelativeVirtualAddress==0)return "";
   var r=pe.GetSectionData(d.RelativeVirtualAddress).GetReader();var list=new List<string>();
   for(int i=0;i<1024&&r.RemainingBytes>=20;i++){
    r.Offset+=12;var addr=r.ReadInt32();r.Offset+=4;if(addr==0)break;
    var b=pe.GetSectionData(addr).GetReader();list.Add(b.ReadUTF8(Math.Min(128,b.RemainingBytes)).Split('\0')[0]);
   }return string.Join(" ",list).ToLowerInvariant();
  }catch{return "";}
 }
 public static bool ProtectedTarget(Game g){
  if(Regex.IsMatch(g.Name+" "+g.Short,@"(?i)Call of Duty|Fallout 76|Halo: The Master Chief|Fortnite|Valorant|Apex Legends|Rainbow Six Siege|Destiny 2|Counter.Strike (2|Global)|^cs2\.exe|Warzone|PUBG|Overwatch|Marvel Rivals|THE FINALS|GTA Online|Helldivers 2|Dead by Daylight")||g.SteamId is "730" or "1172470" or "1245620" or "359550" or "1085660" or "1938090" or "578080")return true;
  foreach(var d in new[]{g.Dir,g.Base}.Distinct()){
   if(!Directory.Exists(d))return true;
   var opts=new EnumerationOptions{RecurseSubdirectories=true,MaxRecursionDepth=5,AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=true};
   if(Directory.EnumerateFileSystemEntries(d,"*",opts).Any(x=>Regex.IsMatch(Path.GetFileName(x),@"(?i)easy[ _-]?anti[ _-]?cheat|battleye|start_protected_game|^BEService|^BEClient|^EACLauncher|_EAC\.|^ACE-Guard|GameGuard|^vgk\.|^vgc\.|^XIGNCODE|^equ8|^FACEIT|^VAC\.dll|^ricochet|^eaanticheat|^EAAntiCheat|^EACLauncher|^BEService|^BattlEye|^EasyAntiCheat|^AntiCheatExpert|^ACE_BASE|^JavelinAnticheat|^denuvo[-_ ]anti.?cheat")))return true;
  }return false;
 }
 public static Info Probe(Game g,Profile p){
  string F(string n)=>Path.Combine(g.Dir,n);
  bool xbox=g.IsXbox();
  if(xbox&&!XboxOblivion.Listed(g))throw new IOException("The Xbox game folder changed. Select the game folder again.");
  bool oblivion=xbox&&g.Short.Equals(XboxOblivion.Shipping,StringComparison.OrdinalIgnoreCase);
  int bits=oblivion?64:xbox?XboxOblivion.Bitness(g):Arch(g.Exe);
  var warnings=new List<string>();
  var imp=oblivion||bits==0?"":Imports(g.Exe)+" "+Imports(F("UnityPlayer.dll"));
  var log=Disk.Tail(F("ReShade.log"),600000);
  var gameLog=log.Contains(g.Short,StringComparison.OrdinalIgnoreCase)||Disk.Tail(F("dlss5-feed.log")).Contains(g.Short,StringComparison.OrdinalIgnoreCase);
  string api="Unknown",why="No conclusive renderer evidence";
  var conf=Disk.Tail(F(Path.GetFileNameWithoutExtension(g.Exe)+"_config.ini"));
  if(p.Api!="Auto"){api=p.Api;why="Profile override";}
  else if(imp.Contains("d3d9.dll")&&!imp.Contains("d3d11.dll")&&!imp.Contains("d3d12.dll")){api="DX9";why="Executable imports";}
  else if(gameLog&&Regex.Matches(log,@"(?im)NR-VERDICT [^\r\n]*?\bapi=(d3d11|d3d12|vulkan)\b").LastOrDefault() is Match v){
   api=v.Groups[1].Value.ToLowerInvariant() switch{"d3d11"=>"DX11","d3d12"=>"DX12",_=>"Vulkan"};why=v.Value.Contains("d3d11")&&log.Contains("path=bridge")?"DX11 via RenoDX bridge":"RenoDX runtime";
  }
  else if(g.SteamId=="1326470"&&File.Exists(F("UnityPlayer.dll"))){api="DX11";why="Sons of the Forest • Unity default";}
  else if(gameLog&&Regex.IsMatch(log,@"(?i)(api=d3d12|Creating.*Direct3D 12|ID3D12CommandQueue|D3D12CreateDevice\(pAdapter)")){api="DX12";why="ReShade log";}
  else if(gameLog&&Regex.IsMatch(log,@"(?i)(api=vulkan|vkCreateSwapchainKHR\()")){api="Vulkan";why="ReShade log";}
  else if(gameLog&&Regex.IsMatch(log,@"(?i)(api=d3d11|D3D11CreateDevice\(pAdapter|ID3D11DeviceContext)")){api="DX11";why="ReShade log";}
  else if(oblivion){api="DX12";why="Oblivion Xbox profile (DX12, x64). Confirm DLSS in the game.";}
  else if(Regex.IsMatch(conf,@"(?i)(PCDXver|TargetPlatform)=DirectX(11|12)")){api=conf.Contains("PCDXver=DirectX11")?"DX11":conf.Contains("DirectX12")?"DX12":"DX11";why="Game configuration";}
  else {
   var hints=new[]{"d3d12.dll","d3d11.dll","d3d9.dll","vulkan-1.dll"}.Where(s=>imp.Contains(s)).Select(s=>s.StartsWith("v")?"Vulkan":"DX"+s[3..^4]).ToList();
   if(hints.Count>0){api=hints.Count==1?hints[0]:"Unknown";why="Imports suggest "+string.Join(" / ",hints);}
   else if(File.Exists(F("UnityPlayer.dll"))){api="DX11";why="Unity default estimate • confirm API";}
  }
  if(api=="DX9"&&File.Exists(F("d3d9.dll"))&&FileVersionInfo.GetVersionInfo(F("d3d9.dll")).ProductName=="DXVK"&&p.Api=="Auto"){api="Vulkan";why="DX9 via existing DXVK";}
  var all=Directory.GetFiles(g.Dir).Select(t=>Path.GetFileName(t).ToLowerInvariant()).ToArray();
  var native=oblivion||(File.Exists(F("NVUnityPlugin.dll"))||Directory.Exists(Path.ChangeExtension(g.Exe,null)+"_Data")&&File.Exists(Path.Combine(Path.ChangeExtension(g.Exe,null)+"_Data","Plugins","x86_64","NVUnityPlugin.dll")))||imp.Contains("nvngx_dlss")||imp.Contains("sl.interposer")||all.Contains("sl.dlss.dll")||all.Contains("sl.interposer.dll")||File.Exists(F("nvngx_dlssg.dll"))||new[]{@"Engine\Plugins\Runtime\Nvidia\DLSS",@"Engine\Plugins\Marketplace\DLSS",@"Engine\Plugins\Runtime\Nvidia\Streamline"}.Any(n=>Directory.Exists(Path.Combine(g.Base,n)));
  bool prot=ProtectedTarget(g)||Regex.IsMatch(g.Name,@"(?i)Call of Duty|Fallout 76|Halo: The Master Chief|Fortnite|Valorant|Apex Legends|Rainbow Six Siege|Destiny 2")||new[]{g.Dir,g.Base}.Any(d=>Directory.EnumerateFileSystemEntries(d).Any(x=>Regex.IsMatch(Path.GetFileName(x),@"(?i)easyanticheat|battleye|^start_protected_game|^BEService|^EACLauncher|_EAC\.|^ACE-Guard|^GameGuard|^vgk\.")));
  if(xbox&&!oblivion)warnings.Add("Xbox PC. Confirm the renderer and start the game in the Xbox app.");
  if(oblivion)warnings.Add("Xbox profile assumes x64 and native DLSS. Start the game in the Xbox app after applying.");
  if(prot)warnings.Add("Anti-cheat or protected title detected. Changes are disabled.");
  if(api=="Unknown")warnings.Add("Choose the renderer in the game profile before installing.");
  if(native)warnings.Add("Native support is likely. Enable DLSS in game and confirm the route.");
  else if(all.Contains("nvngx_dlss.dll"))warnings.Add("A loose SR library alone does not establish native support.");
  if(Directory.Exists(F("reframework"))||all.Contains("re2_framework_log.txt")||all.Contains("reframework.ini"))warnings.Add("REFramework files found. Check the VR or input mod before installing.");
  if(all.Contains("dinput8.dll"))warnings.Add("dinput8.dll present. Check input or framework mods before testing.");
  if(all.Any(n=>n.StartsWith("optiscaler")||n.Contains("dlss5-bridge")||n.Contains("deep-fried")))warnings.Add("Another neural provider may conflict. Inspect before applying.");
  if(all.Count(n=>n.Contains("renodx")&&n.Contains("dlss")&&n.EndsWith("addon64"))>1)warnings.Add("Duplicate RenoDX add-ons found.");
  if(all.Contains("dxgi.dll")&&all.Contains("d3d11.dll"))warnings.Add("Multiple graphics proxies. Check their owners.");
  var preset=Disk.Tail(F("ReShadePreset.ini"));
  if((preset+Disk.Tail(F("ReShade.ini"))).Contains("DLSS5_MV_PROVIDER=3")&&!Regex.IsMatch(preset,@"(?im)^Techniques=.*Lumenite_Kernel@"))warnings.Add("Provider 3 needs Lumenite before Feed. Repair will correct the motion source.");
  if(File.Exists(F("nvngx_dlssnr.dll.renodx-ours")))warnings.Add("Launcher-managed NR runtime. A stable install uses a signed replacement.");
  return new(bits,api,why,native,prot,bits==32||p.Helper||(p.Route=="Auto"&&all.Contains("dlss5-feed-helper.addon64")),warnings.ToArray());
 }
 public bool Feeder(Profile p)=>p.Route=="Feeder"||(p.Route=="Auto"&&(!Native||Host));
}






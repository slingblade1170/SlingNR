using System.Globalization;
namespace SlingNR;
class Ini {
 readonly List<string> lines;
 public Ini(string path){lines=File.Exists(path)?File.ReadAllLines(path).ToList():[];}
 int Find(string section,string key,out bool exists){
  var i=section==""?0:lines.FindIndex(l=>l.Trim().Equals("["+section+"]",StringComparison.OrdinalIgnoreCase))+1;
  exists=false;if(section!=""&&i==0)return -1;
  for(;i<lines.Count&&!lines[i].TrimStart().StartsWith('[');i++){
   var idx=lines[i].IndexOf('=');
   if(idx>0&&lines[i][..idx].Trim().Equals(key,StringComparison.OrdinalIgnoreCase)){exists=true;break;}
  }return i;
 }
 public string Get(string section,string key){
  int i=Find(section,key,out bool yes);return yes?lines[i].Split('=',2)[1].Trim():"";
 }
 public void Set(string section,string key,string value){
  var i=Find(section,key,out bool exists);
  if(i<0){lines.Add("");lines.Add("["+section+"]");i=lines.Count;}
  if(exists)lines.RemoveAt(i);
  lines.Insert(i,key+"="+value);
 }
 public void Define(string section,int provider){
  var list=Get(section,"PreprocessorDefinitions").Split(',',StringSplitOptions.RemoveEmptyEntries).Where(s=>!s.TrimStart().StartsWith("DLSS5_MV_PROVIDER")).ToList();
  list.Add("DLSS5_MV_PROVIDER="+provider);Set(section,"PreprocessorDefinitions",string.Join(',',list));
 }
 public void Append(string section,string key,string value){
  var list=Get(section,key).Split(',',StringSplitOptions.RemoveEmptyEntries).ToList();if(!list.Contains(value,StringComparer.OrdinalIgnoreCase))list.Add(value);
  Set(section,key,string.Join(',',list));
 }
 public override string ToString()=>string.Join("\r\n",lines).TrimEnd()+"\r\n";
}
record Change(string Rel,string? Before,string? After);
record Journal(string GamePath,List<Change> Changes,string State,string Summary,string Exe="",string[]? Generated=null);
partial class Plan : IDisposable {
 public Game Game;public Profile Profile;public Info Info;
 public string Temp=Disk.Data("work",Guid.NewGuid().ToString("N"));
 public List<Change> Files=[];
 public List<string> Notes=[];
 public string? Operation;
 public string Label=>Operation??(Profile.Channel=="Local snapshot"?"Restore pinned game files":Profile.Channel+"   •   "+Info.Api+"   •   "+(Info.Feeder(Profile)?"Feeder":"Native DLSS")+"   •   "+Profile.Passes+" passes   •   "+Profile.Resolution);
 public static string Vault(Game g)=>Disk.Data("backups",Disk.Id(g.Dir));
 public static string? Latest(Game g)=>Active(g).FirstOrDefault();
 public Plan(Game g,Profile p,Info info){Game=g;Profile=p;Info=info;}
 public void Dispose(){if(Directory.Exists(Temp))Directory.Delete(Temp,true);}
 public string To(string rel)=>Safe(Game.Dir,rel);
 public static string Safe(string root,string rel){
  if(!Regex.IsMatch(rel,@"(?i)^(?:(?:host64/)?(?:ReShade\.ini|dxgi\.dll|renodx-(?:dlss5|neural)\.addon64|nvngx_dlss(?:nr)?\.dll)|host64/dlss5-feed-host64\.exe|ReShadePreset\.ini|d3d9\.dll|dgVoodoo\.conf|dlss5-feed(?:-helper)?\.addon(?:32|64)|reshade-shaders/Shaders/(?:DLSS5_Feed\.fx|ReShade\.fxh|ReShadeUI\.fxh|DrawText\.fxh))$"))throw new Exception("Unmanaged path: "+rel);
  NoLinks(root);string p=root;
  foreach(var part in rel.Split('/')){
   p=Path.Combine(p,part);
   if((Directory.Exists(p)||File.Exists(p))&&File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint))throw new Exception("Linked file or directory: "+p);
  }return p;
 }
 string Stage(string rel)=>Safe(Temp,rel);
 static string? Finger(string path)=>File.Exists(path)?Disk.Hash(path):null;
 void Track(string rel,bool remove=false){
  var old=Finger(To(rel));var next=remove?null:Disk.Hash(Stage(rel));
  if(old!=next)Files.Add(new(rel,old,next));
 }
 void Write(string rel,string str){
  var f=Stage(rel);Directory.CreateDirectory(Path.GetDirectoryName(f)!);File.WriteAllText(f,str);Track(rel);
 }
 void Package(string zip,string entry,string rel,int arch=0){
  var path=Stage(rel);Web.Extract(zip,entry,path);
  if(arch!=0&&SlingNR.Info.Arch(path)!=arch)throw new Exception("Wrong architecture: "+entry);
  if(entry.StartsWith("nvngx_")&&!Trust.Signed(path,"NVIDIA Corporation"))throw new Exception(entry+" is not verified as NVIDIA-signed.");
  if(entry.StartsWith("ReShade")&&entry.EndsWith(".dll")&&!Addon(path))throw new Exception("ReShade add-on support not found.");
  Track(rel);
 }
 public static bool Addon(string f){
  if(!File.Exists(f)||new FileInfo(f).Length>60_000_000)return false;
  var a=File.ReadAllBytes(f);return a.AsSpan().IndexOf("ReShadeRegisterAddon"u8)>=0&&a.AsSpan().IndexOf("ReShadeUnregisterAddon"u8)>=0;
 }
 public static bool Stack(string f){
  if(!File.Exists(f)||new FileInfo(f).Length>100_000_000)return false;
  var a=File.ReadAllBytes(f);return a.AsSpan().IndexOf("NRPasses"u8)>=0&&a.AsSpan().IndexOf("NRResolutionScale"u8)>=0;
 }
 public static string VulkanPath(int bits)=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),"ReShade","ReShade"+bits+".dll");
 public static bool VulkanReady(Game g,int bits){
  var dll=VulkanPath(bits);
  var apps=Disk.Tail(Path.Combine(Path.GetDirectoryName(dll)!,"ReShadeApps.ini"));
  try{using var k=Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\"+(bits==32?@"WOW6432Node\":"")+@"Khronos\Vulkan\ImplicitLayers");
  return Addon(dll)&&apps.Contains(g.Exe,StringComparison.OrdinalIgnoreCase)&&k?.GetValue(Path.ChangeExtension(dll,".json")) is int n&&n==0;}catch{return false;}
 }
 public static bool Re2(Game g,Info info)=>info.Bits==64&&info.Api=="DX12"&&(g.SteamId=="883710"||g.Short.Equals("re2.exe",StringComparison.OrdinalIgnoreCase));
 public static Asset Release(Catalog catalog,string id,Game g,Info info,Profile p){
  if(p.Channel!="Local snapshot"&&p.Versions?.TryGetValue(id,out var choice)==true){
   var a=catalog.Items.Concat(Catalog.Seed).FirstOrDefault(x=>x.Id==id&&x.Version==choice);
   if(a==null)throw new Exception("Selected "+id+" version is unavailable. Reset version choices in Components.");
   if(a.Preview&&p.Channel!="Preview")throw new Exception("Enable Preview before choosing a prerelease.");
   if(id=="ReShade"&&Re2(g,info)&&p.Channel!="Preview"&&choice!="6.8.0")throw new Exception("RE2 requires the compatibility build unless you choose Preview.");
   return a;
  }
  if(id=="ReShade"&&Re2(g,info)&&p.Channel!="Preview"&&p.Channel!="Local snapshot")
   return Catalog.Seed.Single(a=>a.Id=="ReShade"&&a.Version=="6.8.0");
  return catalog.Pick(id,p.Channel);
 }
 public static string? Guard(Game g,Profile p,Info i){
  if(i.Protected)return "Protected game detected. File changes are unavailable.";
  if(g.IsXbox()&&i.Bits==0)return "Xbox game architecture unknown. Start it from Xbox, rescan while it is running, then close it before installing.";
  if(i.Bits!=32&&i.Bits!=64)return "Choose a supported x86 or x64 game executable.";
  if(i.Api=="DX11"&&i.Bits==64&&!i.Host&&g.SteamId=="1326470"&&i.Feeder(p))return "Sons uses its own DLSS with the RenoDX bridge. Choose Native DLSS.";
  if(i.Api is not ("DX9" or "DX11" or "DX12" or "Vulkan"))return "Choose DX9, DX11, DX12 or Vulkan after confirming the renderer.";
  if(p.Channel=="Local snapshot"&&PinPath(g)==null&&GoodPath(g)==null)return "No saved set yet. Choose Diagnostics to pin a setup.";
  if(!i.Feeder(p)&&(i.Host||i.Api=="DX9"))return "Select Feeder for DX9, 32-bit and helper profiles.";
  if(i.Host&&i.Bits==64&&i.Api=="Vulkan")return "Use the inline Vulkan profile for 64-bit games.";
  if(i.Api=="Vulkan"&&!VulkanReady(g,i.Bits))return "Install the official full add-on ReShade Vulkan layer for this game first, then scan again.";
  return null;
 }
 public async Task Prepare(Catalog catalog,Action<string> status,CancellationToken ct){
  var problem=Guard(Game,Profile,Info);if(problem!=null)throw new Exception(problem);
  if(Disk.Running(Game))throw new Exception("Close "+Game.Short+" before preparing file changes.");
  if(Latest(Game) is string last&&Disk.Read<Journal>(Path.Combine(last,"journal.json"))?.State=="pending")throw new Exception("Interrupted change detected. Restore first.");
  if(Paused(Game))throw new Exception("Resume the paused installation first.");
  if(Conflict(Game,Info,Profile) is string why)throw new Exception(why);
  if(Profile.Channel=="Local snapshot"){LoadPin();return;}
  bool keep=Profile.Channel=="Keep installed",feed=Info.Feeder(Profile),host=Info.Host;
  var h=host?"host64/":"";
  var addon=h+"renodx-dlss5.addon64";var legacy=h+"renodx-neural.addon64";
  var feeder=Info.Bits==32?"dlss5-feed.addon32":host?"dlss5-feed-helper.addon64":"dlss5-feed.addon64";
  var hook=h+"ReShade.ini";
  var ini=new Ini(To("ReShade.ini"));var nr=host?new Ini(To(hook)):ini;
  var files=Directory.GetFiles(Game.Dir).Concat(Directory.Exists(Path.Combine(Game.Dir,"host64"))?Directory.GetFiles(Path.Combine(Game.Dir,"host64")):[]).Select(x=>Path.GetFileName(x).ToLowerInvariant()).ToList();
  if(files.Any(n=>Regex.IsMatch(n,@"(?i)^optiscaler\.dll$|dlss5-bridge\.addon|deep.fried.*\.addon|^alexs-toolkit.*addon|^renodx-dlss5.+\.addon64$|^renodx-dlss\.addon64$")))throw new Exception("Conflicting neural tools detected. Restore the previous installer first to avoid double processing.");
  if(Info.Api!="Vulkan"&&new[]{"d3d11.dll","d3d12.dll","d3d10.dll","version.dll","winmm.dll"}.Any(f=>File.Exists(Path.Combine(Game.Dir,f))&&Addon(Path.Combine(Game.Dir,f))))throw new Exception("Existing ReShade proxy uses a different DLL. Restore it before switching to dxgi.dll.");
  if(Info.Warnings.Any(w=>w.StartsWith("Multiple graphics")))throw new Exception("Resolve the extra graphics proxy before applying changes.");
  if(host&&new[]{"renodx-dlss5.addon64","renodx-neural.addon64"}.Any(f=>File.Exists(To(f))))throw new Exception("An inline neural add-on is already installed. Restore it before switching to helper mode.");
  if(new[]{ini,nr}.Any(iniFile=>Regex.IsMatch(iniFile.Get("ADDON","DisabledAddons"),"(?i)renodx|dlss.?5|dlss5-feed")))throw new Exception("The required add-on is disabled. Re-enable it in the ReShade Add-ons tab first.");
  if(ini.Get("ADDON","AddonPath") is string ap&&ap!=""&&ap!="."&&ap!=@".\")throw new Exception("Custom add-on directory detected. Restore a standard ReShade profile first.");
  if(!feed&&File.Exists(To("dlss5-feed.addon64")))throw new Exception("Feeder is already installed. Restore before switching to native DLSS.");
  if(feed&&Info.Native)Notes.Add("Native DLSS hints found. Do not run two consumers together. Disable the game's own DLSS when using Feeder.");
  if(!feed)Notes.Add("Turn on DLSS in the game. Native mode preserves the game's own SR and ray reconstruction DLLs.");
  foreach(var n in new[]{"dlss5-feed.addon64","dlss5-feed-helper.addon64","dlss5-feed.addon32"})if(n!=feeder&&File.Exists(To(n)))throw new Exception("Mismatched feeder: "+n+". Restore before switching routes.");
  var downloaded=new Dictionary<string,string>();
  async Task<string> Fetch(string id){
   ct.ThrowIfCancellationRequested();
   if(!downloaded.ContainsKey(id)){
    var a=Release(catalog,id,Game,Info,Profile);
    downloaded[id]=await Web.Download(a,status,ct);Notes.Add(id+"  "+a.Version+(a.Preview?"  (preview)":""));
   }return downloaded[id];
  }
  var re2=Re2(Game,Info)&&Profile.Channel!="Preview";
  if(re2){
   ini.Append("ADDON","DisabledAddons","Effect Runtime Sync");
   Notes.Add("RE2 DX12 compatibility: ReShade 6.8.0 with Effect Runtime Sync disabled. Keep RE2 focused while shaders compile. First start may take 90 seconds or more.");
  }
  foreach(string dll in new[]{"dxgi.dll","host64/dxgi.dll"}.Where(n=>n=="dxgi.dll"?Info.Api!="Vulkan":host)){
   var path=To(dll);int bits=dll.StartsWith("host")?64:Info.Bits;
   if(File.Exists(path)&&!Addon(path)&&!(FileVersionInfo.GetVersionInfo(path).ProductName??"").Contains("ReShade"))throw new Exception("Unknown proxy at "+dll+". No overwrite.");
   if(!keep||Chosen("ReShade")||(re2&&!Disk.VersionOf(path).StartsWith("6.8.0."))||!Addon(path)||SlingNR.Info.Arch(path)!=bits||(Version.TryParse(Disk.VersionOf(path),out var rs)&&rs<new Version(6,8)))Package(await Fetch("ReShade"),"ReShade"+bits+".dll",dll,bits);
  }
  if(Info.Api=="DX9"){
   var d=To("d3d9.dll");
   if(File.Exists(d)){
    var v=FileVersionInfo.GetVersionInfo(d);
    if(!Regex.IsMatch(v.CompanyName+" "+v.ProductName+" "+v.LegalCopyright,"(?i)dgVoodoo|Dege"))throw new Exception("Existing d3d9.dll has an unknown owner. Restore it first.");
   }
   if(!keep||Chosen("dgVoodoo")||!File.Exists(d)){
    var z=await Fetch("dgVoodoo");Package(z,"MS/x"+(Info.Bits==32?"86":"64")+"/D3D9.dll","d3d9.dll",Info.Bits);
    if(!File.Exists(To("dgVoodoo.conf"))){Web.Extract(z,"dgVoodoo.conf",Stage("dgVoodoo.conf"));Write("dgVoodoo.conf",Regex.Replace(File.ReadAllText(Stage("dgVoodoo.conf")),@"(?im)^(\s*dgVoodooWatermark\s*=\s*)true","$1false"));}
   }
  }
  if(!keep||Chosen("RenoDX")||!Stack(To(addon))){
   Package(await Fetch("RenoDX"),"renodx-dlss5.addon64",addon,64);
   if(!Stack(Stage(addon)))throw new Exception("RenoDX release does not expose stack controls.");
  }
  if(File.Exists(To(legacy)))Track(legacy,true);
  foreach(var id in feed?new[]{"DLSS NR","DLSS SR"}:new[]{"DLSS NR"}){
   var n=id=="DLSS NR"?"nvngx_dlssnr.dll":"nvngx_dlss.dll";
   if(keep&&!Chosen(id)&&File.Exists(To(h+n))){
    if(!Trust.Signed(To(h+n),"NVIDIA Corporation"))throw new Exception(n+" has no valid NVIDIA signature. Choose Stable for signed files.");
   }else Package(await Fetch(id),n,h+n,64);
  }
  if(feed){
   const string shader="reshade-shaders/Shaders/DLSS5_Feed.fx";
   bool old=!File.Exists(To(shader))||!File.Exists(To(feeder))||(host&&!File.Exists(To("host64/dlss5-feed-host64.exe")));
   var lumen=File.Exists(Path.Combine(Game.Dir,"reshade-shaders","Shaders","lumenite_Kernel.fx"));
   bool Builtin(string f)=>File.Exists(f)&&Regex.IsMatch(File.ReadAllText(f),@"DLSS5_MV_PROVIDER\s*==\s*5");
   bool upgrade=!keep||Chosen("Feeder")||old||(!Builtin(To(shader))&&!lumen);
   if(upgrade){
    var z=await Fetch("Feeder");Package(z,feeder,feeder,Info.Bits);Package(z,shader,shader);
    if(host)Package(z,"host64/dlss5-feed-host64.exe","host64/dlss5-feed-host64.exe",64);
   }
   foreach(var hdr in new[]{"ReShade.fxh","ReShadeUI.fxh","DrawText.fxh"}){
    var dest="reshade-shaders/Shaders/"+hdr;
    if(!File.Exists(To(dest))){var source=await Fetch(hdr);Directory.CreateDirectory(Path.GetDirectoryName(Stage(dest))!);File.Copy(source,Stage(dest));Track(dest);}
   }
   var provider=Builtin(upgrade?Stage(shader):To(shader))?5:3;
   if(provider==3&&!lumen)throw new Exception("No built-in motion estimator or Lumenite kernel found.");
   var presetPath=ini.Get("GENERAL","PresetPath");
   if(presetPath!=""&&!Path.GetFullPath(presetPath,Game.Dir).Equals(To("ReShadePreset.ini"),StringComparison.OrdinalIgnoreCase))throw new Exception("Custom ReShade preset detected. Switch to ReShadePreset.ini to keep your custom preset intact.");
   var preset=new Ini(To("ReShadePreset.ini"));
   ini.Set("GENERAL","PresetPath",@".\ReShadePreset.ini");
   ini.Append("GENERAL","EffectSearchPaths",@".\reshade-shaders\Shaders\**");
   ini.Append("GENERAL","TextureSearchPaths",@".\reshade-shaders\Textures\**");
   ini.Define("GENERAL",provider);preset.Define("DLSS5_Feed.fx",provider);
   foreach(string key in new[]{"Techniques","TechniqueSorting"}){
    var list=preset.Get("",key).Split(',',StringSplitOptions.RemoveEmptyEntries).Where(t=>!Regex.IsMatch(t,@"(?i)^(DLSS5_Feed(_Debug)?|Lumenite_Kernel)(@|$)")).ToList();
    list.Insert(0,"DLSS5_Feed@DLSS5_Feed.fx");if(provider==3)list.Insert(0,"Lumenite_Kernel@lumenite_Kernel.fx");preset.Set("",key,string.Join(',',list));
   }
   Notes.Add(provider==5?"Motion vectors  •  built-in (5)":"Motion vectors  •  Lumenite Kernel (3)");
   Write("ReShadePreset.ini",preset.ToString());
  }
  if(host){
   if(nr.Get("GENERAL","EffectSearchPaths")=="")nr.Set("GENERAL","EffectSearchPaths",@".\");
   Write("ReShade.ini",ini.ToString());
  }
  var preload=nr.Get("ADDON","LoadFromDllMain");
  if(preload!=""&&!Regex.IsMatch(preload,@"(?i)^renodx-(dlss5|neural)\.addon64$"))throw new Exception("Another early-load add-on is configured. Resolve that conflict first.");
  nr.Set("ADDON","LoadFromDllMain","renodx-dlss5.addon64");
  foreach(var k in new[]{"DirectNeuralRendering","DirectNeuralRenderingEnabled"})nr.Set("RENODX-DLSS",k,"1");
  const string sec="RenoDX.DLSS5";
  if(Disk.VersionOf(File.Exists(Stage(addon))?Stage(addon):To(addon)).Contains("2026.1020.1459")){
   nr.Set(sec,"ConfigVersion","10");nr.Set(sec,"ConfigRevision","1");
  }
  nr.Set(sec,"EnableHooks","2");nr.Set(sec,"NeuralUplift","1");nr.Set(sec,"NRPasses",Math.Clamp(Profile.Passes,1,4).ToString());
  nr.Set(sec,"NRResolutionScale",Profile.Resolution switch{"1080p"=>"0.5","1440p"=>"0.666667","1620p"=>"0.75",_=>"1"});
  if(feed)nr.Set(sec,"NREnableUpscaling","0");
  if(nr.Get(sec,"NRStyle")=="2")nr.Set(sec,"NRStyle","0");
  Write(hook,nr.ToString());ct.ThrowIfCancellationRequested();
 }
 static void Replace(string? source,string target){
  if(source==null){File.Delete(target);return;}
  Directory.CreateDirectory(Path.GetDirectoryName(target)!);
  var tmp=target+"."+Guid.NewGuid().ToString("N")+".tmp";
  try{File.Copy(source,tmp);File.Move(tmp,target,true);}finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public string Commit(){
  if(Info.Protected||Info.ProtectedTarget(Game)||Disk.Running(Game))throw new Exception("Game protected or running.");
  if(Files.Count==0)return "No changes needed.";
  if(Game.IsXbox())XboxOblivion.CheckDestination(Game);
  var vault=Path.Combine(Vault(Game),DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff"));
  Directory.CreateDirectory(vault);
  var journal=Path.Combine(vault,"journal.json");
  foreach(var item in Files){
   var dest=To(item.Rel);if(Finger(dest)!=item.Before||Finger(Stage(item.Rel))!=item.After)throw new Exception("Plan changed, rescan: "+item.Rel);
   if(item.Before!=null){
    var bak=Safe(vault,item.Rel)+".bak";Directory.CreateDirectory(Path.GetDirectoryName(bak)!);File.Copy(dest,bak);
    if(Disk.Hash(bak)!=item.Before)throw new Exception("Backup verification failed.");
   }
  }
  var j=new Journal(Game.Dir,Files,"pending",Label,Game.Short,TrackOutputs());
  Disk.Save(journal,j);
  try{
   foreach(var item in Files){
    if(Finger(To(item.Rel))!=item.Before)throw new Exception("A file changed during installation. Close other mod managers first.");
    Replace(item.After==null?null:Stage(item.Rel),To(item.Rel));
    if(Finger(To(item.Rel))!=item.After)throw new Exception("Write verification failed for "+item.Rel);
   }
   Disk.Save(journal,j with{State="active"});return $"Installed {Files.Count} changes. Backup verified.";
  }catch{Restore(Game,vault,true);throw;}
 }
 public static void Restore(Game g,string vault,bool automatic=false,ProxyChoice? consent=null){
  if(Disk.Running(g))throw new Exception("Close the game first.");
  var path=Path.Combine(vault,"journal.json");var j=Validate(g,vault);
  if(!g.Dir.Equals(j.GamePath,StringComparison.OrdinalIgnoreCase)||!(j.State is "pending" or "active"))throw new Exception("Backup does not match.");
  var observed=new Dictionary<string,string?>();
  foreach(var item in j.Changes){
   if(item.Before!=null&&Finger(Safe(vault,item.Rel)+".bak")!=item.Before)throw new Exception("Damaged backup: "+item.Rel);
   var dest=Safe(g.Dir,item.Rel);
   var current=Finger(dest);observed[item.Rel]=current;
   if(current!=null&&current!=item.After&&current!=item.Before){
    if(Binary(item.Rel)&&(consent==null||consent!=EligibleProxy(g,j,vault,item,current)))throw new Exception("Another app replaced "+item.Rel+". The new file was preserved. Check its owner before restoring.");
    var copy=Safe(Path.Combine(vault,"later-"+DateTime.UtcNow.Ticks),item.Rel)+".bak";
    Directory.CreateDirectory(Path.GetDirectoryName(copy)!);File.Copy(dest,copy);if(Disk.Hash(copy)!=current)throw new Exception("Could not preserve later changes.");
   }
  }
  foreach(var item in j.Changes.AsEnumerable().Reverse()){
   var dest=Safe(g.Dir,item.Rel);var now=Finger(dest);if(now==item.Before)continue;
   if(now!=observed[item.Rel])throw new IOException(item.Rel+" changed during restore. Please check the file and retry.");
   Replace(item.Before==null?null:Safe(vault,item.Rel)+".bak",dest);
   if(Finger(dest)!=item.Before)throw new Exception("Could not restore "+item.Rel);
  }
  if(!automatic)ArchiveOutputs(g,vault,j);
  Disk.Save(path,j with{State=automatic?"rolled back":"restored"});
 }
}







namespace SlingNR;
partial class Plan{
 internal const string PauseLabel="Vanilla mode • paused";
 bool Chosen(string id)=>Profile.Versions?.ContainsKey(id)==true;
 internal static bool Binary(string rel)=>Regex.IsMatch(rel,@"(?i)\.(dll|addon64|addon32|exe)$");
 internal static void NoLinks(string path){
  for(var d=new DirectoryInfo(path);d!=null;d=d.Parent)
   if(d.Exists&&d.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("Linked folders aren't supported. Choose the physical game and launcher folders.");
 }
 public static string? GoodPath(Game g){
  var p=Disk.Data("verified",g.Key);
  return Directory.Exists(p)?Directory.GetDirectories(p).Where(x=>File.Exists(Path.Combine(x,"set.json"))).OrderDescending().FirstOrDefault():null;
 }
 public static string? Conflict(Game g,Info i,Profile p){
  bool Exists(string n)=>File.Exists(Path.Combine(g.Dir,n));
  if(Exists("dinput8.dll")&&(Directory.Exists(Path.Combine(g.Dir,"reframework"))||Exists("re2_framework_log.txt")||Exists("reframework.ini")||Disk.VersionOf(Path.Combine(g.Dir,"dinput8.dll")).Contains("REFramework")))return "REFramework is installed. Disable its VR hook in your mod manager before testing. SlingNR will leave its files alone.";
  if(Directory.EnumerateFiles(g.Dir).Select(Path.GetFileName).Any(n=>Regex.IsMatch(n!,@"(?i)^(?:optiscaler\.(?:dll|ini)|dlss5-bridge.*addon|deep.fried.*addon|alexs-toolkit.*addon|renodx-dlss5.+\.addon64|renodx-dlss\.addon64)")))return "A second neural mod is installed. Remove it with its own installer first. The current RenoDX bridge is built in.";
  if(i.Warnings.Any(w=>w.StartsWith("Multiple graphics")||w.StartsWith("Duplicate RenoDX")))return "Multiple graphics hooks detected. Use the original mod manager to disable the extra hook.";
  if(i.Api!="Vulkan"&&Exists("dxgi.dll")&&!Addon(Path.Combine(g.Dir,"dxgi.dll"))&&!(FileVersionInfo.GetVersionInfo(Path.Combine(g.Dir,"dxgi.dll")).ProductName??"").Contains("ReShade"))return "An unknown mod owns dxgi.dll. It will not be replaced.";
  if(i.Api!="Vulkan"&&new[]{"d3d11.dll","d3d12.dll","d3d10.dll","version.dll","winmm.dll"}.Any(n=>Exists(n)&&Addon(Path.Combine(g.Dir,n))))return "Another ReShade hook is active. Remove that installation before changing hooks.";
  if(!i.Feeder(p)&&Exists("dlss5-feed.addon64"))return "Feeder is installed. Restore before switching to native DLSS.";
  if(i.Feeder(p)&&i.Native&&!i.Host&&Exists("nvngx_dlss.dll"))return "The game has its own DLSS runtime. Choose Native DLSS to preserve it.";
  return null;
 }
 public static IEnumerable<string> Active(Game g){
  if(!Directory.Exists(Vault(g)))yield break;
  foreach(var dir in Directory.EnumerateDirectories(Vault(g)).OrderByDescending(x=>x,StringComparer.Ordinal)){
   var path=Path.Combine(dir,"journal.json");
   if(!File.Exists(path))continue;
   var j=Disk.Read<Journal>(path)??throw new IOException("A backup record is unreadable. Keep SlingData intact and use Emergency Restore to inspect.");
   if(j.State is "active" or "pending")yield return dir;
  }
 }
 public static bool Paused(Game g)=>Latest(g) is string dir && Disk.Read<Journal>(Path.Combine(dir,"journal.json")) is {State:"active",Summary:PauseLabel};
 public static Journal Validate(Game g,string dir){
  NoLinks(dir);NoLinks(g.Dir);
  if(!string.Equals(Path.GetFullPath(Vault(g)),Path.GetDirectoryName(Path.GetFullPath(dir)),StringComparison.OrdinalIgnoreCase))throw new IOException("Backup is outside the selected game vault.");
  var j=Disk.Read<Journal>(Path.Combine(dir,"journal.json"))??throw new IOException("Unreadable journal.");
  if(!g.Dir.Equals(j.GamePath,StringComparison.OrdinalIgnoreCase)||j.State is not ("active" or "pending")||j.Changes is not {Count:>0 and <64}||j.Changes.Select(x=>x.Rel).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=j.Changes.Count)throw new IOException("Invalid journal or game path.");
  if(!string.IsNullOrEmpty(j.Exe)&&!string.Equals(j.Exe,g.Short,StringComparison.OrdinalIgnoreCase))throw new IOException("Choose "+j.Exe+" to restore this backup.");
  foreach(var c in j.Changes){
   Safe(g.Dir,c.Rel);var b=Safe(dir,c.Rel)+".bak";
   if(c.Before!=null&&(!File.Exists(b)||File.GetAttributes(b).HasFlag(FileAttributes.ReparsePoint)||Disk.Hash(b)!=c.Before))throw new IOException("Missing or damaged backup for "+c.Rel+". No further changes.");
   if(c.After!=null&&!Regex.IsMatch(c.After,@"\A[0-9A-F]{64}\z"))throw new IOException("Invalid journal fingerprint.");
  }return j;
 }
 public sealed record ProxyChoice(string Vault,string Hash,string Found,string Expected){
  public string Prompt=>"This copy's restore record lists ReShade "+Expected+". The game has a verified ReShade "+Found+" build. This can happen when you switch launcher folders.\n\nThe original game had no dxgi.dll in this record. SlingNR can archive the current DLL and remove it with the other tracked files. Cancel if you installed ReShade for another mod.\n\nBackup folder\n"+Vault;
 }
 public sealed class ProxyReview(ProxyChoice choice):IOException(choice.Prompt){public ProxyChoice Choice=>choice;}
 static string? KnownShade(string? hash)=>hash switch{
  "0CEE63F9C9F13F3AC909C5B4903F4DBB4B719A7AB3B4F13B0DEAF83C814B94F7"=>"6.8.0",
  "3077D9683D2A567DC86C2D936D817B6E9CB7BDD31F060EB8223F6ABD6ADDC75B"=>"6.9.0",
  _=>null
 };
 static ProxyChoice? EligibleProxy(Game g,Journal j,string dir,Change item,string current){
  if(item.Rel!="dxgi.dll"||item.Before!=null||j.State!="active"||KnownShade(current) is not string found||KnownShade(item.After) is not string expected||found==expected)return null;
  foreach(string n in new[]{"renodx-dlss5.addon64","nvngx_dlssnr.dll"}){
   var c=j.Changes.SingleOrDefault(t=>t.Rel==n);if(c?.After==null||c.Before!=null||Finger(Safe(g.Dir,n))!=c.After)return null;
  }
  return new ProxyChoice(dir,current,found,expected);
 }
 static readonly string[] Outputs=["ReShade.log","dlss5-feed.log","dlss5-feed.cfg","RenoDX-DLSS5-crash.log"];
 string[] TrackOutputs(){
  bool Introduced(string rel)=>Files.Any(c=>c.Rel==rel&&c.Before==null&&c.After!=null);
  if(Operation!=null||!Introduced("dxgi.dll")||!Introduced("renodx-dlss5.addon64"))return [];
  return Outputs.Where(n=>(!n.StartsWith("dlss5-")||Introduced("dlss5-feed.addon64"))&&!Path.Exists(Path.Combine(Game.Dir,n))).ToArray();
 }
 static void ArchiveOutputs(Game g,string vault,Journal j){
  if(j.Generated==null||j.State!="active"||File.Exists(Safe(g.Dir,"dxgi.dll"))||File.Exists(Safe(g.Dir,"renodx-dlss5.addon64")))return;
  foreach(string name in Outputs.Intersect(j.Generated,StringComparer.Ordinal)){
   var file=Path.Combine(g.Dir,name);
   if(!File.Exists(file)||File.GetAttributes(file).HasFlag(FileAttributes.ReparsePoint))continue;
   if(Disk.Running(g))throw new IOException("Close the game to finish archiving its mod logs.");
   var dst=Path.Combine(vault,"generated-"+Guid.NewGuid().ToString("N")+"-"+name+".bak");
   var hash=Disk.Hash(file);File.Copy(file,dst);
   if(Disk.Hash(dst)!=hash||Disk.Hash(file)!=hash)throw new IOException("A log changed during cleanup. Close the game and retry.");
   File.Delete(file);
  }
 }
 public static string[] Preflight(Game g,bool all,ProxyChoice? consent=null){
  if(!XboxOblivion.Present(g)||Disk.Running(g))throw new IOException("Choose the original game executable and close the game first.");
  var dirs=Active(g).Take(all?int.MaxValue:1).ToArray();
  if(dirs.Length==0)throw new IOException("This copy has no changes to undo for that game.");
  ProxyChoice? offer=null;
  var seen=new Dictionary<string,string?>(StringComparer.OrdinalIgnoreCase);
  foreach(var dir in dirs){
   var j=Validate(g,dir);
   foreach(var item in j.Changes){
    bool disk=!seen.TryGetValue(item.Rel,out var current);
    if(disk)current=Finger(Safe(g.Dir,item.Rel));
    if(Binary(item.Rel)&&current!=null&&current!=item.After&&current!=item.Before){
     if(!all||!disk||EligibleProxy(g,j,dir,item,current) is not ProxyChoice candidate)throw new IOException(item.Rel+" differs from this launcher's backup. No files were replaced. Use the SlingNR folder that last installed this game.\n\nCurrent backup\n"+dir);
     offer=candidate;
    }
    seen[item.Rel]=item.Before;
   }
  }
  if(consent!=null&&offer!=consent)throw new IOException("The files changed during review. Please scan again.");
  if(offer!=null&&consent==null)throw new ProxyReview(offer);
  return dirs;
 }
 public static void Undo(Game g,bool all,ProxyChoice? consent=null){
  var dirs=Preflight(g,all,consent);
  foreach(var dir in dirs)Restore(g,dir,false,consent);
 }
 public void Pause(){
  if(Paused(Game)||Latest(Game)==null)throw new IOException("No active SlingNR installation to pause.");
  Operation=PauseLabel;
  var original=new Dictionary<string,(Change c,string dir)>(StringComparer.OrdinalIgnoreCase);
  foreach(var dir in Active(Game)){
   var j=Validate(Game,dir);
   if(j.State!="active")throw new IOException("Restore the interrupted installation first.");
   foreach(var c in j.Changes){
    if(!original.ContainsKey(c.Rel)&&Binary(c.Rel)&&Finger(To(c.Rel))!=c.After)throw new IOException("An installed file changed. Check "+c.Rel+" before pausing.");
    original[c.Rel]=(c,dir);
   }
  }
  foreach(var (c,dir) in original.Values){
   if(c.Before!=null){
    var path=Stage(c.Rel);Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.Copy(Safe(dir,c.Rel)+".bak",path);
   }
   Track(c.Rel,c.Before==null);
  }
  if(Files.Count==0)throw new IOException("No managed file differences to pause.");
  Commit();
 }
}


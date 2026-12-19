using Microsoft.Win32;

namespace SlingNR;

record StoreFolder(string Store,string Path);

static partial class Library {
 internal const string Epic="Epic", Gog="GOG", Ubisoft="Ubisoft", EA="EA";
 internal static readonly string[] Stores=["All stores","Steam",Epic,Gog,XboxOblivion.Store,Ubisoft,EA,"Manual"];
 internal static List<Game> Filter(IEnumerable<Game> games,string store,string text) =>
  games.Where(g=>(store=="All stores"||store==g.Store)&&
   new[]{g.Name,g.Store,g.Short}.Any(t=>t.Contains(text.Trim(),StringComparison.OrdinalIgnoreCase))).ToList();

 // Keep executable resolution local to the physical installation. Launch parameters
 // and third-party commands in manifests never become executable shell input.
 internal static string? RootOf(string? path){
  if(string.IsNullOrWhiteSpace(path)||!Regex.IsMatch(path,@"\A[A-Za-z]:[\\/]")||path[2..].Contains(':'))return null;
  string root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
  string windows=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
  if(root.Length<=3||root.Equals(windows,StringComparison.OrdinalIgnoreCase)||
     (windows!=""&&root.StartsWith(windows+"\\",StringComparison.OrdinalIgnoreCase))||
     root.Equals(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),StringComparison.OrdinalIgnoreCase)||
     root.Equals(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),StringComparison.OrdinalIgnoreCase)||
     root.Split('\\').Contains("WindowsApps",StringComparer.OrdinalIgnoreCase)||
    !Directory.Exists(root))return null;
  Plan.NoLinks(root);return root;
 }
 internal static string? LocalPath(string root,string? path,bool folder=false,bool listedOnly=false){
  if(string.IsNullOrWhiteSpace(path)||path.Any(char.IsControl)||path.Contains('"'))return null;
  string full=Path.GetFullPath(path,root);
  if(!full.StartsWith(Path.TrimEndingDirectorySeparator(root)+"\\",StringComparison.OrdinalIgnoreCase)
   ||full[2..].Contains(':'))return null;
  if(folder)return RootOf(full);
  if(!full.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)||Regex.IsMatch(full,Skip))return null;
  Plan.NoLinks(Path.GetDirectoryName(full)!);
  if(listedOnly)return Directory.EnumerateFiles(Path.GetDirectoryName(full)!,Path.GetFileName(full))
    .FirstOrDefault(f=>f.Equals(full,StringComparison.OrdinalIgnoreCase));
  return File.Exists(full)&&!File.GetAttributes(full).HasFlag(FileAttributes.ReparsePoint)?full:null;
 }
 static string? ActiveTarget(string root,string? hint,string title,Settings cfg){
  string? custom=LocalPath(root,cfg.Overrides.GetValueOrDefault(Disk.Id(root)));
  if(custom!=null)return custom;
  // Preserve the old target when a previous installation already owns files there.
  bool Tracked(string path){
   var g=new Game(path,title);
   return g.HasMod||Directory.Exists(Plan.Vault(g));
  }
  if(hint!=null&&(Tracked(hint)||hint.EndsWith("-Shipping.exe",StringComparison.OrdinalIgnoreCase)||
     Directory.Exists(Path.ChangeExtension(hint,null)+"_Data")))return hint;
  var candidates=Files(root,"*-Shipping.exe",true).Where(x=>!Regex.IsMatch(x,Skip)&&
    Regex.IsMatch(x,@"(?i)\\Binaries\\(Win64|Win32|WinGDK)\\")&&LocalPath(root,x)!=null).ToList();
  if(candidates.Count==1&&(hint==null||Path.GetDirectoryName(hint)!.Equals(root,StringComparison.OrdinalIgnoreCase)
    ||LooksLikeLauncher(hint)))return candidates[0];
  if(hint!=null&&!LooksLikeLauncher(hint))return hint;
  var best=LocalPath(root,Pick(root,title));
  return best!=null&&!LooksLikeLauncher(best)?best:null;
 }
 static bool LooksLikeLauncher(string file)=>Regex.IsMatch(Path.GetFileName(file),@"(?i)(launcher|launchhelper|bootstrap|^start_protected_game|gamelaunchhelper|^galaxyclient|^eadesktop|^ubisoftconnect)");
 static Game? Entry(Settings cfg,string? install,string name,string store,string id="",string? start=null,string? work=null,bool needsClient=false){
  string? root=RootOf(install);
  if(root==null||string.IsNullOrWhiteSpace(name)||name.Length>300)return null;
  var hint=LocalPath(root,start);
  if(!string.IsNullOrWhiteSpace(start)&&hint==null)return null;
  if(store is EA or Ubisoft && Regex.IsMatch(Path.GetFileName(root),@"(?i)^(games|EA Games|Origin Games|Ubisoft|Ubisoft Game Launcher)$"))return null;
  var exe=ActiveTarget(root,hint,name,cfg);
  if(exe==null)return null;
  var cwd=string.IsNullOrWhiteSpace(work)?null:Path.GetFullPath(work,root);
  if(cwd!=null&&!cwd.Equals(root,StringComparison.OrdinalIgnoreCase)&&LocalPath(root,cwd,true)==null)return null;
  return new Game(exe,Regex.Replace(name,@"\s+"," ").Trim(),store,"",root,id,hint??"",cwd??"",needsClient);
 }
 static string Text(JsonElement j,string key)=>j.ValueKind==JsonValueKind.Object&&j.TryGetProperty(key,out var v)&&
   v.ValueKind is JsonValueKind.String or JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False?v.ToString().Trim():"";
 static bool Flag(JsonElement j,string key)=>Text(j,key).Equals("true",StringComparison.OrdinalIgnoreCase)||Text(j,key)=="1";
 static JsonDocument Document(string path){
  var fi=new FileInfo(path);
  if(!fi.Exists||fi.Length>4_000_000||fi.Attributes.HasFlag(FileAttributes.ReparsePoint))throw new IOException("Invalid game metadata.");
  return JsonDocument.Parse(File.ReadAllText(path),new JsonDocumentOptions{MaxDepth=32,AllowTrailingCommas=true});
 }
 static bool NonGame(string title)=>Regex.IsMatch(title,@"(?i)(^Unreal Engine| UE Plugin$|^Quixel Bridge$|^Epic Games Launcher$|^Unreal Editor|^Epic Online Services|^UE_[45]\.|^GOG Galaxy$|^EA Desktop$|^Ubisoft Connect$)");
 static bool EpicExtra(JsonElement data){
  if(Flag(data,"bIsIncompleteInstall")||Flag(data,"bIsDLC")||NonGame(Text(data,"DisplayName")))return true;
  var main=Text(data,"MainGameAppName");
  if(main!=""&&!main.Equals(Text(data,"AppName"),StringComparison.OrdinalIgnoreCase))return true;
  return data.TryGetProperty("AppCategories",out var cats)&&cats.ValueKind==JsonValueKind.Array&&
   cats.EnumerateArray().Any(c=>Regex.IsMatch(c.ToString(),@"(?i)^(dlc|plugins?|engines?|mods?|editor|assets?|samples?)$"));
 }
 static string EpicId(JsonElement data,bool dat=false){
  var app=Text(data,"AppName");
  if(!StoreLaunch.ValidPart(app))return "";
  var ns=Text(data,dat?"NamespaceId":"CatalogNamespace");
  var item=Text(data,dat?"ItemId":"CatalogItemId");
  var artifact=dat?Text(data,"ArtifactId"):app;
  if(artifact=="")artifact=app;
  return StoreLaunch.ValidPart(ns)&&StoreLaunch.ValidPart(item)&&StoreLaunch.ValidPart(artifact)
    ?string.Join(":",ns,item,artifact):app;
 }
 // Parse the stronger installation records first. Never resurrect an incomplete
 // game from a stale LauncherInstalled.dat entry.
 internal static List<Game> ReadEpic(Settings cfg,string manifests,string dat,HashSet<string>? excluded=null){
  var found=new List<Game>();var known=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var file in Files(manifests,"*.item"))try{
   using var d=Document(file);var j=d.RootElement;
   var title=Text(j,"DisplayName");var root=RootOf(Text(j,"InstallLocation"));
   if(root==null)continue;
   var start=Text(j,"LaunchExecutable");
   if(Flag(j,"bIsIncompleteInstall")&&!Flag(j,"bIsDLC"))excluded?.Add(root);
   if(!Flag(j,"bIsDLC"))known.Add(root);
   if(NonGame(title)||EpicExtra(j)||start=="")continue;
   var game=Entry(cfg,root,title,Epic,EpicId(j),start);
   if(game!=null)found.Add(game);
  }catch(Exception ex)when(BadRecord(ex)){}
  try{
   using var data=Document(dat);
   if(data.RootElement.TryGetProperty("InstallationList",out var rows)&&rows.ValueKind==JsonValueKind.Array)
    foreach(var j in rows.EnumerateArray())try{
     var root=RootOf(Text(j,"InstallLocation"));var id=EpicId(j,true);
     if(root==null||known.Contains(root)||NonGame(Path.GetFileName(root))||NonGame(Text(j,"AppName"))||
        id==""||EpicExtra(j)||!Directory.Exists(Path.Combine(root,".egstore")))continue;
     var game=Entry(cfg,root,Path.GetFileName(root),Epic,id);
     if(game!=null)found.Add(game);
    }catch(Exception ex)when(BadRecord(ex)){}
  }catch(Exception ex)when(BadRecord(ex)){}
  return found.DistinctBy(g=>g.Key).ToList();
 }

 internal static Game? ReadGog(Settings cfg,string folder,string id="",string name="",string? registryExe=null){
  var root=RootOf(folder);if(root==null)return null;
  var files=Files(root,"goggame-*.info").Order(StringComparer.OrdinalIgnoreCase).ToArray();
  foreach(var file in files)try{
   var m=Regex.Match(Path.GetFileName(file),@"(?i)^goggame-(\d{1,20})\.info$");
   if(!m.Success||id!=""&&m.Groups[1].Value!=id)continue;
   using var d=Document(file);var j=d.RootElement;
   var gameId=Text(j,"gameId");var parent=Text(j,"rootGameId");
   if(gameId=="")gameId=m.Groups[1].Value;
   if(gameId!=m.Groups[1].Value||parent!=""&&parent!=gameId||Flag(j,"isDlc"))continue;
   var title=Text(j,"name");if(title=="")title=name==""?Path.GetFileName(root):name;
   if(NonGame(title))continue;
   if(j.TryGetProperty("playTasks",out var tasks)&&tasks.ValueKind==JsonValueKind.Array){
    var task=tasks.EnumerateArray().Where(t=>Text(t,"type").Equals("FileTask",StringComparison.OrdinalIgnoreCase)
      &&Text(t,"path").EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
      .OrderByDescending(t=>Flag(t,"isPrimary")).FirstOrDefault();
    if(task.ValueKind!=JsonValueKind.Undefined){
     return Entry(cfg,root,title,Gog,gameId,Text(task,"path"),Text(task,"workingDir"),Text(task,"arguments")!="");
    }
   }
   if(!string.IsNullOrWhiteSpace(registryExe))return Entry(cfg,root,title,Gog,gameId,registryExe);
  }catch(Exception ex)when(BadRecord(ex)){}
  if(files.Length>0||!StoreLaunch.Numeric(id)||NonGame(name))return null;
  return Entry(cfg,root,name,Gog,id,registryExe);
 }

 internal static bool BadRecord(Exception ex)=>ex is IOException or UnauthorizedAccessException or ArgumentException
  or System.Security.SecurityException or JsonException or InvalidOperationException or NotSupportedException or System.Xml.XmlException;
 internal static List<Game> FolderGames(Settings cfg,StoreFolder spec,HashSet<string>? excluded=null){
  var found=new List<Game>();
  try{
   var path=RootOf(spec.Path);if(path==null)return found;
   void Inspect(string folder){
    try{
     if(NonGame(Path.GetFileName(folder)))return;
     Game? game=null;
     if(spec.Store==Gog)game=ReadGog(cfg,folder);
     else if(spec.Store==Epic&&Directory.Exists(Path.Combine(folder,".egstore"))&&!NonGame(Path.GetFileName(folder))){
      if(excluded?.Contains(folder)==true)return;
      var id="";
      var manifests=Files(Path.Combine(folder,".egstore"),"*.mancpn").ToArray();
      foreach(var f in manifests)try{
       using var doc=Document(f);var j=doc.RootElement;
       if(!EpicExtra(j)&&(id=EpicId(j))!="")break;
      }catch(Exception ex)when(BadRecord(ex)){}
      if(id==""&&manifests.Length>0)return;
      game=Entry(cfg,folder,Path.GetFileName(folder),Epic,id);
     }else if(spec.Store==XboxOblivion.Store)game=XboxOblivion.FromFolder(folder);
     else if(spec.Store is EA or Ubisoft)game=Entry(cfg,folder,Path.GetFileName(folder),spec.Store);
     if(game!=null)found.Add(game);
    }catch(Exception ex)when(BadRecord(ex)){}
   }
   Inspect(path);
   if(found.Count==0&&spec.Store is Gog or Epic or XboxOblivion.Store)
    foreach(var folder in Directory.EnumerateDirectories(path,"*",new EnumerationOptions{IgnoreInaccessible=true,AttributesToSkip=FileAttributes.ReparsePoint|FileAttributes.System}))Inspect(folder);
  }catch(Exception ex)when(BadRecord(ex)){}
  return found;
 }

 static List<Game> RegistryGames(Settings cfg){
  var games=new List<Game>();
  foreach(var view in new[]{RegistryView.Registry32,RegistryView.Registry64})
  foreach(var (store,path) in new[]{(Gog,@"SOFTWARE\GOG.com\Games"),(Ubisoft,@"SOFTWARE\Ubisoft\Launcher\Installs"),
    (EA,@"SOFTWARE\EA Games"),(EA,@"SOFTWARE\Electronic Arts\EA Games")})try{
   using var hive=RegistryKey.OpenBaseKey(RegistryHive.LocalMachine,view);using var reg=hive.OpenSubKey(path);
   if(reg==null)continue;
   foreach(var key in reg.GetSubKeyNames())try{
    using var entry=reg.OpenSubKey(key);if(entry==null)continue;
    string Get(string n)=>entry.GetValue(n) as string??"";
    var dir=RootOf(store==Gog?Get("path"):store==EA?Get("Install Dir"):Get("InstallDir"));if(dir==null)continue;
    var title=Get(store==Gog?"gameName":"DisplayName");if(title=="")title=Path.GetFileName(dir);
    if(NonGame(title))continue;
    var game=store==Gog?ReadGog(cfg,dir,key,title,Get("exe").Trim('"')):Entry(cfg,dir,title,store);
    if(game!=null)games.Add(game);
   }catch(Exception ex)when(BadRecord(ex)){}
  }catch(Exception ex)when(BadRecord(ex)){}
  return games;
 }
 internal static List<Game> Combine(IEnumerable<Game> source)=>source.DistinctBy(g=>g.Store is Epic or Gog?g.Store+Disk.Id(g.Base):g.Key).DistinctBy(g=>g.Key)
   .OrderByDescending(g=>g.HasMod).ThenBy(g=>g.Name,StringComparer.OrdinalIgnoreCase).ToList();
 static IEnumerable<Game> StoreGames(Settings cfg){
  var data=Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
  var excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var epic=ReadEpic(cfg,Path.Combine(data,@"Epic\EpicGamesLauncher\Data\Manifests"),Path.Combine(data,@"Epic\UnrealEngineLauncher\LauncherInstalled.dat"),excluded);
  var games=new List<Game>(epic);
  games.AddRange(RegistryGames(cfg));
  games.AddRange(XboxOblivion.Discover());
  foreach(var library in cfg.Folders??[])if(library!=null)games.AddRange(FolderGames(cfg,library,excluded));
  var roots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var p in new[]{Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)})
   if(p.Length>0)roots.Add(Path.Combine(p,@"GOG Galaxy\Games"));
  try{foreach(var d in DriveInfo.GetDrives())if(d.DriveType==DriveType.Fixed&&d.IsReady)roots.Add(Path.Combine(d.RootDirectory.FullName,"GOG Games"));}catch(IOException){}
  foreach(var p in roots)if(Directory.Exists(p))games.AddRange(FolderGames(cfg,new(Gog,p)));
  return games;
 }
}

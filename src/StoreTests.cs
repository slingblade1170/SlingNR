namespace SlingNR;
static partial class Tests {
 static async Task StoreChecks(string root,Catalog cat,Action<bool,string> check){
  var cfg=new Settings();
  string Folder(params string[] parts)=>Directory.CreateDirectory(Path.Combine(root,Path.Combine(parts))).FullName;
  static void Save(string f,object obj)=>File.WriteAllText(f,JsonSerializer.Serialize(obj));
  static void Image(string f)=>File.Copy(Environment.ProcessPath!,f);
  var manifests=Folder("Epic","Manifests");var dat=Path.Combine(root,"LauncherInstalled.dat");
  var epic=Folder("Epic","Blue Valley");var bin=Folder("Epic","Blue Valley","Project","Binaries","Win64");
  var real=Path.Combine(bin,"Valley-Win64-Shipping.exe");
  var front=Path.Combine(epic,"GameLauncher.exe");
  Image(real);File.WriteAllText(front,"bootstrapper");File.WriteAllText(Path.Combine(bin,"save.sav"),"keep");
  var es=Folder("Epic","Blue Valley",".egstore");
  var record=new {DisplayName="Blue Valley",InstallLocation=epic,LaunchExecutable="GameLauncher.exe",
    CatalogNamespace="Sandbox",CatalogItemId="Item123",AppName="Artifact_7"};
  Save(Path.Combine(manifests,"app.item"),record);Save(Path.Combine(es,"install.mancpn"),record);
  Save(Path.Combine(manifests,"engine.item"),record with{DisplayName="Unreal Engine"});
  File.WriteAllText(Path.Combine(manifests,"bad.item"),"{");
  var bad=Folder("Epic","Unfinished");
  Folder("Epic","Unfinished",".egstore");File.WriteAllText(Path.Combine(bad,"Other.exe"),"bad");
  Save(Path.Combine(manifests,"bad-install.item"),new {DisplayName="Unfinished",AppName="Bad",InstallLocation=bad,LaunchExecutable="Other.exe",bIsIncompleteInstall=true});
  Save(Path.Combine(manifests,"dlc.item"),new {DisplayName="DLC",AppName="Expansion",MainGameAppName="Base",InstallLocation=bad,LaunchExecutable="Other.exe"});
  var old=Folder("Epic","Fallback");Folder("Epic","Fallback",".egstore");File.WriteAllText(Path.Combine(old,"Fallback.exe"),"test");
  Save(dat,new {InstallationList=new[]{new {InstallLocation=old,AppName="Legacy",NamespaceId="S",ItemId="I",ArtifactId="A"},
   new {InstallLocation=bad,AppName="Bad",NamespaceId="S",ItemId="I",ArtifactId="B"}}});
  var excluded=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var found=Library.ReadEpic(cfg,manifests,dat,excluded);
  check(Library.FolderGames(cfg,new("Epic",bad),excluded).Count==0,"Adding an Epic folder cannot reinstate an incomplete download");
  Save(Path.Combine(bad,".egstore","DLC.mancpn"),new{AppName="Addon",bIsDLC=true});
  check(Library.FolderGames(cfg,new("Epic",bad)).Count==0,"Epic DLC metadata alone never creates a patch target");
  check(found.Count==2&&found.Count(g=>g.Name=="Blue Valley")==1&&!found.Any(g=>g.Base==bad),"Epic skips invalid records, engines, DLC and incomplete installs");
  check(found.Any(g=>g.Base==old&&g.StoreId=="S:I:A"),"Epic secondary installation list");
  var e=found.Single(g=>g.Base==epic);
  check(e.Exe==real&&e.StartExe==front&&e.SteamId=="","Epic selects the rendering EXE independently of the launcher");
  check(StoreLaunch.Build(e,true,null).Command?.FileName=="com.epicgames.launcher://apps/Sandbox%3AItem123%3AArtifact_7?action=launch&silent=true","Epic launcher URI uses encoded catalog IDs");
  check(StoreLaunch.Build(e,false,null).External&&StoreLaunch.EpicUri("foo?bad=1")==null&&StoreLaunch.EpicUri("A:B")==null&&StoreLaunch.EpicUri("Legacy")!=null,"Epic missing launcher and invalid IDs handled safely");
  check(Library.FolderGames(cfg,new("Epic",epic)).Single().StoreId==e.StoreId,"Epic custom folder with local metadata");
  check(Library.LocalPath(epic,@"..\Fallback\Fallback.exe")==null&&Library.LocalPath(epic,@"..\..\missing.exe")==null&&Library.LocalPath(epic,"GameLauncher.exe:stream.exe")==null,"Reject paths outside installation and alternate streams");
  var custom=Path.Combine(epic,"MyGame.exe");File.WriteAllText(custom,"test");
  cfg.Overrides[Disk.Id(epic)]=custom;
  check(Library.ReadEpic(cfg,manifests,dat).Any(g=>g.Exe==custom&&g.StoreId==e.StoreId),"Manual patch target override preserves Epic launch route");
  cfg.Overrides.Clear();
  var gog=Folder("GOG Games","Violet Beach");var gogBin=Folder("GOG Games","Violet Beach","bin");
  var gexe=Path.Combine(gogBin,"Violet.exe");Image(gexe);
  File.WriteAllText(Path.Combine(gog,"Manual.exe"),"helper");
  var metadata=Path.Combine(gog,"goggame-1234567890.info");
  void GogFile(string args="")=>Save(metadata,new {gameId="1234567890",rootGameId="1234567890",name="Violet Beach",playTasks=new[]{
    new{type="FileTask",path="Manual.exe",workingDir="",isPrimary=false,arguments=""},
    new{type="FileTask",path=@"bin\Violet.exe",workingDir="bin",isPrimary=true,arguments=args}}});
  GogFile();
  Save(Path.Combine(gog,"goggame-111.info"),new{gameId="111",rootGameId="1234567890",name="DLC"});
  var g=Library.FolderGames(cfg,new("GOG",Path.GetDirectoryName(gog)!)).Single();
  check(g.Exe==gexe&&g.WorkDir==gogBin&&g.Store=="GOG"&&g.StoreId=="1234567890","GOG offline folder finds the primary play task and ignores DLC");
  var offline=StoreLaunch.Build(g,true,null);
  check(offline.Command?.FileName==gexe&&offline.Command.WorkingDirectory==gogBin&&!offline.Command.UseShellExecute,"GOG direct mode keeps the task working directory");
  var galaxy=StoreLaunch.Build(g,true,Path.Combine(root,"GOG Galaxy","GalaxyClient.exe"));
  check(galaxy.Command!=null&&galaxy.Command.ArgumentList.SequenceEqual(new[]{"/command=runGame","/gameId=1234567890","/path="+gog}),"Galaxy gets separate arguments with spaces preserved");
  GogFile("--setting special");
  check(StoreLaunch.Build(Library.ReadGog(cfg,gog)!,false,null).External,"Offline GOG tasks requiring custom arguments use the original shortcut");
  GogFile();
  var legacy=Folder("Legacy");
  File.WriteAllText(Path.Combine(legacy,"test.exe"),"test");
  check(Library.ReadGog(cfg,legacy,"123","Test","test.exe")?.Short=="test.exe","Registry-style GOG install resolves a relative executable");
  var wrong=Folder("GOG Games","Invalid");
  Save(Path.Combine(wrong,"goggame-100.info"),new{gameId=100,name="Invalid",playTasks=new[]{new{type="FileTask",isPrimary=true,path=@"..\Violet Beach\bin\Violet.exe"}}});
  check(Library.ReadGog(cfg,wrong)==null,"GOG metadata cannot launch another installation");
  check(StoreLaunch.Build(g with{WorkDir=epic},true,null).External,"Offline launches reject a changed working directory outside the game");
  var merged=Library.Combine(new[]{e,e with{Exe=front},g,g with{Store="Manual"}});
  check(merged.Count==2&&Library.Filter(merged,"GOG","violet").Single().Key==g.Key&&Library.Filter(merged,"Epic","beach").Count==0,"One entry per game, store filters and search");
  check(StoreLaunch.Build(g with{Store="Steam",SteamId="883710"},true,null).Command?.FileName=="steam://rungameid/883710","Steam launch protocol preserved");
  foreach(var store in new[]{"EA","Ubisoft"}){
   var entry=Library.FolderGames(cfg,new(store,legacy)).Single();
   check(entry.Store==store&&StoreLaunch.Build(entry,true,null).External,store+" folder detection and explicit client handoff");
  }
  var x=Folder("Xbox sample","Content");var xe=Path.Combine(x,"target.exe");File.WriteAllText(xe,"stub");
  var xml=Path.Combine(x,"MicrosoftGame.config");
  File.WriteAllText(xml,"""<Game><ShellVisuals DefaultDisplayName="Green Isles"/><ExecutableList><Executable Name="target.exe" TargetDeviceFamily="PC"/><Executable Name="dev.exe" IsDevOnly="true"/></ExecutableList></Game>""");
  var game=XboxOblivion.FromFolder(x)!;
  check(game.Name=="Green Isles"&&game.Exe==xe&&XboxOblivion.Listed(game)&&StoreLaunch.Build(game,true,null).External,"Game Pass config resolves a non-Oblivion PC game");
  using(var hold=new FileStream(xe,FileMode.Open,FileAccess.Read,FileShare.None)){
   var detail=Info.Probe(game,new());
   check(detail.Bits==0&&!detail.Native&&detail.Api=="Unknown"&&Plan.Guard(game,new(),detail)!=null,"Unknown locked game never inherits the Oblivion profile");
  }
  File.WriteAllText(Path.Combine(x,"second.exe"),"stub");
  File.WriteAllText(xml,"""<Game><ExecutableList><Executable Name="target.exe"/><Executable Name="second.exe"/></ExecutableList></Game>""");
  check(XboxOblivion.FromFolder(x)==null&&!XboxOblivion.Listed(game),"Ambiguous Game Pass metadata blocks changes");
  File.WriteAllText(xml,"""<Game><ExecutableList><Executable Name="..\..\Legacy\test.exe"/></ExecutableList></Game>""");
  check(XboxOblivion.FromFolder(x)==null,"Xbox metadata cannot redirect to a sibling game");
  var guard=Directory.CreateDirectory(Path.Combine(epic,"EasyAntiCheat"));
  check(Info.ProtectedTarget(e),"Anti-cheat guard covers the root of nested Epic games");guard.Delete();
  foreach(var target in new[]{e,g}){
   var profile=new Profile("Pinned set",2,"1440p","DX12","Feeder");
   var before=Disk.Hash(target.Exe);
   var info=Info.Probe(target,profile);using var plan=new Plan(target,profile,info);
   await plan.Prepare(cat,_=>{},default);plan.Commit();
   check(Plan.Addon(plan.To("dxgi.dll"))&&!File.Exists(Path.Combine(target.Base,"dxgi.dll"))&&Disk.Hash(target.Exe)==before,target.Store+" install targets the rendering directory and keeps its executable");
   Plan.Undo(target,true);
   check(!File.Exists(plan.To("dxgi.dll"))&&Disk.Hash(target.Exe)==before&&File.ReadAllText(Path.Combine(bin,"save.sav"))=="keep",target.Store+" restore preserves games and saves");
  }
 }
}

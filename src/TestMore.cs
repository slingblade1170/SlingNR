using System.IO.Compression;
namespace SlingNR;
static partial class Tests{
 static async Task Extra(string root,Catalog cat,List<Game> games,Action<bool,string> check){
  static bool Denied(Action action){try{action();return false;}catch{return true;}}
  const string releases="""[{"draft":true,"prerelease":false,"tag_name":"v9.0.0"},{"draft":false,"prerelease":true,"tag_name":"v2.0.1"},{"draft":false,"prerelease":false,"tag_name":"v2.0.0"}]""";
  check(MainWindow.LatestRelease(releases)==(new Version(2,0,1),true),"GitHub check finds the public beta and ignores drafts");
  check(MainWindow.LatestRelease(releases.Replace("v2.0.0","v2.0.1"))==(new Version(2,0,1),false),"GitHub check prefers a stable release at the same version");
  check(Denied(()=>MainWindow.LatestRelease("[]")),"Empty release list cannot report success");
  // Exercise the entire install/restore path with a visible but unreadable Xbox image.
  var xboxLibrary=Path.Combine(root,"XboxGames");
  var xboxRoot=Path.Combine(xboxLibrary,"Oblivion Test");
  var content=Path.Combine(xboxRoot,"Content");
  var bin=Path.Combine(content,@"OblivionRemastered\Binaries\WinGDK");
  Directory.CreateDirectory(bin);
  var shipping=Path.Combine(bin,XboxOblivion.Shipping);
  string FileInXbox(string name)=>Path.Combine(bin,name);
  File.WriteAllText(Path.Combine(content,"gamelaunchhelper.exe"),"launch via Xbox only");
  File.WriteAllText(FileInXbox("unrelated.exe"),"another game");
  check(XboxOblivion.FromFolder(xboxRoot)==null,"Xbox folder rejects helpers and unrelated games");
  File.WriteAllText(shipping,"locked game");
  File.WriteAllText(FileInXbox("nvngx_dlss.dll"),"native upscaler");
  File.WriteAllText(FileInXbox("save.sav"),"keep");
  using(var locked=new FileStream(shipping,FileMode.Open,FileAccess.Read,FileShare.None)){
   check(Denied(()=>Info.Arch(shipping)),"Test Xbox EXE denies a normal image read");
   var xbox=XboxOblivion.InLibrary(xboxLibrary).Single();
   check(xbox.Exe==shipping&&xbox.Base==content&&xbox.IsXbox(),"Xbox library locates the locked WinGDK game");
   check(new[]{xboxRoot,content,Path.Combine(content,"OblivionRemastered"),Path.GetDirectoryName(bin)!,bin}.All(x=>XboxOblivion.FromFolder(x)==xbox),"Xbox picker accepts game root through WinGDK");
   var sibling=Directory.CreateDirectory(Path.Combine(content,"Unrelated"));
   check(XboxOblivion.FromFolder(sibling.FullName)==null&&!XboxOblivion.Listed(xbox with {Exe=FileInXbox("unrelated.exe")}),"Xbox picker rejects unrelated branches and stale targets");
   var localSettings=new Settings{Manual=[xbox]};
   check(Library.Scan(JsonSerializer.Deserialize<Settings>(JsonSerializer.Serialize(localSettings))!).Count(x=>x.Key==xbox.Key)==1,"Xbox manual entry survives save and rescan");
   var xprofile=new Profile("Pinned set",2,"1440p");
   var xinfo=Info.Probe(xbox,xprofile);
   check(xinfo.Bits==64&&xinfo.Api=="DX12"&&xinfo.Native&&!xinfo.Feeder(xprofile)&&!xinfo.Protected,"Xbox profile handles the locked image without changing its permissions");
   var acPath=Directory.CreateDirectory(Path.Combine(content,"EasyAntiCheat"));
   check(Info.Probe(xbox,xprofile).Protected,"Xbox root still checked for anti-cheat");
   acPath.Delete();
   using var installer=new Plan(xbox,xprofile,xinfo);
   await installer.Prepare(cat,_=>{},default);
   check(!installer.Files.Any(x=>x.Rel.EndsWith(".exe")||x.Rel=="nvngx_dlss.dll")&&!File.Exists(FileInXbox("dxgi.dll")),"Xbox review leaves the game unchanged and excludes executables and native SR");
   installer.Commit();
   check(Plan.Addon(FileInXbox("dxgi.dll"))&&File.Exists(FileInXbox("renodx-dlss5.addon64"))&&new Ini(FileInXbox("ReShade.ini")).Get("RenoDX.DLSS5","NRPasses")=="2","Xbox two-pass installation works alongside a locked executable");
   Plan.Undo(new Game(shipping,"Recovery"),true);
   check(!File.Exists(FileInXbox("dxgi.dll"))&&!File.Exists(FileInXbox("ReShade.ini"))&&!Directory.EnumerateFiles(bin,".slingnr-*.tmp").Any(),"Xbox restore removes tracked changes and leaves no write probe");
  }
  check(File.ReadAllText(shipping)=="locked game"&&File.ReadAllText(FileInXbox("save.sav"))=="keep"&&File.ReadAllText(FileInXbox("nvngx_dlss.dll"))=="native upscaler","Xbox restore keeps the game, native upscaler and save intact");
  var path=Path.Combine(root,"v2");Directory.CreateDirectory(path);
  string F(string n)=>Path.Combine(path,n);
  var g=new Game(F("mock.exe"),"PrivateUser","Steam","883710");File.Copy(Environment.ProcessPath!,g.Exe);
  var p=new Profile("Stable",2,"1440p","DX12","Feeder");var i=new Info(64,"DX12","test",false,false,false,[]);
  var gpu=new Gpu("RTX 5080","621.47","14 GB","20%");
  File.WriteAllText(F("ReShade.ini"),"[GENERAL]\r\nOther=PersonalValue\r\nPreprocessorDefinitions=DLSS5_MV_PROVIDER=3\r\n");
  File.WriteAllText(F("ReShadePreset.ini"),"Techniques=DLSS5_Feed@DLSS5_Feed.fx\r\n");
  File.WriteAllText(F("original.sav"),"DO NOT TOUCH");File.WriteAllText(F("other.mod"),"intact");
  var original=Disk.Hash(F("ReShade.ini"));var exeHash=Disk.Hash(g.Exe);
  check(Doctor.Inspect(g,p,i,gpu).Any(x=>x.Code=="motion"),"Provider 3 without Lumenite triggers repair");
  File.WriteAllText(F("dxgi.dll"),"unknown provider");
  check(Plan.Conflict(g,i,p)!=null,"Foreign proxy ownership guard");File.Delete(F("dxgi.dll"));
  File.WriteAllText(F("dinput8.dll"),"VR");Directory.CreateDirectory(F("reframework"));
  check(Plan.Conflict(g,i,p)!=null,"REFramework conflict guard");File.Delete(F("dinput8.dll"));
  File.WriteAllText(F("OptiScaler.ini"),"present");
  check(Plan.Conflict(g,i,p)!=null,"OptiScaler conflict guard");File.Delete(F("OptiScaler.ini"));
  var ac=Directory.CreateDirectory(F("Game/Binaries/EasyAntiCheat"));
  check(Info.ProtectedTarget(g)&&Plan.Guard(g,p,i with{Protected=true})!=null,"Nested anti-cheat blocks writes");ac.Delete();
  File.WriteAllText(F("nvngx_dlss.dll"),"loose");
  check(!Info.Probe(g,p).Native,"Loose DLSS library alone is not native integration");File.Delete(F("nvngx_dlss.dll"));
  check(Plan.Release(cat,"ReShade",g,i,p).Version=="6.8.0","RE2 compatibility pin on DX12");
  var ver=p with{Channel="Keep installed",Versions=new(){{"ReShade","6.8.0"}}};
  check(Plan.Release(cat,"ReShade",g with{SteamId=""},i,ver).Version=="6.8.0","Component override");
  check(Denied(()=>Plan.Release(cat,"ReShade",g,i,ver with{Versions=new(){{"ReShade","other"}}})),"Unknown release blocked");
  var canned=new Catalog();
  using var step1=new Plan(g,p,i);
  await step1.Prepare(canned,_=>{},default);step1.Commit();
  check(File.ReadAllText(F("ReShadePreset.ini")).Contains("DLSS5_MV_PROVIDER=5")&&File.ReadAllText(F("ReShade.ini")).Contains("Effect Runtime Sync"),"RE2 motion repair and startup workaround");
  var first=Plan.Latest(g)!;
  var firstHash=Disk.Hash(F("ReShade.ini"));
  using(var locked=new Plan(g,p with{Channel="Keep installed",Passes=3},i)){
   File.AppendAllText(F("ReShadePreset.ini"),"Other=changed\r\n");var prior=Disk.Hash(F("ReShadePreset.ini"));
   File.WriteAllText(F("ReShadePreset.ini"),File.ReadAllText(F("ReShadePreset.ini")).Replace("PROVIDER=5","PROVIDER=3"));prior=Disk.Hash(F("ReShadePreset.ini"));
   await locked.Prepare(canned,_=>{},default);
   using(var block=File.Open(F("ReShade.ini"),FileMode.Open,FileAccess.Read,FileShare.Read)){
    check(locked.Files.Count>1&&Denied(()=>locked.Commit()),"Installation halts on a locked second file");
   }
   check(Disk.Hash(F("ReShadePreset.ini"))==prior&&Disk.Hash(F("ReShade.ini"))==firstHash&&Plan.Active(g).Count()==1,"Partial install automatically rolled back");
  }
  var verified=step1.PinCurrent("verified test",true);
  check(verified==Plan.GoodPath(g)&&Plan.PinPath(g)==null,"Separate verified and manual snapshots");
  using var step2=new Plan(g,p with{Passes=3,Channel="Keep installed"},i);
  await step2.Prepare(canned,_=>{},default);step2.Commit();var third=Disk.Hash(F("ReShade.ini"));
  check(Plan.Active(g).Count()==2&&firstHash!=third,"Two stacked installations");
  using(var vanilla=new Plan(g,p,i))vanilla.Pause();
  check(Plan.Paused(g)&&Disk.Hash(F("ReShade.ini"))==original&&!File.Exists(F("dxgi.dll")),"Vanilla mode restores the original state");
  Plan.Undo(g,false);check(!Plan.Paused(g)&&Disk.Hash(F("ReShade.ini"))==third&&File.Exists(F("dxgi.dll")),"Resume returns to most recent state");
  using(var good=new Plan(g,p with{Channel="Local snapshot"},i){VerifiedPin=true}){await good.Prepare(canned,_=>{},default);good.Commit();}
  check(Disk.Hash(F("ReShade.ini"))==firstHash,"Last known good restore");
  File.Move(F("dxgi.dll"),F("saved.bin"));File.WriteAllText(F("dxgi.dll"),"Other manager");
  check(Denied(()=>Plan.Undo(g,true))&&File.ReadAllText(F("dxgi.dll"))=="Other manager"&&Plan.Active(g).Count()==3,"Foreign replacement preserved before rollback");
  File.Move(F("saved.bin"),F("dxgi.dll"),true);
  var backup=Path.Combine(first,"ReShade.ini.bak");var data=File.ReadAllBytes(backup);File.WriteAllText(backup,"damaged");
  check(Denied(()=>Plan.Undo(g,true))&&Plan.Active(g).Count()==3&&Disk.Hash(F("ReShade.ini"))==firstHash,"Corrupted oldest backup blocks the entire restore");
  File.WriteAllBytes(backup,data);
  File.AppendAllText(F("ReShade.ini"),"later=retained");
  Plan.Undo(g,true);
  check(Plan.Latest(g)==null&&Disk.Hash(F("ReShade.ini"))==original&&!File.Exists(F("dxgi.dll"))&&Directory.EnumerateFiles(Plan.Vault(g),"ReShade.ini.bak",SearchOption.AllDirectories).Any(f=>File.ReadAllText(f).Contains("later=retained")),"Full restore and preservation of later configuration edits");
  check(File.ReadAllText(F("original.sav"))=="DO NOT TOUCH"&&File.ReadAllText(F("other.mod"))=="intact"&&exeHash==Disk.Hash(g.Exe),"Save, unrelated mod and executable unchanged");
  var fake=Path.Combine(Plan.Vault(g),"20990101-000000-0000000");Directory.CreateDirectory(fake);
  var journal=Path.Combine(fake,"journal.json");
  Disk.Save(journal,new Journal(g.Dir,[new("dxgi.dll",null,new string('A',64))],"pending","test",g.Short));
  check(Doctor.Inspect(g,p,i,gpu).Any(x=>x.Code=="interrupted"),"Interrupted transaction detected");
  Plan.Undo(g,false);check(Plan.Latest(g)==null,"Pending journal can be recovered offline");
  Disk.Save(journal,new Journal(g.Dir,[new("../other.mod",null,new string('A',64))],"pending","test",g.Short));
  check(Denied(()=>Plan.Undo(g,true))&&File.ReadAllText(F("other.mod"))=="intact","A tampered journal cannot redirect recovery");File.Delete(journal);
  var sample="feature 18 evaluation succeeded (count=1, NR input 2560x1440 (guides 3840x2160), output 3840x2160, 2 stack pass(es) [native])\nNR effective settings: enabled=1 passes=2 resolution_scale=0.666667\nNR-VERDICT v3 state=ENGAGED evals=1\ntelemetry t=91.31s win=30.01s presents=1211 fps=40.49 nr[evals=1210]\nNR cost: gpu_ms=12.32\nNR-VERDICT v3 state=ENGAGED evals=1211 build=v10.8.0 trigger=interval api=d3d11 path=bridge\n";
  var sm=Sample.Parse(sample,true,true);
  var local=new Game(Environment.ProcessPath!,"Monitor self-test");
  var stamp=DateTime.Now.ToString("HH:mm:ss:fff",System.Globalization.CultureInfo.InvariantCulture)+" [100] | INFO | ";
  var liveFixture="Initializing crosire from "+local.Exe+"\n"+string.Join('\n',sample.Split('\n').Select(x=>stamp+x));
  File.WriteAllText(F("ReShade.log"),liveFixture);
  File.WriteAllText(F("RenoDX-DLSS5-crash.log"),"[session] pid="+Environment.ProcessId);
  check(Sample.FromDirectory(local,i,path).Live,"Monitor pairs a synthetic fresh log with the real test process");
  File.WriteAllText(F("RenoDX-DLSS5-crash.log"),"[session] pid=0");
  check(!Sample.FromDirectory(local,i,path).Live,"Monitor rejects a different process ID");
  File.WriteAllText(F("RenoDX-DLSS5-crash.log"),"[session] pid="+Environment.ProcessId);
  File.SetLastWriteTimeUtc(F("ReShade.log"),DateTime.UtcNow.AddMinutes(-5));
  check(!Sample.FromDirectory(local,i,path).Live,"Monitor rejects an old file even when counters rose");
  check(sm.Live&&sm.Measurable&&sm.Cost=="12.32"&&sm.Bridge=="bridge"&&sm.Evals==1211,"Live frame increase, cost, bridge, and active interval parsing");
  check(!Sample.Parse(sample.Replace("interval","shutdown"),true,true).Live&&!Sample.Parse(sample+"feature 18 evaluation failed",true,true).Live&&!Sample.Parse(sample+"NR-VERDICT v3 state=OFF evals=1250",true,true).Live,"Shutdown, failure and disabled state override success");
  check(!Sample.Parse(sample.Replace("evals=1210","evals=34"),true,true).Measurable,"Mixed menu interval excluded");
  var tune=new Tune{Target=60};
  check(tune.Record(sm,"621.47","one")&&!tune.Record(sm,"621.47","one")&&tune.Recommendation(p,"621.47")==null,"Reject repeated interval and one-sample tuning");
  check(tune.Record(sm,"621.47","two")&&tune.Recommendation(p,"621.47")?.Resolution=="1080p"&&tune.Recommendation(p,"617.42")==null,"Tune down under target and isolate driver results");
  check(Tune.Preset("Auto Detect",p,gpu.Name).Passes==2&&Tune.Preset("Cinematic",p,gpu.Name).Passes==4,"GPU presets");
  var now=DateTime.UtcNow;var w=new Watch{Start=now};var notLive=sm with{Live=false};
  check(w.Check(notLive,true,now.AddSeconds(100),now)==null&&w.Check(notLive,true,now.AddSeconds(180),now.AddSeconds(170))==null&&w.Check(notLive,true,now.AddSeconds(270),now)=="stalled","No early warning while shaders progress and detection of a later stall");
  check(w.Check(notLive,false,now.AddSeconds(300),now)=="early","Early exit offers recovery");
  var w2=new Watch();w2.Check(sm,true,now,now);check(w2.Check(notLive,false,now,now)=="finished","Verified session completes without false crash alert");
  var card=new Card(g.SteamId,ver);var encoded=JsonSerializer.Serialize(card);
  check(Card.Parse(encoded,g,cat).Settings.Versions?["ReShade"]=="6.8.0"&&!encoded.Contains(g.Dir),"Portable profile round trip");
  check(Denied(()=>Card.Parse(encoded.Replace("883710","730"),g,cat))&&Denied(()=>Card.Parse(encoded.Replace("\"Passes\":2","\"Passes\":99"),g,cat))&&Denied(()=>Card.Parse(encoded.Replace("\"GPU\":","\"Url\":\"http://bad/\",\"GPU\":"),g,cat))&&Denied(()=>Card.Repo("owner/../evil")),"Reject incompatible, unsafe or URL-bearing profiles");
  var zip=F("support.zip");
  Doctor.Support(zip,g,p,i,gpu,sm with{Evidence=@"C:\Users\PrivateUser\Secret.txt",Resolution="PersonalValue"},Doctor.Inspect(g,p,i,gpu));
  using(var file=ZipFile.OpenRead(zip)){
   var txt=string.Join("",file.Entries.Select(en=>{using var sr=new StreamReader(en.Open());return sr.ReadToEnd();}));
   check(file.Entries.Count==2&&txt.Contains("1211")&&!txt.Contains("PrivateUser")&&!txt.Contains("PersonalValue")&&!txt.Contains("Secret")&&!txt.Contains("DO NOT TOUCH"),"Support ZIP includes metrics and excludes raw private fields");
  }
  if(games.FirstOrDefault(x=>x.SteamId=="1326470") is Game sons&&File.Exists(Path.Combine(sons.Dir,"NVUnityPlugin.dll"))){
   var details=Info.Probe(sons,new());
   if(Disk.Tail(Path.Combine(sons.Dir,"ReShade.log")).Contains("api=d3d11 path=bridge"))check(details.Native&&details.Api=="DX11","Local Sons log identifies Unity native DX11 bridge");
  }
  foreach(var target in games.Where(q=>q.SteamId=="883710"||q.SteamId=="1326470")){
   var text=Disk.Tail(Path.Combine(target.Dir,"ReShade.log"),2000000);
   if(!text.Contains("feature 18 evaluation succeeded")||!text.Contains("trigger=shutdown"))continue;
   var session=Sample.Parse(text,false,true);
   check(!session.Live&&session.Evals>0&&session.Passes>0,"Closed real session treated as history for Steam "+target.SteamId);
   var lines=text.Split('\n');var pos=Array.FindLastIndex(lines,x=>x.Contains("NR-VERDICT")&&x.Contains("trigger=interval")&&x.Contains("state=ENGAGED"));
   if(pos>0){
    var rows=Enumerable.Range(1,pos).Where(k=>lines[k].Contains("NR-VERDICT")&&lines[k].Contains("trigger=interval")).Select(k=>Sample.Parse(string.Join('\n',lines.Take(k+1)),true,true)).Where(x=>x.Live).ToList();
    if(rows.Count>0)check(rows.Any(x=>x.Passes>0&&x.Cost!=""&&x.Resolution.Contains("→")),"Replay detects active measurement in Steam "+target.SteamId);
   }
  }
  var replay=Path.Combine(root,"stale-record");Directory.CreateDirectory(replay);
  var trial=new Game(Path.Combine(replay,"mock.exe"),"Recovery","Steam","883710");File.WriteAllText(trial.Exe,"Test stub");
  var log=Path.Combine(replay,"ReShade.log");var cfg=Path.Combine(replay,"dlss5-feed.cfg");
  File.WriteAllText(cfg,"pre-existing");
  using(var firstInstall=new Plan(trial,p,i)){
   await firstInstall.Prepare(canned,_=>{},default);firstInstall.Commit();
   var d=Plan.Latest(trial)!;var record=Path.Combine(d,"journal.json");
   var source=Disk.Read<Journal>(record)!;
   var real=Disk.Hash(firstInstall.To("dxgi.dll"));
   var old=source with{Changes=source.Changes.Select(c=>c.Rel=="dxgi.dll"?c with{After="3077D9683D2A567DC86C2D936D817B6E9CB7BDD31F060EB8223F6ABD6ADDC75B"}:c).ToList()};
   Disk.Save(record,old);File.WriteAllText(log,"generated after installation");
   Plan.ProxyChoice? approval=null;
   try{Plan.Undo(trial,true);}catch(Plan.ProxyReview review){approval=review.Choice;}
   check(approval is {Expected:"6.9.0",Found:"6.8.0"}&&Disk.Hash(firstInstall.To("dxgi.dll"))==real&&File.Exists(log),"Mismatched ReShade build needs explicit review before writes");
   check(Denied(()=>Plan.Undo(trial,false)),"Single-step undo never auto-accepts a changed DLL");
   var proxy=firstInstall.To("dxgi.dll");var held=Path.Combine(replay,"held.bin");File.Move(proxy,held);File.WriteAllText(proxy,"Unrelated hook");
   check(Denied(()=>Plan.Undo(trial,true,approval))&&File.ReadAllText(proxy)=="Unrelated hook","Changed file after review blocks recovery");
   File.Move(held,proxy,true);Plan.Undo(trial,true,approval);
   check(!File.Exists(proxy)&&Directory.EnumerateFiles(d,"dxgi.dll.bak",SearchOption.AllDirectories).Any(x=>Disk.Hash(x)==real),"Approved alternate ReShade archived byte for byte");
   check(File.ReadAllText(cfg)=="pre-existing"&&!File.Exists(log)&&Directory.EnumerateFiles(d,"generated-*-ReShade.log.bak").Any(x=>File.ReadAllText(x)=="generated after installation"),"Generated logs archived and pre-existing config preserved");
   using var again=new Plan(trial,p,i);await again.Prepare(canned,_=>{},default);again.Commit();Plan.Undo(trial,true);
   check(Plan.Latest(trial)==null&&Directory.EnumerateFiles(replay,"*",SearchOption.AllDirectories).Count()==2,"Repeat installation and full restore leave a clean test target");
  }
  Directory.Delete(Disk.Data("verified",g.Key),true);
 }
}

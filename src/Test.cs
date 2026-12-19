namespace SlingNR;
static partial class Tests{
 public static async Task<int> Run(){
  var sandbox=Path.Combine(AppContext.BaseDirectory,"Test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(sandbox);
  var result=Path.Combine(AppContext.BaseDirectory,"Test-results.txt");
  File.WriteAllText(result,"SlingNR   "+DateTime.Now+"\n");
  void Log(string message)=>File.AppendAllText(result,message+"\n");
  void Check(bool ok,string text){if(!ok)throw new Exception(text);Log("PASS   "+text);}
  try{
   Log(Gpu.Read().ToString());
   var games=Library.Scan(new Settings());
   foreach(var g in games)try{var i=Info.Probe(g,new());Log(g.Name+" | "+g.Short+" | "+i.Api+" "+i.Bits+(i.Protected?" protected":""));}catch(Exception e){Log(e.Message);}
   var cat=await Catalog.Load().Refresh(default);Log("Live refresh: "+string.Join(", ",cat.Items.DistinctBy(x=>x.Id).Select(x=>x.Id+" "+x.Version))+"  "+string.Join("\n",cat.Errors));
   foreach(var a in Catalog.Seed){
    
    await Web.Download(a,x=>{if(x.StartsWith("Verifying"))Log(x);},default);
   }
   foreach(var mode in new[]{"DX12","DX11","DX9","Native"}){
    string path=Path.Combine(sandbox,mode);Directory.CreateDirectory(path);
    var g=new Game(Path.Combine(path,"mock.exe"),"Test");File.WriteAllText(g.Exe,"Test only");
    File.WriteAllText(Path.Combine(path,"ReShade.ini"),"[GENERAL]\r\nOther=Kept\r\n");
    var p=new Profile("Pinned set",2,"1440p",mode=="Native"?"DX12":mode,mode=="Native"?"Native DLSS":"Feeder");
    var i=new Info(mode=="DX9"?32:64,p.Api,"test",mode=="Native",false,mode=="DX9",[]);
    using var plan=new Plan(g,p,i);
    await plan.Prepare(cat,_=>{},default);Log(plan.Commit());
    Check(File.ReadAllText(plan.To("ReShade.ini")).Contains("Other=Kept"),mode+" merge");
    Check(Plan.Addon(plan.To("dxgi.dll")),mode+" ReShade addon exports");
    if(mode!="Native")Check(File.ReadAllText(plan.To("ReShadePreset.ini")).Contains("DLSS5_MV_PROVIDER=5"),mode+" motion provider");
    else Check(!File.Exists(plan.To("nvngx_dlss.dll"))&&!File.Exists(plan.To("dlss5-feed.addon64")),"Native game SR preserved");
    if(i.Host)Check(Info.Arch(plan.To("d3d9.dll"))==32&&Info.Arch(plan.To("host64/dxgi.dll"))==64,"DX9 x86 to x64 host");
    plan.PinCurrent("Test only");
    using var redo=new Plan(g,p with{Passes=3,Channel="Keep installed"},i);
    await redo.Prepare(cat,_=>{},default);redo.Commit();
    Check(File.ReadAllText(redo.To(i.Host?"host64/ReShade.ini":"ReShade.ini")).Contains("NRPasses=3"),mode+" three-pass configuration");
    using var pin=new Plan(g,p with{Channel="Local snapshot"},i);
    await pin.Prepare(cat,_=>{},default);pin.Commit();
    Check(File.ReadAllText(pin.To(i.Host?"host64/ReShade.ini":"ReShade.ini")).Contains("NRPasses=2"),mode+" snapshot recovery");
    Plan.Restore(g,Plan.Latest(g)!);Plan.Restore(g,Plan.Latest(g)!);Plan.Restore(g,Plan.Latest(g)!);
    Check(File.ReadAllText(plan.To("ReShade.ini"))=="[GENERAL]\r\nOther=Kept\r\n"&&Directory.GetFiles(path,"*",SearchOption.AllDirectories).Length==2,mode+" complete rollback");
   }
   var re=games.FirstOrDefault(g=>g.SteamId=="883710");
   if(re!=null&&File.Exists(Path.Combine(re.Dir,"ReShade.ini"))&&File.Exists(Path.Combine(re.Dir,"ReShadePreset.ini"))){
    var path=Path.Combine(sandbox,"RE2-profile");Directory.CreateDirectory(path);
    var fake=new Game(Path.Combine(path,"test.exe"),"RE2 fixture","Steam","883710");File.WriteAllText(fake.Exe,"Stub");
    var selected=new Profile("Stable",2,"1440p","DX12","Feeder");
    var i=new Info(64,"DX12","test",false,false,false,[]);
    using var plan=new Plan(fake,selected,i);
    foreach(var name in new[]{"ReShade.ini","ReShadePreset.ini"})File.Copy(Path.Combine(re.Dir,name),plan.To(name));
    var before=Disk.Hash(plan.To("ReShade.ini"));
    await plan.Prepare(cat,_=>{},default);
    plan.Commit();
    var ini=new Ini(plan.To("ReShade.ini"));
    var preset=new Ini(plan.To("ReShadePreset.ini"));
    Check(Disk.VersionOf(plan.To("dxgi.dll")).StartsWith("6.8.0.")&&ini.Get("ADDON","DisabledAddons").Contains("Effect Runtime Sync")&&Plan.Release(cat,"ReShade",fake,i,selected with{Channel="Preview"}).Version==cat.Pick("ReShade","Preview").Version,"RE2 stable compatibility and independent preview channel");
    Check(ini.Get("RenoDX.DLSS5","NRPasses")=="2"&&ini.Get("RenoDX.DLSS5","NRResolutionScale")=="0.666667"&&preset.Get("DLSS5_Feed.fx","PreprocessorDefinitions").Contains("DLSS5_MV_PROVIDER=5")&&!preset.Get("","Techniques").Contains("Lumenite_Kernel"),"Existing RE2 preset migration on a private copy");
    Plan.Restore(fake,Plan.Latest(fake)!);
    Check(Disk.Hash(plan.To("ReShade.ini"))==before,"Existing RE2 preset byte-for-byte restore");
   }
   var good="feature 18 evaluation succeeded (count=1, NR input 2560x1440 (guides 3840x2160), output 3840x2160, 2 stack pass(es) [native])\nNR-VERDICT v3 state=ENGAGED evals=1\nNR-VERDICT v3 state=ENGAGED evals=420 build=v10.8.0\n";
   Check(Sample.Parse(good,true,true).Live&&!Sample.Parse(good,false,true).Live&&!Sample.Parse(good,true,false).Live&&!Sample.Parse(good+good.Split('\n')[2],true,true).Live&&!Sample.Parse(good.Replace("succeeded","intercepted"),true,true).Live,"Reject stale, idle, intercepted and stalled counters");
   bool block=false;try{Plan.Safe(sandbox,"../escape");}catch{block=true;}Check(block,"Reject traversal");
   await StoreChecks(sandbox,cat,Check);
   await Extra(sandbox,cat,games,Check);
   foreach(var d in Directory.GetDirectories(sandbox)){
    var testGame=new Game(Path.Combine(d,"mock.exe"),"Test");
    var snap=Disk.Data("snapshots",testGame.Key);
    if(Directory.Exists(snap))Directory.Delete(snap,true);
    var vault=Plan.Vault(testGame);if(Directory.Exists(vault))Directory.Delete(vault,true);
   }
   Directory.Delete(sandbox,true);Log("ALL TESTS PASSED");return 0;
  }catch(Exception e){Log(e.ToString());return 1;}
 }
}






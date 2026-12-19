using System.Windows.Controls;
namespace SlingNR;
public partial class MainWindow{
 void Install(object sender,RoutedEventArgs e)=>_=Apply(true,false);
 async void Fix(object sender,RoutedEventArgs e){
  if(selected is not Game g||busy||info is not Info i)return;
  if(Plan.Paused(g)){Vanilla(sender,e);return;}
  if(Plan.Latest(g) is string path&&Disk.Read<Journal>(Path.Combine(path,"journal.json"))?.State=="pending"){Restore(sender,e);return;}
  if(failure!=null&&!Disk.Running(g)&&g.HasMod&&failure.StartsWith("No verified frames")){OfferFallback(g,failure);return;}
  var chosen=page==0?profile with{Channel="Stable",Versions=null}:profile;
  await Apply(false,true,chosen);
 }
 async Task Apply(bool play,bool repair,Profile? custom=null,bool verified=false){
  if(busy||selected is not Game g||info==null)return;
  var route=CurrentRoute(g);
  if(route.External)play=false;
  var p=custom??profile;
  repairing=repair;failure=null;Busy(true);cancel=new();bool ok=false;
  var ct=cancel.Token;
  try{
   Say("Checking the game, graphics files and backup history…");
   var i=await Task.Run(()=>Info.Probe(g,p));using var plan=new Plan(g,p,i){VerifiedPin=verified};
   var findings=await Task.Run(()=>Doctor.Inspect(g,p,i,gpu));ct.ThrowIfCancellationRequested();
   var summary=string.Join("\n\n",findings.OrderByDescending(m=>m.Stop).Select(m=>"•  "+m.Text));
   if(findings.Any(m=>m.Stop)){
    failure=findings.First(m=>m.Stop).Text;Say(failure);Report("Review this game",summary+"\n\nNo game files were changed.");return;
   }
   if(repair&&!verified&&findings.Count>0&&!Report("What we found",g.Name+"\n\n"+summary+"\n\nNext, SlingNR will prepare a repair for review. Nothing in the game folder changes until you confirm.","Prepare repair"))return;
   if(p.Channel!="Local snapshot"&&p.Channel!="Pinned set"){
    while(refreshing)await Task.Delay(100,ct);
    if((DateTime.Now-catalog.Checked).TotalMinutes>30){Say("Checking for the newest releases…");catalog=await catalog.Refresh(ct);ShowSync();}
   }
   await Task.Run(()=>plan.Prepare(catalog,t=>Dispatcher.Invoke(()=>Say(t)),ct));ct.ThrowIfCancellationRequested();
   CancelBtn.Visibility=Visibility.Collapsed;
   string details=g.Exe+"\n"+plan.Label+"\n\n"+string.Join("\n",plan.Notes)+"\n\n"+string.Join("\n",plan.Files.Select(f=>(f.After==null?"Remove":f.Before==null?"Add":"Replace")+"   "+f.Rel));
   if(plan.Files.Count==0){
    if(!play){Report("Already configured","The selected files match the plan. Launch the game and play for a couple of minutes to verify processing.\n\n"+summary+"\n\n"+details);Say("No changes needed.");return;}
   }else{
    var txt=g.Name+"\n"+g.Exe+"\n\n"+
     (route.External?route.Help+"\n\n":"Launch via "+route.Label+"\n\n")+(p.Channel=="Local snapshot"?"Recover the saved setup.":$"{p.Passes} pass(es)   •   {p.Resolution} at 4K   •   {i.Api}\n"+(i.Feeder(p)?"Frame data supplied by Feeder.":"Enable DLSS in the game. The original upscaler stays in place."))+
     $"\n\nSlingNR will back up and verify {plan.Files.Count} file changes. Keep the SlingData folder for recovery. Your saves are outside this plan."+
     (g.HasMod&&Plan.Latest(g)==null?"\n\nAn existing setup was found. Restore will return to that setup. Keep your previous installer's backups.":"")+
     (catalog.Errors.Count>0&&p.Channel!="Local snapshot"?"\n\nSome sources did not respond. Using available releases.":"")+
     (p.Channel=="Preview"?"\n\nPreview may use experimental releases and bypass compatibility pins.":"")+
     (plan.Notes.Any(x=>x.Contains("two consumers"))?"\n\nDisable the game's own DLSS to avoid double processing.":"")+
     (findings.Any(x=>x.Code=="input-hook")?"\n\nA VR or input hook is installed. Check for conflicts before continuing.":"")+
     "\n\nUse only with offline games that permit mods.";
    if(!Report(repair?"Repair this installation":"Ready to install",txt,play?"Install & Play":"Back up & apply",("File details",()=>Report("Planned changes",details)))){Say("Canceled. Game files unchanged.");return;}
   }
   committing=true;Say("Backing up and verifying changes…");string msg=await Task.Run(plan.Commit);
   if(p.Channel=="Local snapshot"){p=ReadProfile(g);mode="Custom";}
   if(custom!=null||verified)mode="Custom";
   profile=p;cfg.Profiles[g.Key]=p;cfg.Presets[g.Key]=mode;cfg.Save();
   SetProfile(p,mode);sample=null;ShowSample(null);ok=true;Say(msg+" Launch to verify.");
  }catch(OperationCanceledException){Say("Canceled or timed out. No game changes.");}
  catch(Exception ex){failure=ex.Message;Say(ex.Message);RefreshEasy();Report("Installation stopped",ex.Message+"\n\nCheck Diagnostics. If there is an interrupted change, undo it before trying again. Keep SlingData for recovery.");}
  finally{committing=false;Busy(false);repairing=false;}
  if(ok&&route.External)StoreInstructions(g,route);
  else if(ok&&play)Launch(this,new RoutedEventArgs());
 }
 void Restore(object sender,RoutedEventArgs e)=>_=Recover(false,false);
 void Panic(object sender,RoutedEventArgs e)=>_=Recover(true,false);
 void Vanilla(object sender,RoutedEventArgs e){if(selected!=null)_=Recover(false,!Plan.Paused(selected));}
 async Task Recover(bool all,bool pause){
  if(busy||selected is not Game g||info is not Info i)return;
  var dirs=Plan.Active(g).ToArray();if(dirs.Length==0){Say("This copy has no backup for the selected game.");return;}
  bool resume=!all&&!pause&&Plan.Paused(g);
  var title=all?"Restore Original Game":pause?"Pause SlingNR":resume?"Resume SlingNR":"Undo last change";
  if(!Report(title,g.Name+"\n"+g.Dir+"\n\n"+(all?$"Undo all {dirs.Length} tracked change(s), newest first. This returns the game to the state before this copy of SlingNR first changed it. Earlier mods may still be present.":pause?"Temporarily restore the files from before SlingNR. Use Resume SlingNR to return to your current setup.":resume?"Bring back the files saved when you paused.":"Restore the state before the latest change.")+"\n\nClose the game first. Later settings and tracked mod logs are archived with your backups. Game saves and other files stay in place.",title))return;
  repairing=true;Busy(true);committing=true;CancelBtn.Visibility=Visibility.Collapsed;
  try{
   try{await Task.Run(()=>{if(pause){using var plan=new Plan(g,profile,i);plan.Pause();}else Plan.Undo(g,all);});}
   catch(Plan.ProxyReview review){
    if(!Report("ReShade version mismatch",review.Message,"Archive & restore")){Say("Canceled. No game files changed.");return;}
    await Task.Run(()=>Plan.Undo(g,all,review.Choice));
   }
   cfg.Profiles.Remove(g.Key);cfg.Presets.Remove(g.Key);cfg.Save();watchers.Remove(g.Key);
   failure=null;sample=null;var p=ReadProfile(g);SetProfile(g.HasMod?p:Tune.Preset("Auto Detect",p,gpu.Name),g.HasMod?"Custom":"Auto Detect");ShowSample(null);
   Say(pause?"Paused. Choose Resume SlingNR in Tools to bring it back.":"Restored and verified.");
  }catch(Exception ex){Report("Restore stopped",ex.Message);Say(ex.Message);}
  finally{committing=false;Busy(false);repairing=false;}
 }
 void VaultFolder(object sender,RoutedEventArgs e){if(selected is Game g){Directory.CreateDirectory(Plan.Vault(g));Disk.Open(Plan.Vault(g));}}
 void ManualPin(object sender,RoutedEventArgs e){if(selected is Game g&&info is Info i)PinSetup(g,profile,i);}
 void LastGood(object sender,RoutedEventArgs e){
  if(selected is not Game g||Plan.GoodPath(g) is not string dir||Disk.Read<Pin>(System.IO.Path.Combine(dir,"set.json")) is not Pin pin)return;
  if(Report("Last known good",pin.Description+"\n"+pin.Created.ToString("g")+"\n\nRestore the verified files and settings saved after that session?","Review recovery"))_=Apply(false,true,new Profile("Local snapshot",2,"1440p",pin.Api,pin.Feed?"Feeder":"Native DLSS",pin.Helper),true);
 }
 readonly Dictionary<string,(Watch Watch,Info Info,Profile Profile)> watchers=new();
 readonly Dictionary<string,Sample> successes=new();
 void StartWatch(Game g,Info i){
  successes.Remove(g.Key);watchers[g.Key]=(new Watch(),i,profile);
 }
 async Task Observe(Game g,Info i,Sample sm){
  overlay?.Display(g,sm,gpu,i.Protected);
  if(i.Protected||busy||Previewing)return;
  if(!watchers.ContainsKey(g.Key)&&sm.Running&&g.HasMod)StartWatch(g,i);
  if(!watchers.TryGetValue(g.Key,out var row))return;
  var w=row.Watch;
  var path=System.IO.Path.Combine(g.Dir,i.Host?"host64":"","ReShade.log");
  var active=sm.Running||Disk.Running(g);
  if(sm.Live){
   failure=null;
   successes[g.Key]=sm;
   if(Tuner(g).Record(sm,gpu.Driver,w.Start.Ticks.ToString()))cfg.Save();
  }
  var status=w.Check(sm,active,DateTime.UtcNow,File.GetLastWriteTimeUtc(path));if(status==null)return;
  if(w.Complete)watchers.Remove(g.Key);
  if(status=="finished"){
   var crash=System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!,"RenoDX-DLSS5-crash.log");
   var tail=Disk.Tail(crash,12000);
   if(File.GetLastWriteTimeUtc(crash)>=w.Start&&tail.Contains("ends=logged")&&!tail.Contains("shutdown:end")){
    failure="The last session ended without a clean shutdown. Check for a crash before changing settings.";RefreshEasy();OfferFallback(g,failure);return;
   }
   if(successes.TryGetValue(g.Key,out var success)&&Plan.Latest(g)!=null){
    var actual=ReadProfile(g);
    var saved=actual with{Api=row.Info.Api,Route=row.Info.Feeder(row.Profile)?"Feeder":"Native DLSS",Helper=row.Info.Host};
    if(actual.Passes==success.Passes&&Tune.Scale(success.Scale)==actual.Resolution&&sm.Evals>=success.Evals&&sm.Passes==success.Passes&&sm.State=="Last session"&&File.GetLastWriteTimeUtc(path)>=w.Start){
     Busy(true);committing=true;CancelBtn.Visibility=Visibility.Collapsed;
     try{
      var id=$"{g.Name} • {gpu.Name} • {gpu.Driver} • {success.Build} • {actual.Passes} passes • {actual.Resolution}";
      using var plan=new Plan(g,saved,row.Info);
      var prior=Plan.GoodPath(g);
      if(prior==null||Disk.Read<Pin>(System.IO.Path.Combine(prior,"set.json"))?.Description!=id)
       await Task.Run(()=>plan.PinCurrent(id,true));
      Say("A verified setup is available in Tools → Last known good.");
     }catch(Exception ex){Say("Could not save a verified setup. "+ex.Message);}
     finally{committing=false;Busy(false);}
    }
   }
   var tune=Tuner(g);
   if(tune.Adaptive&&tune.Recommendation(profile,gpu.Driver) is Profile pick&&(pick.Passes!=profile.Passes||pick.Resolution!=profile.Resolution)){
    SetProfile(pick);cfg.Profiles[g.Key]=pick;cfg.Presets[g.Key]="Custom";cfg.Save();
    Say($"Adaptive recommendation for next launch • {pick.Passes} pass(es), {pick.Resolution} at 4K. Choose Apply & Play to review.");
   }
   return;
  }
  var reason=status=="early"?"The game closed before processing was verified. It may have exited normally or crashed.":status=="missing"?"The game process was not detected. Check the selected game EXE and store client.":"No verified frames yet. Startup may be stuck. You can keep waiting while shaders compile.";
  failure=reason;RefreshEasy();Say(reason);
  if(active||status=="missing")return;
  OfferFallback(g,reason);
 }
 void OfferFallback(Game g,string why){
  var options=new List<(string,Action)>();
  void Later(Action a)=>Dispatcher.BeginInvoke(a);
  if(Plan.GoodPath(g)!=null)options.Add(("Last good",()=>Later(()=>LastGood(this,new()))));
  if(Plan.Latest(g)!=null)options.Add(("Restore",()=>Later(()=>Panic(this,new()))));
  var p=profile with{Channel="Pinned set",Versions=null,Passes=1,Resolution="1080p"};
  if(profile.Channel!="Pinned set"||profile.Passes!=1||profile.Resolution!="1080p")options.Add(("Try safer settings",()=>Later(()=>_=Apply(true,true,p))));
  else if(info is Info i&&!Plan.Re2(g,i)&&i.Api!="Vulkan"&&profile.Versions?.ContainsKey("ReShade")!=true){
   options.Add(("Try ReShade 6.8",()=>Later(()=>_=Apply(true,true,p with{Versions=new(){{"ReShade","6.8.0"}}}))));
  }
  Report("Startup needs attention",why+"\n\nEnable DLSS in native games. The safer option uses the bundled version list and one pass at half resolution. If that also fails, restore the previous files. No changes are made while the game is running.",null,options.ToArray());
 }
}

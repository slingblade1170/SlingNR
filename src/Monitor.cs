using System.Globalization;
namespace SlingNR;
record Proof(string Game,string Driver,string Version,string Resolution,int Passes,long Evals,DateTime When);
record Sample(string State,long Evals,string Rate,string Resolution,int Passes,string Build,string Reason,bool Live,string Evidence,string Cost="",bool Running=false,string Scale="",string Bridge="",string Window="",bool Measurable=false){
 public static Sample Parse(string log,bool running,bool fresh,string feed=""){
  static Match Last(string s,string pattern){var a=Regex.Matches(s,pattern,RegexOptions.IgnoreCase|RegexOptions.Multiline);return a.Count==0?Match.Empty:a[^1];}
  var begin=log.LastIndexOf("Initializing crosire",StringComparison.OrdinalIgnoreCase);
  if(begin>0)log=log[begin..];
  var eval=Last(log,@"feature 18 evaluation succeeded[^\r\n]*");
  var dimensions=Last(eval.Value,@"input (\d+x\d+).*?output (\d+x\d+), (\d+) stack");
  var verdicts=Regex.Matches(log,@"NR-VERDICT [^\r\n]*?state=(\w+)[^\r\n]*? evals=(\d+)[^\r\n]*");
  var latest=verdicts.Count>0?verdicts[^1]:Match.Empty;
  long.TryParse(latest.Groups[2].Value,out long count);
  long prev=0;if(verdicts.Count>1)long.TryParse(verdicts[^2].Groups[2].Value,out prev);
  var rate=Last(log,@"telemetry t=[^\r\n]*?fps=([\d.]+)[^\r\n]*?nr\[evals=(\d+)");
  var activeRates=Regex.Matches(log,@"telemetry t=[^\r\n]*?fps=([\d.]+)[^\r\n]*?nr\[evals=(\d+)").Where(m=>long.TryParse(m.Groups[2].Value,out long frames)&&frames>=100).ToList();
  string fps=!running&&activeRates.Count>0?activeRates[^1].Groups[1].Value:rate.Groups[1].Value;
  if(fps==""&&feed!="")fps=Last(feed,@"\(([\d.]+) fps\)").Groups[1].Value;
  var dims=dimensions.Success?dimensions.Groups[1].Value+" → "+dimensions.Groups[2].Value:"";
  int.TryParse(dimensions.Groups[3].Value,out int passes);
  var settings=Last(log,@"NR effective settings:[^\r\n]*?passes=(\d+)[^\r\n]*?resolution_scale=([\d.]+)");
  if(settings.Success&&settings.Index>eval.Index&&int.TryParse(settings.Groups[1].Value,out int active))passes=active;
  var ver=Last(latest.Value,@"build=v?([0-9.\-a-z]+)").Groups[1].Value;
  var evidence=eval.Value+"\n"+settings.Value+"\n"+latest.Value;
  var error=Last(log,@"(?:feature 18[^\r\n]*?failed|NR-VERDICT [^\r\n]*state=(?:FAULTED|FAILED)|Failed to compile[^\r\n]*DLSS5_Feed)[^\r\n]*");
  bool failed=error.Success&&error.Index>eval.Index;
  bool ok=eval.Success&&count>0&&latest.Groups[1].Value=="ENGAGED"&&!failed;
  bool rising=verdicts.Count>=2&&count>prev&&rate.Groups[2].Value!="0";
  var cost=Last(!running&&activeRates.Count>0&&rate.Index>activeRates[^1].Index?log[..rate.Index]:log,@"NR cost: gpu_ms=([\d.]+)");
  var interval=Last(log,@"telemetry t=([\d.]+)s win=([\d.]+)s presents=(\d+)[^\r\n]*?nr\[evals=(\d+)");
  bool measurable=interval.Success&&double.TryParse(interval.Groups[2].Value,CultureInfo.InvariantCulture,out var win)&&win>=20
   &&long.TryParse(interval.Groups[3].Value,out var presents)&&long.TryParse(interval.Groups[4].Value,out var frames)&&frames>=100&&frames>=presents*.85
   &&(settings.Index<interval.Index||!settings.Success)&&latest.Index>interval.Index&&latest.Value.Contains("trigger=interval");
  var scale=settings.Groups[2].Value;
  var route=Last(latest.Value,@"api=(\w+) path=(\w+)").Groups[2].Value;
  bool live=ok&&rising&&running&&fresh&&!latest.Value.Contains("trigger=shutdown")&&!(settings.Success&&settings.Index>latest.Index&&settings.Value.Contains("enabled=0"));
  string state=live?"Verified live":!running?ok?"Last session":"Offline":failed?"Check log":!fresh?"Waiting for data":ok?"No new frames":"Waiting for NR";
  string reason=live?"NGX feature 18 succeeded and the evaluation count is rising.":!running?ok?"History only. FPS is the last active interval. Launch the game to verify again.":"Launch the game and leave it in focus for at least 60 seconds.":failed?error.Value:!fresh?"Waiting for fresh RenoDX telemetry from this process.":!eval.Success?"Waiting for a successful NGX feature 18 evaluation.":"Waiting for the next increase in processed frames. Keep the game in focus.";
  return new(state,count,fps,dims,passes,ver,reason,live,evidence,cost.Groups[1].Value,running,scale,route,interval.Groups[1].Value,measurable);
 }
 public static Sample Read(Game g,Info info)=>FromDirectory(g,info,info.Host?Path.Combine(g.Dir,"host64"):g.Dir);
 internal static Sample FromDirectory(Game g,Info info,string dir){
  var path=Path.Combine(dir,"ReShade.log");
  var time=File.GetLastWriteTimeUtc(path);
  string log=Disk.Tail(path,2_000_000);
  var session=Disk.Tail(Path.Combine(dir,"RenoDX-DLSS5-crash.log"),6000);
  var id=Regex.Matches(session,@"\[session\].*?pid=(\d+)").LastOrDefault()?.Groups[1].Value;
  bool running=false,fresh=false;
  var name=info.Host?"dlss5-feed-host64":Path.GetFileNameWithoutExtension(g.Exe);
  foreach(var p in Process.GetProcessesByName(name)){
   using(p)try{
    if(!string.Equals(p.MainModule?.FileName,info.Host?Path.Combine(dir,"dlss5-feed-host64.exe"):g.Exe,StringComparison.OrdinalIgnoreCase))continue;
    running=true;fresh=time>=p.StartTime.ToUniversalTime()&&log.Contains(p.MainModule!.FileName,StringComparison.OrdinalIgnoreCase)&&DateTime.UtcNow-time<TimeSpan.FromSeconds(50)&&(id==null||p.Id.ToString()==id);
   }catch{}
  }
  // Some restricted sessions cannot enumerate the game. Never label old counters live.
  var stamps=Regex.Matches(log,@"(?m)^(\d\d:\d\d:\d\d):\d+ .+?NR-VERDICT");
  if(stamps.Count>0&&TimeSpan.TryParse(stamps[^1].Groups[1].Value,out var tod)){
   var lag=(DateTime.Now.TimeOfDay-tod).TotalSeconds;
   if(lag< -43200)lag+=86400;if(lag>50||lag< -2)fresh=false;
  }
  if(stamps.Count==0)fresh=false;
  var result=Parse(log,running,fresh,Disk.Tail(Path.Combine(g.Dir,"dlss5-feed.log"),15000));
  if(result.Evals==0&&DateTime.UtcNow-time>TimeSpan.FromSeconds(150)&&log.TrimEnd().Split('\n').Last().Contains("IDXGISwapChain::ResizeBuffers")&&log.Contains("presents=1 ")){
   return result with{State=running?"Startup stalled":"Last start incomplete",Reason="Log stopped at display resize before neural evaluation. Close the game and review Diagnostics.",Evidence=result.Evidence+"\n"+log.TrimEnd().Split('\n').Last()};
  }
  if(running&&!result.Live&&result.Evals==0&&DateTime.UtcNow-time<TimeSpan.FromSeconds(60)&&Regex.IsMatch(log,@"(?i)compiling|compiled|shader cache"))return result with{Reason="Shaders may still be compiling. Keep the game in focus. The first start can take several minutes."};
  return result;
 }
}
record Gpu(string Name,string Driver,string Vram,string Busy){
 public static Gpu Read(){
  try{
   var cmd=new[]{Path.Combine(Environment.SystemDirectory,"nvidia-smi.exe"),Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),@"NVIDIA Corporation\NVSMI\nvidia-smi.exe")}.First(File.Exists);
   using var p=Process.Start(new ProcessStartInfo(cmd,"--query-gpu=name,driver_version,memory.used,memory.total,utilization.gpu --format=csv,noheader,nounits"){CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true})!;
   if(p.WaitForExit(3500)&&p.ExitCode==0){
    var a=p.StandardOutput.ReadLine()!.Split(',',StringSplitOptions.TrimEntries);return new(a[0].Replace("NVIDIA GeForce ",""),a[1],$"{double.Parse(a[2])/1024:F1} / {Math.Round(double.Parse(a[3])/1024)} GB",a[4]+"%");
   }
  }catch{}return new("GPU unavailable","—","—","—");
 }
}






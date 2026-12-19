using System.IO.Compression;
namespace SlingNR;
record Finding(string Code,string Text,bool Stop=false);
static class Doctor{
 public static List<Finding> Inspect(Game g,Profile p,Info i,Gpu gpu){
  var notes=new List<Finding>();
  void Add(string code,string text,bool stop=false)=>notes.Add(new(code,text,stop));
  string FileAt(string file)=>Path.Combine(g.Dir,file);
  string Nr(string file)=>Path.Combine(g.Dir,i.Host?"host64":"",file);
  var shader=FileAt("reshade-shaders/Shaders/DLSS5_Feed.fx");
  string log=Disk.Tail(Nr("ReShade.log"),1400000);
  var last=Plan.Latest(g);
  if(last!=null&&Disk.Read<Journal>(Path.Combine(last,"journal.json"))?.State=="pending")Add("interrupted","An earlier installation was interrupted. Undo the last change in Tools first.",true);
  if(Plan.Paused(g))Add("paused","Resume the paused installation from Tools before repairing.",true);
  if(Plan.Guard(g,p,i) is string guard)Add("unsupported",guard,true);
  if(Plan.Conflict(g,i,p) is string conflict)Add("conflict",conflict,true);
  if(Disk.Running(g))Add("running","Close the game before applying repairs.",true);
  if(File.Exists(FileAt("dinput8.dll")))Add("input-hook","An input or VR mod may affect startup. SlingNR will leave it alone.");
  if(!i.Feeder(p)&&!i.Native)Add("native-unconfirmed","Native DLSS support was not detected. Consider Auto or Feeder.");
  if(i.Native&&!i.Feeder(p))Add("native","Turn on DLSS in the game. Its native upscaler and ray reconstruction libraries will be left alone.");
  if(!i.Native&&File.Exists(FileAt("nvngx_dlss.dll")))Add("loose-sr","A loose NVIDIA library does not prove the game has native DLSS.");
  if(Plan.Re2(g,i))Add("re2","RE2 DX12 can stall on the first display resize. The stable plan uses ReShade 6.8.0 and disables Effect Runtime Sync.");
  var hook=i.Api=="Vulkan"?Plan.VulkanPath(i.Bits):FileAt("dxgi.dll");
  if(!Plan.Addon(hook))Add("reshade","The ReShade hook is missing or lacks add-on support.");
  if(!Plan.Stack(Nr("renodx-dlss5.addon64")))Add("consumer","A compatible multipass RenoDX add-on is missing.");
  if(i.Api=="DX11")Add("dx11","Current RenoDX handles DX11 translation internally. A second bridge is unnecessary.");
  foreach(var name in i.Feeder(p)?new[]{"nvngx_dlssnr.dll","nvngx_dlss.dll"}:new[]{"nvngx_dlssnr.dll"}){
   var file=Nr(name);if(!File.Exists(file))Add("missing-"+name,"Missing NVIDIA component "+name+".");
   else if(!Trust.Signed(file,"NVIDIA Corporation"))Add("signature-"+name,"Windows could not verify the NVIDIA signature on "+name+". Use Stable to replace it.");
  }
  if(i.Feeder(p)){
   var preset=new Ini(FileAt("ReShadePreset.ini"));
   var defs=preset.Get("DLSS5_Feed.fx","PreprocessorDefinitions")+","+new Ini(FileAt("ReShade.ini")).Get("GENERAL","PreprocessorDefinitions");
   var techniques=preset.Get("","Techniques");
   if(!File.Exists(FileAt(i.Bits==32?"dlss5-feed.addon32":i.Host?"dlss5-feed-helper.addon64":"dlss5-feed.addon64"))||!File.Exists(shader))Add("feed-files","The frame data provider is missing or incomplete.");
   if(!techniques.Contains("DLSS5_Feed@DLSS5_Feed.fx"))Add("feed-disabled","The Feed effect is off. Repair enables it.");
   if(defs.Contains("DLSS5_MV_PROVIDER=3")&&!Regex.IsMatch(techniques,@"(?i)Lumenite_Kernel@.*DLSS5_Feed@"))Add("motion","The old motion source requires Lumenite before Feed. Repair chooses built-in motion when supported.");
  }
  if(Regex.IsMatch(log,@"(?im)(failed to compile.*DLSS5_Feed|DLSS5_Feed.*error X\d+)"))Add("shader-failed","The last log reports a shader compilation failure. Check the shader files and preset.");
  if(Regex.IsMatch(log,@"(?im)no NGX module loaded|NGX.{0,30}(?:failed|unsupported)|feature 18 .*failed"))Add("ngx-error","The last log reports a neural runtime error. Check the driver, native DLSS setting and component versions.");
  if(log.TrimEnd().Split('\n').Last().Contains("IDXGISwapChain::ResizeBuffers")&&!log.Contains("evaluation succeeded"))Add("resize","The last log stopped at display resize. Try the compatibility build after closing the game.");
  if(gpu.Driver=="—")Add("gpu-unknown","GPU and driver details are unavailable. Hardware support is unconfirmed.");
  if(Regex.IsMatch(log,@"build=v?4\.7\b")&&Regex.IsMatch(gpu.Driver,@"^(616|617)\."))Add("legacy","Older RenoDX and driver combination. Try the pinned modern build before changing drivers.");
  return notes;
 }
 static string Field(string? v,string pattern)=>v!=null&&Regex.IsMatch(v,@"\A(?:"+pattern+@")\z")?v:"unknown";
 public static void Support(string path,Game g,Profile p,Info i,Gpu gpu,Sample sm,List<Finding> issues){
  var hardware=Regex.Match(gpu.Name,@"(?i)\b(?:RTX|GTX)\s?\d{3,4}(?:\s?(?:Ti|Super))?\b").Value;
  string V(string t)=>Field(t,@"\d{1,5}(?:\.\d{1,6}){1,5}");
  var prefix=i.Host?"host64/":"";
  var versions=new[]{"dxgi.dll","dlss5-feed.addon32","dlss5-feed.addon64","dlss5-feed-helper.addon64",prefix+"renodx-dlss5.addon64",prefix+"nvngx_dlssnr.dll",prefix+"nvngx_dlss.dll",prefix+"nvngx_dlssd.dll"}.ToDictionary(n=>n,n=>File.Exists(Path.Combine(g.Dir,n))?V(Disk.VersionOf(Path.Combine(g.Dir,n))):"absent");
  var data=new{App="2.1.0",Store=Field(g.Store,"Steam|Epic|GOG|Xbox PC|Ubisoft|EA|Manual"),Steam=Field(g.SteamId,@"[0-9]{2,10}"),GPU=hardware,Driver=V(gpu.Driver),Renderer=Field(i.Api,"DX9|DX11|DX12|Vulkan"),i.Bits,i.Native,i.Host,Feed=i.Feeder(p),PlannedPasses=p.Passes,PlannedScale=Field(p.Resolution,"1080p|1440p|1620p|Full"),Files=versions,Checks=issues.Select(x=>x.Code).Where(x=>Regex.IsMatch(x,@"^[a-z0-9_.-]{1,45}$"))};
  var log=new{SuccessfulEvaluation=sm.Evidence.Contains("evaluation succeeded"),sm.Live,sm.Evals,sm.Passes,Build=V(sm.Build),FPS=Field(sm.Rate,@"\d{1,4}(\.\d{1,3})?"),GpuMs=V(sm.Cost),Size=Field(sm.Resolution,@"\d{2,5}x\d{2,5} → \d{2,5}x\d{2,5}"),Route=Field(sm.Bridge,"inline|bridge|native")};
  using var archive=new ZipArchive(new FileStream(path,FileMode.CreateNew,FileAccess.Write),ZipArchiveMode.Create);
  void Entry(string name,object d){using var f=archive.CreateEntry(name).Open();JsonSerializer.Serialize(f,d,new JsonSerializerOptions{WriteIndented=true});}
  Entry("diagnostic.json",data);Entry("runtime-summary.json",log);
 }
}
record Card(string SteamId,Profile Settings,string GPU="",string Driver="",string Build="",double FPS=0,string Issue=""){
 public bool Valid(Game g,Catalog cat){
  if(Settings is not Profile p||p.Channel is not ("Stable" or "Pinned set" or "Keep installed" or "Preview")||p.Api is not ("Auto" or "DX9" or "DX11" or "DX12" or "Vulkan")||p.Route is not ("Auto" or "Feeder" or "Native DLSS")||p.Passes<1||p.Passes>4||!Tune.Scales.Contains(p.Resolution))return false;
  if(SteamId==null||SteamId.Length>0&&(!Regex.IsMatch(SteamId,@"\A[0-9]{2,10}\z")||SteamId!=g.SteamId))return false;
  if(Issue==null||Issue.Length>250||Issue.Any(char.IsControl)||!double.IsFinite(FPS)||FPS<0||FPS>2000)return false;
  if(new[]{GPU,Driver,Build}.Any(x=>x==null||!Regex.IsMatch(x,@"\A[a-zA-Z0-9 ._-]{0,42}\z")))return false;
  return p.Versions==null||p.Versions.All(k=>Tune.Versions.Contains(k.Key)&&cat.Items.Concat(Catalog.Seed).Any(x=>x.Id==k.Key&&x.Version==k.Value&&(!x.Preview||p.Channel=="Preview")));
 }
 public static Card Parse(string json,Game g,Catalog c){
  var opt=new JsonSerializerOptions{UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow,MaxDepth=6};
  if(json.Length>16384||JsonSerializer.Deserialize<Card>(json,opt) is not Card record||!record.Valid(g,c))throw new IOException("Incompatible profile. Check the game and available component versions.");
  return record;
 }
 public static string Repo(string value)=>Regex.IsMatch(value,@"\A[A-Za-z0-9][A-Za-z0-9-]{0,38}/[a-zA-Z0-9_-][a-zA-Z0-9._-]{0,99}\z")?value:throw new IOException("Enter a GitHub owner and repository, such as owner/project.");
}

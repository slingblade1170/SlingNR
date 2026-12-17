namespace SlingNR;
record Pin(string Key,string Description,string Api,bool Helper,bool Feed,DateTime Created,Dictionary<string,string?> Hashes);
partial class Plan{
 public static string? PinPath(Game g){
  var root=Disk.Data("snapshots",g.Key);
  return Directory.Exists(root)?Directory.EnumerateDirectories(root).Where(t=>File.Exists(Path.Combine(t,"set.json"))).OrderByDescending(t=>t).FirstOrDefault():null;
 }
 IEnumerable<string> Managed(){
  var h=Info.Host?"host64/":"";
  if(Info.Api!="Vulkan")yield return "dxgi.dll";
  if(Info.Api=="DX9"){yield return "d3d9.dll";yield return "dgVoodoo.conf";}
  yield return "ReShade.ini";
  yield return h+"renodx-dlss5.addon64";yield return h+"renodx-neural.addon64";
  yield return h+"nvngx_dlssnr.dll";
  if(!Info.Feeder(Profile))yield break;
  yield return h+"nvngx_dlss.dll";
  if(Info.Host){
   yield return h+"dxgi.dll";yield return h+"dlss5-feed-host64.exe";yield return h+"ReShade.ini";
  }
  yield return Info.Bits==32?"dlss5-feed.addon32":Info.Host?"dlss5-feed-helper.addon64":"dlss5-feed.addon64";
  yield return "ReShadePreset.ini";
  foreach(var file in new[]{"ReShade.fxh","DrawText.fxh","DLSS5_Feed.fx","ReShadeUI.fxh"})yield return "reshade-shaders/Shaders/"+file;
 }
 public string PinCurrent(string description,bool verified=false){
  if(Info.Protected||Info.Api=="Unknown"||Disk.Running(Game))throw new Exception("Confirm the graphics API and close this unprotected game before saving.");
  var h=Info.Host?"host64/":"";
  if(!File.Exists(To(h+"renodx-dlss5.addon64"))||!File.Exists(To(h+"nvngx_dlssnr.dll")))throw new Exception("No supported RenoDX installation in this route.");
  if(Info.Feeder(Profile)&&!File.Exists(To("reshade-shaders/Shaders/DLSS5_Feed.fx")))throw new Exception("Missing Feeder shader. Check the rendering path.");
  if(Info.Api!="Vulkan"&&!Addon(To("dxgi.dll")))throw new Exception("Expected an add-on ReShade proxy.");
  var dir=Disk.Data(verified?"verified":"snapshots",Game.Key,DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fffffff"));
  var hashes=new Dictionary<string,string?>();
  foreach(var rel in Managed()){
   string file=To(rel);hashes[rel]=Finger(file);if(hashes[rel]==null)continue;
   string dest=Safe(dir,rel)+".bin";Directory.CreateDirectory(Path.GetDirectoryName(dest)!);File.Copy(file,dest);
   if(Disk.Hash(dest)!=hashes[rel])throw new Exception("File changed while saving. Try again.");
  }
  Disk.Save(Path.Combine(dir,"set.json"),new Pin(Game.Key,description,Info.Api,Info.Host,Info.Feeder(Profile),DateTime.Now,hashes));return dir;
 }
 public bool VerifiedPin {get;set;}
 void LoadPin(){
  var dir=(VerifiedPin?GoodPath(Game):PinPath(Game))??throw new Exception("Pin this game in Diagnostics first.");
  var pin=Disk.Read<Pin>(Path.Combine(dir,"set.json"))??throw new Exception("Unreadable snapshot");
  if(pin.Key!=Game.Key||pin.Helper!=Info.Host||pin.Api!=Info.Api||pin.Feed!=Info.Feeder(Profile))throw new Exception($"Match the snapshot route: {pin.Api}, {(pin.Feed?"Feeder":"native")}, helper {(pin.Helper?"on":"off")}.");
  if(!pin.Hashes.Keys.ToHashSet().SetEquals(Managed()))throw new Exception("Invalid snapshot file list");
  Notes.Add($"Restoring the saved files from {pin.Created:g} with their original settings.\n"+pin.Description);
  foreach(var (rel,hash) in pin.Hashes){
   if(hash==null){
    if(rel.EndsWith("renodx-neural.addon64"))Track(rel,true);
    continue;
   }
   var src=Safe(dir,rel)+".bin";
   if(Disk.Hash(src)!=hash)throw new Exception("Snapshot integrity error: "+rel);
   var target=Stage(rel);Directory.CreateDirectory(Path.GetDirectoryName(target)!);File.Copy(src,target);
   if(rel.EndsWith("nvngx_dlssnr.dll")&&!Trust.Signed(target,"NVIDIA Corporation"))throw new Exception("The saved NR runtime is not signature-valid.");
   Track(rel);
  }
 }
}


using System.IO.Compression;
using System.Security.Cryptography.X509Certificates;
using System.Runtime.InteropServices;
namespace SlingNR;
record Asset(string Id,string Version,string Url,string Hash,bool Preview=false){
 public string FileName=>Path.GetFileName(new Uri(Url).LocalPath);
 public string Local=>Disk.Data("cache",Hash.ToUpperInvariant(),FileName);
}
class Catalog {
 public List<Asset> Items {get;set;}=[];
 public DateTime Checked {get;set;}
 public List<string> Errors {get;set;}=[];
 public const string Feed="jlrouzies-fr/DLSS5-Feeder",Rhi="RankFTW/rhi-repo",Dg="dege-diosg/dgVoodoo2";
 public static Asset Git(string id,string v,string repo,string tag,string file,string h,bool beta=false)=>new(id,v,$"https://github.com/{repo}/releases/download/{tag}/{file}",h.ToUpperInvariant(),beta);
 static Asset Header(string name,string sha)=>new(name,"slim","https://raw.githubusercontent.com/crosire/reshade-shaders/slim/Shaders/"+name,sha);
 public static Asset Shade(string v,string h)=>new("ReShade",v,$"https://reshade.me/downloads/ReShade_Setup_{v}_Addon.exe",h);
 public static readonly Asset[] Seed=[
  Git("Feeder","2.0.0",Feed,"v2.0.0","DLSS5-Feeder-2.0.0.zip","fa41fe2c5d3da803688775b802dc373a922daab0e721c8154a17066fcdd62584"),
  Git("RenoDX","10.8.0",Rhi,"renodx-dlss5-10.8.0","renodx-dlss5_10.8.0.zip","faba7814fa90b6b21786c98a45732dbe80f01fa36745c46324472e14ac0f440d"),
  Git("DLSS NR","310.9.16",Rhi,"dlssnr-310.9.16-nvidia","nvngx_dlssnr_310.9.16-nvidia.zip","5277355f0578d36f2a25413d8c7ff4c6f9966cea5bad714305f23b20173e09f6"),
  Git("DLSS SR","310.9.16",Rhi,"dlss-310.9.16","nvngx_dlss_310.9.16.zip","1823ec911c77482e6731447dfb0db3def8aa710e092f59f58c4c4c55285d492d"),
  Git("dgVoodoo","2.87.6",Dg,"2.87.6","dgVoodoo2_87_6.zip","9afa493396feec7108f42a2d97661eef96bbaac5addf0dfb5cfbc3001cd76a0a"),
  Shade("6.9.0","838CFF900D7A3F43825EC53BDEB48CF16DB0583096005B05D144F0336312BDDC"),
  Shade("6.8.0","AFE4C8F13048306307983B8B3D41D5BF00A86820440B0E57DEA10950E1176445"),
  Header("ReShade.fxh","6DABFBBAF968C3871905D2EA17F96572FF7B1CEC01310B5D0E5252B66B30174F"),
  Header("ReShadeUI.fxh","78ADF672DF47460297EB9FE6DD238D2AAFA24510B52B84FEB1A745DFF70EB901"),
  Header("DrawText.fxh","B79CC4DFB3E98BCF4C06193D00EA7631D74F467F73A4DEEEEE13E71336D3E680")];
 public static Catalog Load()=>Disk.Read<Catalog>(Disk.Data("catalog.json"))??new();
 public Asset Pick(string id,string channel){
  var list=Items.Concat(Seed).Where(a=>a.Id==id);
  if(channel=="Pinned set")return Seed.First(a=>a.Id==id);
  return list.First(a=>channel=="Preview"||!a.Preview);
 }
 public static IEnumerable<Asset> Parse(string repo,string json){
  using var doc=JsonDocument.Parse(json);
  
  foreach(var rel in doc.RootElement.EnumerateArray().OrderByDescending(x=>x.GetProperty("published_at").GetString())){
   if(rel.GetProperty("draft").GetBoolean())continue;
   string tag=rel.GetProperty("tag_name").GetString()!;
   if(!Regex.IsMatch(tag,@"^[A-Za-z0-9._+-]+$"))continue;
   bool beta=rel.GetProperty("prerelease").GetBoolean()||Regex.IsMatch(tag,"(?i)beta|alpha|preview|nightly|rc[0-9]");
   foreach(var a in rel.GetProperty("assets").EnumerateArray()){
    string name=a.GetProperty("name").GetString()!;
    if(!Regex.IsMatch(name,@"^[A-Za-z0-9._+-]+\.zip$"))continue;
    string id="",ver=tag.TrimStart('v');
    if(repo==Feed&&Regex.IsMatch(name,@"^DLSS5-Feeder-v?\d",RegexOptions.IgnoreCase))id="Feeder";
    if(repo==Dg&&Regex.IsMatch(name,@"^dgVoodoo2_[0-9_]+\.zip$"))id="dgVoodoo";
    if(repo==Rhi){
     if(tag.StartsWith("renodx-dlss5-")&&name.StartsWith("renodx-dlss5_")){id="RenoDX";ver=tag["renodx-dlss5-".Length..];}
     if(Regex.IsMatch(tag,@"^dlssnr-[\d.]+-nvidia$")&&name.StartsWith("nvngx_dlssnr_")){id="DLSS NR";ver=tag.Split('-')[1];}
     if(Regex.IsMatch(tag,@"^dlss-[\d.]+$")&&name.StartsWith("nvngx_dlss_")){id="DLSS SR";ver=tag.Split('-')[1];}
    }
    if(id==""||!a.TryGetProperty("digest",out var digest)||digest.GetString() is not string hash||!Regex.IsMatch(hash,"^sha256:[a-fA-F0-9]{64}$"))continue;
    yield return Git(id,ver,repo,tag,name,hash[7..],beta);
   }
  }
 }
 public async Task<Catalog> Refresh(CancellationToken ct){
  var next=new Catalog{Checked=DateTime.Now};
  await Task.WhenAll(new[]{Feed,Rhi,Dg,"ReShade"}.Select(async repo=>{
   try{
    List<Asset> found;
    if(repo=="ReShade"){
     var html=await Web.Get("https://reshade.me/",ct);
     var ver=Regex.Match(html,@"ReShade_Setup_([\d.]+)_Addon\.exe").Groups[1].Value;
     if(ver.Length==0)throw new Exception("No add-on installer found");
     found=[Shade(ver,Seed.FirstOrDefault(x=>x.Id=="ReShade"&&x.Version==ver)?.Hash??"SIGNATURE")];
    }else{
     var data=await Web.Get("https://api.github.com/repos/"+repo+"/releases?per_page=100",ct);
     found=Parse(repo,data).ToList();
    }
    if(found.Count==0)throw new Exception("No matching checksummed releases");
    lock(next)next.Items.AddRange(found);
   }catch(Exception ex){lock(next)next.Errors.Add(repo+" • "+ex.Message);}
  }));
  ct.ThrowIfCancellationRequested();
  foreach(var id in new[]{"RenoDX","DLSS NR","DLSS SR","Feeder","ReShade","dgVoodoo"}){
   if(!next.Items.Any(a=>a.Id==id&&!a.Preview))next.Errors.Add(id+" • using last available release");
  }
  next.Items.AddRange(Items.Where(old=>!next.Items.Any(a=>a.Id==old.Id&&a.Version==old.Version)).ToArray());
  Disk.Save(Disk.Data("catalog.json"),next);return next;
 }
}
static class Web {
 static readonly HttpClient http=new(new HttpClientHandler{AutomaticDecompression=System.Net.DecompressionMethods.All}){Timeout=TimeSpan.FromMinutes(6)};
 static Web(){http.DefaultRequestHeaders.UserAgent.ParseAdd("SlingNR/2.0");}
 public static async Task<string> Get(string url,CancellationToken ct){
  using var c=CancellationTokenSource.CreateLinkedTokenSource(ct);c.CancelAfter(TimeSpan.FromSeconds(35));return await http.GetStringAsync(url,c.Token);
 }
 public static async Task<string> Download(Asset a,Action<string> status,CancellationToken ct){
  var url=new Uri(a.Url);
  if(url.Scheme!="https"||!(a.Url.StartsWith("https://reshade.me/downloads/ReShade_Setup_")||a.Url.StartsWith("https://raw.githubusercontent.com/crosire/reshade-shaders/slim/Shaders/")||
   new[]{Catalog.Feed,Catalog.Rhi,Catalog.Dg}.Any(x=>a.Url.StartsWith("https://github.com/"+x+"/releases/download/")))||
   !Regex.IsMatch(a.Hash,"^([0-9A-Fa-f]{64}|SIGNATURE)$")||!Regex.IsMatch(a.FileName,@"^[A-Za-z0-9._+-]+\.(exe|zip|fxh)$"))throw new Exception("Unrecognized release location");
  string file=a.Local;
  bool Valid(string path)=>a.Hash=="SIGNATURE"?a.Id=="ReShade"&&Trust.Signed(path,"ReShade"):Disk.Hash(path).Equals(a.Hash,StringComparison.OrdinalIgnoreCase);
  status($"Verifying {a.Id}  {a.Version}");
  if(File.Exists(file)&&Valid(file))return file;
  Directory.CreateDirectory(Path.GetDirectoryName(file)!);
  var tmp=file+"."+Guid.NewGuid().ToString("N")+Path.GetExtension(file);
  try{
   using var res=await http.GetAsync(url,HttpCompletionOption.ResponseHeadersRead,ct);
   res.EnsureSuccessStatusCode();using var stream=await res.Content.ReadAsStreamAsync(ct);
   long n=0;var timer=Stopwatch.StartNew();
   using(var save=File.Create(tmp)){
    var buf=new byte[131072];int read;
    while((read=await stream.ReadAsync(buf,ct))>0){
     n+=read;if(n>600_000_000)throw new IOException("Download too large");
     await save.WriteAsync(buf.AsMemory(0,read),ct);
     if(timer.ElapsedMilliseconds>180){status($"Downloading {a.Id}   {n/1048576.0:F1} MB");timer.Restart();}
    }
   }
   if(!Valid(tmp))throw new Exception(a.Id+" failed checksum or publisher verification. No files installed.");
   File.Move(tmp,file,true);return file;
  }finally{if(File.Exists(tmp))File.Delete(tmp);}
 }
 public static void Extract(string zip,string entry,string dest){
  using var fs=File.OpenRead(zip);Stream input=fs;
  if(zip.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)){
   var data=File.ReadAllBytes(zip);
   int end=data.AsSpan().LastIndexOf("PK\u0005\u0006"u8);
   if(end<0)throw new Exception("Cannot locate ReShade archive");
   int start=end-BitConverter.ToInt32(data,end+12)-BitConverter.ToInt32(data,end+16);
   input=new MemoryStream(data,start,end+22-start,false);
  }
  using var archive=new ZipArchive(input,ZipArchiveMode.Read);
  var item=archive.Entries.SingleOrDefault(x=>x.FullName.Replace('\\','/').Equals(entry,StringComparison.OrdinalIgnoreCase))??throw new Exception("Missing package entry "+entry);
  if(item.Length>480_000_000)throw new Exception("Unexpected archive size");
  Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
  using var source=item.Open();using var file=File.Create(dest);source.CopyTo(file);
 }
}
static class Trust {
 [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]struct FileInfoW {public uint size;public IntPtr path,handle,known;}
 [StructLayout(LayoutKind.Sequential)]struct TrustData {
  public uint size;public IntPtr policy,sip;public uint ui,revoke,choice;public IntPtr file;public uint state;public IntPtr stateData,url;public uint flags,context;public IntPtr signature;
 }
 [DllImport("wintrust.dll",ExactSpelling=true)]static extern int WinVerifyTrust(IntPtr hwnd,ref Guid action,ref TrustData data);
 public static bool Signed(string path,string org){
  var action=new Guid("00AAC56B-CD44-11d0-8CC2-00C04FC295EE");
  var f=new FileInfoW{size=(uint)Marshal.SizeOf<FileInfoW>(),path=Marshal.StringToCoTaskMemUni(Path.GetFullPath(path))};
  var d=new TrustData{size=(uint)Marshal.SizeOf<TrustData>(),ui=2,choice=1,file=Marshal.AllocCoTaskMem((int)f.size),flags=0x1000};
  try{
   Marshal.StructureToPtr(f,d.file,false);
   if(WinVerifyTrust(new IntPtr(-1),ref action,ref d)!=0)return false;
#pragma warning disable SYSLIB0057
   using var cert=new X509Certificate2(X509Certificate.CreateFromSignedFile(path));
#pragma warning restore SYSLIB0057
   return cert.GetNameInfo(X509NameType.SimpleName,false).Equals(org,StringComparison.OrdinalIgnoreCase);
  }catch{return false;}finally{Marshal.FreeCoTaskMem(f.path);Marshal.FreeCoTaskMem(d.file);}
 }
}



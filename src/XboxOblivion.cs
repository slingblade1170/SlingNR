using System.Xml;
using System.Xml.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
namespace SlingNR;

// Game Pass can permit listing an executable while denying all reads of its bytes.
// Only Oblivion gets the known profile. Other Xbox games require independent evidence.
internal static class XboxOblivion {
 internal const string Shipping = "OblivionRemastered-WinGDK-Shipping.exe";
 internal const string Store = "Xbox PC";
 const string Relative = @"OblivionRemastered\Binaries\WinGDK";
 internal static bool IsXbox(this Game game) => game.Store == Store;

 static Game? ReadConfig(string root){
  string path=Path.Combine(root,"MicrosoftGame.config");
  if(!File.Exists(path)||File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint))return null;
  using var reader=XmlReader.Create(path,new XmlReaderSettings{DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=1000000});
  var doc=XDocument.Load(reader);
  if(doc.Root?.Name.LocalName!="Game")return null;
  var entries=doc.Root.Elements().Where(x=>x.Name.LocalName=="ExecutableList")
   .SelectMany(x=>x.Elements()).Where(e=>e.Name.LocalName=="Executable"&&
     !Regex.IsMatch((string?)e.Attribute("IsDevOnly")??"","(?i)^(true|1)$")&&
     Regex.IsMatch((string?)e.Attribute("TargetDeviceFamily")??"","(?i)^(|PC|Desktop|Windows.Desktop)$"))
   .Select(e=>(string?)e.Attribute("Name")).Where(n=>!string.IsNullOrWhiteSpace(n)).ToArray();
  var targets=entries.Select(x=>Library.LocalPath(root,x,listedOnly:true))
    .Where(x=>x!=null&&!Regex.IsMatch(Path.GetFileName(x),@"(?i)(launcher|launchhelper|bootstrap)"))
    .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
  // Ambiguous packages and helper-only entries require a title-specific profile.
  if(targets.Count!=1)return null;
  string title=doc.Descendants().FirstOrDefault(e=>e.Name.LocalName=="ShellVisuals")?.Attribute("DefaultDisplayName")?.Value??"";
  if(string.IsNullOrWhiteSpace(title)||title.Length>200||title.Any(char.IsControl)||title.StartsWith("ms-resource:",StringComparison.OrdinalIgnoreCase))
   title=Directory.GetParent(root)!.Name;
  return new Game(targets[0]!,title,Store,"",root);
 }
 // Query only the processor type of a matching running game. Never read its memory.
 [DllImport("kernel32.dll")] static extern SafeProcessHandle OpenProcess(uint rights,bool inherit,int pid);
 [DllImport("kernel32.dll")] static extern bool IsWow64Process2(SafeProcessHandle process,out ushort image,out ushort system);
 [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] static extern bool QueryFullProcessImageName(SafeProcessHandle process,uint flags,StringBuilder file,ref int length);
 static readonly System.Collections.Concurrent.ConcurrentDictionary<string,(long Stamp,int Bits)> knownBits=new();
 internal static int Bitness(Game g){
  try{return Info.Arch(g.Exe);}catch(Exception ex)when(ex is IOException or UnauthorizedAccessException or BadImageFormatException){}
  long stamp=File.GetLastWriteTimeUtc(g.Exe).Ticks;
  if(knownBits.TryGetValue(g.Key,out var last)&&last.Stamp==stamp)return last.Bits;
  if(Info.ProtectedTarget(g))return 0;
  foreach(var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(g.Exe))){
   using(p)try{
    using var handle=OpenProcess(0x1000,false,p.Id); // PROCESS_QUERY_LIMITED_INFORMATION
    int length=32768;var file=new StringBuilder(length);
    if(handle.IsInvalid||!QueryFullProcessImageName(handle,0,file,ref length)||
       !file.ToString().Equals(g.Exe,StringComparison.OrdinalIgnoreCase)||
       !IsWow64Process2(handle,out var image,out var system))continue;
    int bits=(image==0?system:image) switch{0x8664=>64,0x14c=>32,_=>0};
    if(bits!=0)knownBits[g.Key]=(stamp,bits);
    return bits;
   }catch(Exception ex)when(ex is EntryPointNotFoundException or InvalidOperationException or System.ComponentModel.Win32Exception){}
  }
  return 0;
 }

 static Game? AtContent(string root) {
  if (!Path.GetFileName(root).Equals("Content", StringComparison.OrdinalIgnoreCase)) return null;
  var bin = Path.Combine(root, Relative);
  if(!Directory.Exists(root))return null;
  Plan.NoLinks(root);
  if (!Directory.Exists(bin)) return ReadConfig(root);
  Plan.NoLinks(bin);
  // Directory metadata is sufficient. Do not request read access to the image.
  var path = Directory.EnumerateFiles(bin, Shipping, SearchOption.TopDirectoryOnly)
    .FirstOrDefault(x => Path.GetFileName(x).Equals(Shipping, StringComparison.OrdinalIgnoreCase));
  return path == null ? ReadConfig(root) : new Game(path, "Oblivion Remastered", Store, "", root);
 }

 internal static Game? FromFolder(string folder) {
  var dir = new DirectoryInfo(folder);
  if (!dir.Exists || dir.FullName.StartsWith(@"\\",StringComparison.Ordinal) ||
      dir.FullName.Split(Path.DirectorySeparatorChar).Contains("WindowsApps",StringComparer.OrdinalIgnoreCase))
   return null;
  Plan.NoLinks(dir.FullName);
  // Accept the folder Xbox opens, Content, or any segment down to WinGDK.
  var direct = AtContent(Path.Combine(dir.FullName, "Content"));
  if (direct != null) return direct;
  for (int i = 0; i <= 8 && dir != null; i++, dir = dir.Parent) {
   if (!dir.Name.Equals("Content",StringComparison.OrdinalIgnoreCase)) continue;
   var match = AtContent(dir.FullName);
   if (match != null && (match.Dir + Path.DirectorySeparatorChar)
      .StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)) + Path.DirectorySeparatorChar,
                  StringComparison.OrdinalIgnoreCase)) return match;
  }
  return null;
 }

 internal static bool Listed(Game g) {
  try {
   if (!g.IsXbox()&&!g.Short.Equals(Shipping,StringComparison.OrdinalIgnoreCase)&&!g.Dir.Split(Path.DirectorySeparatorChar).Contains("Content",StringComparer.OrdinalIgnoreCase)) return false;
   var known = FromFolder(g.Dir);
   return known != null && known.Key == g.Key &&
     (!g.IsXbox() || string.Equals(g.Base,known.Base,StringComparison.OrdinalIgnoreCase));
  } catch (Exception e) when (Library.BadRecord(e)) { return false; }
 }
 internal static bool Present(Game g) => g.IsXbox() ? Listed(g) : File.Exists(g.Exe) || Listed(g);

 internal static List<Game> InLibrary(string xboxGames) {
  var games = new List<Game>();
  try {
   if(!Directory.Exists(xboxGames))return games;
   Plan.NoLinks(xboxGames);
   foreach(var folder in Directory.EnumerateDirectories(xboxGames,"*",new EnumerationOptions {
       AttributesToSkip=FileAttributes.ReparsePoint,IgnoreInaccessible=true
   })) {
    try {
     var game=AtContent(Path.Combine(folder,"Content"));
     if(game!=null)games.Add(game);
    } catch(Exception ex) when (Library.BadRecord(ex)) { }
   }
  } catch(Exception ex) when (Library.BadRecord(ex)) { }
  return games;
 }
 internal static List<Game> Discover() {
  var games=new List<Game>();
  try {
   foreach(var drive in DriveInfo.GetDrives()) {
    try {
     if(drive.DriveType==DriveType.Fixed && drive.IsReady)
      games.AddRange(InLibrary(Path.Combine(drive.RootDirectory.FullName,"XboxGames")));
    } catch(Exception ex) when (Library.BadRecord(ex)) { }
   }
  } catch(Exception ex) when (Library.BadRecord(ex)) { }
  return games;
 }

 internal static void CheckDestination(Game game) {
  if(!Listed(game))throw new IOException("Xbox game files changed. Select the Xbox folder again.");
  // Check write/delete rights only after the user approves. Never change ACLs.
  try {
   using var test = new FileStream(Path.Combine(game.Dir,".slingnr-"+Guid.NewGuid().ToString("N")+".tmp"),
    FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);
  } catch(Exception ex) when (ex is IOException or UnauthorizedAccessException) {
   throw new IOException("Windows could not create a temporary file in this Xbox game folder. No game files changed. Check the install location in the Xbox app. Leave Windows permissions unchanged.\n\n"+ex.Message,ex);
  }
 }
}

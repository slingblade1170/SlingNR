using System.Globalization;
namespace SlingNR;
record Trial(int Passes,string Scale,double Fps,string Build,string Driver,DateTime When,string Id,string Output);
class Tune {
 public int Target {get;set;}=60;
 public bool Adaptive {get;set;}
 public List<Trial> Samples {get;set;}=[];
 public static string[] Modes=["Auto Detect","Performance","Balanced","Quality","Cinematic"];
 public static string[] Scales=["1080p","1440p","1620p","Full"];
 public static string[] Names=["Half","Two thirds","Three quarters","Full"];
 public static string[] Versions=["ReShade","RenoDX","Feeder","DLSS NR","DLSS SR","dgVoodoo"];
 public static string Scale(string v)=>double.TryParse(v,NumberStyles.Float,CultureInfo.InvariantCulture,out var d)?d switch{>=.49 and <=.51=>"1080p",>=.65 and <=.68=>"1440p",>=.74 and <=.76=>"1620p",>=.99 and <=1.01=>"Full",_=>""}:"";
 public static Profile Preset(string preset,Profile p,string gpu){
  var mode=preset=="Auto Detect"?(Regex.IsMatch(gpu,"(?i)50[789]0|4090")?"Balanced":"Performance"):preset;
  var (n,r)=mode switch{"Performance"=>(1,"1080p"),"Quality"=>(3,"1440p"),"Cinematic"=>(4,"1620p"),_=>(2,"1440p")};
  return p with{Passes=n,Resolution=r,Channel=p.Channel=="Keep installed"?"Keep installed":"Stable",Versions=null};
 }
 public bool Record(Sample sm,string driver,string session){
  if(!sm.Live||!sm.Measurable||sm.Passes is <1 or >4||Scale(sm.Scale)==""||sm.Build==""||driver=="—"||!double.TryParse(sm.Rate,NumberStyles.Float,CultureInfo.InvariantCulture,out var fps)||fps<1||fps>2000)return false;
  var key=session+"-"+sm.Window;var output=sm.Resolution.Split(' ').Last();
  if(Samples.Any(x=>x.Id==key)||!Regex.IsMatch(output,@"^\d+x\d+$"))return false;
  Samples.Add(new(sm.Passes,Scale(sm.Scale),fps,sm.Build,driver,DateTime.Now,key,output));
  Samples=Samples.TakeLast(120).ToList();return true;
 }
 public IEnumerable<(int N,string Scale,double Fps,int Count)> Results(string driver){
  var last=Samples.LastOrDefault(x=>x.Driver==driver);if(last==null)yield break;
  foreach(var group in Samples.Where(x=>x.Driver==driver&&x.Output==last.Output&&x.Build==last.Build).GroupBy(x=>(x.Passes,x.Scale))){
   var f=group.TakeLast(7).Select(x=>x.Fps).Order().ToArray();yield return (group.Key.Passes,group.Key.Scale,(f[f.Length/2]+f[(f.Length-1)/2])/2,f.Length);
  }
 }
 public Profile? Recommendation(Profile p,string driver,bool next=false){
  var rows=Results(driver).Where(x=>x.Count>=2).ToList();
  (int N,string Scale)[] ladder=[(1,"1080p"),(1,"1440p"),(2,"1080p"),(2,"1440p"),(3,"1440p"),(4,"1620p")];
  var eligible=rows.Where(x=>x.Fps>=Target*.97).OrderByDescending(x=>x.N*new[]{.25,.4444,.5625,1}[Array.IndexOf(Scales,x.Scale)]).FirstOrDefault();
  Profile Set(int n,string scale)=>p with{Channel="Keep installed",Passes=n,Resolution=scale,Versions=null};
  if(next){
   var options=ladder.Where(k=>!rows.Any(x=>x.N==k.N&&x.Scale==k.Scale)).ToList();
   if(options.Count==0)return null;
   var test=rows.Count==0?(N:2,Scale:"1440p"):options.OrderBy(x=>Math.Abs(x.N-p.Passes)+Math.Abs(Array.IndexOf(Scales,x.Scale)-Array.IndexOf(Scales,p.Resolution))*.4).First();
   return Set(test.N,test.Scale);
  }
  if(eligible.N>0)return Set(eligible.N,eligible.Scale);
  if(rows.Count==0)return null;
  var fastest=rows.MaxBy(x=>x.Fps);
  var pos=Array.IndexOf(ladder,(fastest.N,fastest.Scale));
  if(pos>0)return Set(ladder[pos-1].N,ladder[pos-1].Scale);
  return Set(fastest.N,fastest.Scale);
 }
}
class Watch{
 public DateTime Start=DateTime.UtcNow;
 public bool Seen,Proven,Offered,Complete;
 public string? Check(Sample s,bool active,DateTime now,DateTime logWrite){
  Seen|=active;Proven|=s.Live;
  if(Complete)return null;
  if(Seen&&!active){Complete=true;return Proven?"finished":"early";}
  if(Proven||Offered)return null;
  if(!Seen&&(now-Start).TotalSeconds>180){Offered=true;return "missing";}
  if(active&&((s.State=="Check log"&&logWrite>Start)||(now-Start).TotalSeconds>=150&&(now-logWrite).TotalSeconds>=90||(now-Start).TotalMinutes>=5)){
   Offered=true;return "stalled";
  }return null;
 }
}

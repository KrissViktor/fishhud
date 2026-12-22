using System;
using System.IO;
using System.Drawing;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

partial class Fish {
 // Samples of the inventory icons and price glyphs, independent of card order.
 static class BuyerMasks {
  public static Dictionary<string,byte[]> Icons,Digits;
  static BuyerMasks(){
   using(var reader=new StreamReader(typeof(Fish).Assembly.GetManifestResourceStream("buyerMasks.json"))){
    var sets=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>[]>(reader.ReadToEnd())
     .Select(set=>set.ToDictionary(p=>p.Key,p=>Convert.FromBase64String(p.Value))).ToArray();
    Icons=sets[0];Digits=sets[1];
   }
  }
 }
 static string BuyerMatch(byte[] sample,Dictionary<string,byte[]> templates,int limit,int margin){
  int best=int.MaxValue,next=int.MaxValue;string name=null;
  foreach(var pair in templates){
   int score=0;
   for(int i=0;i<sample.Length;i++)score+=Math.Abs(sample[i]-pair.Value[i]);
   if(score<best){next=best;best=score;name=pair.Key;}
   else next=Math.Min(next,score);
  }
  return best<limit*sample.Length&&next-best>=margin*sample.Length?name:null;
 }
 static int BuyerPrice(Bitmap b,int x,int y,Func<int,int> px,int threshold){
  int w=px(300),h=px(68);
  var a=new byte[w,h];
  for(int i=0;i<w;i++)for(int j=0;j<h;j++)a[i,j]=b.GetPixel(x+i,y+j).G;
  // Split off the low comma even when its horizontal span overlaps a 7.
  int comma=-1;
  for(int i=px(52);i<w;i++)for(int j=px(49);j<h;j++)if(a[i,j]>130){comma=i;break;}
  if(comma<0)return 0;
  int start=comma;
  while(start>0&&Enumerable.Range(px(40),h-px(40)).Any(j=>a[start-1,j]>130))start--;
  int end=comma;
  while(end<w&&Enumerable.Range(px(40),h-px(40)).Any(j=>a[end,j]>130))end++;
  if(end-start>px(14))return 0;
  for(int i=start;i<end;i++)for(int j=px(35);j<h;j++)a[i,j]=0;
  string result="";
  for(int i=0;i<w;i++){
   int l=i,t=h,d=-1;
   for(;i<w;i++){
    bool lit=false;
    for(int j=0;j<h;j++)if(a[i,j]>threshold){lit=true;t=Math.Min(j,t);d=Math.Max(j,d);}
    if(!lit)break;
   }
   if(d<0)continue;
   if(d-t<px(20)||i-l>px(27))return 0;
   var sample=new byte[192];
   for(int u=0;u<12;u++)for(int v=0;v<16;v++)
    sample[v*12+u]=a[l+(2*u+1)*(i-l)/24,t+(2*v+1)*(d-t+1)/32];
   var digit=BuyerMatch(sample,BuyerMasks.Digits,60,4);
   if(digit==null)return 0;
   if(l>=start&&!result.Contains("."))result+=".";
   result+=digit;
  }
  if(!System.Text.RegularExpressions.Regex.IsMatch(result,@"^\$[1-9]\d{0,4}\.\d{2}$"))return 0;
  return int.Parse(result.Substring(1).Replace(".",""));
 }
 static Dictionary<string,int> BuyerScan(Bitmap b){
  var rows=new Dictionary<string,int>();
  Func<int,int> px=n=>(int)Math.Round(n*b.Height/2160.0);
  int left=b.Width/2-px(1350);
  if(left<0||b.Height<720)return rows;
  for(int i=0;i<8;i++){
   var bg=b.GetPixel(left+px(25+335*i),px(310));
   if(Math.Abs(bg.G-22)>3||bg.R!=bg.B)return rows;
  }
  var marks=new List<PointF>();
  for(int col=0;col<4;col++){
   int x=left+px(col*680);
   for(int line=px(750);line<px(1890);line++){
    if(b.GetPixel(x+px(23),line).G>19||b.GetPixel(x+px(23),line-1).G<20||
       b.GetPixel(x+px(23),line+px(40)).G>19)continue;
    int y=line-px(414);
    var sample=new byte[540];
    for(int u=0;u<15;u++)for(int v=0;v<12;v++){
     int red=0,green=0,blue=0;
     for(int a=-8;a<=8;a+=4)for(int z=-8;z<=8;z+=4){
      var c=b.GetPixel(x+px(190+20*u+a),y+px(120+20*v+z));
      red+=c.R;green+=c.G;blue+=c.B;
     }
     int k=(15*v+u)*3;sample[k]=(byte)(red/25);sample[k+1]=(byte)(green/25);sample[k+2]=(byte)(blue/25);
    }
    var id=BuyerMatch(sample,BuyerMasks.Icons,34,4);
    if(id==null)continue;
    int cents=0;
    foreach(int threshold in new[]{150,175,195,130,210}){
     cents=BuyerPrice(b,x+px(40),y+px(450),px,threshold);
     if(cents>0)break;
    }
    if(cents>0){
     rows[id]=cents;
     marks.Add(new PointF((x+px(572))/(float)b.Width,(y+px(144))/(float)b.Height));
    }
    line+=px(600);
   }
  }
  if(rows.Count>0){marketMarks=marks;cacheKey="buyer";}
  return rows;
 }
 static Dictionary<string,int> buyerQueue=new Dictionary<string,int>();
 static Dictionary<string,Tuple<int,DateTime>> buyerSent=new Dictionary<string,Tuple<int,DateTime>>();
 static bool buyerBusy;
 static readonly Dictionary<string,int> localBuyer=new Dictionary<string,int>();
 static bool localLoaded;
 static string BuyerStatus="";
 static bool SaveBuyer(Dictionary<string,int> rows){
  try{
   string file=Path.Combine(folder,"buyer.csv");
   if(!localLoaded){
    if(File.Exists(file))foreach(string line in File.ReadAllLines(file)){
     var fields=line.Split(';');
     int cents;
     if(fields.Length==2&&BuyerMasks.Icons.ContainsKey(fields[0])&&int.TryParse(fields[1],out cents))localBuyer[fields[0]]=cents;
    }
    localLoaded=true;
   }
   if(rows.All(p=>localBuyer.ContainsKey(p.Key)&&localBuyer[p.Key]==p.Value))return true;
   var next=new Dictionary<string,int>(localBuyer);
   foreach(var p in rows)next[p.Key]=p.Value;
   File.WriteAllLines(file+".tmp",next.Select(p=>p.Key+";"+p.Value));
   if(File.Exists(file))File.Replace(file+".tmp",file,null);else File.Move(file+".tmp",file);
   foreach(var p in rows)localBuyer[p.Key]=p.Value;
   return true;
  }catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
 }
 static string BuyerMessage(Dictionary<string,int> rows){
  if(rows==null||rows.Count==0)return "";
  string local=SaveBuyer(rows)?"":" · ошибка записи на диск";
  var prefix="Считано "+rows.Count+" · ";
  if(string.IsNullOrEmpty(key))return prefix+"нужна авторизация"+local;
  if(DateTime.UtcNow<buyerRetry)return prefix+"нет подтверждения · повтор через "+Math.Ceiling((buyerRetry-DateTime.UtcNow).TotalSeconds)+" с"+local;
  return prefix+(rows.Keys.Any(id=>buyerQueue.ContainsKey(id))?"отправка…":"сохранено на сайте")+local;
 }
 static DateTime buyerRetry;
 static async void UploadBuyer(Dictionary<string,int> prices){
  if(string.IsNullOrEmpty(key)){buyerQueue.Clear();return;}
  if(prices!=null)foreach(var p in prices){
   Tuple<int,DateTime> last;
   if(!buyerSent.TryGetValue(p.Key,out last)||last.Item1!=p.Value||last.Item2<DateTime.UtcNow)
    buyerQueue[p.Key]=p.Value;
  }
  if(buyerBusy||buyerQueue.Count==0||DateTime.UtcNow<buyerRetry)return;
  buyerBusy=true;
  var rows=buyerQueue.Select(p=>new{id=p.Key,cents=p.Value}).ToArray();
  try{
   var response=await Task.Run(()=>Send("/buyer",new{rows}));
   var ack=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,int>>(response);
   if(ack==null||!ack.ContainsKey("received")||ack["received"]!=rows.Length)throw new InvalidDataException();
   nextQuotes=DateTime.UtcNow.AddSeconds(2);
   foreach(var p in rows){
    buyerSent[p.id]=Tuple.Create(p.cents,DateTime.UtcNow.AddMinutes(5));
    int value;
    if(buyerQueue.TryGetValue(p.id,out value)&&value==p.cents)buyerQueue.Remove(p.id);
   }
  }catch(Exception){buyerRetry=DateTime.UtcNow.AddSeconds(15);}
  finally{buyerBusy=false;}
 }
 static int BuyerTest(string[] args){
  using(var log=new StreamWriter("buyer.log"))foreach(var file in args.Skip(1))
   using(var original=new Bitmap(file))foreach(int h in new[]{2160,1080,1440})
    using(var bitmap=new Bitmap(original,original.Width*h/original.Height,h))
     log.WriteLine(h+" "+string.Join(" ",BuyerScan(bitmap).Select(p=>p.Key+"="+p.Value)));
  return 0;
 }
}

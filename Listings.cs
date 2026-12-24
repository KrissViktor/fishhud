using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

partial class Fish {
 class Listing {
  public string name;
  public int price;
  public PointF mark;
 }
 static volatile int scanGeneration;
 static string scanFrame,scanPending;
 static int listingCardCount;
 static List<Listing> lastListings=new List<Listing>();
 static List<Listing> ReadListings(Bitmap b,bool test,int generation){
  var rows=new List<Listing>();
  if(!test&&mode!=4)return rows;
  Func<int,int> x=n=>(int)Math.Round(n*b.Width/3840.0);
  Func<int,int> px=n=>(int)Math.Round(n*b.Height/2160.0);
  foreach(int u in new[]{80,310,465}){
   var c=b.GetPixel(x(u),px(704));
   if(c.B<160||c.B-c.R<80||c.G-c.R<35){scanFrame=scanPending=null;return rows;}
  }
  // Detect image-to-caption edges, independent of scroll position.
  var cards=new List<Point>();
  long hash=17;
  for(int col=0;col<5;col++){
   int left=x(620+635*col);
   int probe=left+x(16);
   for(int y=px(188);y<b.Height-px(175);y++){
    if(b.GetPixel(probe,y).G>25||b.GetPixel(probe,y-1).G<=25||
       Math.Abs(b.GetPixel(probe,y-px(4)).G-34)>4||Math.Abs(b.GetPixel(probe,y+px(5)).G-22)>2)continue;
    cards.Add(new Point(left,y));
    hash=unchecked(hash*31+y+left);
    foreach(int dy in new[]{40,48,53,138,146,153})
     for(int dx=38;dx<460;dx+=6)hash=unchecked(hash*31+b.GetPixel(left+x(dx),y+px(dy)).G);
    y+=px(180);
   }
  }
  string frame=b.Size+"-"+hash;
  if(!test){
   if(scanPending!=frame){scanPending=frame;return rows;}
   if(scanFrame==frame)return lastListings;
  }
  if(cards.Count==0)return rows;
  string tab=Read(b,new Rectangle(x(132),px(695),x(220),px(65)),2);
  if(test)File.AppendAllText("listings.log",b.Height+" "+tab+" "+cards.Count+"\n");
  if(Norm(tab)!="предметы")return rows;
  foreach(var card in cards){
   if(!test&&(generation!=scanGeneration||mode!=4))return new List<Listing>();
   int l=card.X,y=card.Y;
   string raw=ListingPrice(b,l+x(150),y+px(115),x(185),px(60));
   string name=ListingTitle(b,l+x(26),y+px(23),x(560),px(48));
   if(test)File.AppendAllText("listings.log",name+" | "+raw+"\n");
   int price;
   if(!Regex.IsMatch(raw,@"^\$[1-9]\d{0,8}$")||!int.TryParse(raw.Substring(1),out price)||Norm(name).Length<2||name.Length>90)continue;
   rows.Add(new Listing{name=name,price=price,mark=new PointF((l+x(565))/(float)b.Width,(y+px(98))/(float)b.Height)});
  }
  if(!test&&generation==scanGeneration){listingCardCount=cards.Count;scanFrame=frame;lastListings=rows;}
  return rows;
 }
 static Dictionary<string,byte[]> listingDigits;
 static void LoadDigitMasks(){
  if(listingDigits==null)using(var reader=new StreamReader(typeof(Fish).Assembly.GetManifestResourceStream("listingDigits.json")))
   listingDigits=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(reader.ReadToEnd()).ToDictionary(p=>p.Key,p=>Convert.FromBase64String(p.Value));
 }
 // Match entire numeric fields at several contrast levels. Reject clipped or ambiguous runs.
 internal static string TemplateNumber(Bitmap b,Rectangle r,string pattern,int contrast=150){
  if(r.Width<4||r.Height<6||r.Left<0||r.Top<0||r.Right>b.Width||r.Bottom>b.Height)return "";
  string result=MatchNumber(b,r,pattern,contrast);
  if(result!=""||r.Width>240||r.Height>90)return result;
  foreach(double scale in new[]{3.0,2.0,0.6667,0.5}){
   if(scale<1&&r.Height<32)break;
   using(var big=new Bitmap((int)Math.Round(r.Width*scale),(int)Math.Round(r.Height*scale))){
    var bounds=new Rectangle(0,0,big.Width,big.Height);
    using(var g=Graphics.FromImage(big))g.DrawImage(b,bounds,r,GraphicsUnit.Pixel);
    result=MatchNumber(big,bounds,pattern,contrast);
    if(result!="")break;
   }
  }
  return result;
 }
 static string MatchNumber(Bitmap b,Rectangle r,string pattern,int contrast){
  LoadDigitMasks();
  int w=r.Width,h=r.Height;
  var a=new byte[w,h];
  for(int x=0;x<w;x++)for(int y=0;y<h;y++)a[x,y]=b.GetPixel(r.X+x,r.Y+y).G;
  string candidate=null;
  int hits=0;
  foreach(int shift in new[]{0,-22,22,42,-40}){
   int threshold=contrast+shift;
   if(threshold<60||threshold>240)continue;
   string s="";
   int height=0,baseLine=0;
   for(int x=0;x<w;x++){
    int l=x,t=h,d=-1;
    for(;x<w;x++){
     bool ink=false;
     for(int y=0;y<h;y++)if(a[x,y]>threshold){ink=true;t=Math.Min(t,y);d=Math.Max(d,y);}
     if(!ink)break;
    }
    if(d<0)continue;
    int gw=x-l,gh=d-t+1;
    if(l==0||x==w||t==0||d==h-1){s="";break;}
    if(height>0&&gh<=height*.46&&gw<=height*.38&&Math.Abs(d-baseLine)<=height*.35){
     s+=".";continue;
    }
    if(gh<6||gh<h*.23||gw>gh*1.14||gw<gh*.21||
       (height>0&&(Math.Abs(gh-height)>height*.28||Math.Abs(d-baseLine)>height*.23))){s="";break;}
    var sample=new byte[192];
    for(int u=0;u<12;u++)for(int v=0;v<16;v++)
     sample[v*12+u]=a[l+(2*u+1)*gw/24,t+(2*v+1)*gh/32];
    var digit=BuyerMatch(sample,listingDigits,55,7);
    if(digit==null){s="";break;}
    if(digit!="$"&&height==0){height=gh;baseLine=d;}
    s+=digit;
   }
   if(s==""||!Regex.IsMatch(s,pattern))continue;
   if(candidate!=null&&candidate!=s)return "";
   candidate=s;hits++;
  }
  return hits>=2?candidate:"";
 }
 static string ListingPrice(Bitmap b,int x,int y,int w,int h){
  string stable=TemplateNumber(b,new Rectangle(x,y,w,h),@"^\$[1-9]\d{0,8}$");
  if(stable!="")return stable;
  var a=new byte[w,h];
  for(int i=0;i<w;i++)for(int j=0;j<h;j++)a[i,j]=b.GetPixel(x+i,y+j).G;
  foreach(int threshold in new[]{145,170,195,120,155,185,205,215,135,110,160,165,175,180,190,200,220,225,230,235,240}){
   string result="";
   for(int i=0;i<w;i++){
    int l=i,t=h,d=-1;
    for(;i<w;i++){
     bool lit=false;
     for(int j=0;j<h;j++)if(a[i,j]>threshold){lit=true;t=Math.Min(j,t);d=Math.Max(j,d);}
     if(!lit)break;
    }
    if(d<0)continue;
    // At small scales adjacent glyphs can touch. Split at the thinnest column.
    if(i<w&&i-l>h*.49&&h<=42){
     int cut=Enumerable.Range(l+(int)(h*.27),(int)(h*.14)).OrderBy(col=>Enumerable.Range(0,h).Count(j=>a[col,j]>threshold)).First();
     i=cut;
     t=h;d=-1;
     for(int col=l;col<i;col++)for(int j=0;j<h;j++)if(a[col,j]>threshold){t=Math.Min(t,j);d=Math.Max(d,j);}
    }
    if(i==w||d-t<h*.25||i-l>h*.43){result="";break;}
    var sample=new byte[192];
    for(int u=0;u<12;u++)for(int v=0;v<16;v++)
     sample[v*12+u]=a[l+(2*u+1)*(i-l)/24,t+(2*v+1)*(d-t+1)/32];
    var digit=BuyerMatch(sample,listingDigits,62,4);
    if(digit==null){result="";break;}
    result+=digit;
   }
   if(result.StartsWith("$")&&result.Length>1)return result;
  }
  return "";
 }
 static string ListingTitle(Bitmap b,int x,int y,int w,int h){
  int right=w-1;
  for(;right>=0;right--){
   bool lit=false;
   for(int j=0;j<h;j+=2)if(b.GetPixel(x+right,y+j).G>150){lit=true;break;}
   if(lit)break;
  }
  if(right<10)return "";
  var rect=new Rectangle(x,y,Math.Min(w,right+h/3),h);
  foreach(int zoom in new[]{2,3,4}){
   var s=Read(b,rect,zoom).Trim();
   s=Regex.Replace(s,@"^(\d+(?:\.\d+)?)[хx]([Зз0-9]+)(?:тт|mm)$",m=>m.Groups[1].Value+"x"+m.Groups[2].Value.Replace('З','3').Replace('з','3')+"mm");
   s=Regex.Replace(s,@"^12да ","12ga ");
   if(Regex.IsMatch(s,@"\b[мm][кk][аa]$",RegexOptions.IgnoreCase)){
    s=Read(b,new Rectangle(x,y,w,h),zoom).Trim();
    if(!Regex.IsMatch(s,@"[мm][кk]\d+$",RegexOptions.IgnoreCase))continue;
   }
   if(s.Length>1&&(!Regex.IsMatch(s,@"Bucksh|Rifled")||s.StartsWith("12ga")))return s;
  }
  return "";
 }
 static volatile Dictionary<string,string> listingCatalog;
 static List<int> listingAmounts=new List<int>();
 static string listingStatus="";
 static bool listingLoading,listingSending;
 static DateTime catalogRetry,listingRetry;
 static Dictionary<string,int> listingQueue=new Dictionary<string,int>();
 static Dictionary<string,int> savedListings=new Dictionary<string,int>();
 static Dictionary<string,DateTime> listingTimes=new Dictionary<string,DateTime>();
 static string ListingKey(string name){
  string clean=Regex.Replace(name.ToLowerInvariant().Replace('ё','е').Trim(),@"\s+"," ");
  clean=Regex.Replace(clean,@"[мm][кk]\s*(\d+)\b","mk$1");
  clean=Regex.Replace(clean,@"\b[bв][il1]ue\b","blue");
  clean=Regex.Replace(clean,@"^\.?357\s+[мm][аa][дg][пn][иu][тm]$",".357 magnum");
  clean=Regex.Replace(clean,@"(?<!\S)з(?=\s*уровня\b)","3");
  return Regex.Replace(clean,"[«»“”„‟\"]","\"");
 }
 static bool ResolveListing(string name,out string id){
  string key=ListingKey(name);
  if(listingCatalog.TryGetValue(key,out id))return true;
  string prefix=key.TrimEnd('.','…',' ');
  if(prefix.Length<16||prefix==key&&key.Length<26)return false;
  foreach(var entry in listingCatalog){
   if(!entry.Key.StartsWith(prefix,StringComparison.Ordinal))continue;
   if(id!=null&&id!=entry.Value){id=null;return false;}
   id=entry.Value;
  }
  return id!=null;
 }
 static async void LoadListingCatalog(){
  if(listingCatalog!=null||listingLoading||DateTime.UtcNow<catalogRetry||string.IsNullOrEmpty(key))return;
  listingLoading=true;
  try{
   var catalog=await Task.Run(()=>new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(Send("/listing-items",new{})));
   if(catalog==null||catalog.Count==0)throw new InvalidDataException();
   string file=Path.Combine(folder,"listings.csv");
   if(File.Exists(file))foreach(string line in File.ReadAllLines(file)){
    var fields=line.Split(';');
    int price;
    if(fields.Length==2&&int.TryParse(fields[1],out price))savedListings[fields[0]]=price;
   }
   listingCatalog=catalog.GroupBy(p=>ListingKey(p.Key)).Where(g=>g.Count()==1).ToDictionary(g=>g.Key,g=>g.First().Value);
  }catch(Exception){catalogRetry=DateTime.UtcNow.AddSeconds(15);}
  finally{listingLoading=false;}
 }
 static async void SendListings(){
  if(mode!=4||listingSending||listingQueue.Count==0||DateTime.UtcNow<listingRetry)return;
  listingSending=true;
  var rows=listingQueue.Take(24).Select(p=>new{id=p.Key,price=p.Value}).ToArray();
  try{
   var reply=await Task.Run(()=>Send("/listings",new{rows}));
   var ack=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,int>>(reply);
   if(ack["received"]!=rows.Length)throw new InvalidDataException();
   foreach(var row in rows){
    int value;
    if(listingQueue.TryGetValue(row.id,out value)&&value==row.price)listingQueue.Remove(row.id);
   }
   nextQuotes=DateTime.UtcNow;
  }catch(Exception){listingRetry=DateTime.UtcNow.AddSeconds(15);}
  finally{listingSending=false;}
 }
 static void PresentListings(List<Listing> rows){
  var marks=new List<PointF>();
  var amounts=new List<int>();
  var changes=new Dictionary<string,int>();
  if(rows!=null)foreach(var row in rows){
   string id;
   if(!ResolveListing(row.name,out id))continue;
   int prior;
   DateTime last;
   if(!savedListings.TryGetValue(id,out prior)||prior!=row.price||!listingTimes.TryGetValue(id,out last)||last<DateTime.UtcNow.AddMinutes(-5))
    changes[id]=row.price;
   marks.Add(row.mark);
   amounts.Add(row.price);
  }
  string status=string.IsNullOrEmpty(key)?"Нужна авторизация":listingCatalog==null?
   (listingLoading?"Загрузка предметов…":"Каталог недоступен"):"Откройте «Предметы» и прокрутите список";
  if(changes.Count>0){
   var next=new Dictionary<string,int>(savedListings);
   foreach(var p in changes)next[p.Key]=p.Value;
   string path=Path.Combine(folder,"listings.csv");
   try{
    File.WriteAllLines(path+".tmp",next.Select(p=>p.Key+";"+p.Value));
    if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
    savedListings=next;
    foreach(var p in changes){listingQueue[p.Key]=p.Value;listingTimes[p.Key]=DateTime.UtcNow;}
   }catch(Exception){marks.Clear();amounts.Clear();status="Не удалось записать цены";}
  }
  SendListings();
  if(marks.Count>0)status="Считано "+marks.Count+" из "+listingCardCount+" · "+(listingQueue.Count==0?"на сайте":listingSending?"отправка…":"локально · повтор отправки");
  string text="Сканирование маркетплейса\n"+status;
  if(cacheKey!="listings"||listingStatus!=text||!marketMarks.SequenceEqual(marks)||!listingAmounts.SequenceEqual(amounts)){
   listingAmounts=amounts;marketMarks=marks;
  }
  listingStatus=text;cacheKey="listings";ShowMarketMarks();
 }
 static int ListingsTest(string path){
  File.WriteAllText("listings.log","");
  if(File.Exists("listings-test.json"))listingCatalog=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Dictionary<string,string>>(File.ReadAllText("listings-test.json"));
  using(var src=new Bitmap(path))foreach(int h in new[]{2160,1440,1080})
   using(var b=new Bitmap(src,src.Width*h/src.Height,h)){
    var rows=ReadListings(b,true,0);
    if(listingCatalog!=null)foreach(var row in rows){
     string id;
     if(!ResolveListing(row.name,out id))return 3;
     File.AppendAllText("listings.log","match "+id+"="+row.price+"\n");
    }
    File.AppendAllText("listings.log","total "+rows.Count+"\n");
    if(ReadListings(b,false,0).Count!=0)return 1;
    using(var g=Graphics.FromImage(b))g.FillRectangle(Brushes.Black,0,h*31/100,b.Width/8,h/20);
    if(ReadListings(b,true,0).Count!=0)return 2;
   }
  return 0;
 }
}

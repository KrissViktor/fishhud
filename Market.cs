using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
partial class Fish {
 static string cacheKey;
 static readonly System.Collections.Concurrent.ConcurrentDictionary<string,byte> iconQueue=new System.Collections.Concurrent.ConcurrentDictionary<string,byte>();
 static void QueueIcon(Bitmap frame,Rectangle area,string fish){
  if(!enabled||!pictures||!new Rectangle(Point.Empty,frame.Size).Contains(area)||!iconQueue.TryAdd(fish,0))return;
  using(var crop=frame.Clone(area,frame.PixelFormat))
  using(var ms=new MemoryStream()){
   crop.Save(ms,System.Drawing.Imaging.ImageFormat.Jpeg);
   var bytes=Convert.ToBase64String(ms.ToArray());
   System.Threading.Tasks.Task.Run(delegate{
    try{if(enabled&&pictures)Send("/icon",new{name=fish,bytes});}
    catch{byte unused;iconQueue.TryRemove(fish,out unused);}
   });
  }
 }
 static Dictionary<string,decimal> Market(Bitmap b,bool test){
  double scale=b.Height/2160.0;
  Func<int,int> px=v=>(int)Math.Round(v*scale);
  int left=b.Width/2-px(1920);
  Func<int,int,int> color=(x,y)=>b.GetPixel(left+px(x),y).ToArgb()&0xffffff;
  if(left+px(570)<0||color(800,px(180))!=0x161616||color(2600,px(190))!=0x161616){
   cacheKey=null;return null;
  }
  var lines=new List<int>();
  for(int y=px(670);y<px(1850);y++){
   if(color(800,y)<=0x131313&&color(800,y-1)>0x131313&&color(800,y-3)==0x161616&&color(1480,y+2)==0x111111&&color(1480,y-3)==0x161616)lines.Add(y);
  }
  if(lines.Count==0)return null;
  int hash=1;
  foreach(int y in lines)
   for(int a=610;a<740;a+=4)
    for(int j=53;j<86;j+=4)hash=unchecked(hash*31+color(a,y+px(j)));
  string key=string.Join(",",lines)+"-"+hash;
  if(key==cacheKey&&!test)return null;
  var result=new Dictionary<string,decimal>();
  foreach(int y in lines){
   if(y-px(380)<px(340))continue;
   for(int i=0;i<4;i++){
    int x=left+px(607+i*680);
    string name=Read(b,new Rectangle(x,y-px(380),px(520),px(60))).Trim();
    if(!prices.Keys.Any(n=>Clean(n)==Clean(name))){
     var small=new Rectangle(x,y-px(380),px(185),px(60));
     name=Read(b,small);
     if(!prices.Keys.Any(n=>Clean(n)==Clean(name)))name=Read(b,small,3);
    }
    string price=Read(b,new Rectangle(x,y+px(34),px(165),px(73)));
    if(!price.StartsWith("$"))price=Read(b,new Rectangle(x+px(35),y+px(39),px(110),px(62)));
    if(test)File.AppendAllText("market.log",name+" | "+price+Environment.NewLine);
    string fish=prices.Keys.FirstOrDefault(n=>Clean(n)==Clean(name));
    decimal value;
    var m=Regex.Match(price.Replace(" ",""),@"^\$?(\d[.,]\d{2})$");
    if(fish!=null&&m.Success&&Number(m.Groups[1].Value,out value)&&value>0&&value<5){
     result[fish]=value;
     if(!test)QueueIcon(b,new Rectangle(x+px(105),y-px(306),px(375),px(222)),fish);
    }
   }
  }
  cacheKey=key;
  return result;
 }

 static string MarketFile {get{return Path.Combine(folder,"market.csv");}}
 static bool requested;
 static DateTime statusUntil;
 static string marketStatus;
 static void ApplyPrices(Dictionary<string,decimal> found){
  if(found.Any(p=>prices[p.Key]!=p.Value)){
   var next=new Dictionary<string,decimal?>(prices);
   foreach(var p in found)next[p.Key]=p.Value;
   File.WriteAllLines(MarketFile+".tmp",next.Select(p=>p.Key+";"+(p.Value.HasValue?p.Value.Value.ToString("F2",CultureInfo.InvariantCulture):"")));
   if(File.Exists(MarketFile))File.Replace(MarketFile+".tmp",MarketFile,null);
   else File.Move(MarketFile+".tmp",MarketFile);
   foreach(var p in found)prices[p.Key]=p.Value;
  }
  Reprice(Last,found,Save);
  Refresh();
 }
 static void UpdateMarket(Dictionary<string,decimal> found){
  if(found==null)return;
  if(found.Count>0){
   ApplyPrices(found);
   Exchange(found);ReadNotice("Цены прочитаны","Позиций в лавке · "+found.Count);
   requested=false;
  }
  marketStatus=found.Count>0?"Лавка · цен обновлено: "+found.Count:"Лавка · прокрутите список";
  statusUntil=DateTime.UtcNow.AddSeconds(6);
  Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=marketStatus;
 }
 static void Distribute(List<Catch> group,decimal total){
  bool weighted=group.All(c=>c.Value>0);
  Func<Catch,decimal> weight=c=>weighted?c.Value.Value:c.Grams;
  decimal sum=group.Sum(weight),running=0,paid=0;
  foreach(var c in group){
   running+=weight(c);
   decimal target=Math.Round(total*running/sum,2,MidpointRounding.AwayFromZero);
   c.Paid=target-paid;
   paid=target;
  }
 }
 static void SaveGroup(List<Catch> group,decimal total){
  var old=group.Select(c=>c.Paid).ToArray();
  Distribute(group,total);
  int done=0;
  try{
   foreach(var c in group){Save(c);done++;}
  }catch{
   for(int i=0;i<group.Count;i++)group[i].Paid=old[i];
   for(int i=0;i<done;i++)Save(group[i]);
   throw;
  }
 }
}




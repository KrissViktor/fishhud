using System.Windows.Controls;
using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
partial class Fish {
 static string cacheKey;
 static List<PointF> drawnMarket;
 static List<PointF> marketMarks=new List<PointF>();
 static void ShowMarketMarks(){
  if(cacheKey==null||(marketMarks.Count==0&&mode!=4)||hidden||mapOpen||phoneOpen||panel!=null||!Game()||IsIconic(target)){
   marketLayer.Hide();return;
  }
  var area=GameArea(target);
  if(area.IsEmpty){marketLayer.Hide();return;}
  double scale=System.Windows.SystemParameters.PrimaryScreenWidth/System.Windows.Forms.Screen.PrimaryScreen.Bounds.Width;
  marketLayer.Left=area.Left*scale;
  marketLayer.Top=area.Top*scale;
  double width=area.Width*scale,height=area.Height*scale;
  DrawMarks(width,height);
  if(!marketLayer.IsVisible)marketLayer.Show();
 }
 static void DrawMarks(double width,double height){
  if(drawnMarket!=marketMarks||marketLayer.Width!=width||marketLayer.Height!=height){
   marketLayer.Width=width;marketLayer.Height=height;
   var canvas=(Canvas)marketLayer.Content;
   canvas.Children.Clear();
   double d=Math.Max(18,height/42);
   for(int index=0;index<marketMarks.Count;index++){
    var point=marketMarks[index];
    var badge=new Border{
     Width=d,Height=d,CornerRadius=new System.Windows.CornerRadius(d/2),
     Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(13,135,90)),
     BorderBrush=System.Windows.Media.Brushes.White,BorderThickness=new System.Windows.Thickness(1),
     Child=new TextBlock{Text="✓",FontFamily=new System.Windows.Media.FontFamily("Segoe UI Symbol"),
      FontSize=d*.66,FontWeight=System.Windows.FontWeights.Bold,Foreground=System.Windows.Media.Brushes.White,
      HorizontalAlignment=System.Windows.HorizontalAlignment.Center,VerticalAlignment=System.Windows.VerticalAlignment.Center}
    };
    if(cacheKey=="listings"&&mode==4&&index<listingAmounts.Count){
     var caption=(TextBlock)badge.Child;
     caption.Text="✓  $"+listingAmounts[index].ToString("N0",CultureInfo.InvariantCulture).Replace(',', ' ');
     caption.FontFamily=new System.Windows.Media.FontFamily("Segoe UI");
     caption.FontSize=d*.53;
     badge.Padding=new System.Windows.Thickness(d*.29,0,d*.29,0);
     badge.Width=double.NaN;
     badge.Measure(new System.Windows.Size(double.PositiveInfinity,d));
     badge.Width=badge.DesiredSize.Width;
    }
    Canvas.SetLeft(badge,point.X*width+d/2-badge.Width);Canvas.SetTop(badge,point.Y*height-d/2);
    canvas.Children.Add(badge);
   }
   if(cacheKey=="listings"&&mode==4){
    var label=new TextBlock{Text=listingStatus,TextWrapping=System.Windows.TextWrapping.Wrap,Width=d*8,FontSize=d*.48,
     Foreground=System.Windows.Media.Brushes.White,Background=new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromArgb(230,22,22,24)),
     Padding=new System.Windows.Thickness(d*.25)};
    Canvas.SetLeft(label,d);Canvas.SetTop(label,height*.59);canvas.Children.Add(label);
   }
   if(cacheKey=="buyer"&&BuyerStatus!=""){
    var status=new TextBlock{Text=BuyerStatus,FontSize=d*.53,Foreground=System.Windows.Media.Brushes.White};
    Canvas.SetLeft(status,width/2-5*d);Canvas.SetTop(status,height/9-d*.35);
    canvas.Children.Add(status);
   }
   drawnMarket=marketMarks;
  }
 }
 static void TestMarketMarks(){
  foreach(int height in new[]{1080,1440,2160}){
   int width=height*16/9;
   marketMarks=new List<PointF>{new PointF(.3f,.4f),new PointF(.8f,.7f)};
   DrawMarks(width,height);
   var children=((Canvas)marketLayer.Content).Children;
   if(children.Count!=2||Math.Abs(Canvas.GetLeft(children[1])+((Border)children[1]).Width/2-width*.8)>1)throw new Exception("Market position");
   marketMarks=new List<PointF>{new PointF(.5f,.5f)};
   DrawMarks(width,height);
   if(children.Count!=1||Math.Abs(Canvas.GetTop(children[0])+((Border)children[0]).Height/2-height*.5)>1)throw new Exception("Market scroll");
   marketMarks.Clear();drawnMarket=null;DrawMarks(width,height);
   if(children.Count!=0)throw new Exception("Market clear");
   int previousMode=mode;
   mode=4;cacheKey="listings";
   marketMarks=new List<PointF>{new PointF(.5f,.5f)};
   listingAmounts=new List<int>{450000};
   DrawMarks(width,height);
   var priceBadge=(Border)children[0];
   if(((TextBlock)priceBadge.Child).Text!="✓  $450 000"||priceBadge.Width>width*.075)
    throw new Exception("Listing price badge");
   mode=previousMode;cacheKey=null;listingAmounts.Clear();marketMarks=new List<PointF>();
   DrawMarks(width,height);
  }
 }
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
  if(lines.Count==0){cacheKey=null;return null;}
  int hash=1;
  foreach(int y in lines)
   for(int col=0;col<4;col++){
   for(int a=610+680*col;a<990+680*col;a+=8)
    for(int j=330;j<375;j+=6)hash=unchecked(hash*31+color(a,y-px(j)));
   for(int a=610+680*col;a<740+680*col;a+=4)
    for(int j=53;j<86;j+=4)hash=unchecked(hash*31+color(a,y+px(j)));
   }
  string key=b.Size+"-"+string.Join(",",lines)+"-"+hash;
  if(key==cacheKey&&!test)return null;
  if(!test)marketLayer.Dispatcher.BeginInvoke(new Action(marketLayer.Hide));
  var marks=new List<PointF>();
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
     marks.Add(new PointF((x+px(535))/(float)b.Width,(y-px(270))/(float)b.Height));
     if(!test)QueueIcon(b,new Rectangle(x+px(105),y-px(306),px(375),px(222)),fish);
    }
   }
  }
  marketMarks=marks;
  cacheKey=key;
  return result;
 }

 static string MarketFile {get{return Path.Combine(folder,"market.csv");}}
 static bool requested;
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
   Exchange(found);
   requested=false;
  }
  Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=requested?"Лавка · прокрутите список":"●  Автозапись включена";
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




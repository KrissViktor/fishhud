using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Globalization;
partial class Overlay {
 static string Recognize(Bitmap b,bool raw=false){
 return Fish.Read(b,new Rectangle(0,0,b.Width,b.Height),1);
 }
 static Bitmap Template(string name){
 using(var stream=typeof(Overlay).Assembly.GetManifestResourceStream(name))
 using(var b=new Bitmap(stream))return new Bitmap(b);
 }
 static string ReadPart(Bitmap b,int x,int y,int w,int h){
 using(var part=b.Clone(new Rectangle(x,y,w,h),b.PixelFormat))return Recognize(part,true).Trim().ToLowerInvariant();
 }
 static bool PassData(Bitmap b,out int lv,out int sec){
 lv=0;sec=-1;
 foreach(int scale in new[]{2,3,1}){
  string text=Fish.Read(b,new Rectangle(450,125,176,55),scale);
  var m=Regex.Match(text,@"^\s*([0-5]?\d)\s*[мm]\s*([0-5]?\d)\s*[сc]?\s*$",RegexOptions.IgnoreCase);
  if(!m.Success)continue;
  sec=60*int.Parse(m.Groups[1].Value)+int.Parse(m.Groups[2].Value);
  break;
 }
 if(sec<0)return false;
 foreach(int scale in new[]{2,3,1}){
  var level=Fish.Read(b,new Rectangle(13,20,155,64),scale);
  var number=Regex.Match(level,@"^\s*(\d{1,3})(?!\d)");
  if(number.Success&&int.TryParse(number.Groups[1].Value,out lv)&&lv>0)break;
 }
 return true;
 }
 static Bitmap steak=Template("food.png"),flask=Template("water.png");
 class Stock {
 public int food,water,count,drinks;
 public bool unknown;
 public Point meat,bottle;
 }
 static int Gauge(Bitmap b,int y,bool food){
 int n=0;
 for(int x=0;x<576;x++){
 var c=b.GetPixel((b.Width==W?1624:88)+x,b.Width==W?y:y-958);
 if(food?c.R>210&&c.G>150&&c.B<120:c.B>205&&c.G>130&&c.R<130)n++;
 }
 return (int)Math.Round(n*100.0/576);
 }
 static bool Inventory(Bitmap b){
 int hits=0;
 for(int x=1552;x<1584;x+=2)for(int y=974;y<1006;y+=2){
 var a=b.GetPixel(x,y);var c=b.GetPixel(x,y+54);
 if(a.R>210&&a.G>150&&a.B<120&&c.B>200&&c.R<130)hits++;
 }
 return hits>12&&ReadPart(b,2350,100,215,62).Contains("инвентарь");
 }
 static bool SameItem(Bitmap b,Point p,bool drink){
 var icon=drink?flask:steak;
 for(int dy=-2;dy<=2;dy++)for(int dx=-2;dx<=2;dx++){
 int bad=0;
 for(int y=-34;y<=8&&bad<=19;y+=3)for(int x=-31;x<=31;x+=3){
 var a=icon.GetPixel((drink?63:61)+x,66+y);
 if(a.R<65&&a.G<65&&a.B<65)continue;
 var c=b.GetPixel(p.X+x+dx,p.Y+y+dy);
 if(Math.Abs(a.R-c.R)+Math.Abs(a.G-c.G)+Math.Abs(a.B-c.B)>85)bad++;
 }
 if(bad<=19)return true;
 }
 return false;
 }
 static Stock Inspect(Bitmap b){
 if(!Inventory(b))return null;
 var s=new Stock{food=Gauge(b,990,true),water=Gauge(b,1044,false)};
 for(int row=0;row<17;row++)for(int col=0;col<6;col++){
 var p=new Point(2398+(int)Math.Round(col*108.5),240+(int)Math.Round(row*108.5));
 if(SameItem(b,p,false)){s.count++;if(s.meat.IsEmpty)s.meat=p;}
 else if(SameItem(b,p,true)){
 var label=ReadPart(b,p.X-22,p.Y+11,77,43);
 var m=Regex.Match(label.Replace("0/0","%"),@"^\s*(100|80|60|40|20|0)\s*%");
 if(!m.Success){s.unknown=true;continue;}
 int qty=int.Parse(m.Groups[1].Value)/20;
 s.drinks+=qty;if(qty>0&&s.bottle.IsEmpty)s.bottle=p;
 }
 }
 return s;
 }
}


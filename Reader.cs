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
 static bool PassAtBar(Bitmap b,out int lv,out int sec){
  lv=0;sec=-1;
  int h=b.Height;
  // The season pass can occupy a smaller window. Trace its progress bar.
  for(int y=h*30/100;y<h*47/100;y+=2){
   for(int x=b.Width/2-h*60/100;x<b.Width/2-h/5;x+=3){
    if(x<1)continue;
    var c=b.GetPixel(x,y);
    if(c.B<220||Math.Abs(c.G-137)>24||Math.Abs(c.R-82)>24)continue;
    int l=x,r=x;
    while(l>0&&BarPixel(b.GetPixel(l-1,y)))l--;
    while(r<b.Width&&BarPixel(b.GetPixel(r,y)))r++;
    // Anti-aliasing at the boundary between the fill and track.
    if(r+3<b.Width&&BarPixel(b.GetPixel(r+2,y))){
     r+=2;
     while(r<b.Width&&BarPixel(b.GetPixel(r,y)))r++;
    }
    x=r;
    int w=r-l;
    if(w<h*.18||w>h*.30||l<20)continue;
    double k=w/576.0;
    var time=new Rectangle(l+(int)(426*k),y+(int)(26*k),(int)(166*k),(int)(54*k));
    if(time.Right>b.Width)continue;
    foreach(int scale in new[]{2,3,4,1}){
     string text=Fish.Read(b,time,scale);
     var match=Regex.Match(text,@"^\s*([0-5]?\d)\s*[мm]\s*([0-5]?\d)\s*[сc]?\s*$",RegexOptions.IgnoreCase);
     if(!match.Success)continue;
     sec=60*int.Parse(match.Groups[1].Value)+int.Parse(match.Groups[2].Value);
     foreach(int zoom in new[]{2,1,3}){
     string number=ReadMaskedStrip(b,l-(int)(12*k),y-(int)(73*k),(int)(62*k),(int)(55*k),145,zoom,3);
     var n=Regex.Match(number,@"^(\d{1,3})\1\1$");
     if(n.Success){lv=int.Parse(n.Groups[1].Value);break;}
     }
     return true;
    }
   }
  }
  return false;
 }
 static bool BarPixel(Color c){
  return (c.B>185&&c.G>90&&c.G<170&&c.R<120)||(c.R>=34&&c.R<65&&c.G>=37&&c.G<70&&c.B>=42&&c.B<83);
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
 int best=0;
 for(int row=y-12;row<=y+12;row++){
  int n=0;
  for(int x=1615;x<2208;x++){
   var c=b.GetPixel(x,row);
   if(food?c.R>210&&c.G>150&&c.B<120:c.B>205&&c.G>130&&c.R<130)n++;
  }
  best=Math.Max(best,n);
 }
 return Math.Min(100,(int)Math.Round(best*100.0/576));
 }
 static bool Inventory(Bitmap b){
 int hits=0;
 for(int x=1552;x<1584;x+=2)for(int y=974;y<1006;y+=2){
 var a=b.GetPixel(x,y);var c=b.GetPixel(x,y+54);
 if(a.R>210&&a.G>150&&a.B<120&&c.B>200&&c.R<130)hits++;
 }
 return hits>12&&ReadPart(b,2350,100,215,62).Contains("вентарь");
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
 static Stock Inspect(Bitmap frame){
  // Normalize both grids around the player, independently of the aspect ratio.
  int top=0;
  if(frame.GetPixel(frame.Width/2,4).R>245){
   while(top<frame.Height/20&&frame.GetPixel(frame.Width/2,top+2).R>245)top++;
   if(top<10||top>=frame.Height/20)top=0;else top+=2;
  }
  int height=frame.Height-top;
  double k=height/(double)H;
  int cx=frame.Width/2;
  if(cx<400*k)return null;
  bool blue=false;
  for(int y=1018;y<1072&&!blue;y+=3)for(int x=1546;x<1604;x+=3){
   var c=frame.GetPixel(cx+(int)((x-1920)*k),top+(int)(y*k));
   if(c.B>200&&c.R<130&&c.G>125){blue=true;break;}
  }
  if(!blue)return null;
  using(var b=new Bitmap(W,H)){
   using(var g=Graphics.FromImage(b))g.DrawImage(frame,new Rectangle(0,0,W,H),new RectangleF((float)(cx-1920*k),top,(float)(W*k),height),GraphicsUnit.Pixel);
   if(!Inventory(b))return null;
   var s=new Stock{food=Gauge(b,990,true),water=Gauge(b,1044,false)};
   ScanGrid(b,s,2398,240,17);
   ScanGrid(b,s,902,1215,8);
   return s;
  }
 }
 static void ScanGrid(Bitmap b,Stock s,int left,int top,int rows){
 for(int row=0;row<rows;row++)for(int col=0;col<6;col++){
 var p=new Point(left+(int)Math.Round(col*108.5),top+(int)Math.Round(row*108.5));
 if(SameItem(b,p,false)){s.count++;if(s.meat.IsEmpty)s.meat=p;}
 else if(SameItem(b,p,true)){
 var label=ReadPart(b,p.X-22,p.Y+11,77,43);
 var m=Regex.Match(label.Replace("0/0","%"),@"^\s*(100|80|60|40|20|0)\s*%");
 if(!m.Success){
  foreach(int threshold in new[]{120,105,135}){
   string digits=ReadMaskedStrip(b,p.X-9,p.Y+16,33,25,threshold,2,3);
   m=Regex.Match(digits,@"^(80|60|40|20)\1\1$");
   if(m.Success)break;
  }
 }
 if(!m.Success){s.unknown=true;continue;}
 int qty=int.Parse(m.Groups[1].Value)/20;
 s.drinks+=qty;if(qty>0&&s.bottle.IsEmpty)s.bottle=p;
 }
 }
 }
}

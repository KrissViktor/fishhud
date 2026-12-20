using System;
using System.IO;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Globalization;
partial class Overlay {
 static string FuelOCR(Bitmap b,int x,int y,int w,int h,int scale){
 using(var a=new Bitmap(w,h))using(var z=new Bitmap(w*(scale>=5?4:scale)+40,h*3+40))using(var g=Graphics.FromImage(z)){
 // Estimate background separately for each strip from the margins outside the digits.
 for(int i=0;i<w;i++){
 int sum=0,n=0;
 for(int k=Math.Max(0,i-5);k<=Math.Min(w-1,i+5);k++){
 sum+=b.GetPixel(x+k,y).G+b.GetPixel(x+k,y+h-1).G;n+=2;
 }
 int threshold=Math.Max(155,Math.Min(225,sum/n+(255-sum/n)*(scale==5?57:scale==6?63:50)/100));
 for(int j=0;j<h;j++){
 var c=b.GetPixel(x+i,y+j);
 int lo=Math.Min(c.R,Math.Min(c.G,c.B)),hi=Math.Max(c.R,Math.Max(c.G,c.B));
 a.SetPixel(i,j,lo>threshold&&hi-lo<48?Color.White:Color.Black);
 }}
 g.Clear(Color.Black);g.DrawImage(a,20,20,w*(scale>=5?4:scale),h*3);
 return Recognize(z,true).Replace(" ","").Replace(',','.');
 }}
 static int Divider(Bitmap b){
 int best=0,line=-1;
 for(int y=40;y<=123;y++){
 int score=0;
 for(int x=265;x<=300;x++){
 int diff=b.GetPixel(x,y).G-Math.Max(b.GetPixel(x,y-3).G,b.GetPixel(x,y+3).G);
 if(diff>23)score++;
 }
 if(score>best){best=score;line=y;}
 }
 return best>=26?line:-1;
 }
 static string GaugeText(Bitmap b,int s){
 int offset=Divider(b)-100;
 if(offset < -60)return "";
 int zoom=s>=5?4:s;
 return FuelOCR(b,255,64+offset,59,32,s)+"|"+FuelOCR(b,255,104+offset,59,32,s)+"|"+FuelOCR(b,12,204+offset,205,43,zoom);
 }
 internal static int SelfTest(){using(var o=new Overlay()){
 using(var b=new Bitmap(560,320))using(var g=Graphics.FromImage(b)){
 o.DrawDrive(g);
 if(steak==null||flask==null||Recognize(b,true).Length==0)return 61;
 }
 for(int i=0;i<8;i++)o.RecordDrive(new Vehicle{litres=i<3?106:i<6?105:130,capacity=130,odo=100+i*.1},i*2000);
 if(o.car.used!=1||Math.Abs(o.car.km-.4)>.001||o.car.seconds!=8)return 53;
 for(int i=8;i<10;i++)o.RecordDrive(new Vehicle{litres=30,capacity=60,odo=2},i*2000);
 if(o.cars.Count!=2||o.car.used!=0)return 54;
 o.car.plate="AAAAAAAAAAAAAAAAAAAAAAAA";
 for(int i=10;i<12;i++)o.RecordDrive(new Vehicle{litres=30,capacity=60,odo=2,plate="BBBBBBBBBBBBBBBBBBBBBBBB"},10000+i*2000);
 if(o.cars.Count!=3)return 55;
 var keep=o.car;keep.pinned=true;
 for(int i=0;i<2;i++)o.RecordDrive(new Vehicle{litres=29,capacity=60,odo=340},40000+i*2000);
 if(o.car!=keep||keep.km!=0||o.cars.Count!=3)return 58;
 o.cars.Clear();o.car=o.pending=null;
 var one=new Vehicle{capacity=95,litres=43,odo=9954.32,km=10,used=3,plate="AAAAAAAAAAAAAAAAAAAAAAAA"};
 o.cars.Add(one);
 for(int i=0;i<2;i++)o.RecordDrive(new Vehicle{litres=30,capacity=95,odo=10250},90000+i*2000);
 if(o.car!=one||one.km!=10||one.used!=3)return 59;
 var sum=Combine(new List<Vehicle>{one,new Vehicle{capacity=95,km=3,used=1}});
 if(sum.km!=13||sum.used!=4||sum.odo!=10250)return 60;
 }return 0;}
 static string Plate(Bitmap b){
 using(var a=new Bitmap(600,370)){
 int[] rows=new int[370];
 for(int y=0;y<370;y++)for(int x=0;x<600;x++){
 var c=b.GetPixel(1620+x,1450+y);
 bool gold=c.R>36&&c.R>c.B*2&&c.G>c.B*1.6&&c.G<c.R&&c.G>c.R*.55;
 a.SetPixel(x,y,gold?Color.White:Color.Black);if(gold)rows[y]++;
 }
 int best=0,by=0;
 for(int y=10;y<346;y++){
 int n=0;for(int j=0;j<17;j++)if(rows[y+j]>=6&&rows[y+j]<68)n++;
 if(n>best){best=n;by=y;}
 }
 if(best<13)return "";
 int left=600,right=0;
 for(int y=by;y<by+17;y++)for(int x=0;x<600;x++)if(a.GetPixel(x,y).R>0){left=Math.Min(left,x);right=Math.Max(right,x);}
 if(right-left<45||right-left>150)return "";
 // Compare the visible glyph pattern even when OCR cannot transcribe the plate.
 string code="";
 for(int i=0;i<24;i++){
 int bits=0;
 for(int j=0;j<4;j++){
 int n=0;for(int k=0;k<4;k++)for(int l=0;l<2;l++)
 if(a.GetPixel(left+(right-left)*(2*i+l)/48,by+j*4+k).R>0)n++;
 if(n>=3)bits|=1<<j;
 }
 code+=bits.ToString("X");
 }
 return code;
 }}
 class Vehicle {
 public int capacity,litres,used;
 public double odo,km,seconds;
 public string plate="",name="";
 public bool pinned;
 public long seen;
 public string Row(){return string.Format(CultureInfo.InvariantCulture,"{0}|{1}|{2}|{3}|{4}|{5}|{6}",capacity,litres,odo,used,km,seconds,plate)+"|"+name+"|"+seen+"|"+(pinned?"1":"0");}
 }
 readonly List<Vehicle> cars=new List<Vehicle>();
 readonly string garage=Path.Combine(Fish.folder,"vehicles.tsv");
 Vehicle car,pending;
 string driveStatus="Ищу спидометр",reward="",inventoryTime="";
 DateTime rewardEnd;
 Stock supplies;
 long lastDrive,nextDrive,pendingAt;
 readonly System.Diagnostics.Stopwatch road=new System.Diagnostics.Stopwatch();
 void LoadGarage(){
 if(cars.Count==0&&File.Exists(garage))foreach(var line in File.ReadAllLines(garage)){
 var p=line.Split('|');if(p.Length!=7&&p.Length!=10)continue;
 try{var ci=CultureInfo.InvariantCulture;cars.Add(new Vehicle{capacity=int.Parse(p[0]),litres=int.Parse(p[1]),odo=double.Parse(p[2],ci),used=int.Parse(p[3]),km=double.Parse(p[4],ci),seconds=double.Parse(p[5],ci),plate=p[6],name=p.Length>7?p[7]:"",seen=p.Length>7?long.Parse(p[8]):0,pinned=p.Length>7&&p[9]=="1"});}catch(FormatException){}
 }
 }
 static Vehicle Meter(Bitmap b){
 string fuel="",tank="",distance="";
 foreach(int scale in new[]{3,4,5,6}){
 var parts=GaugeText(b,scale).Split('|');
 if(parts.Length!=3)continue;
 if(Regex.IsMatch(parts[0],@"^\d{1,4}$"))fuel=parts[0];
 if(Regex.IsMatch(parts[1],@"^\d{1,4}$"))tank=parts[1];
 if(Regex.IsMatch(parts[2],@"^\d{1,7}\.\d{2}(?!\d)"))distance=parts[2];
 var m=Regex.Match(fuel+"|"+tank+"|"+distance,@"^(\d{1,4})\|(\d{1,4})\|(\d{1,7}\.\d{2})(?!\d)");
 if(!m.Success)continue;
 var v=new Vehicle{litres=int.Parse(m.Groups[1].Value),capacity=int.Parse(m.Groups[2].Value),odo=double.Parse(m.Groups[3].Value,CultureInfo.InvariantCulture)};
 if(v.capacity>=5&&v.litres<=v.capacity)return v;
 }
 return null;
 }
 static bool PlateMatch(string a,string b){
 return a.Length==24&&b.Length==24&&a.Zip(b,(x,y)=>x==y?0:1).Sum()<=5;
 }
 static bool Near(Vehicle a,Vehicle b,double max){
 return a!=null&&a.capacity==b.capacity&&b.odo>=a.odo-.001&&b.odo-a.odo<=max;
 }
 void RecordDrive(Vehicle v,long now){
 if(v==null){if(now-pendingAt>6000)pending=null;driveStatus=car!=null&&now-lastDrive<=6000?"Последний замер":"Ищу показания приборов";return;}
 var prev=now-pendingAt>7000?null:pending;pendingAt=now;pending=new Vehicle{capacity=v.capacity,litres=v.litres,odo=v.odo,plate=v.plate};
 if(!Near(prev,v,.65)||prev.litres!=v.litres){driveStatus="Подтверждаю замер";return;}
 if(!PlateMatch(prev.plate,v.plate))v.plate="";
 double dt=(now-lastDrive)/1000.0;
 bool continuous=dt>0&&dt<=7&&Near(car,v,dt*.22+.05);
 var match=cars.FirstOrDefault(c=>c.capacity==v.capacity&&PlateMatch(c.plate,v.plate));
 var pin=cars.FirstOrDefault(c=>c.pinned&&c.capacity==v.capacity);
 if(pin!=null&&pin!=car||pin==null&&match!=null&&match!=car)continuous=false;
 if(continuous&&pin==null&&car.plate!=""&&v.plate!=""&&!PlateMatch(car.plate,v.plate)&&Math.Abs(car.litres-v.litres)>5)continuous=false;
 if(!continuous){
 var choices=cars.Where(c=>c.capacity==v.capacity&&(v.plate==""||c.plate==""||PlateMatch(c.plate,v.plate))).ToList();
 var pick=pin??match;
 if(pick==null&&choices.Contains(car)&&Near(car,v,Math.Max(2,dt*.22))&&Math.Abs(car.litres-v.litres)<=5)pick=car;
 if(pick==null&&choices.Count>0){
 var ranked=choices.Where(c=>v.odo>=c.odo-.02).OrderBy(c=>Cost(c,v)).ToList();
 if(ranked.Count==1||ranked.Count>1&&Cost(ranked[1],v)-Cost(ranked[0],v)>1.0)pick=ranked[0];
 if(pick==null){car=null;driveStatus="Выберите авто в таблице";return;}
 }
 car=pick;
 if(car==null){car=new Vehicle{capacity=v.capacity};cars.Add(car);}
 }else if(car.litres>=v.litres&&car.litres-v.litres<=3){
 if(solo)LogDrive(dt,v.odo-car.odo,car.litres-v.litres);
 car.seconds+=dt;car.km+=v.odo-car.odo;car.used+=car.litres-v.litres;
 }
 car.seen=DateTime.UtcNow.Ticks;
 if(car.plate==""&&v.plate!="")car.plate=v.plate;
 car.odo=v.odo;car.litres=v.litres;lastDrive=now;
 driveStatus=Title(car)+(pin!=null?" · закреплено":match!=null?" · номер":" · по данным");
 }
 void SaveGarage(){
 if(cars.Count==0)return;
 File.WriteAllLines(garage+".tmp",cars.Select(c=>c.Row()));
 if(File.Exists(garage))File.Replace(garage+".tmp",garage,null);else File.Move(garage+".tmp",garage);
 }
 internal Action Measure(Bitmap frame){
  long now=road.ElapsedMilliseconds;
  if(now<nextDrive)return null;
  nextDrive=now+1600;
  using(var b=new Bitmap(frame,W,H))
  using(var a=b.Clone(new Rectangle(3400,1800,340,270),b.PixelFormat))
  using(var panel=b.Clone(new Rectangle(810,650,640,200),b.PixelFormat)){
   var v=Meter(a);
   if(v!=null)v.plate=Plate(b);
   var bag=Inspect(b);
   int level,seconds;
   bool pass=PassData(panel,out level,out seconds);
   return delegate{
    Fish.ObserveMeter(v!=null);if(Visible)RecordDrive(v,now);
    if(bag!=null){ObserveFood(bag.food);supplies=bag;inventoryTime=DateTime.Now.ToString("HH:mm");}
    if(pass){rewardEnd=DateTime.UtcNow.AddSeconds(seconds);reward="Ур. "+level;}
    if(Visible){SaveGarage();Invalidate();}
   };
  }
 }

 DateTime foodAt;
 double rate;
 internal void ObserveFood(int food){
  if(food<0||food>100)return;
  var now=DateTime.UtcNow;
  if(supplies!=null&&supplies.food==food&&Food==food)return;
  double minutes=(now-foodAt).TotalMinutes;
  if(supplies!=null&&food<supplies.food&&minutes>=1&&minutes<=60){
   double sample=(supplies.food-food)/minutes;
   rate=rate==0?sample:rate*.7+sample*.3;
  }
  foodAt=now;
  try{
   var file=Path.Combine(Fish.folder,"food.csv");
   if(!File.Exists(file))File.WriteAllText(file,"UTC;FoodPercent;PercentPerMinute\r\n");
   File.AppendAllText(file,now.ToString("o")+";"+food+";"+rate.ToString("F4",CultureInfo.InvariantCulture)+Environment.NewLine);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 internal int Food{get{return supplies==null?-1:Math.Max(0,supplies.food-(int)((DateTime.UtcNow-foodAt).TotalMinutes*rate));}}
 internal string FoodText{get{return supplies==null?"Еда и вода · инвентарь (I)":"Еда "+Food+"%"+(rate>0?" ≈ "+(int)(Food/rate)+" мин":"")+"   Вода "+supplies.water+"%";}}
 internal static int Countdown(double seconds){return ((int)Math.Ceiling(seconds)%3600+3600)%3600;}
 internal string RewardText{get{
  if(reward=="")return "Награда · откройте F2";
  int left=Countdown((rewardEnd-DateTime.UtcNow).TotalSeconds);
  return reward+" · F2   "+(left/60).ToString("00")+":"+(left%60).ToString("00");
 }}
 internal string Footer{get{return FoodText+"\n"+RewardText;}}
 void DrawDrive(Graphics g){
 Color blue=Color.LightSkyBlue,mint=Color.Aquamarine;
 using(var pen=new Pen(mint,2)){
  if(tracking){
   g.DrawRectangle(pen,21,17,19,15);
   g.DrawLines(pen,new[]{new Point(40,21),new Point(47,21),new Point(52,27),new Point(52,32),new Point(40,32)});
   g.DrawEllipse(pen,25,32,6,6);g.DrawEllipse(pen,43,32,6,6);
  }else{
   g.DrawArc(pen,21,14,30,30,150,240);
   g.DrawLine(pen,36,29,44,21);g.DrawEllipse(pen,34,27,4,4);
  }
 }
 int split=tracking?251:183;
 Cell(g,tracking?"ДАЛЬНОБОЙЩИК":"ЗА РУЛЁМ",new Rectangle(61,8,split-64,38),21,mint);
 Cell(g,Fish.VersionLabel,new Rectangle(split,8,80,38),18,Color.LightGray);
 Cell(g,driveStatus,new Rectangle(split+82,8,455-split,38),21,Color.White,true);
 var c=car??(driveStatus=="Подтверждаю замер"?pending:null);
 Cell(g,c==null?"Ожидаю данные":string.Format("{0} / {1} л     ·     {2:F2} км",c.litres,c.capacity,c.odo),new Rectangle(21,49,520,46),30,Color.White);
 string km=c==null||c.used==0||c.km<.01?"—":(c.used/c.km).ToString("F3");
 string min=c==null||c.used==0||c.seconds<=0?"—":(60*c.used/c.seconds).ToString("F3");
 Cell(g,km+" л/км      ·      "+min+" л/мин",new Rectangle(21,98,520,40),25,mint);
 Cell(g,c==null?"Таблица машин · ПКМ в трее":string.Format("Учтено {0:F2} км  ·  {1:F1} мин  ·  {2} л",c.km,c.seconds/60,c.used),new Rectangle(21,140,520,34),19,blue);
 int offset=tracking?160:0;
 g.DrawLine(Pens.SlateGray,21,181+offset,539,181+offset);
 var s=supplies;
 Cell(g,FoodText+(s==null?"":"  ·  "+s.count+" порц. / "+s.drinks+" нап."),new Rectangle(21,189+offset,520,41),22,Food>=0&&Food<7?Color.Salmon:Color.White);
 Cell(g,RewardText,new Rectangle(21,233+offset,520,38),22,blue);
 Cell(g,Fish.Shortcut(2)+"   ·   Скрыть"+(s==null?"":"     Запасы на "+inventoryTime),new Rectangle(21,276+offset,520,32),17,Color.LightGray);
 }
}












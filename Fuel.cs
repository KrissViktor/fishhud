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
 if(best>=26)return line;
 // Recover the horizontal separator when a one-pixel stroke is blurred.
 for(int y=40;y<=123;y++){
  int count=0;
  for(int x=265;x<=300;x++){
   int bg=Math.Max(b.GetPixel(x,y-6).G,b.GetPixel(x,y+6).G);
   if(b.GetPixel(x,y).G>bg+12)count++;
  }
  if(count>=30)return y;
 }
 return -1;
 }
 static string GaugeText(Bitmap b,int s){
 int offset=Divider(b)-100;
 if(offset < -60)return "";
 int zoom=s>=5?4:s;
 return FuelOCR(b,255,64+offset,59,32,s)+"|"+FuelOCR(b,255,104+offset,59,32,s)+"|"+FuelOCR(b,12,204+offset,205,43,zoom);
 }
 internal static int SelfTest(){using(var o=new Overlay()){
 using(var b=new Bitmap(560,320)){
 using(var g=Graphics.FromImage(b)){g.Clear(Color.Black);g.DrawString("12345",SystemFonts.DefaultFont,Brushes.White,10,10);}
 if(steak==null||flask==null||Recognize(b,true).Length==0)return 61;
 }
 for(int i=0;i<8;i++)o.RecordDrive(new Vehicle{litres=i<3?106:i<6?105:130,plate="CCCCCCCCCCCCCCCCCCCCCCCC",capacity=130,odo=100+i*.1},i*2000);
 if(o.car.used!=1||Math.Abs(o.car.km-.4)>.001||o.car.seconds!=8)return 53;
 for(int i=8;i<10;i++)o.RecordDrive(new Vehicle{litres=30,capacity=60,odo=2,plate="AAAAAAAAAAAAAAAAAAAAAAAA"},i*2000);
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
 for(int i=0;i<2;i++)o.RecordDrive(new Vehicle{litres=30,capacity=95,odo=10250,plate=one.plate},90000+i*2000);
 if(o.car!=one||one.km!=10||one.used!=3)return 59;
 var sum=Combine(new List<Vehicle>{one,new Vehicle{capacity=95,km=3,used=1}});
 for(int i=0;i<4;i++)o.RecordDrive(new Vehicle{litres=78-i/2,capacity=93,odo=2451+i/2,wholeKm=true},100000+i*1600);
 if(o.car.km!=1||o.car.used!=1)return 63;
 if(sum.km!=13||sum.used!=4||sum.odo!=10250)return 60;
 o.RecordDrive(null,135000);
 if(o.car!=null||o.cars.Count!=1)return 64;
 o.RecordDrive(new Vehicle{estimated=true,speed=36,capacity=90,litres=73},112000);
 o.RecordDrive(new Vehicle{estimated=true,speed=72,capacity=90,litres=72},114000);
 if(Math.Abs(o.car.km-.03)>.00001||o.car.used!=1)return 65;
 o.RecordDrive(null,115000);
 if(o.car==null||o.car.used!=1)return 67;
 o.RecordDrive(null,126000);
 if(o.car==null||o.car.used!=1)return 68;
 o.RecordDrive(new Vehicle{estimated=true,speed=230,capacity=90,litres=72},127000);
 if(o.car.used!=1||Math.Abs(o.car.km-.03)>.00001)return 69;
 foreach(int speed in new[]{230,340,230})o.RecordDrive(new Vehicle{estimated=true,speed=speed,capacity=90,litres=72},(o.lastDrive+1600));
 if(o.peak!=230)return 70;
 o.RecordDrive(new Vehicle{capacity=90,litres=72,odo=100,speed=230},133000);
 if(o.car.used!=1||o.peak!=230)return 71;
 o.RecordDrive(null,163000);
 if(o.car!=null||o.cars.Count!=1)return 66;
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
 public int capacity,litres,used,speed=-1;
 public double odo,km,seconds;
 public string plate="",name="";
 public bool estimated,pinned,wholeKm;
 public long seen;
 public string Row(){return string.Format(CultureInfo.InvariantCulture,"{0}|{1}|{2}|{3}|{4}|{5}|{6}",capacity,litres,odo,used,km,seconds,plate)+"|"+name+"|"+seen+"|"+(pinned?"1":"0");}
 }
 readonly List<Vehicle> cars=new List<Vehicle>();
 readonly string garage=Path.Combine(Fish.folder,"vehicles.tsv");
 Vehicle car,pending,tripMeter,sessionOwner;
 long sessionAt,lastDialSeen;
 void EndSession(){
  if(tripMeter!=null&&car==tripMeter){car=null;runCar=null;samples.Clear();}
  tripMeter=sessionOwner=null;sessionAt=0;
 }
 void SessionDrive(Vehicle v,long now,Vehicle owner){
  if(tripMeter==null||tripMeter.capacity!=v.capacity||now-lastDialSeen>30000||
     (owner!=null&&owner!=sessionOwner)){
   EndSession();
   sessionOwner=owner;
   tripMeter=new Vehicle{capacity=v.capacity,litres=v.litres,odo=v.odo,speed=v.speed,estimated=v.estimated};
   runCar=tripMeter;runKm=moving=stopped=peak=idleFuel=totalFuel=0;samples.Clear();
   sessionAt=now;
  }
  lastDialSeen=now;
  car=tripMeter;
  double dt=(now-sessionAt)/1000d;
  if(car.estimated!=v.estimated){
   car.estimated=v.estimated;car.odo=v.odo;dt=0;
  }
  double km=v.estimated?(car.speed+v.speed)*dt/7200d:v.odo-car.odo;
  int used=car.litres-v.litres;
  if(dt>0&&dt<=7&&km>=0&&km<=(v.wholeKm?Math.Ceiling(dt*.22):dt*.22+.05)){
   if(v.estimated)v.odo=car.odo+km;
   if(used<0||used>3){used=0;car.litres=v.litres;}
   Sample(dt,v);
   if(solo)LogDrive(dt,km,used);
   car.seconds+=dt;car.km+=km;car.used+=used;
   if(owner!=null&&owner==sessionOwner){
    owner.seconds+=dt;owner.km+=km;owner.used+=used;owner.litres=v.litres;owner.seen=DateTime.UtcNow.Ticks;
   }
  }
  car.odo=v.odo;car.wholeKm=v.wholeKm;
  car.litres=v.litres;car.speed=v.speed;sessionAt=lastDrive=now;
  driveStatus=(owner==null?"Расход сессии":Title(owner))+(v.speed>=0?" · "+v.speed+" км/ч":"");
 }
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
static string ReadMaskedStrip(Bitmap b,int x,int y,int w,int h,int threshold,int scale,int repeat){
using(var z=new Bitmap((w+10)*scale*repeat+40,h*scale+40))using(var g=Graphics.FromImage(z))using(var m=new Bitmap(w,h)){
g.Clear(Color.Black);
for(int i=0;i<w;i++)for(int j=0;j<h;j++)m.SetPixel(i,j,b.GetPixel(x+i,y+j).G>=threshold?Color.White:Color.Black);
for(int k=0;k<repeat;k++)g.DrawImage(m,20+k*(w+10)*scale,20,w*scale,h*scale);
return Regex.Replace(Recognize(z),@"\s","");}}
 // The compact dial has a short line between fuel and capacity, and five boxed digits.
 static string ClassicNumber(Bitmap b,int x,int y,int threshold){
  string matched=Fish.TemplateNumber(b,new Rectangle(x-33,y-13,66,26),@"^\d{1,4}$",threshold);
  if(matched!="")return matched;
  foreach(int scale in new[]{2,3,4}){
   string s=ReadMaskedStrip(b,x-33,y-13,66,26,threshold,scale,3);
   var m=Regex.Match(s,@"^(\d{1,4})\1\1$");
   if(m.Success)return m.Groups[1].Value;
  }
  return "";
 }
 static Vehicle ClassicMeter(Bitmap b){
  int cx=0,cy=0;
  for(int y=H-433;y<=H-385&&cx==0;y++){
   int start=0;
   for(int x=W-151;x<W-47;x++){
    var c=b.GetPixel(x,y);
    if(c.G>Math.Max(b.GetPixel(x,y-5).G,b.GetPixel(x,y+5).G)+35){
     if(start==0)start=x;
    }else{
     if(start!=0&&x-start>=26&&x-start<=42){
      int mid=(start+x)/2;
      cx=mid;cy=y;break;
     }
     start=0;
    }
   }
  }
  if(cx==0)return null;
  int background=b.GetPixel(cx,cy+5).G;
  string fuel="";
  foreach(int contrast in new[]{32,60,30,70}){
   fuel=ClassicNumber(b,cx,cy-18,background+(255-background)*contrast/100);
   if(fuel!="")break;
  }
  if(fuel=="")return null;
  int peak=background;
  for(int x=cx-22;x<=cx+22;x++)for(int y=cy+11;y<=cy+22;y++)peak=Math.Max(peak,(int)b.GetPixel(x,y).G);
  if(peak-background<14)return null;
  string tank="";
  foreach(int contrast in new[]{55,45,65}){
   tank=ClassicNumber(b,cx,cy+17,background+(peak-background)*contrast/100);
   if(tank!="")break;
  }
  if(tank=="")return null;
  int capacity=int.Parse(tank),litres=int.Parse(fuel);
  if(capacity<5||litres>capacity)return null;
  int floor=b.GetPixel(cx-421,cy+158).G;
  foreach(int threshold in new[]{130,floor+(255-floor)*40/100,145,120,155,110}){
   string s=ReadMaskedStrip(b,cx-446,cy+157,244,28,threshold,threshold==130?3:2,1).ToUpperInvariant().Replace('О','0').Replace('O','0');
   if(Regex.IsMatch(s,@"^\d{5}$"))return new Vehicle{capacity=capacity,litres=litres,odo=int.Parse(s),wholeKm=true,speed=SpeedAt(b,cx-388,cy+1,198,88)};
  }
  return null;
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
 if(v==null){if(tripMeter!=null){
  if(now-lastDialSeen<30000){driveStatus="Последний замер";return;}
  EndSession();
 }if(now-pendingAt>6000)pending=null;driveStatus=car!=null&&now-lastDrive<=6000?"Последний замер":"Ищу показания приборов";return;}
 var selected=cars.FirstOrDefault(c=>c.pinned&&c.capacity==v.capacity);
 if(selected==null&&v.plate!="")selected=cars.FirstOrDefault(c=>c.capacity==v.capacity&&PlateMatch(c.plate,v.plate));
 if(v.estimated||selected==null&&(v.plate==""||tripMeter!=null&&tripMeter.capacity==v.capacity)){
  pending=null;SessionDrive(v,now,selected);return;
 }
 EndSession();
 var prev=now-pendingAt>7000?null:pending;pendingAt=now;pending=new Vehicle{capacity=v.capacity,litres=v.litres,odo=v.odo,plate=v.plate};
 if(!Near(prev,v,v.wholeKm?0:.65)||prev.litres!=v.litres){driveStatus="Подтверждаю замер";return;}
 if(!PlateMatch(prev.plate,v.plate)){
  v.plate="";if(selected==null){SessionDrive(v,now,null);return;}
 }
 double dt=(now-lastDrive)/1000.0;
 bool continuous=dt>0&&dt<=7&&Near(car,v,v.wholeKm?Math.Ceiling(dt*.22):dt*.22+.05);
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
 if(pick==null){SessionDrive(v,now,null);return;}
 }
 car=pick;
 if(car==null){car=new Vehicle{capacity=v.capacity};cars.Add(car);}
 }else if(car.litres>=v.litres&&car.litres-v.litres<=3){
 Sample(dt,v);if(solo)LogDrive(dt,v.odo-car.odo,car.litres-v.litres);
 car.seconds+=dt;car.km+=v.odo-car.odo;car.used+=car.litres-v.litres;
 }
 if(runCar!=car){samples.Clear();runCar=car;runKm=moving=stopped=peak=idleFuel=totalFuel=0;}
 car.speed=v.speed;car.wholeKm=v.wholeKm;car.seen=DateTime.UtcNow.Ticks;
 if(car.plate==""&&v.plate!="")car.plate=v.plate;
 car.odo=v.odo;car.litres=v.litres;lastDrive=now;
 driveStatus=Title(car)+(pin!=null?" · закреплено":match!=null?" · номер":" · по данным");
 }
 void SaveGarage(){
 if(cars.Count==0)return;
 File.WriteAllLines(garage+".tmp",cars.Select(c=>c.Row()));
 if(File.Exists(garage))File.Replace(garage+".tmp",garage,null);else File.Move(garage+".tmp",garage);
 }

 // Match the fuel separator and the two coloured arcs independently of digit OCR.
 static bool DialVisible(Bitmap frame,Bitmap gauge){
  if(Divider(gauge)<0)return false;
  int hits=0;
  for(int deg=8;deg<=37;deg+=3){
   double angle=deg*Math.PI/180;
   for(int side=-1;side<=1;side+=2){
    for(int radius=201;radius<=216;radius++){
     var p=frame.GetPixel(3525+side*(int)(radius*Math.Cos(angle)),1865+(int)(radius*Math.Sin(angle)));
     if(p.R>155&&p.R-p.B>90&&(side<0?p.R-p.G>75:p.G>105)){hits++;break;}
    }
   }
  }
  return hits>=8;
 }
 string StateFile{get{return Path.Combine(Fish.folder,"status.json");}}
 public class StoredStatus {
  public long rewardTicks,foodTicks,waterTicks;
  public double waterRate;
  public string label,time;
  public int food=-1,water,count,drinks;
  public bool unknown;
  public double rate;
 }
 void SaveStatus(){
  var state=new StoredStatus{rewardTicks=rewardEnd.Ticks,label=reward,foodTicks=foodAt.Ticks,waterTicks=waterAt.Ticks,waterRate=waterRate,time=inventoryTime,rate=rate};
  if(supplies!=null){
   state.food=supplies.food;state.water=supplies.water;state.count=supplies.count;
   state.drinks=supplies.drinks;state.unknown=supplies.unknown;
  }
  try{
   File.WriteAllText(StateFile+".tmp",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(state));
   if(File.Exists(StateFile))File.Replace(StateFile+".tmp",StateFile,null);
   else File.Move(StateFile+".tmp",StateFile);
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 void RestoreStatus(){
  if(!File.Exists(StateFile))return;
  try{
   var v=new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<StoredStatus>(File.ReadAllText(StateFile));
   if(v==null)return;
   if(v.rewardTicks>0&&v.rewardTicks<=DateTime.MaxValue.Ticks){
    rewardEnd=new DateTime(v.rewardTicks,DateTimeKind.Utc);reward=v.label??"";
   }
   if(v.food<0||v.food>100||v.water<0||v.water>100||v.foodTicks<=0||v.foodTicks>DateTime.UtcNow.Ticks)return;
   foodAt=new DateTime(v.foodTicks,DateTimeKind.Utc);
   rate=v.rate>=0&&v.rate<=100?v.rate:0;
   waterAt=v.waterTicks>0&&v.waterTicks<=DateTime.UtcNow.Ticks?new DateTime(v.waterTicks,DateTimeKind.Utc):foodAt;
   waterBaseAt=waterAt;waterBase=v.water;
   waterRate=v.waterRate>=.01&&v.waterRate<=100?v.waterRate:0;
   inventoryTime=v.time??"";
   supplies=new Stock{food=v.food,water=v.water,count=v.count,drinks=v.drinks,unknown=v.unknown};
  }catch(Exception e){System.Diagnostics.Debug.WriteLine(e.Message);}
 }
 internal static void TestStatus(){
  using(var a=new Overlay())using(var b=new Overlay()){
   a.rewardEnd=DateTime.UtcNow.AddSeconds(3377);a.reward="Ур. 61";a.SaveStatus();
   a.foodAt=DateTime.UtcNow.AddMinutes(-2);a.rate=.5;a.supplies=new Stock{food=67,water=84,count=12,drinks=4};a.SaveStatus();
   b.RestoreStatus();
   if(b.rewardEnd!=a.rewardEnd||b.reward!=a.reward||b.Food!=66||b.supplies.water!=84||b.supplies.count!=12)throw new Exception("HUD restore");
   if(b.Water!=83)throw new Exception("legacy water");
   b.waterBaseAt=DateTime.UtcNow.AddMinutes(-4);
   b.ObserveWater(80);b.supplies.water=80;
   if(Math.Abs(b.waterRate-1)>.01||b.Water!=80)throw new Exception("water estimate");
   b.waterAt=DateTime.UtcNow.AddMinutes(-2.5);b.SaveStatus();a.RestoreStatus();
   if(a.Water!=78||a.Food!=66||!a.FoodText.Contains("Вода 78%"))throw new Exception("water restore");
   a.ObserveWater(95);a.supplies.water=95;
   if(a.Water!=95||Math.Abs(a.waterRate-1)>.01)throw new Exception("water refill");
   File.Delete(Path.Combine(Fish.folder,"water.csv"));
   File.Delete(a.StateFile);
  }
 }
 internal Action Measure(Bitmap frame){
  long now=road.ElapsedMilliseconds;
  if(now<nextDrive)return null;
  nextDrive=now+1600;
  using(var b=GaugeFrame(frame))
  using(var a=b.Clone(new Rectangle(3400,1800,340,270),b.PixelFormat))
  using(var panel=b.Clone(new Rectangle(810,650,640,200),b.PixelFormat)){
   bool dial=DialVisible(b,a);
   bool visible=dial||Divider(a)>=0;
   var v=ReadDashboard(b,a,dial,false);
   Fish.RoadTrace(frame.Width+"×"+frame.Height+" · "+(v==null?"приборы не прочитаны":v.litres+"/"+v.capacity+" л · "+v.odo+" км"));
   if(v!=null)try{v.plate=Plate(b);}catch(Exception e){Fish.RoadTrace("Номер авто "+e.GetType().Name);}
   Stock bag=null;
   int level=0,seconds=0;
   bool pass=false;
   try{bag=Inspect(frame);pass=bag==null&&(PassData(panel,out level,out seconds)||PassAtBar(frame,out level,out seconds));}
   catch(Exception e){Fish.RoadTrace("Инвентарь/F2 "+e.GetType().Name);}
   return delegate{
    if(v!=null)dialAt=DateTime.UtcNow;if(bag!=null)bagAt=DateTime.UtcNow;if(pass)passAt=DateTime.UtcNow;
    if(visible&&v==null)lastDialSeen=now;
    Fish.ObserveMeter(visible||v!=null);if(Fish.RecordingDrive)RecordDrive(v,now);
    if(bag!=null){ObserveFood(bag.food);ObserveWater(bag.water);supplies=bag;inventoryTime=DateTime.Now.ToString("HH:mm");}
    if(pass){rewardEnd=DateTime.UtcNow.AddSeconds(seconds);reward=level>0?"Ур. "+level:"Награда";}
    if(Fish.RecordingDrive){Invalidate();if(v!=null)SaveGarage();}
    if(bag!=null||pass)SaveStatus();
   };
  }
 }

 DateTime waterAt,waterBaseAt;
 int waterBase;
 double waterRate;
 double WaterSpeed{get{return waterRate>0?waterRate:rate>0?rate:.5;}}
 internal int Water{get{return supplies==null?-1:Math.Max(0,supplies.water-(int)((DateTime.UtcNow-waterAt).TotalMinutes*WaterSpeed));}}
 internal bool LowStock{get{return supplies!=null&&(Food<7||Water<7);}}
 void ObserveWater(int water){
  var now=DateTime.UtcNow;
  double elapsed=(now-waterBaseAt).TotalMinutes;
  bool reset=supplies==null||water>supplies.water||elapsed>60||elapsed<0;
  bool measured=!reset&&water<waterBase&&elapsed>=1;
  if(measured){
   double sample=(waterBase-water)/elapsed;
   waterRate=waterRate==0?sample:waterRate*.7+sample*.3;
  }
  if(reset||measured){waterBase=water;waterBaseAt=now;}
  if(!reset&&!measured&&water==supplies.water&&Water==water)return;
  waterAt=now;
  try{
   var file=Path.Combine(Fish.folder,"water.csv");
   if(!File.Exists(file))File.WriteAllText(file,"UTC;WaterPercent;PercentPerMinute\r\n");
   File.AppendAllText(file,now.ToString("o")+";"+water+";"+waterRate.ToString("F4",CultureInfo.InvariantCulture)+Environment.NewLine);
  }catch(IOException){}catch(UnauthorizedAccessException){}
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
 internal string FoodText{get{return supplies==null?"Еда и вода · инвентарь (I)":"Еда "+Food+"%"+(rate>0?" ≈ "+(int)(Food/rate)+" мин":"")+"   Вода "+Water+"% ≈ "+(int)(Water/WaterSpeed)+" мин";}}
 internal static int Countdown(double seconds){return ((int)Math.Ceiling(seconds)%3600+3600)%3600;}
 internal string RewardText{get{
  if(reward=="")return "Награда · откройте F2";
  int left=Countdown((rewardEnd-DateTime.UtcNow).TotalSeconds);
  return reward+" · F2   "+(left/60).ToString("00")+":"+(left%60).ToString("00");
 }}
 internal string Footer{get{return FoodText+"\n"+RewardText;}}
 internal string DriveDiagnostic(){
  return (car==null?driveStatus:string.Format("Учтено {0:F2} км · {1} л",car.km,car.used))+
   Environment.NewLine+"В журнале рейсов: "+trips.Count+Environment.NewLine;
 }
 void DrawDrive(){
  var c=car??(driveStatus=="Подтверждаю замер"?pending:null);
  Computer(c);Set("status",driveStatus);
  Set("tank",c==null?"Ожидаю данные":string.Format("{0} / {1} л",c.litres,c.capacity));
  Set("odo",c==null?"":c.estimated?"≈ "+c.km.ToString("N2")+" км":c.odo.ToString("N2")+" км");
  string km=c==null||c.used==0||c.km<.01?"—":(c.used/c.km).ToString("F3");
  string min=c==null||c.used==0||c.seconds<=0?"—":(60*c.used/c.seconds).ToString("F3");
  Field("rates").Visibility=c==null?System.Windows.Visibility.Collapsed:System.Windows.Visibility.Visible;Set("rates",km+" л/км    ·    "+min+" л/мин");
  Set("distance",c==null?"Таблица машин · "+Fish.Shortcut(5):string.Format("Учтено {0:F2} км · {1:F1} мин · {2} л",c.km,c.seconds/60,c.used));
  var s=supplies;
  Set("stock",FoodText+(s==null?"":"\nЗапасы на "+inventoryTime+" · "+s.count+" порц. / "+s.drinks+(s.unknown?"+?":"")+" нап."));
  Field("stock").Foreground=LowStock?System.Windows.Media.Brushes.Salmon:System.Windows.Media.Brushes.White;
  Set("rewardLabel",RewardText);
  Set("hideKey",Fish.Shortcut(2));
 }
}

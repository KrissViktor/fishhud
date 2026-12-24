using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Overlay : IDisposable {
 const int W=3840,H=2160;
 // The HUD can cover the upper right bezel. Sample below it, outside app content.
 internal static bool HasPhone(Bitmap frame){
  double k=frame.Height/(double)H;
  if(frame.Width<715*k||frame.Height<540)return false;
  int inset=(int)Math.Round(9*k);
  for(int dx=-8;dx<=8;dx++){
   int left=frame.Width-(int)Math.Round((696-dx)*k);
   int right=frame.Width-(int)Math.Round((65-dx)*k);
   int hits=0;
   for(int row=0;row<12;row++){
    int y=(int)((1440+50*row)*k);
    if(Bezel(frame,left,y,inset)&&Bezel(frame,right,y,-inset))hits++;
    if(hits>=8)return true;
    if(row-hits>=4)break;
   }
  }
  return false;
 }
 static bool Bezel(Bitmap frame,int x,int y,int inset){
  var rim=frame.GetPixel(x,y);
  if(Math.Abs(rim.G-54)>15||Math.Abs(rim.R-rim.G)>10||Math.Abs(rim.B-rim.G)>10)return false;
  var inner=frame.GetPixel(x+inset,y);
  return inner.R<24&&inner.G<24&&inner.B<24;
 }
 System.Windows.Window card;
 bool Visible{get{return card!=null&&card.IsVisible;}}
 internal void LoadData(){LoadGarage();LoadTrips();RestoreStatus();road.Start();}
 internal void SetMode(bool truck){tracking=truck;}
 internal void Hide(){if(Visible)card.Hide();}
 public void Dispose(){if(card!=null&&!card.Dispatcher.HasShutdownStarted)card.Close();}
 System.Windows.Controls.TextBlock Field(string id){return (System.Windows.Controls.TextBlock)card.FindName(id);}
 void Set(string id,string text){Field(id).Text=text;}
 internal void Invalidate(){if(Visible)Render();}
 void Render(){
  Set("modeName",tracking?"ДАЛЬНОБОЙЩИК":"ЗА РУЛЁМ");
  Set("version",Fish.VersionLabel);
  var icon=(System.Windows.Shapes.Path)card.FindName("icon");
  if(icon.Tag==null||(bool)icon.Tag!=tracking){
   icon.Tag=tracking;
   icon.Data=System.Windows.Media.Geometry.Parse(tracking?
    "M1,3 H19 V17 H9 M3,17 H1 V3 M19,8 H25 L30,14 V17 H28 M22,17 H19 M9,17 A3,3 0 1 1 3,17 A3,3 0 1 1 9,17 M28,17 A3,3 0 1 1 22,17 A3,3 0 1 1 28,17":
    "M3,20 A14,14 0 1 1 29,20 M16,16 L24,8 M18,16 A2,2 0 1 1 14,16 A2,2 0 1 1 18,16 M16,2 V5 M4,9 L7,11 M28,9 L25,11");
  }
  ((System.Windows.Controls.StackPanel)card.FindName("tripBlock")).Visibility=tracking?System.Windows.Visibility.Visible:System.Windows.Visibility.Collapsed;
  DrawDrive();if(tracking)DrawTrips();
 }
 internal void Show(){PrepareCard().Show();}
 internal System.Windows.Window PrepareCard(){
  if(card==null)card=Fish.Card(@"<StackPanel Orientation='Horizontal'>
<Path Name='icon' Width='32' Height='23' Stroke='{DynamicResource HudIcon}' StrokeThickness='2' StrokeLineJoin='Round'/>
<TextBlock Name='modeName' Margin='9,0,0,0' VerticalAlignment='Center' FontWeight='Bold' FontSize='13'/>
<TextBlock Name='version' Margin='6,0,0,0' VerticalAlignment='Center' FontSize='11' Foreground='{DynamicResource HudVersion}'/>
</StackPanel>
<TextBlock Name='status' TextWrapping='Wrap' Foreground='{DynamicResource HudAccent}' FontSize='12' Margin='0,8,0,0'/>
<TextBlock Name='odometerLabel' Margin='0,15,0,1' Foreground='{DynamicResource HudCaption}'>Топливо</TextBlock>
<Grid><Grid.ColumnDefinitions><ColumnDefinition Width='3*'/><ColumnDefinition Width='2*'/></Grid.ColumnDefinitions>
<Viewbox StretchDirection='DownOnly' HorizontalAlignment='Left'><TextBlock Name='tank' FontSize='29' Foreground='{DynamicResource HudAmount}' FontWeight='SemiBold'/></Viewbox>
<TextBlock Grid.Column='1' Name='odo' HorizontalAlignment='Right' VerticalAlignment='Center' TextWrapping='Wrap'/></Grid>
<TextBlock Name='range' TextWrapping='Wrap' Foreground='{DynamicResource HudAccent}'/><TextBlock Name='detailDrive' TextWrapping='Wrap' Margin='0,6,0,0' FontSize='12'/><TextBlock Name='rates' TextWrapping='Wrap' FontWeight='SemiBold' Margin='0,9,0,5'/>
<Polyline Name='trend' Width='276' Height='25' Stroke='{DynamicResource HudAccent}' StrokeThickness='2' StrokeLineJoin='Round' Margin='0,3'/>
<TextBlock Name='distance' TextWrapping='Wrap' Foreground='{DynamicResource HudSecondary}'/>
<StackPanel Name='tripBlock'>
<Border Height='1' Background='{DynamicResource HudDivider}' Margin='0,13'/>
<TextBlock Foreground='{DynamicResource HudCaption}'>Доход за рейсы</TextBlock>
<Viewbox StretchDirection='DownOnly' HorizontalAlignment='Left'><TextBlock Name='pay' FontSize='29' Foreground='{DynamicResource HudAmount}' FontWeight='SemiBold'/></Viewbox>
<TextBlock Name='trips' TextWrapping='Wrap' FontWeight='SemiBold' Margin='0,6,0,4'/>
<TextBlock Name='xp' TextWrapping='Wrap' Foreground='{DynamicResource HudSecondary}'/>
<TextBlock Name='details' TextWrapping='Wrap' FontSize='12' Margin='0,5,0,0'/></StackPanel>
<TextBlock Name='stock' TextWrapping='Wrap' FontSize='12' Margin='0,10,0,0'/>
<TextBlock Name='rewardLabel' FontSize='12'/>
<Border Height='1' Background='{DynamicResource HudDivider}' Margin='0,13'/>
<Grid Name='help' TextElement.FontSize='12'><TextBlock>Скрыть</TextBlock><TextBlock Name='hideKey' HorizontalAlignment='Right' Foreground='{DynamicResource HudShortcut}'/></Grid>");
  Render();
  return card;
 }
 static Bitmap RegionOf(Bitmap source,Rectangle area){
  double k=source.Height/(double)H;
  var rect=new RectangleF((float)((source.Width-W*k)/2+area.X*k),(float)(area.Y*k),(float)(area.Width*k),(float)(area.Height*k));
  var result=new Bitmap(area.Width,area.Height);
  using(var g=Graphics.FromImage(result))g.DrawImage(source,new Rectangle(Point.Empty,area.Size),rect,GraphicsUnit.Pixel);
  return result;
 }
 // Only compare the receipt itself. The scene behind it changes continuously.
 int? savedReceipt;
 static int ReceiptKey(Bitmap panel){
  int hash=17;
  for(int y=240;y<860;y+=4)
   for(int x=540;x<895;x+=4){
    var p=panel.GetPixel(x,y);
    hash=unchecked(hash*31+(p.G>120?1:0));
   }
  return hash;
 }
 // Find the solid strip above the rating banner, then the top of the card.
 static Bitmap FindReceipt(Bitmap frame){
  double bottom;
  return FindReceipt(frame,out bottom);
 }
 static Bitmap FindReceipt(Bitmap frame,out double bottom){
  bottom=1670.0/H;
  int w=frame.Width,h=frame.Height,mid=w/2;
  Func<int,int,bool> dark=(x,y)=>{
   var c=frame.GetPixel(x,y);
   return Math.Abs(c.R-17)<6&&Math.Abs(c.G-17)<6&&Math.Abs(c.B-17)<6;
  };
  if(w<h/2)return null;
  for(int row=44;row<=48;row++){
   int y=h*row/100;
   if(!dark(mid,y)||!dark(mid-h/6,y)||!dark(mid+h/6,y))continue;
   int l=mid,r=mid;
   while(l>0&&dark(l-1,y))l--;
   while(r<w&&dark(r,y))r++;
   int width=r-l;
   if(width<h*.37||width>h*.51||Math.Abs(l+r-w)>h*.03)continue;
   int top=y;
   while(top>0&&dark(l+width/25,top-1)&&dark(r-width/25,top-1))top--;
   if(top<h*.18||top>h*.32)continue;
   float unit=width/960f;
   bottom=(top+(1180-14.615)*unit)/h;
   var result=new Bitmap(960,1180);
   using(var g=Graphics.FromImage(result))
    g.DrawImage(frame,new Rectangle(0,0,960,1180),new RectangleF(l,top-14.615f*unit,width,1180*unit),GraphicsUnit.Pixel);
   return result;
  }
  return null;
 }
 internal Action CheckDelivery(Bitmap frame,out bool dark){
  using(var edge=RegionOf(frame,new Rectangle(1455,710,6,320))){
   int hits=0;
   for(int y=0;y<320;y+=8){var c=edge.GetPixel(2,y);if(Math.Abs(c.G-17)<7&&Math.Abs(c.R-17)<7&&Math.Abs(c.B-17)<7)hits++;}
   dark=hits>=36;
  }
  for(int attempt=dark?0:1;attempt<2;attempt++){
   double bottom=1670.0/H;
   var panel=attempt==0?RegionOf(frame,new Rectangle(1440,490,960,1180)):FindReceipt(frame,out bottom);
   if(panel==null)break;
   dark=true;
   try{
    int key=ReceiptKey(panel);
    if(latched&&savedReceipt==key){
     panel.Dispose();
     return CheckRoad(frame,true);
    }
    string data;
    using(var crop=panel.Clone(new Rectangle(0,60,960,825),panel.PixelFormat))data=Receipt(crop);
    Fish.RoadTrace("отчёт "+(attempt==0?"обычный":"по границам")+" · "+(data==""?"не прочитан":data));
    if(data!=""&&Trip.Parse(data)!=null){
     int duration=Duration(panel);
     Action gauges=null;
     try{gauges=Measure(frame);}catch(Exception e){Fish.RoadTrace("приборы "+e.GetType().Name);}
     return delegate{using(panel){absent=0;SaveReceipt(panel,data,duration,key,bottom);}if(gauges!=null)gauges();};
    }
   }catch{panel.Dispose();throw;}
   panel.Dispose();
  }
  return null;
 }
 internal Action CheckRoad(Bitmap frame,bool dark){
  var measure=Measure(frame);
  return delegate{
   if(dark)absent=0;else if(++absent>=3&&latched){latched=false;SaveTrips();}
   if(measure!=null)measure();
  };
 }
 internal static int TestReceipt(string path){
  using(var frame=new Bitmap(path))
  using(var panel=FindReceipt(frame)){
   if(panel==null){System.IO.File.WriteAllText("receipt.log","No panel");return 1;}
   using(var crop=panel.Clone(new Rectangle(0,60,960,825),panel.PixelFormat)){
    var data=Receipt(crop);
    System.IO.File.WriteAllText("receipt.log",data+" seconds="+Duration(panel));
    return Trip.Parse(data)==null?1:0;
   }
  }
 }
 internal static int TestReports(string path){
  int checks=0;
  int successes=0;
  var files=System.IO.Directory.GetFiles(path,"*.png");
  foreach(var file in files){
   var expected=string.Join("|",System.IO.Path.GetFileNameWithoutExtension(file).Split('_').Skip(2).Take(4));
   using(var src=new Bitmap(file))
   foreach(int h in new[]{1080,1440,2160})
   using(var frame=new Bitmap(h*16/9,h))
   using(var g=Graphics.FromImage(frame)){
    g.DrawImage(src,1440*h/2160,490*h/2160,960*h/2160,1180*h/2160);
    using(var panel=RegionOf(frame,new Rectangle(1440,490,960,1180)))
    using(var b=panel.Clone(new Rectangle(0,60,960,825),panel.PixelFormat)){
     var value=Receipt(b);
     using(var edge=RegionOf(frame,new Rectangle(1455,710,6,320))){
      int count=0;for(int y=0;y<320;y+=8){var c=edge.GetPixel(2,y);if(Math.Abs(c.G-17)<7&&Math.Abs(c.R-17)<7&&Math.Abs(c.B-17)<7)count++;}
      if(count>=36)checks++;
     }
     if(value==expected)successes++;
     else System.IO.File.AppendAllText("reports.log",h+" "+expected+" => "+value+Environment.NewLine);
    }
   }
  }
  System.IO.File.AppendAllText("reports.log","edge "+checks+" OK "+successes+Environment.NewLine);
  if(files.Length==0||checks!=files.Length*3||successes!=checks)return 62;
  return SelfTest();
 }
}
partial class Fish {
 static Overlay driver;
 static volatile int mode;

 static bool hidden,phoneOpen,waiting;
 static System.Windows.Window idle;
 static DateTime lastAction=DateTime.UtcNow,firstMeter,lastMeter,closedAt;
 internal static void Phone(bool open){
  if(phoneOpen==open||driver==null)return;
  phoneOpen=open;
  if(open)firstMeter=DateTime.MinValue;
  ApplyVisibility();
 }
 internal static bool RecordingDrive {get{return (mode==1||mode==2)&&!waiting;}}
 static void ToggleHud(){
  hidden=!hidden;
  ApplyVisibility();
 }
 static void ApplyVisibility(){
  bool show=!hidden&&!phoneOpen&&!mapOpen;
  if(show&&!waiting&&mode==0)hud.Show();
  else hud.Hide();
  ShowDealer(show&&mode==3);if(!show)marketLayer.Hide();
  if(show&&RecordingDrive)driver.Show();else driver.Hide();
  if(idle!=null){if(show&&waiting)idle.Show();else idle.Hide();}
  if(receiptAnchor!=null)PositionReceipt();
 }
 internal static void ObserveMeter(bool visible){
  var now=DateTime.UtcNow;
  if(!visible){if((now-lastMeter).TotalSeconds>8)firstMeter=DateTime.MinValue;return;}
  if((now-lastMeter).TotalSeconds>8||firstMeter==DateTime.MinValue)firstMeter=now;
  lastMeter=now;if(mode!=0)lastAction=now;
  if(waiting&&now>firstMeter)Switch(driver.session!=0?1:2);
  else if(mode==0&&(now-firstMeter).TotalSeconds>=60)Switch(2);
 }
 static void IdleTick(){
  if(phoneOpen||panel!=null||driver==null||mode>=3)return;
  var now=DateTime.UtcNow;
  if(Last.Live(now)||Last.Count==0)closedAt=DateTime.MinValue;
  else if(closedAt==DateTime.MinValue)closedAt=now;
  if(!waiting&&driver.session==0&&!requested&&current==null&&(now-lastMeter).TotalSeconds>8&&
   ((now-lastAction).TotalMinutes>=15||(mode==0&&closedAt!=DateTime.MinValue&&(now-closedAt).TotalMinutes>=4&&(now-lastAction).TotalMinutes>=4))){
   if(idle==null)idle=Card(@"<TextBlock Name='idleTitle' Foreground='{DynamicResource HudButtonFill}' FontWeight='Bold'/><TextBlock Name='idleInfo' TextWrapping='Wrap' Margin='0,6,0,0' FontSize='12'/><TextBlock Name='idleDetail' Margin='0,7,0,0' Foreground='{DynamicResource HudSecondary}' FontSize='12'>Автопоиск активности включён</TextBlock>");
   waiting=true;ApplyVisibility();
  }
  if(waiting){
   Get<System.Windows.Controls.TextBlock>(idle,"idleTitle").Text="Ожидание   "+VersionLabel+"   "+new string('●',1+now.Second%3);
   var info=Get<System.Windows.Controls.TextBlock>(idle,"idleInfo");info.Text=driver.Footer;
   info.Foreground=driver.LowStock?System.Windows.Media.Brushes.Salmon:System.Windows.Media.Brushes.White;
  }
 }
 internal static readonly string[] Modes={"Рыбалка","Дальнобойщик","За рулем","Перекуп","Сканирование маркетплейса"};
 static string ModePath {get{return System.IO.Path.Combine(folder,"mode.txt");}}
 internal static void Switch(int target){
  if(driver==null)return;
  if(target==1&&Last.Live(DateTime.UtcNow)){
   var c=Last.Last();c.EndsSession=true;
   try{Save(c);}catch{c.EndsSession=false;throw;}
  }
  if(mode!=target&&(mode==4||target==4)){
   scanGeneration++;scanFrame=scanPending=null;cacheKey=null;
   if(marketLayer!=null)marketLayer.Hide();
   if(rankingCard!=null)rankingCard.Hide();
  }
  if(target<3&&target!=1&&driver.session!=0)driver.ResetTrips();
  if(mode!=target)System.IO.File.WriteAllText(ModePath,target.ToString());
  mode=target;mapOpen=false;firstMeter=DateTime.MinValue;lastAction=DateTime.UtcNow;waiting=false;
  driver.solo=target==2;
  driver.SetMode(mode==1);
  ApplyVisibility();
 }
 static void SetupModes(ContextMenuStrip menu,ToolStripMenuItem modes,ToolStripMenuItem logs,ToolStripMenuItem actions){
  logs.DropDownItems.Add("Диагностика транспорта",null,delegate{
   string text;
   lock(trace)text=string.Join(Environment.NewLine,trace.Reverse().Take(14));
   System.Windows.MessageBox.Show(driver.DriveDiagnostic()+(text==""?"Ожидание первого кадра":text),"FishHUD "+VersionLabel+" · Диагностика транспорта");
  });
  var items=new ToolStripMenuItem[Modes.Length];
  for(int i=0;i<Modes.Length;i++){
   int target=i;
   items[i]=new ToolStripMenuItem(Modes[i]);
   items[i].Click+=delegate{hidden=false;Switch(target);};
   modes.DropDownItems.Add(items[i]);
  }
  menu.Opening+=delegate{modes.Text="Режим · "+Modes[mode];for(int j=0;j<Modes.Length;j++)items[j].Checked=mode==j;};
  logs.DropDownItems.Add("Расход еды",null,delegate{
   var path=System.IO.Path.Combine(folder,"food.csv");
   if(System.IO.File.Exists(path))System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});
   else MessageBox.Show("Откройте инвентарь в игре для первого замера.");
  });
  logs.DropDownItems.Add("Расход воды",null,delegate{
   var path=System.IO.Path.Combine(folder,"water.csv");
   if(System.IO.File.Exists(path))System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path){UseShellExecute=true});
   else MessageBox.Show("Откройте инвентарь в игре для первого замера.");
  });
  logs.DropDownItems.Add("Таблица машин",null,delegate{driver.GarageTable();});
  logs.DropDownItems.Add("Сессии рейсов",null,delegate{driver.History();});
  actions.DropDownItems.Add("Завершить рейсы",null,delegate{driver.ResetTrips();});
 }
}

partial class Fish {
 static int ModeTest(string source){
  folder=System.IO.Path.Combine(System.IO.Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  System.IO.Directory.CreateDirectory(folder);
  Init();hidden=true;
  using(driver=new Overlay()){
   driver.LoadData();
   var c=new Catch{Name="Альбула",Grams=1000,Shot=System.IO.Path.Combine(folder,Guid.NewGuid()+".jpg"),At=DateTime.UtcNow};
   Add(c);
   using(var panel=new Bitmap(System.IO.Directory.GetFiles(source,"*.png").First()))
   using(var frame=new Bitmap(1920,1080))
   using(var g=Graphics.FromImage(frame)){
    g.DrawImage(panel,720,245,480,590);
    bool dark;
    (driver.CheckDelivery(frame,out dark)??driver.CheckRoad(frame,dark))();
    if(mode!=1||driver.session==0||!c.EndsSession)return 81;
    (driver.CheckDelivery(frame,out dark)??driver.CheckRoad(frame,dark))();
    if(driver.Reports().Count()!=1)return 82;
    Switch(0);Add(new Catch{At=DateTime.UtcNow,Shot=System.IO.Path.Combine(folder,Guid.NewGuid()+".jpg")});
    if(mode!=0||driver.session!=0||trips.Count!=2)return 83;
   }
   Switch(2);
   if(mode!=2||!Last.Live(DateTime.UtcNow))return 84;
  }
  System.IO.Directory.Delete(folder,true);
  return 0;
 }
}



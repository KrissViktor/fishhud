using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;

partial class Overlay : Form {
 const int W=3840,H=2160;
 static bool PhoneFrame(Bitmap strip){
 int hits=0;
 for(int y=0;y<strip.Height;y+=4){
 for(int dx=-2;dx<=2;dx++){
 int left=4+dx,right=643+dx;
 if(strip.GetPixel(left,y).G<88||strip.GetPixel(right,y).G<88)continue;
 var a=strip.GetPixel(left+4,y);
 var b=strip.GetPixel(right-4,y);
 if(Math.Abs(a.G-55)<=12&&Math.Abs(b.G-55)<=12&&
    Math.Abs(a.R-a.B)<10&&Math.Abs(b.R-b.B)<10){hits++;break;}
 }}
 return hits*4>=strip.Height*.8;
 }
 protected override bool ShowWithoutActivation {get{return true;}}
 protected override CreateParams CreateParams{
 get{var p=base.CreateParams;p.ExStyle|=0x80000|0x20|0x08000000|0x80;return p;}
 }
 static void Cell(Graphics g,string value,Rectangle bounds,int size,Color color,bool right=false){
 var flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.EndEllipsis;
 if(right)flags|=TextFormatFlags.Right;
 for(int px=size;px>=16;px--){
 using(var f=new Font("Segoe UI",px,FontStyle.Bold,GraphicsUnit.Pixel)){
 var m=TextRenderer.MeasureText(g,value,f,new Size(5000,500),TextFormatFlags.NoPadding|TextFormatFlags.SingleLine);
 if(px>16&&(m.Width>bounds.Width-4||m.Height>bounds.Height))continue;
 TextRenderer.DrawText(g,value,f,bounds,color,flags);break;
 }
 }
 }
}




partial class Overlay {
 internal Overlay(){
  FormBorderStyle=FormBorderStyle.None;StartPosition=FormStartPosition.Manual;
  ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;AutoScaleMode=AutoScaleMode.None;
 }
 internal void LoadData(){LoadGarage();LoadTrips();road.Start();}
 internal void SetMode(bool truck){tracking=truck;TripSize();}
 void Place(){
  var r=Screen.PrimaryScreen.Bounds;
  float k=Math.Min(1f,Math.Max(.60f,r.Height/2160f));
  ClientSize=new Size((int)(560*k),(int)((tracking?480:320)*k));
  Location=new Point(r.Right-Width-22,r.Top+(r.Height-Height)/2);
  Opacity=.874;Invalidate();
 }
 protected override void OnPaint(PaintEventArgs e){
  using(var b=new Bitmap(560,tracking?480:320))
  using(var g=Graphics.FromImage(b)){
   g.Clear(Color.FromArgb(12,31,43));DrawDrive(g);if(tracking)DrawTrips(g);
   e.Graphics.DrawImage(b,ClientRectangle);
  }
 }
 static Bitmap RegionOf(Bitmap source,Rectangle area){
  double k=source.Height/(double)H;
  var rect=new RectangleF((float)((source.Width-W*k)/2+area.X*k),(float)(area.Y*k),(float)(area.Width*k),(float)(area.Height*k));
  var result=new Bitmap(area.Width,area.Height);
  using(var g=Graphics.FromImage(result))g.DrawImage(source,new Rectangle(Point.Empty,area.Size),rect,GraphicsUnit.Pixel);
  return result;
 }
 internal Action Check(Bitmap frame,bool driving){
  bool phone;
  using(var strip=RegionOf(frame,new Rectangle(3136,900,650,48)))phone=PhoneFrame(strip);
  bool dark=false;
  using(var edge=RegionOf(frame,new Rectangle(1455,710,6,320))){
   int hits=0;
   for(int y=0;y<320;y+=8){var c=edge.GetPixel(2,y);if(Math.Abs(c.G-17)<7&&Math.Abs(c.R-17)<7&&Math.Abs(c.B-17)<7)hits++;}
   dark=hits>=36;
  }
  if(dark&&!latched){
   var panel=RegionOf(frame,new Rectangle(1440,490,960,1180));
   try{
    string data;
    using(var crop=panel.Clone(new Rectangle(0,60,960,825),panel.PixelFormat))data=Receipt(crop);
    if(data!=""){
     int duration=Duration(panel);
     return delegate{using(panel){absent=0;SaveReceipt(panel,data,duration);}};
    }
   }catch{panel.Dispose();throw;}
   panel.Dispose();
  }
  var measure=!phone?Measure(frame):null;
  return delegate{
   if(dark)absent=0;else if(++absent>=3&&latched){latched=false;SaveTrips();}
   Fish.Phone(phone);
   if(measure!=null)measure();
  };
 }
 internal static int TestReports(string path){
  int checks=0;
  int successes=0;
  foreach(var file in System.IO.Directory.GetFiles(path,"*.png")){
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
  if(checks!=30||successes!=30)return 62;
  return SelfTest();
 }
}
partial class Fish {
 static Overlay driver;
 static int mode;

 static bool hidden,phoneOpen,waiting;
 static System.Windows.Window idle;
 static DateTime lastAction=DateTime.UtcNow,firstMeter,lastMeter,closedAt;
 internal static void Phone(bool open){
  if(phoneOpen==open||driver==null)return;
  phoneOpen=open;
  if(open){firstMeter=DateTime.MinValue;hud.Hide();toast.Hide();driver.Hide();if(idle!=null)idle.Hide();}
  else if(!hidden){if(waiting)idle.Show();else if(mode==0)hud.Show();else driver.Show();}
 }
 internal static void ObserveMeter(bool visible){
  var now=DateTime.UtcNow;
  if(!visible){firstMeter=DateTime.MinValue;return;}
  if((now-lastMeter).TotalSeconds>5||firstMeter==DateTime.MinValue)firstMeter=now;
  lastMeter=now;if(mode!=0)lastAction=now;
  if(mode==0&&(now-firstMeter).TotalSeconds>=60)Switch(2);
  else if(waiting&&mode!=0)Switch(mode);
 }
 static void IdleTick(){
  if(hidden||phoneOpen||panel!=null||driver==null)return;
  var now=DateTime.UtcNow;
  if(Last.Live(now)||Last.Count==0)closedAt=DateTime.MinValue;
  else if(closedAt==DateTime.MinValue)closedAt=now;
  if(!waiting&&driver.session==0&&!requested&&current==null&&(now-lastMeter).TotalSeconds>6&&
   ((now-lastAction).TotalMinutes>=15||(mode==0&&closedAt!=DateTime.MinValue&&(now-closedAt).TotalMinutes>=4&&(now-lastAction).TotalMinutes>=4))){
   if(idle==null)idle=Layer(@"<TextBlock Name='idleTitle' Foreground='#88EAD6' FontWeight='Bold'/><TextBlock Name='idleInfo' Margin='0,6,0,0' FontSize='12'/>",280,true);
   idle.Left=System.Windows.SystemParameters.PrimaryScreenWidth-idle.Width-24;idle.Top=System.Windows.SystemParameters.PrimaryScreenHeight/2-50;waiting=true;driver.Hide();hud.Hide();toast.Hide();idle.Show();
  }
  if(waiting){
   Get<System.Windows.Controls.TextBlock>(idle,"idleTitle").Text="Ожидание   "+VersionLabel+"   "+new string('●',1+now.Second%3);
   var info=Get<System.Windows.Controls.TextBlock>(idle,"idleInfo");info.Text=driver.Footer;
   info.Foreground=driver.Food>=0&&driver.Food<7?System.Windows.Media.Brushes.Salmon:System.Windows.Media.Brushes.White;
  }
 }
 internal static readonly string[] Modes={"Рыбалка","Дальнобойщик","За рулем"};
 static string ModePath {get{return System.IO.Path.Combine(folder,"mode.txt");}}
 internal static void Switch(int target){
  if(driver==null)return;
  if(target==1&&Last.Live(DateTime.UtcNow)){
   var c=Last.Last();c.EndsSession=true;
   try{Save(c);}catch{c.EndsSession=false;throw;}
  }
  if(target!=1&&driver.session!=0)driver.ResetTrips();
  if(mode!=target)System.IO.File.WriteAllText(ModePath,target.ToString());
  mode=target;firstMeter=DateTime.MinValue;lastAction=DateTime.UtcNow;waiting=false;if(idle!=null)idle.Hide();
  driver.solo=target==2;
  if(phoneOpen||hidden||mode!=0){hud.Hide();toast.Hide();}else hud.Show();
  if(phoneOpen||hidden||mode==0)driver.Hide();else{driver.SetMode(mode==1);driver.Show();}
 }
 static void SetupModes(ContextMenuStrip menu,ToolStripMenuItem modes,ToolStripMenuItem logs,ToolStripMenuItem actions){
  var items=new ToolStripMenuItem[3];
  for(int i=0;i<3;i++){
   int target=i;
   items[i]=new ToolStripMenuItem(Modes[i]);
   items[i].Click+=delegate{hidden=false;Switch(target);};
   modes.DropDownItems.Add(items[i]);
  }
  menu.Opening+=delegate{modes.Text="Режим · "+Modes[mode];for(int j=0;j<3;j++)items[j].Checked=mode==j;};
  logs.DropDownItems.Add("Расход еды",null,delegate{
   var path=System.IO.Path.Combine(folder,"food.csv");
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
    driver.Check(frame,false)();
    if(mode!=1||driver.session==0||!c.EndsSession)return 81;
    driver.Check(frame,false)();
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



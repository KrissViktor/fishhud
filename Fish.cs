using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Threading;
using System.Drawing;
using System.Xml.Serialization;

public class Catch : System.ComponentModel.INotifyPropertyChanged {
 public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
 public string UnitPrice {get{return Money(Rate);}}
 public void NotifyPrice(){
  var handler=PropertyChanged;
  if(handler!=null)handler(this,new System.ComponentModel.PropertyChangedEventArgs(""));
 }
 public DateTime At;
 public bool EndsSession;
 public string Alias,ChatStamp;
 public string Name {get;set;}
 public string Shot;
 public string Kind {get;set;}
 public bool Approx {get;set;}
 public string Weight {get{return Grams+(Approx?"~":"");}}
 public int Grams;
 public decimal? Rate;
 public decimal? Paid;
 public bool Released;
 public decimal? Income {get{return Released?0m:Paid??Value;}}
 public decimal? Value {get{return Grams*Rate;}}
 public string Time {get{return At.ToLocalTime().ToString("HH:mm:ss");}}
 public static string Money(decimal? n){return n.HasValue?"$"+n.Value.ToString("N2"):"—";}
 public string Estimate {get{return Money(Value);}}
 public string Sale {get{return Released?"Отпущен":Paid.HasValue?Money(Paid):Value.HasValue?"≈ "+Estimate:"—";}}
}
public class Trip : List<Catch> {
 public string Caption {get{return ToString();}}
 public bool Live(DateTime now){return Count>0 && !this.Last().EndsSession && now-this.Last().At<TimeSpan.FromHours(1);}
 public string Duration(DateTime now){
  if(Count==0)return "00:00:00";
  var d=(Live(now)?now:this.Last().At)-this[0].At+TimeSpan.FromMinutes(2);
  return ((int)d.TotalHours).ToString("00")+d.ToString(@"\:mm\:ss");
 }
 public IEnumerable<Catch> Kept {get{return this.Where(c=>!c.Released);}}
 public long Weight {get{return Kept.Sum(c=>(long)c.Grams);}}
 public string Total {get{return Catch.Money(Kept.Sum(c=>c.Value??0))+(Kept.Any(c=>c.Rate==null)?" + ?":"");}}
 public string Income {get{return (Kept.Any(c=>!c.Paid.HasValue&&c.Value.HasValue)?"≈ ":"")+Catch.Money(Kept.Sum(c=>c.Income??0))+(Kept.Any(c=>!c.Income.HasValue)?" + ?":"");}}
 public override string ToString(){return this[0].At.ToLocalTime().ToString("dd.MM.yy   HH:mm:ss")+"    ·    "+Kept.Count()+" рыб.    ·    "+Total;}
}
partial class Fish {
 [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,int mods,int key);
 [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
 [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
 static List<Trip> trips=new List<Trip>();
 static Trip Last {get{return trips.LastOrDefault()??new Trip();}}
 static Dictionary<string,decimal?> prices=new Dictionary<string,decimal?>();
 static XmlSerializer xml=new XmlSerializer(typeof(Catch));
 static Window hud,marketLayer,panel;
 static Window receiptToast,receiptAnchor;
 static DispatcherTimer receiptTimer;
 static string CatchMessage(Catch c){
  return "✓ "+c.Name+" "+(c.Approx?"≈ ":"")+(c.Grams/1000m).ToString("0.###")+" кг — "+
   (c.Value.HasValue?c.Value.Value.ToString("#,0.##")+" $":"нет цены");
 }
 static double receiptBottom;
 static Rectangle receiptArea;
 static System.Windows.Point ReceiptPoint(Rectangle area,double dx,double dy,double bottom,double width,double height){
  return new System.Windows.Point((area.Left+area.Width*.5)*dx-width*.5,
   Math.Max(area.Top*dy,Math.Min((area.Top+area.Height*bottom)*dy+16,area.Bottom*dy-height-6)));
 }
 static void PositionReceipt(){
  var a=receiptAnchor;
  if(a==null||!a.IsVisible||(a!=hud&&mode!=1)){
   receiptTimer.Stop();receiptToast.Hide();receiptAnchor=null;return;
  }
  var dpi=PresentationSource.FromVisual(a).CompositionTarget.TransformFromDevice;
  var point=ReceiptPoint(receiptArea,dpi.M11,dpi.M22,receiptBottom,receiptToast.Width,receiptToast.ActualHeight);
  receiptToast.Left=point.X;
  receiptToast.Top=point.Y;
 }
 internal static void ShowReceipt(Window anchor,string message,double bottom){
  ShowReceipt(anchor,message,bottom,GameArea(target));
 }
 static void ShowReceipt(Window anchor,string message,double bottom,Rectangle area){
  if(area.IsEmpty)return;
  receiptArea=area;receiptBottom=bottom;
  if(anchor==null||!anchor.IsVisible)return;
  if(receiptToast==null){
   receiptToast=Layer("<TextBlock Name='confirmation' Foreground='{DynamicResource HudToast}' TextWrapping='Wrap' FontWeight='SemiBold' TextAlignment='Center'/>",HudWidth,true);
   receiptTimer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(4)};
   receiptTimer.Tick+=delegate{receiptAnchor=null;PositionReceipt();};
   receiptToast.SizeChanged+=delegate{if(receiptAnchor!=null)PositionReceipt();};
  }
  receiptTimer.Stop();
  receiptAnchor=anchor;
  StyleWindow(receiptToast,true);
  receiptToast.Width=anchor.Width;
  var root=(Border)receiptToast.Content;
  root.LayoutTransform=new System.Windows.Media.ScaleTransform(anchor.Width/HudWidth,anchor.Width/HudWidth);
  root.Padding=new Thickness(10,9,10,9);
  Get<TextBlock>(receiptToast,"confirmation").Text=message;
  PositionReceipt();receiptToast.Show();PositionReceipt();receiptTimer.Start();
 }
 internal static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"FishOver");
 static void Add(Catch c){
  if(!Last.Live(c.At))trips.Add(new Trip());
  Last.Add(c);
 }
 static void Save(Catch c){
  string file=Path.ChangeExtension(c.Shot,"xml");
  using(var s=File.Create(file+".tmp"))xml.Serialize(s,c);
  if(File.Exists(file)) File.Replace(file+".tmp",file,null);
  else File.Move(file+".tmp",file);
 }
 internal const int HudWidth=320;
 internal static Window Card(string body){
  var card=Layer(body,HudWidth,true);
  Decorate(card);
  card.IsVisibleChanged+=delegate{if(card.IsVisible&&SystemParameters.ClientAreaAnimation)card.BeginAnimation(Window.OpacityProperty,new System.Windows.Media.Animation.DoubleAnimation(.35,1,TimeSpan.FromMilliseconds(150)));};
  card.SizeChanged+=delegate{Place(card);};
  return card;
 }
 internal static Window Layer(string body,int width,bool passive){
  var w=(Window)XamlReader.Parse(@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' WindowStyle='None' AllowsTransparency='True' Background='Transparent' Topmost='True' ShowInTaskbar='False' ResizeMode='NoResize' SizeToContent='Height' FontFamily='Segoe UI' FontSize='14' Foreground='{DynamicResource HudText}'>
<Window.Resources>
<Style TargetType='Button'><Setter Property='Background' Value='{DynamicResource HudButtonFill}'/><Setter Property='Foreground' Value='{DynamicResource HudButtonText}'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='12,7'/><Setter Property='FontWeight' Value='SemiBold'/></Style>
<Style TargetType='TextBox'><Setter Property='Padding' Value='6'/></Style>
</Window.Resources>
<Border CornerRadius='19' BorderBrush='{DynamicResource HudEdge}' BorderThickness='1' Padding='20,16'>

<StackPanel>"+body+"</StackPanel></Border></Window>");
  StyleWindow(w,passive);
  w.Width=width;
  w.ShowActivated=!passive;
  if(passive)w.SourceInitialized+=delegate{
   var h=new WindowInteropHelper(w).Handle;
   SetWindowLong(h,-20,GetWindowLong(h,-20)|0x8000020|0x80);
  };
  else {
   w.WindowStartupLocation=WindowStartupLocation.CenterScreen;
   w.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){
    var viewer=Get<StackPanel>(w,"viewer");
    if(viewer!=null && viewer.Visibility==Visibility.Visible)Get<Button>(w,"back").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    else w.Close();
    e.Handled=true;
   }};
   w.Closed+=delegate{if(panel==w)panel=null;};
  }
  return w;
 }
 internal static T Get<T>(Window w,string id){return (T)w.FindName(id);}
 [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);
 static Icon FishIcon(){
  using(var bmp=new Bitmap(32,32))
  using(var g=Graphics.FromImage(bmp))
  using(var pen=new Pen(Color.FromArgb(119,240,211),2.6f)){
   g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
   g.FillEllipse(Brushes.MidnightBlue,0,0,32,32);
   g.DrawBezier(pen,4,10,12,14,16,30,28,16);
   g.DrawBezier(pen,4,22,12,18,16,2,28,16);
   g.DrawLine(pen,4,10,4,22);
   g.FillEllipse(Brushes.White,20,13,3,3);
   IntPtr handle=bmp.GetHicon();
   try{using(var icon=Icon.FromHandle(handle))return (Icon)icon.Clone();}
   finally{DestroyIcon(handle);}
  }
 }
 static bool clearing;
 static int DeleteHistory(string root){
  int failed=0;
  foreach(string path in Directory.GetFiles(root)){
   string name=Path.GetFileName(path);
   if(!System.Text.RegularExpressions.Regex.IsMatch(name,@"^[a-f0-9]{32}\.(jpg|xml|xml\.tmp)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))continue;
   try{File.Delete(path);}
   catch(IOException){failed++;}
   catch(UnauthorizedAccessException){failed++;}
  }
  return failed;
 }
 static async void ClearHistory(){
  if(clearing)return;
  clearing=true;
  try{
   while(busy)await System.Threading.Tasks.Task.Delay(50);
   if(MessageBox.Show("Удалить все рыболовные сессии, продажи и снимки рыбалки на этом компьютере? Цены сохранятся. Отменить удаление нельзя.","Очистить историю",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   if(panel!=null)panel.Close();
   int failed=DeleteHistory(folder);
   trips.Clear();current=null;missing=0;RebuildProfile();
   marketLayer.Hide();Refresh();
   if(failed>0)MessageBox.Show("Не удалось удалить файлов: "+failed+". Повторите очистку.","FishOver");
   else MessageBox.Show("История очищена.","FishOver");
  }catch(Exception ex){MessageBox.Show(ex.Message,"Ошибка очистки");}
  finally{clearing=false;}
 }
 [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
 static Action checkUpdates;
 internal static string VersionLabel {get{return "v"+Build.ToString(3);}}
 static int RunTray(Application app,System.Threading.Mutex guard){
  using(var icon=FishIcon())
  using(var menu=new System.Windows.Forms.ContextMenuStrip())
  using(var tray=new System.Windows.Forms.NotifyIcon()){
   var modes=new System.Windows.Forms.ToolStripMenuItem("Режим");
   var logs=new System.Windows.Forms.ToolStripMenuItem("Журналы");
   var actions=new System.Windows.Forms.ToolStripMenuItem("Действия");
   menu.Items.AddRange(new System.Windows.Forms.ToolStripItem[]{modes,logs,actions});
   SetupModes(menu,modes,logs,actions);
   menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
   menu.Items.Add("Настройки",null,delegate{if(panel==null)Open(Settings());else panel.Activate();});
   checkUpdates=async delegate{
    if(clearing)return;
    clearing=true;
    try{
     while(busy)await System.Threading.Tasks.Task.Delay(50);
     if(CheckVersion(guard,true))app.Shutdown();
    }finally{clearing=false;}
   };
   SiteMenu(menu);
   var label=menu.Items.Add("FishHUD   v"+Build.ToString(3));
   label.Enabled=false;
   label.Font=new Font(menu.Font.FontFamily,8f);
   logs.DropDownItems.Add("Журнал рыбалки",null,delegate{
    if(panel==null)Open(History());else panel.Activate();
   });
   actions.DropDownItems.Add("Обновить цены",null,delegate{requested=true;hidden=false;Switch(mode);});
   var finish=actions.DropDownItems.Add("Завершить рыбалку",null,delegate{
    if(!Last.Live(DateTime.UtcNow))return;
    var last=Last.Last();
    last.EndsSession=true;
    try{Save(last);}
    catch(Exception ex){last.EndsSession=false;MessageBox.Show(ex.Message,"Сессия не завершена");return;}
    Refresh();
   });
   menu.Opening+=delegate{finish.Enabled=Last.Live(DateTime.UtcNow);};
   menu.Items.Add(new System.Windows.Forms.ToolStripSeparator());
   menu.Items.Add("Выход",null,delegate{app.Shutdown();});
   tray.Text="FishHUD • Рыбалка и транспорт";
   tray.Icon=icon;
   tray.ContextMenuStrip=menu;
   tray.Visible=true;
   StartRetention();
   try{return app.Run();}
   finally{tray.Visible=false;}
  }
 }
 static void Init(){
  hud=Card(@"<Grid Name='heading'><Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
<Path HorizontalAlignment='Left' VerticalAlignment='Center' Stroke='{DynamicResource HudIcon}' StrokeThickness='2' StrokeLineJoin='Round' Data='M1,3 L9,8 Q20,-5 32,8 Q20,21 9,8 L1,13 Z M24,7 L24,9'/>
<Viewbox StretchDirection='DownOnly' HorizontalAlignment='Left' Margin='41,0,8,0'><StackPanel Orientation='Horizontal'><TextBlock FontWeight='Bold' FontSize='13'>РЫБАЛКА</TextBlock><TextBlock Name='version' Margin='6,0,0,0' VerticalAlignment='Center' FontSize='11' Foreground='{DynamicResource HudVersion}'/></StackPanel></Viewbox>
<TextBlock Name='clock' Grid.Column='1' HorizontalAlignment='Right' FontFamily='Consolas' FontSize='17' Foreground='{DynamicResource HudAccent}'/></Grid>
<TextBlock Name='auto' Foreground='{DynamicResource HudAccent}' FontSize='12' Margin='0,8,0,0'>Ожидание игры</TextBlock>
<TextBlock Name='driveCountdown' Foreground='{DynamicResource HudAccent}' FontSize='12' Visibility='Collapsed'/>
<TextBlock Name='state' Margin='0,15,0,1' Foreground='{DynamicResource HudCaption}'/>
<Viewbox StretchDirection='DownOnly' HorizontalAlignment='Left'><TextBlock Name='sum' FontSize='31' FontWeight='SemiBold' Foreground='{DynamicResource HudAmount}'/></Viewbox>
<Grid Margin='0,9,0,12'><TextBlock Name='count' FontWeight='SemiBold'/><TextBlock Name='weight' HorizontalAlignment='Right'/></Grid>
<Polyline Name='trend' Width='276' Height='25' Stroke='{DynamicResource HudAccent}' StrokeThickness='2' StrokeLineJoin='Round' Margin='0,3'/>
<TextBlock Name='salePlan' Foreground='{DynamicResource HudAccent}' FontSize='13' LineHeight='19' TextWrapping='Wrap' Margin='0,0,0,7'/>
<TextBlock Name='detailFish' FontSize='12' Margin='0,0,0,6' Foreground='{DynamicResource HudAccent}'/><TextBlock Name='paid' Foreground='{DynamicResource HudSecondary}'/><TextBlock Name='supplies' Margin='0,7,0,0' FontSize='12' TextWrapping='Wrap'/>
<Border Height='1' Background='{DynamicResource HudDivider}' Margin='0,13'/>
<Grid Name='keys' TextElement.FontSize='12'>
<Grid.ColumnDefinitions><ColumnDefinition/><ColumnDefinition Width='Auto'/></Grid.ColumnDefinitions>
<Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
<TextBlock>Записать улов</TextBlock><TextBlock Grid.Column='1' Foreground='{DynamicResource HudShortcut}' Name='entryKey'/>
<TextBlock Grid.Row='1' Margin='0,5,0,0'>Журнал</TextBlock><TextBlock Grid.Row='1' Grid.Column='1' Margin='0,5,0,0' Foreground='{DynamicResource HudShortcut}' Name='journalKey'/>
</Grid>");
  Get<TextBlock>(hud,"version").Text=VersionLabel;
  marketLayer=Layer("",1,true);
  marketLayer.SizeToContent=SizeToContent.Manual;
  marketLayer.Content=new Canvas{IsHitTestVisible=false};
  Refresh();
 }

 internal static int[] keys={7,9,10,11,5,6};
 internal static string Shortcut(int i){return "Ctrl + Shift + F"+keys[i];}
 static string KeyPath{get{return Path.Combine(folder,"keys.txt");}}
 static bool ValidKeys(int[] a){return a.Length==6&&a.Distinct().Count()==6&&a.All(x=>x>=1&&x<=12&&x!=8);}
 static void BindKeys(int[] a,bool persist){
  if(!ValidKeys(a))throw new Exception("Выберите разные клавиши для всех действий.");
  var h=new WindowInteropHelper(hud).Handle;
  for(int i=0;i<keys.Length;i++)UnregisterHotKey(h,8+i);
  try{
   for(int i=0;i<a.Length;i++)if(!RegisterHotKey(h,8+i,0x4006,111+a[i]))throw new Exception("Занято Ctrl + Shift + F"+a[i]);
   if(persist)File.WriteAllLines(KeyPath,a.Select(x=>x.ToString()));
  }catch{
   for(int i=0;i<keys.Length;i++){UnregisterHotKey(h,8+i);RegisterHotKey(h,8+i,0x4006,111+keys[i]);}
   throw;
  }
  keys=a;
  Get<TextBlock>(hud,"entryKey").Text=Shortcut(0);
  Get<TextBlock>(hud,"journalKey").Text=Shortcut(1);
 }
 static void Refresh(){
  if(driver!=null){
   var info=Get<TextBlock>(hud,"supplies");info.Text=driver.Footer;
   info.Foreground=driver.LowStock?System.Windows.Media.Brushes.Salmon:System.Windows.Media.Brushes.White;
   driver.Invalidate();
  }
  var t=Last; var now=DateTime.UtcNow;
  var countdown=Get<TextBlock>(hud,"driveCountdown");
  bool detected=mode==0&&firstMeter!=DateTime.MinValue&&(now-lastMeter).TotalSeconds<=8;
  countdown.Visibility=detected?Visibility.Visible:Visibility.Collapsed;
  if(detected)countdown.Text="За рулём через "+Math.Max(0,60-(int)(now-firstMeter).TotalSeconds)+" с";
  Get<TextBlock>(hud,"clock").Text=t.Duration(now);
  Get<TextBlock>(hud,"state").Text=t.Count==0?"Ожидание первой рыбы":t.Live(now)?"Лавка · оценка улова":"Сессия завершена  ·  оценка";
  Get<TextBlock>(hud,"sum").Text=t.Total;
  var advice=FieldOf(hud,"salePlan");
  advice.Text=t.Live(now)?SalePlan(t,layout.density==0?1:layout.density==1?3:5):"";
  advice.Visibility=advice.Text==""?Visibility.Collapsed:Visibility.Visible;
  Get<TextBlock>(hud,"count").Text="В улове   "+t.Kept.Count();
  Get<TextBlock>(hud,"weight").Text=(t.Weight/1000m).ToString("0.###")+" кг";
  Trend(hud,t.Kept.Select(c=>(double)(c.Income??0)));FieldOf(hud,"detailFish").Text="Отпущено  "+(t.Count-t.Kept.Count())+"    ·    Без цены  "+t.Kept.Count(c=>!c.Rate.HasValue);
  Get<TextBlock>(hud,"paid").Text="Итого    "+t.Income;
  if(!Game()||panel!=null)marketLayer.Hide();
 }
 static void Open(Window w){
  panel=w; w.Show(); w.Activate();
 }
 static Window Entry(Catch c,Bitmap frame){
  var w=Layer(@"<TextBlock FontSize='22' FontWeight='SemiBold'>Новый улов</TextBlock>
<ComboBox Name='fish' Padding='7' Margin='0,16,0,10'/>
<TextBlock>Тип улова</TextBlock><TextBox Name='kind' Margin='0,4,0,10'/>
<TextBlock>Вес, г</TextBlock><TextBox Name='grams' Margin='0,4,0,10'/>
<TextBlock>Цена за грамм, $</TextBlock><TextBox Name='rate' Margin='0,4,0,10'/>
<TextBlock Name='preview' Foreground='{DynamicResource HudButtonFill}' FontSize='20' Margin='0,4,0,14'/>
<Button Name='ok' IsDefault='True'>Записать со снимком</Button>
<TextBlock Margin='0,10,0,0' HorizontalAlignment='Center'>Esc   Отмена</TextBlock>",340,false);
  var fish=Get<ComboBox>(w,"fish");
  var grams=Get<TextBox>(w,"grams");var rate=Get<TextBox>(w,"rate");
  fish.ItemsSource=prices.Keys.OrderBy(x=>x);
  fish.SelectionChanged+=delegate{rate.Text=prices[(string)fish.SelectedItem].ToString();};
  Action update=delegate{
   decimal r; int g;
   bool valid=int.TryParse(grams.Text.Replace(" ",""),out g)&&g>0;
   c.Grams=g;
   c.Rate=Number(rate.Text,out r)&&r>0?(decimal?)r:null;
   Get<Button>(w,"ok").IsEnabled=valid&&(c.Rate.HasValue||rate.Text.Trim()=="");
   Get<TextBlock>(w,"preview").Text=!valid?"Введите вес":c.Rate.HasValue?"≈ "+c.Estimate:"Цена неизвестна";
  };
  rate.TextChanged+=delegate{update();};grams.TextChanged+=delegate{update();};
  fish.SelectedIndex=0;update();
  w.Closed+=delegate{if(frame!=null)frame.Dispose();};
  Get<Button>(w,"ok").Click+=delegate{
   c.Name=(string)fish.SelectedItem;c.Kind=Get<TextBox>(w,"kind").Text.Trim();
   try{
    SaveShot(frame,Locate(frame),c.Shot);
    Save(c);
   }catch(Exception ex){MessageBox.Show(w,ex.Message);return;}
   Switch(0);Add(c);if(Game())current=c;w.Close();Refresh();
  };
  return w;
 }
 static bool Number(string s,out decimal x){
  return decimal.TryParse(s.Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out x)&&x>=0&&x<=1000000000;
 }
 static void DeleteCatch(Trip t,Catch c){
  if(c.EndsSession&&t.Count>1&&t.Last()==c){
   var prev=t[t.Count-2];prev.EndsSession=true;
   try{Save(prev);}catch{prev.EndsSession=false;throw;}
  }
  // An explicit deletion survives offline use. Never infer deletion from a partial journal.
  var marker=Path.ChangeExtension(c.Shot,"deleted");
  File.Move(Path.ChangeExtension(c.Shot,"xml"),marker);
  t.Remove(c);
  try{File.WriteAllText(marker,"");File.Delete(c.Shot);}
  catch(Exception e){MessageBox.Show("Запись удалена. Не удалось очистить файл на диске. "+e.Message);}
 }
 static Dictionary<string,Quote> fishMarket=new Dictionary<string,Quote>();
 static string SalePlan(Trip trip,int limit,bool journal=false){
  var unsold=trip.Kept.Where(c=>!c.Paid.HasValue&&c.Grams>0).ToArray();
  if(unsold.Length==0)return "";
  long now=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;
  var gains=new Dictionary<string,decimal>();
  decimal scan=0,api=0,shop=0,compared=0;
  int scanWeight=0,apiWeight=0,comparedWeight=0,total=unsold.Sum(c=>c.Grams);
  foreach(var c in unsold){
   Quote quote;
   if(!fishMarket.TryGetValue(Norm(c.Name),out quote))continue;
   if(quote.askKg<=0||quote.askAt<now-86400000L){
    if(quote.marketKg>0&&quote.marketAt>=now-1800000L){
     api+=quote.marketKg*c.Grams/1000m;apiWeight+=c.Grams;
    }
    continue;
   }
   decimal offer=quote.askKg*c.Grams/1000m;
   scan+=offer;scanWeight+=c.Grams;
   decimal? rate=c.Rate;
   if(journal&&prices.ContainsKey(c.Name))rate=prices[c.Name];
   if(!(rate>0))continue;
   decimal baseValue=rate.Value*c.Grams;
   compared+=offer;shop+=baseValue;comparedWeight+=c.Grams;
   if(offer>baseValue){
    if(!gains.ContainsKey(c.Name))gains[c.Name]=0;
    gains[c.Name]+=offer-baseValue;
   }
  }
  Func<int,string> kg=g=>(g/1000m).ToString("0.###")+" кг";
  var lines=new List<string>();
  if(scanWeight>0)lines.Add("Скан · "+kg(scanWeight)+" ≈ "+Catch.Money(scan));
  if(apiWeight>0)lines.Add("API · "+kg(apiWeight)+" ≈ "+Catch.Money(api));
  if(total>scanWeight+apiWeight)lines.Add("Нет цены · "+kg(total-scanWeight-apiWeight));
  if(scanWeight==0)lines.Add("Нет свежих сканов для сравнения");
  if(comparedWeight>0&&gains.Count==0)lines.Add(shop==compared?"Цены совпадают":"Лавка выше на "+Catch.Money(shop-compared));
  if(gains.Count>0){
   lines.Add("По сканам выше на "+Catch.Money(gains.Values.Sum()));
   foreach(var pair in gains.OrderByDescending(g=>g.Value).Take(limit))
    lines.Add(pair.Key+"   +"+Catch.Money(pair.Value));
   if(gains.Count>limit)lines.Add("Ещё видов · "+(gains.Count-limit)+"   /   Журнал");
  }
  if(comparedWeight>0&&comparedWeight<total)lines.Add("Сравнено · "+kg(comparedWeight));
  if(journal||layout.density==2)lines.Add("Скан · цена от, API · средняя, до комиссии");
  return string.Join("\n",lines);
 }
 static void CheckSalePlan(){
  var now=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds;
  var trip=new Trip{new Catch{Name="Лещ",Grams=1000,Rate=.92m},new Catch{Name="Плотва",Grams=500,Rate=1m},
    new Catch{Name="Плотва",Grams=2000,Rate=1m,Released=true},new Catch{Name="Плотва",Grams=2000,Rate=1m,Paid=200m}};
  fishMarket["лещ"]=new Quote{marketKg=340,marketAt=now};
  fishMarket["плотва"]=new Quote{marketKg=1200,marketAt=now};
  var fallback=SalePlan(trip,3);
  if(!fallback.Contains("API")||!fallback.Contains(Catch.Money(940m)))throw new Exception("Fish fallback");
  fishMarket["лещ"].askKg=340;fishMarket["лещ"].askAt=now;
  fishMarket["плотва"].askKg=1200;fishMarket["плотва"].askAt=now;
  fishMarket["плотва"].marketKg=100;
  var plan=SalePlan(trip,3);
  if(!plan.Contains(Catch.Money(940m))||!plan.Contains("Плотва   +"+Catch.Money(100m))||plan.Contains("Лещ"))throw new Exception("Fish market comparison");
  fishMarket["плотва"].askAt=0;
  fishMarket["плотва"].marketAt=0;
  if(!SalePlan(trip,3).Contains(Catch.Money(580m)))throw new Exception("Stale market");
  fishMarket.Clear();
 }
 static Window History(){
  var w=Journal("Журнал рыбалки","РЫБАЛКА",@"<StackPanel Name='listView'>
<ScrollViewer Name='scroll' VerticalScrollBarVisibility='Auto' Margin='0,14,0,0'><StackPanel>
<TextBlock Name='planAll' Foreground='{DynamicResource HudAccent}' TextWrapping='Wrap' LineHeight='20'/><StackPanel Name='sessions'><DataGrid Name='rows' Height='260' AutoGenerateColumns='False' IsReadOnly='True' SelectionMode='Extended' HeadersVisibility='Column' Background='{DynamicResource HudCanvas}' RowBackground='{DynamicResource HudRow}' AlternatingRowBackground='{DynamicResource HudStripe}' Foreground='White' GridLinesVisibility='None' RowHeight='32' BorderThickness='0'>
<DataGrid.ColumnHeaderStyle><Style TargetType='DataGridColumnHeader'><Setter Property='Background' Value='{DynamicResource HudHeader}'/><Setter Property='Padding' Value='0,6'/><Setter Property='Foreground' Value='White'/></Style></DataGrid.ColumnHeaderStyle>
<DataGrid.Columns>
<DataGridTextColumn Header='Время' Binding='{Binding Time}' Width='88'/>
<DataGridTextColumn Header='Рыба' Binding='{Binding Name}' Width='*'/>
<DataGridTextColumn Header='Тип улова' Binding='{Binding Kind}' Width='167'/>
<DataGridTextColumn Header='Вес, г' Binding='{Binding Weight}' Width='85'/>
<DataGridTextColumn Header='$/г' Binding='{Binding UnitPrice}' Width='92'/>
<DataGridTextColumn Header='Оценка' Binding='{Binding Estimate}' Width='125'/>
<DataGridTextColumn Header='Итого' Binding='{Binding Sale}' Width='125'/>
</DataGrid.Columns></DataGrid></StackPanel></StackPanel></ScrollViewer>
<StackPanel Orientation='Horizontal' Margin='0,16,0,0'>
<Button Name='shot' Background='{DynamicResource HudAction}' Foreground='White'>Снимок</Button><Button Name='species' Background='{DynamicResource HudAction}' Foreground='White' Margin='8,0'>Этот вид</Button><Button Name='all' Background='{DynamicResource HudAction}' Foreground='White'>Все непроданные</Button><TextBlock Name='selected' Width='184' Margin='16,6,0,0'>Выделено: 0</TextBlock><TextBox Name='amount' Width='108'/><Button Name='save' Margin='10,0,0,0'>Сохранить</Button></StackPanel>
<DockPanel Margin='0,10,0,0'><Button DockPanel.Dock='Right' Name='removeFish' Background='{DynamicResource HudAction}' Foreground='#FFFFAFAF' IsEnabled='False'>Удалить запись</Button>
<CheckBox Name='releaseFish' Foreground='White' VerticalAlignment='Center' IsEnabled='False'>Отпущен</CheckBox>
<TextBlock Margin='20,0,0,0' Foreground='{DynamicResource HudSecondary}' VerticalAlignment='Center'>≈ оценка вместо суммы продажи · Отпущенные рыбы не входят в итог</TextBlock></DockPanel></StackPanel>
<StackPanel Name='viewer' Visibility='Collapsed'>
<Grid Margin='0,0,0,10'><TextBlock Name='caption' FontSize='18' VerticalAlignment='Center'/><Button Name='back' HorizontalAlignment='Right'>Назад   Esc</Button></Grid>
<Image Name='pic' Stretch='Uniform'/>
</StackPanel>");
  var sessions=Get<StackPanel>(w,"sessions");var rows=Get<DataGrid>(w,"rows");
  var amount=Get<TextBox>(w,"amount");
  StyleJournal(rows,3,4,5,6);rows.FrozenColumnCount=1;
  Get<ScrollViewer>(w,"scroll").MaxHeight=Math.Max(140,Math.Min(490,SystemParameters.WorkArea.Height-330));
  rows.Visibility=Visibility.Collapsed;
  var headers=new Dictionary<Trip,Button>();
  Trip expanded=null;
  string previous=null;
  Action summary=delegate{
   FieldOf(w,"planAll").Text=expanded==null?"":SalePlan(expanded,100,true);
   var kept=trips.SelectMany(t=>t.Kept).ToList();
   string income=(kept.Any(x=>!x.Paid.HasValue&&x.Value.HasValue)?"≈ ":"")+Catch.Money(kept.Sum(x=>x.Income??0m))+(kept.Any(x=>!x.Income.HasValue)?" + ?":"");
   string signature=income+"|"+trips.Count+"|"+kept.Count+"|"+kept.Sum(x=>(long)x.Grams);
   if(previous!=signature){
    Metrics(w,"Итого",income,"Сессий",trips.Count.ToString(),"В улове",kept.Count.ToString(),"Вес",(kept.Sum(x=>(long)x.Grams)/1000m).ToString("N3")+" кг");
    previous=signature;
   }
   var now=DateTime.UtcNow;
   foreach(var pair in headers){
    var t=pair.Key;
    var start=t[0].At.ToLocalTime().AddMinutes(-2);
    var end=t.Last().At.ToLocalTime();
    var stop=t.Live(now)?"идёт":end.ToString(start.Date==end.Date?"HH:mm":"dd.MM HH:mm");
    var fields=new[]{expanded==t?"−":"+",start.ToString("dd.MM.yyyy"),start.ToString("HH:mm")+" – "+stop,t.Duration(now),t.Kept.Count().ToString(),(t.Weight/1000m).ToString("0.###"),t.Total,t.Income};
    var grid=(Grid)pair.Value.Content;
    for(int i=0;i<fields.Length;i++)((TextBlock)grid.Children[i]).Text=fields[i];
   }
  };
  Func<string[],Grid> makeGrid=labels=>{
   var grid=new Grid();
   int[] widths={32,110,162,112,62,104,197,196};
   for(int i=0;i<widths.Length;i++){
    grid.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(widths[i],GridUnitType.Star)});
    var text=new TextBlock{Text=labels[i],FontSize=13,TextAlignment=i>=4?TextAlignment.Right:TextAlignment.Left,TextTrimming=TextTrimming.CharacterEllipsis};
    Grid.SetColumn(text,i);grid.Children.Add(text);
   }
   return grid;
  };
  var titles=makeGrid(new[]{"","Дата","Начало – конец","Длительность","Рыб","Вес, кг","Оценка","Итого"});
  titles.Margin=new Thickness(12,4,12,10);titles.SetResourceReference(TextBlock.ForegroundProperty,"HudHint");
  sessions.Children.Add(titles);
  if(trips.Count==0)sessions.Children.Add(new TextBlock{Text="Пока нет записей. "+Shortcut(0)+" — записать улов."});
  Action<bool> selectGroup=same=>{
   if(expanded==null)return;
   var fish=rows.SelectedItem as Catch;
   if(same&&fish==null){MessageBox.Show(w,"Выберите рыбу в таблице");return;}
   var group=expanded.Where(x=>!x.Released&&!x.Paid.HasValue&&(!same||x.Name==fish.Name)).ToList();
   rows.UnselectAll();
   foreach(var item in group)rows.SelectedItems.Add(item);
   if(group.Count==0)MessageBox.Show(w,"Нет непроданных рыб в этой группе.");
  };
  Get<Button>(w,"species").Click+=delegate{selectGroup(true);};
  Get<Button>(w,"all").Click+=delegate{selectGroup(false);};
  var release=Get<CheckBox>(w,"releaseFish");
  var remove=Get<Button>(w,"removeFish");
  Action updateSelection=delegate{
   var c=rows.SelectedItem as Catch;
   amount.Text=c==null||rows.SelectedItems.Count>1?"":c.Paid.ToString();
   Get<TextBlock>(w,"selected").Text="Выбрано: "+rows.SelectedItems.Count+"   ·   Сумма, $";
   bool one=rows.SelectedItems.Count==1;
   release.IsEnabled=remove.IsEnabled=one;
   release.IsChecked=one&&c.Released;
   Get<Button>(w,"shot").IsEnabled=one&&File.Exists(c.Shot);
   Get<Button>(w,"save").IsEnabled=amount.IsEnabled=c!=null&&!rows.SelectedItems.Cast<Catch>().Any(x=>x.Released);
  };
  rows.SelectionChanged+=delegate{updateSelection();};
  release.Click+=delegate{
   var c=rows.SelectedItem as Catch;if(c==null)return;
   c.Released=!c.Released;
   try{Save(c);}catch(Exception ex){c.Released=!c.Released;MessageBox.Show(w,ex.Message);}
   c.NotifyPrice();updateSelection();summary();Refresh();
  };
  remove.Click+=delegate{
   var c=rows.SelectedItem as Catch;
   if(c==null||expanded==null||rows.SelectedItems.Count!=1)return;
   if(MessageBox.Show(w,"Удалить запись и снимок из журнала и с сайта? "+c.Name+" · "+c.Time,"Удаление улова",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   var t=expanded;
   try{DeleteCatch(t,c);}catch(Exception ex){MessageBox.Show(w,ex.Message);return;}
   rows.ItemsSource=null;
   if(t.Count==0){
    sessions.Children.Remove(headers[t]);headers.Remove(t);trips.Remove(t);expanded=null;rows.Visibility=Visibility.Collapsed;
   }else{
    rows.ItemsSource=t.AsEnumerable().Reverse().ToList();rows.SelectedIndex=0;
   }
   RebuildProfile();summary();Refresh();
  };
  Get<Button>(w,"shot").IsEnabled=Get<Button>(w,"save").IsEnabled=amount.IsEnabled=false;
  foreach(var session in trips.AsEnumerable().Reverse()){
   var header=new Button{Content=makeGrid(new string[8]),Tag=session,Margin=new Thickness(0,2,0,2),Padding=new Thickness(12,13,12,13),HorizontalContentAlignment=HorizontalAlignment.Stretch};
   header.Background=ThemeBrush("Session");
   header.Foreground=ThemeBrush("Link");
   headers.Add(session,header);sessions.Children.Add(header);
   header.Click+=delegate{
    rows.ItemsSource=null;
    expanded=expanded==session?null:session;
    rows.Visibility=expanded==null?Visibility.Collapsed:Visibility.Visible;
    if(expanded!=null){
     sessions.Children.Remove(rows);
     sessions.Children.Insert(sessions.Children.IndexOf(header)+1,rows);
     rows.ItemsSource=session.AsEnumerable().Reverse().ToList();
     rows.SelectedIndex=0;
     rows.Height=Math.Min(260,48+session.Count*40.0);
     rows.BringIntoView();
    }
    summary();
   };
  }
  summary();
  if(Last.Live(DateTime.UtcNow))headers[Last].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
  var clock=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  clock.Tick+=delegate{summary();};
  w.Loaded+=delegate{clock.Start();};
  w.Closed+=delegate{clock.Stop();};
  Get<Button>(w,"save").Click+=delegate{
   var c=rows.SelectedItem as Catch;if(c==null)return;
   var group=rows.SelectedItems.Cast<Catch>().ToList();
   decimal p;if(!Number(amount.Text,out p)||p!=Math.Round(p,2)){MessageBox.Show(w,"Введите сумму с точностью до цента");return;}
   if(group.Count>1){
    string rule=group.All(x=>x.Value>0)?"по стоимости улова":"по весу, поскольку есть рыба без цены";
    string warning=group.Any(x=>x.Paid.HasValue)?" Уже записанные суммы будут заменены.":"";
    if(MessageBox.Show(w,"Распределить "+Catch.Money(p)+" между "+group.Count+" рыбами "+rule+"?"+warning,"Групповая продажа",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   }
   try{SaveGroup(group,p);}catch(Exception ex){MessageBox.Show(w,ex.Message);return;}
   rows.Items.Refresh();summary();Refresh();
  };
  var viewer=Get<StackPanel>(w,"viewer");
  var list=Get<StackPanel>(w,"listView");
  var pic=Get<System.Windows.Controls.Image>(w,"pic");
  var back=Get<Button>(w,"back");
  var shot=Get<Button>(w,"shot");
  Action<bool> toggle=show=>{
   list.Visibility=show?Visibility.Collapsed:Visibility.Visible;
   viewer.Visibility=show?Visibility.Visible:Visibility.Collapsed;
   w.Width=show?SystemParameters.PrimaryScreenWidth*.9:910;
   w.UpdateLayout();
   w.Left=(SystemParameters.PrimaryScreenWidth-w.Width)/2;
   w.Top=Math.Max(0,(SystemParameters.PrimaryScreenHeight-w.ActualHeight)/2);
   if(show)back.Focus();
   else {pic.Source=null;rows.Focus();}
  };
  back.Click+=delegate{toggle(false);};
  Action openShot=delegate{
   var c=rows.SelectedItem as Catch;
   if(c==null)return;
   try{
    if(!File.Exists(c.Shot)){MessageBox.Show(w,"Снимок удалён из кэша.");return;}
    var image=new System.Windows.Media.Imaging.BitmapImage();
    using(var file=File.OpenRead(c.Shot)){
     image.BeginInit();
     image.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
     image.StreamSource=file;
     image.EndInit();
    }
    pic.MaxHeight=SystemParameters.WorkArea.Height-275;
    pic.Source=image;
    Get<TextBlock>(w,"caption").Text=c.Time+"    "+c.Name+"    ·    "+c.Kind+"    ·    "+c.Weight+" г";
    toggle(true);
   }catch(Exception ex){MessageBox.Show(w,ex.Message,"Не удалось открыть снимок");}
  };
  shot.Click+=delegate{openShot();};
  rows.MouseDoubleClick+=(sender,e)=>{
   if(ItemsControl.ContainerFromElement(rows,e.OriginalSource as DependencyObject) is DataGridRow)openShot();
  };
  rows.PreviewKeyDown+=(sender,e)=>{
   if(e.Key==System.Windows.Input.Key.Enter){e.Handled=true;openShot();}
  };
  return w;
 }
 static IntPtr Key(IntPtr h,int msg,IntPtr id,IntPtr data,ref bool handled){
  if(clearing||msg!=0x312)return IntPtr.Zero;
  handled=true;
  try{
   int k=id.ToInt32();
   if(k==11)Application.Current.Shutdown();
   else if(panel!=null){if(panel.IsEnabled)panel.Close();}
   else if(k==12)driver.History();
   else if(k==13)driver.GarageTable();
   else if(k==9)Open(History());
   else if(k==10)ToggleHud();
   else if(k==8 && current==null && !busy){
    var c=new Catch{At=DateTime.UtcNow,Shot=Path.Combine(folder,Guid.NewGuid()+".jpg")};
    var frame=Capture(FindGame());
    if(frame==null){MessageBox.Show("Нет нового кадра игры. Разверните игру и повторите попытку.");return IntPtr.Zero;}
    Open(Entry(c,frame));
   }
  }catch(Exception ex){MessageBox.Show(ex.Message);}
  return IntPtr.Zero;
 }
 [STAThread] static int Main(string[] args){
  if(args.Length==2&&args[0]=="--tip-test")return TipTest(args[1]);
  if(args.Length==3&&args[0]=="--assist-test")return AssistTest(args);
  if(args.Length==2&&args[0]=="--listings-test")return ListingsTest(args[1]);
  if(args.Length>1&&args[0]=="--buyer-test")return BuyerTest(args);
  if(args.Length==2&&args[0]=="--cargo")return Overlay.CargoTest(args[1]);
  if(args.Length==2&&args[0]=="--gauge")return Overlay.GaugeTest(args[1]);
  bool test=args.Contains("--test");
  try{
   // The updater relaunches with --updated, skipping CheckVersion.
   System.Net.ServicePointManager.SecurityProtocol=System.Net.SecurityProtocolType.Tls12;
   bool first;
   using(var guard=new System.Threading.Mutex(true,test?"FishOverTest":"FishOverHUD",out first)){
    if(!first&&!args.Contains("--updated"))return 1;
    if(!first&&!guard.WaitOne(5000))return 1;
    if(!test&&!args.Contains("--updated")&&CheckVersion(guard))return 0;
    CultureInfo.CurrentCulture=new CultureInfo("ru-RU");
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    foreach(var line in File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"prices.csv"))){
     var a=line.Split(';');decimal r;
     prices.Add(a[0],Number(a[1],out r)?(decimal?)r:null);
    }
    // The automatic updater replaces only the executable. Preserve local rates.
    using(var catalog=new StreamReader(typeof(Fish).Assembly.GetManifestResourceStream("prices.csv"))){
     string entry;
     while((entry=catalog.ReadLine())!=null){
      var species=entry.Split(';')[0];
      if(!prices.ContainsKey(species))prices.Add(species,null);
     }
    }
    if(test){
     if((System.Net.ServicePointManager.SecurityProtocol & System.Net.SecurityProtocolType.Tls12)==0)
      throw new Exception("TLS 1.2 unavailable on startup");
     if(args.Length==2&&args[1]=="--drive-test")return Overlay.SelfTest();
     if(args.Length==3&&args[1]=="--receipt")return Overlay.TestReceipt(args[2]);
     TestCaptureSettings();
     var msg=CatchMessage(new Catch{Name="Карп",Grams=1250,Rate=2});
     if(!msg.StartsWith("✓ Карп "+1.25m.ToString("0.###")+" кг")||!msg.EndsWith(" $"))throw new Exception("Catch message");
     Overlay.TestJournals(args.Contains("--preview"));
     if(args.Contains("--preview")){
      for(int i=0;i<4;i++)Add(new Catch{Name="Прибрежный басс",At=DateTime.UtcNow.AddMinutes(i-4),Grams=1458,Rate=1.32m,Kind="Обычный"});
      Overlay.RenderJournal(History(),"fishing");return 0;
     }
     if(args.Length>2 && args[1]=="--journal"){
      foreach(var file in Directory.GetFiles(args[2],"*.xml"))
       using(var input=File.OpenRead(file))Add((Catch)xml.Deserialize(input));
      var journal=History();
      var grid=Get<DataGrid>(journal,"rows");
      int checkedCount=0;
      foreach(var session in trips){
       var header=Get<StackPanel>(journal,"sessions").Children.OfType<Button>().Single(x=>x.Tag==session);
       if(grid.Visibility!=Visibility.Visible||!session.Contains(grid.SelectedItem as Catch))header.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       if(session.Any(x=>!x.Paid.HasValue))Get<Button>(journal,"all").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
       if(session.Any(x=>!x.Paid.HasValue)&&grid.SelectedItems.Count!=session.Count(x=>!x.Paid.HasValue))throw new Exception("group selection");
       grid.UnselectAll();
       foreach(var item in session){
        grid.SelectedItem=item;
        if(string.IsNullOrEmpty(item.Name))throw new Exception("Missing name");
        Get<Button>(journal,"shot").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if(Get<System.Windows.Controls.Image>(journal,"pic").Source==null)throw new Exception("Missing image");
        Get<Button>(journal,"back").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        checkedCount++;
       }
      }
      return checkedCount>=4?0:1;
     }
     if(args.Length>1 && args[1]=="--market"){
      File.WriteAllText("market.log","");
      bool valid=true;
      foreach(int height in new[]{1080,1440,2160}){
       var seen=new HashSet<string>();
       File.AppendAllText("market.log","height "+height+Environment.NewLine);
       foreach(var pathArg in args.Skip(2))
       using(var src=new Bitmap(pathArg))
       using(var b=new Bitmap(src,height*16/9,height)){
        var read=Market(b,true);
        if(read==null)continue;
        foreach(var pair in read){
         if(prices[pair.Key]!=pair.Value){valid=false;File.AppendAllText("market.log","error "+pair.Key+" "+pair.Value+Environment.NewLine);}
         seen.Add(pair.Key);
        }
       }
       foreach(var item in prices.Where(x=>x.Value.HasValue&&!seen.Contains(x.Key))){valid=false;File.AppendAllText("market.log","error missing "+item.Key+Environment.NewLine);}
       File.AppendAllText("market.log","total "+seen.Count+Environment.NewLine);
      }
      return valid?0:1;
     }
     if(args.Length==7&&args[1]=="--window"){
      using(var src=new Bitmap(args[2]))
      using(var game=CropGame(src,new Rectangle(System.Drawing.Point.Empty,src.Size),new Rectangle(int.Parse(args[3]),int.Parse(args[4]),int.Parse(args[5]),int.Parse(args[6])))){
       var card=Locate(game);
       if(card.IsEmpty)return 2;
       var result=ParseCard(game,card);
       File.WriteAllText("window.log",card+" "+string.Join(" ",FindText(game,card))+" "+(result==null?"fail":result.Name+" "+result.Kind+" "+result.Weight+" alias="+result.Alias));
       return result==null?3:0;
      }
     }
     if(args.Length>2&&(args[1]=="--hd"||args[1]=="--scaled"||args[1]=="--qhd"||args[1]=="--full")){
      using(var src=new Bitmap(args[2]))
      using(var b=args[1]=="--full"?new Bitmap(src):args[1]=="--qhd"?new Bitmap(src,2560,1440):args[1]=="--scaled"?new Bitmap(src,1920,1080):src.Clone(new Rectangle(960,530,1920,1080),System.Drawing.Imaging.PixelFormat.Format32bppArgb)){
       var r=Locate(b);
       File.WriteAllText("hd.log",r.ToString()+" "+b.GetPixel(960,330)+Environment.NewLine);
       if(r.IsEmpty)return 1;
       File.AppendAllText("hd.log","Number "+ReadNumber(b)+Environment.NewLine);
       var result=ParseCard(b,r);
       using(var g=Graphics.FromImage(b))g.FillRectangle(Brushes.Black,0,b.Height*85/100,b.Width,b.Height/6);
       var chatResult=ParseCard(b,r);
       File.AppendAllText("hd.log","chat "+(chatResult==null?"fail":chatResult.Weight)+Environment.NewLine);

       File.AppendAllLines("hd.log",new[]{Field(b,r,40,40,465,80),Field(b,r,90,550,630,65),Field(b,r,115,192,365,51),result==null?"fail":result.Name+" "+result.Kind+" "+result.Weight+" alias="+result.Alias});
      }
      return 0;
     }
     if(!GameProcess("GTA5")||!GameTitle("Majestic Multiplayer (v1.28.20)")||
        GameProcess("MajesticLauncher")||GameProcess("chrome")||GameTitle("Рабочий стол"))throw new Exception("Window filtering");
     ProfileTest();
     var priorTrip=new Trip{new Catch{Name="Альбула",At=DateTime.UtcNow,Rate=1m,Grams=1000,EndsSession=true}};
     var liveTrip=new Trip{new Catch{Name="Альбула",At=DateTime.UtcNow,Rate=1m,Grams=1000,Paid=900m},new Catch{Name="Плотва",At=DateTime.UtcNow,Grams=100,Rate=1m}};
     var changes=new Dictionary<string,decimal>{{"Альбула",1.3m}};
     int writes=0;
     foreach(var t in new[]{priorTrip,liveTrip})Reprice(t,changes,c=>writes++);
     if(writes!=1||priorTrip[0].Value!=1000||liveTrip.Sum(c=>c.Value)!=1400||liveTrip[0].Paid!=900)throw new Exception("session prices");
     if(Overlay.Countdown(0)!=0||Overlay.Countdown(-1)!=3599||Overlay.Countdown(-3601)!=3599)throw new Exception("reward timer");
     liveTrip[0].Released=true;
     if(liveTrip.Weight!=100||liveTrip.Income!="≈ "+Catch.Money(100)||liveTrip.Total!=Catch.Money(100))throw new Exception("release");
     liveTrip[1].Paid=0;
     if(liveTrip.Income!=Catch.Money(0))throw new Exception("explicit zero");
     TestPreferences();
     if(ParseStaticId(" #287160 ")!="287160"||ParseStaticId("276490")!="276490"||
        ParseStaticId("")!=""||ParseStaticId("12345678901")!=null||ParseStaticId("28O160")!=null||
        Get<TextBox>(Settings(),"player").Text!=staticId)throw new Exception("static ID input");
     if(args.Length==3&&args[1]=="--sync-test")return TestSync(args[2]);
     if(args.Length>2&&args[1]=="--switch")return ModeTest(args[2]);
     if(args.Length>2&&args[1]=="--reports")return Overlay.TestReports(args[2]);
     if(args.Length>1&&args[1]!="--updated")Probe(args[1]);
     var at=DateTime.UtcNow;
     Add(new Catch{At=at,Rate=2.21m,Grams=1000,Name="Токсичный окунь"});
     catchAt=at;
     if(!FocusFish(at.AddSeconds(150))||FocusFish(at.AddMinutes(4)))throw new Exception("Fishing focus timeout");
     requested=true;
     if(FocusFish(at))throw new Exception("Fishing shop override");
     requested=false;catchAt=DateTime.MinValue;
     using(var frame=new Bitmap(1920,1080)){
      using(var g=Graphics.FromImage(frame)){
       g.Clear(Color.Gray);
       using(var ink=new SolidBrush(Color.FromArgb(18,18,18)))g.FillRectangle(ink,745,297,429,486);
      }
      if(Locate(frame,false,true)!=Locate(frame)||Locate(frame,false,true).IsEmpty)throw new Exception("Fishing center");
     }
     if(Last.Duration(at)!="00:02:00"||Last.Sum(x=>x.Value)!=2210)throw new Exception("price");
     Add(new Catch{At=at.AddMinutes(59)});
     if(Last.Duration(at.AddMinutes(119))!="01:01:00")throw new Exception("duration");
     Add(new Catch{At=at.AddMinutes(119)});
     if(trips.Count!=2)throw new Exception("split");
     if(ChatWeight("выловил Альбула с весом 1634 грамма","Альбула",1600)!=1634||ChatWeight("выловил Альбула с весом 2513 грамм","Альбула",1600)!=0||ChatWeight("выловил Жерех с весом 1600 грамм","Альбула",1600)!=0)throw new Exception("chat");
     if(ChatWeight("Альбула с весом 1597 грамм Альбула с весом 1603 грамм","Альбула",1600)!=1603||
        ChatWeight("Альбула с весом 1597 грамм Альбула с весом 1634 грамм","Альбула",1600)!=1597)throw new Exception("chat order");
     string digest;
     string sha=Digest(new byte[]{1,2});
     if(Newer((Build.Major+1)+".0.0.0 "+sha,out digest)==null||digest!=sha||Newer(Build+" "+sha,out digest)!=null||Newer("9.0.0 invalid",out digest)!=null)throw new Exception("update");
     var batch=new List<Catch>{new Catch{Grams=100,Rate=1},new Catch{Grams=100,Rate=2}};
     Distribute(batch,100);
     if(batch[0].Paid!=33.33m||batch.Sum(x=>x.Paid)!=100)throw new Exception("distribution");
     batch[1].Rate=null;Distribute(batch,100.01m);
     if(batch[0].Paid!=50.01m||batch.Sum(x=>x.Paid)!=100.01m)throw new Exception("weight");
     foreach(var x in batch)x.Shot=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".jpg");
     SaveGroup(batch,45.55m);
     decimal check=0;
     foreach(var x in batch){
      var tmp=Path.ChangeExtension(x.Shot,"xml");
      using(var stream=File.OpenRead(tmp))check+=((Catch)xml.Deserialize(stream)).Paid.Value;
      File.Delete(tmp);
     }
     if(check!=45.55m)throw new Exception("batch persistence");
     var sandbox=Directory.CreateDirectory(Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N")));
     string prefix=Path.Combine(sandbox.FullName,Guid.NewGuid().ToString("N"));
     foreach(string ext in new[]{".xml",".jpg",".xml.tmp"})File.WriteAllText(prefix+ext,"test");
     string keep=Path.Combine(sandbox.FullName,"market.csv");
     File.WriteAllText(keep,"test");
     if(DeleteHistory(sandbox.FullName)!=0||sandbox.GetFiles().Length!=1||!File.Exists(keep))throw new Exception("history cleanup");
     File.Delete(keep);sandbox.Delete();
     Init();History();Entry(new Catch(),null);
     using(var icon=FishIcon()){if(icon.Width==0)throw new Exception("Tray icon");}
     var heading=Get<Grid>(hud,"heading");
     var version=Get<TextBlock>(hud,"version");
     var timerLabel=Get<TextBlock>(hud,"clock");
     heading.Measure(new System.Windows.Size(238,40));
     heading.Arrange(new Rect(0,0,238,40));
     if(version.ActualWidth<20||version.TranslatePoint(new System.Windows.Point(version.ActualWidth,0),heading).X+7>timerLabel.TranslatePoint(new System.Windows.Point(),heading).X)throw new Exception("Header layout");
     if(!ValidKeys(keys)||ValidKeys(new[]{8,9,10,11,5,6})||ValidKeys(new[]{7,7,10,11,5,6}))throw new Exception("Invalid bindings");
     Get<TextBlock>(hud,"entryKey").Text="Ctrl + Shift + F12";
     Get<TextBlock>(hud,"journalKey").Text=Shortcut(1);
     var keyGrid=Get<Grid>(hud,"keys");
     keyGrid.LayoutTransform=new System.Windows.Media.ScaleTransform(1.5,1.5);
     keyGrid.Measure(new System.Windows.Size(357,150));
     keyGrid.Arrange(new Rect(0,0,357,150));
     foreach(TextBlock cell in keyGrid.Children){
      double available=cell.ActualWidth;
      cell.Measure(new System.Windows.Size(double.PositiveInfinity,150));
      if(cell.DesiredSize.Width>available+1)throw new Exception("Shortcut overflow");
     }
     var record=trips[0][0];
     record.Shot=Path.Combine(Path.GetTempPath(),Guid.NewGuid()+".jpg");
     Save(record);record.Kind="Трофейный улов";record.EndsSession=true;record.Paid=2150;Save(record);
     string path=Path.ChangeExtension(record.Shot,"xml");
     using(var stream=File.OpenRead(path)){
      var saved=(Catch)xml.Deserialize(stream);
      trips.Clear();Add(saved);
      if(Last.Live(saved.At)||Last.Duration(saved.At.AddMinutes(10))!="00:02:00")throw new Exception("manual end");
      Add(new Catch{At=saved.At.AddSeconds(5)});
      if(trips.Count!=2)throw new Exception("manual split");
      if(saved.Value!=2210||saved.Paid!=2150||saved.Kind!=record.Kind)throw new Exception("storage");
     }
     record.Released=true;Save(record);
     using(var stream=File.OpenRead(path)){
      var restored=(Catch)xml.Deserialize(stream);
      if(!restored.Released||restored.Income!=0||restored.Paid!=2150)throw new Exception("release storage");
     }
     var deletion=new Trip{record};
     File.WriteAllText(record.Shot,"test");
     DeleteCatch(deletion,record);
     var marker=Path.ChangeExtension(record.Shot,"deleted");
     if(deletion.Count!=0||File.Exists(path)||File.Exists(record.Shot)||!File.Exists(marker))throw new Exception("delete catch");
     File.Delete(marker);
     using(driver=new Overlay()){
      hidden=true;
      double height=0;
      foreach(bool truck in new[]{false,true}){
       driver.SetMode(truck);
       var card=driver.PrepareCard();
       var content=(Border)card.Content;
       content.InvalidateMeasure();content.Measure(new System.Windows.Size(card.Width,double.PositiveInfinity));
       if(card.Width!=hud.Width||content.DesiredSize.Height<=height)throw new Exception("HUD dimensions "+card.Width+" "+hud.Width+" "+height+" "+content.DesiredSize.Height);
       height=content.DesiredSize.Height;
      }
      var original=folder;
      folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
      Directory.CreateDirectory(folder);
      try{
       var recent=Path.Combine(folder,Guid.NewGuid()+".jpg");
       var old=Path.Combine(folder,Guid.NewGuid()+".jpg");
       var cacheDir=Directory.CreateDirectory(Path.Combine(folder,"Trips")).FullName;
       var receipt=Path.Combine(cacheDir,"1_2_3_4_5_6_7.png");
       File.WriteAllText(old,"old");File.WriteAllText(recent,"new");File.WriteAllText(receipt,"trip");
       File.SetLastWriteTimeUtc(old,DateTime.UtcNow.AddDays(-4));
       if(PurgeShots(false)!=1||File.Exists(old)||!File.Exists(recent))throw new Exception("retention");
       if(PurgeShots(true)!=2||File.Exists(receipt)||!File.Exists(Path.ChangeExtension(receipt,"trip")))throw new Exception("cache");
       File.Delete(Path.ChangeExtension(receipt,"trip"));Directory.Delete(cacheDir);
       CheckSalePlan();TestThemes();CheckLayout();CheckCards(args.Contains("--cards"));
       foreach(int hgt in new[]{1080,1440,2160}){
        var box=new Rectangle(80,26,hgt*16/9,hgt);
        foreach(double scale in new[]{1.0,.8,.5}){
         var p=ReceiptPoint(box,scale,scale,.77,320,48);
         if(Math.Abs(p.X+160-(80+box.Width*.5)*scale)>.01||p.Y<(26+hgt*.77)*scale||p.Y+48>box.Bottom*scale)throw new Exception("Receipt position");
        }
       }
       hud.Show();ShowReceipt(hud,msg,.77,new Rectangle(0,0,1920,1080));
       if(!receiptToast.IsVisible||Get<TextBlock>(receiptToast,"confirmation").Text!=msg)throw new Exception("Receipt display");
       hud.Hide();PositionReceipt();
       if(receiptToast.IsVisible)throw new Exception("Receipt dismissal");
       foreach(int density in new[]{0,2,1}){
        layout.density=density;layout.reverse=density==2;
        Decorate(hud);Decorate(driver.ExistingCard);
        if(FieldOf(hud,"detailFish").IsVisible&&density!=2)throw new Exception("Layout");
       }
       var simulated=new[]{new ItemQuote{name="Шапка",kind="clothes",id="0-1-0-0-1"},new ItemQuote{name="Шапка",kind="clothes",id="0-2-0-1-1"}};
       if(MatchQuotes("Шапка",simulated).Length!=2||MatchQuotes("Шапка Для женщин",simulated).Single()!=simulated[1])throw new Exception("Trade ambiguity");
       TestMarketMarks();
       Overlay.TestStatus();
       mode=0;lastMeter=DateTime.UtcNow.AddSeconds(-3);firstMeter=lastMeter.AddSeconds(-58);
       var started=firstMeter;
       var action=lastAction;
       ToggleHud();
       ToggleHud();
       if(!hidden||hud.IsVisible||firstMeter!=started||lastAction!=action)throw new Exception("HUD toggle changed session");
       ObserveMeter(false);
       ObserveMeter(true);
       if(mode!=2||!RecordingDrive||Last.Last().EndsSession)throw new Exception("driving interrupted fishing");
       mode=0;waiting=true;ObserveMeter(true);
       if(mode!=0)throw new Exception("single dial detection");
       firstMeter=DateTime.UtcNow.AddSeconds(-2);ObserveMeter(true);
       if(mode!=2||waiting)throw new Exception("idle recovery");
      }finally{File.Delete(ModePath);Directory.Delete(folder);folder=original;}
     }
     return 0;
    }
    Directory.CreateDirectory(folder);
    if(File.Exists(MarketFile))foreach(var line in File.ReadAllLines(MarketFile)){
     var fields=line.Split(';');decimal rate;
     if(fields.Length==2&&prices.ContainsKey(fields[0])&&Number(fields[1],out rate))prices[fields[0]]=rate;
    }
    var all=new List<Catch>();
    foreach(var file in Directory.GetFiles(folder,"*.xml"))
     using(var s=File.OpenRead(file)){var c=(Catch)xml.Deserialize(s);c.Shot=Path.ChangeExtension(file,"jpg");all.Add(c);}
    foreach(var c in all.OrderBy(x=>x.At))Add(c);
    LoadProfile();RebuildProfile();
    LoadLayout();theme=ReadTheme();Init();hud.Show();Refresh();driver=new Overlay();driver.LoadData();
    int initial=0;if(File.Exists(ModePath))int.TryParse(File.ReadAllText(ModePath),out initial);
    Switch(initial>=0&&initial<=4?initial:0);
    app.Exit+=delegate{if(!busy)EndCapture();driver.Dispose();};
    var h=new WindowInteropHelper(hud).Handle;
    HwndSource.FromHwnd(h).AddHook(Key);
    var savedKeys=File.Exists(KeyPath)?File.ReadAllLines(KeyPath).Select(x=>{int n;return int.TryParse(x,out n)?n:0;}).ToArray():keys;
    try{BindKeys(ValidKeys(savedKeys)?savedKeys:keys,false);}catch(Exception e){MessageBox.Show(e.Message+" Выберите другие клавиши в настройках.");}
    var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
    timer.Tick+=delegate{HelperTick();driver.Expire(DateTime.UtcNow.Ticks);IdleTick();Refresh();};timer.Start();
    var scanner=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
    scanner.Tick+=delegate(object sender,EventArgs argsTick){
     var interval=TimeSpan.FromMilliseconds(FocusFish(DateTime.UtcNow)?300:450);
     if(scanner.Interval!=interval)scanner.Interval=interval;
     Scan(sender,argsTick);
    };scanner.Start();
    try{LoadDevice();StartExchange();}catch(Exception ex){MessageBox.Show("Не удалось загрузить код установки. "+ex.Message);}
    return RunTray(app,guard);
   }
  }catch(Exception e){if(test)File.WriteAllText("test-error.log",e.ToString());else MessageBox.Show(e.Message,"FishOver");return 1;}
 }
}

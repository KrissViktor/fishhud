using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Threading.Tasks;
using Bitmap=System.Drawing.Bitmap;
using RectI=System.Drawing.Rectangle;
using CursorPos=System.Windows.Forms.Cursor;

partial class Fish {
 public class Layout {
  public int density=1,scale=100,opacity=100,price;
  public double x=-1,y=.5;
  public bool reverse, extras=true, footer=true;
  public double[] offers,hover,gauge,chat;
 }
 static Layout layout=new Layout();
 static string LayoutFile{get{return Path.Combine(folder,"layout.json");}}
 static void LoadLayout(){
  try{var l=new JavaScriptSerializer().Deserialize<Layout>(File.ReadAllText(LayoutFile));
   if(l!=null&&l.scale>=75&&l.scale<=140&&l.opacity>=45&&l.opacity<=100&&l.density>=0&&l.density<=2)layout=l;
  }catch(Exception){}
 }
 static void Place(Window w){
  var area=SystemParameters.WorkArea;
  var root=(Border)w.Content;
  if(root.ActualHeight>0){
   double scale=Math.Min(layout.scale/100d,Math.Min(area.Width/HudWidth,area.Height/root.ActualHeight));
   if(Math.Abs(((ScaleTransform)root.LayoutTransform).ScaleX-scale)>.003){
    root.LayoutTransform=new ScaleTransform(scale,scale);w.Width=HudWidth*scale;
   }
  }
  double x=Math.Max(0,area.Width-w.Width),y=Math.Max(0,area.Height-w.ActualHeight);
  w.Left=area.Left+(layout.x<0?Math.Max(0,x-24):layout.x*x);
  w.Top=area.Top+layout.y*y;
 }
 internal static void Decorate(Window w){
  if(w==null)return;
  var root=(Border)w.Content;
  var box=(StackPanel)root.Child;
  double scale=layout.scale/100d;
  w.Width=HudWidth*scale;
  root.LayoutTransform=new ScaleTransform(scale,scale);
  if(root.Background!=null)root.Background.Opacity=.95*layout.opacity/100d;
  root.Padding=layout.density==0?new Thickness(16,10,16,10):new Thickness(20,16,20,16);
  foreach(UIElement child in box.Children){
   var f=child as FrameworkElement;if(f==null)continue;
   if(f.Name=="driveCountdown"||f.Name=="offers"||f.Name=="tripBlock")continue;
   bool hide=(layout.density==0&&(f is Border||new[]{"spread","keys","auto","distance","paid","help","odometerLabel","clockHint"}.Contains(f.Name)))
    ||(!layout.footer&&(f.Name=="supplies"||f.Name=="stock"||f.Name=="rewardLabel"))
    ||(layout.density!=2&&(f.Name=="tradeInfo"||f.Name=="idleDetail"||f.Name=="trend"||f.Name=="detailDrive"||f.Name=="detailFish"));
   f.Visibility=hide?Visibility.Collapsed:Visibility.Visible;
  }
  var trip=Get<StackPanel>(w,"tripBlock");
  if(trip!=null){
   foreach(string id in new[]{"xp","details"})Get<TextBlock>(w,id).Visibility=layout.density==0?Visibility.Collapsed:Visibility.Visible;
   box.Children.Remove(trip);box.Children.Insert(layout.reverse?2:box.Children.IndexOf(FieldOf(w,"stock")),trip);
  }
  Place(w);
 }
 static TextBlock FieldOf(Window w,string id){return Get<TextBlock>(w,id);}
 static DateTime chatAt,frameAt,shopAt,catchAt;
 static string resolution="—",lastHelp="—";
 internal static string Age(DateTime t){return t==DateTime.MinValue?"—":t.ToLocalTime().ToString("HH:mm:ss");}
 internal static void Trend(Window w,IEnumerable<double> source){
  if(layout.density!=2)return;
  var line=Get<System.Windows.Shapes.Polyline>(w,"trend");
  var data=source.Reverse().Take(24).Reverse().ToArray();
  line.Visibility=data.Length<2?Visibility.Collapsed:Visibility.Visible;
  if(data.Length<2)return;
  double max=Math.Max(1,data.Max());
  line.Points=new PointCollection(data.Select((v,i)=>new Point(1+272d*i/(data.Length-1),23-21*v/max)));
 }
 static void ApplyLayout(Layout value){
  layout=value;
  foreach(var card in new[]{hud,idle,driver==null?null:driver.ExistingCard,dealer,rankingCard})Decorate(card);
  if(hud!=null)Refresh();
 }
 static Action Options(Window w){
  Layout saved=layout;
  w.Closed+=delegate{ApplyLayout(saved);};
  var draft=new JavaScriptSerializer().Deserialize<Layout>(new JavaScriptSerializer().Serialize(layout));
  var d=Get<ComboBox>(w,"density");d.ItemsSource=new[]{"Компактный","Стандартный","Расширенный"};d.SelectedIndex=draft.density;
  var scale=Get<Slider>(w,"scale");scale.Value=draft.scale;
  var alpha=Get<Slider>(w,"alpha");alpha.Value=draft.opacity;
  var fuel=Get<TextBox>(w,"fuelPrice");fuel.Text=draft.price.ToString();
  var rev=Get<CheckBox>(w,"reverse");rev.IsChecked=draft.reverse;
  var foot=Get<CheckBox>(w,"footer");foot.IsChecked=draft.footer;
  var orders=Get<CheckBox>(w,"assist");orders.IsChecked=draft.extras;
  Action preview=delegate{
   if(d.SelectedIndex<0)return;
   draft.density=d.SelectedIndex;draft.opacity=(int)alpha.Value;draft.scale=(int)scale.Value;
   draft.reverse=rev.IsChecked==true;draft.footer=foot.IsChecked==true;draft.extras=orders.IsChecked==true;
   ApplyLayout(draft);
  };
  d.SelectionChanged+=delegate{preview();};
  scale.ValueChanged+=delegate{preview();};alpha.ValueChanged+=delegate{preview();};
  rev.Click+=delegate{preview();};foot.Click+=delegate{preview();};
  var diag=FieldOf(w,"diag");
  Get<Button>(w,"locate").Click+=delegate{
   var v=Layer("<TextBlock FontWeight='Bold' Foreground='{DynamicResource HudAccent}'>Переместите панель мышью</TextBlock><TextBlock Margin='0,10'>Отпустите, чтобы закрепить</TextBlock>",HudWidth,false);
   var prev=layout;draft.scale=(int)scale.Value;layout=draft;
   try{v.WindowStartupLocation=WindowStartupLocation.Manual;Decorate(v);v.Show();Place(v);}finally{layout=prev;}
   v.MouseLeftButtonDown+=delegate{v.DragMove();var a=SystemParameters.WorkArea;
    draft.x=Math.Max(0,Math.Min(1,(v.Left-a.Left)/Math.Max(1,a.Width-v.ActualWidth)));
    draft.y=Math.Max(0,Math.Min(1,(v.Top-a.Top)/Math.Max(1,a.Height-v.ActualHeight)));v.Close();preview();};
   w.Closed+=delegate{v.Close();};
  };
  Get<Button>(w,"resetLayout").Click+=delegate{draft.x=-1;draft.y=.5;scale.Value=alpha.Value=100;d.SelectedIndex=1;foot.IsChecked=orders.IsChecked=true;rev.IsChecked=false;preview();};
  var zone=Get<ComboBox>(w,"zone");zone.ItemsSource=new[]{"Список заказов","Карточка у курсора","Спидометр","Игровой чат"};zone.SelectedIndex=0;
  Action<double[]> set=a=>{if(zone.SelectedIndex==0)draft.offers=a;else if(zone.SelectedIndex==1)draft.hover=a;else if(zone.SelectedIndex==2)draft.gauge=a;else draft.chat=a;};
  Get<Button>(w,"resetZone").Click+=delegate{set(null);};
  Get<Button>(w,"selectZone").Click+=delegate{SelectZone(w,set,zone.SelectedIndex);};
  Action refresh=delegate{
   var h=FindGame();
   diag.Text=(h==IntPtr.Zero?"Игра не найдена":"Окно игры найдено")+"  ·  "+resolution+"\nКадр   "+Age(frameAt)+"     OCR RU   "+(Windows.Media.Ocr.OcrEngine.IsLanguageSupported(new Windows.Globalization.Language("ru-RU"))?"доступен":"не установлен")+
    "\nЧат   "+Age(chatAt)+"     Улов   "+Age(catchAt)+"     Лавка   "+Age(shopAt)+"\nУлов · "+fishTiming+"\n"+(driver==null?"":driver.Sensors)+"\nСайт   "+status+"\nПомощник   "+lastHelp;
   FieldOf(w,"zoneState").Text=(zone.SelectedIndex==0?draft.offers:zone.SelectedIndex==1?draft.hover:zone.SelectedIndex==2?draft.gauge:draft.chat)==null?"Авто":"Своя область";
  };
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  timer.Tick+=delegate{refresh();};w.Loaded+=delegate{refresh();timer.Start();};w.Closed+=delegate{timer.Stop();};
  return delegate{
   if(!int.TryParse(fuel.Text,out draft.price)||draft.price<0||draft.price>100000)throw new Exception("Цена литра от 0 до 100 000");
   draft.density=d.SelectedIndex;draft.opacity=(int)alpha.Value;draft.scale=(int)scale.Value;
   draft.reverse=rev.IsChecked==true;draft.footer=foot.IsChecked==true;draft.extras=orders.IsChecked==true;
   File.WriteAllText(LayoutFile+".tmp",new JavaScriptSerializer().Serialize(draft));
   if(File.Exists(LayoutFile))File.Replace(LayoutFile+".tmp",LayoutFile,null);else File.Move(LayoutFile+".tmp",LayoutFile);
   saved=draft;ApplyLayout(saved);
  };
 }
 static void SelectZone(Window owner,Action<double[]> set,int index){
  var area=GameArea(FindGame());
  if(area.IsEmpty){MessageBox.Show("Откройте игру в оконном режиме.");return;}
  var dpi=PresentationSource.FromVisual(owner).CompositionTarget.TransformFromDevice;
  var v=new Window{WindowStyle=WindowStyle.None,AllowsTransparency=true,Topmost=true,Background=new SolidColorBrush(Color.FromArgb(60,0,0,0)),Left=area.Left*dpi.M11,Top=area.Top*dpi.M22,Width=area.Width*dpi.M11,Height=area.Height*dpi.M22,Cursor=System.Windows.Input.Cursors.Cross,ResizeMode=ResizeMode.NoResize};
  var canvas=new Canvas();v.Content=canvas;
  canvas.Children.Add(new TextBlock{Text="  "+new[]{"Выделите список заказов","Выделите карточку товара. Область будет следовать за курсором от центра выделения","Выделите весь спидометр с полями до правого нижнего угла игры","Выделите только текст игрового чата"}[index]+"   ·   Esc — отмена  ",Foreground=Brushes.White,Background=ThemeBrush("Canvas"),FontSize=17,Padding=new Thickness(10)});
  var rect=new Border{BorderBrush=ThemeBrush("Accent"),BorderThickness=new Thickness(2)};canvas.Children.Add(rect);
  Point start=new Point();
  v.MouseLeftButtonDown+=(s,e)=>{start=e.GetPosition(canvas);v.CaptureMouse();};
  v.MouseMove+=(s,e)=>{if(!v.IsMouseCaptured)return;var r=new Rect(start,e.GetPosition(canvas));Canvas.SetLeft(rect,r.Left);Canvas.SetTop(rect,r.Top);rect.Width=r.Width;rect.Height=r.Height;};
  v.MouseLeftButtonUp+=(s,e)=>{v.ReleaseMouseCapture();var r=Rect.Intersect(new Rect(start,e.GetPosition(canvas)),new Rect(0,0,v.Width,v.Height));if(r.Width<50||r.Height<30)return;
   set(new[]{r.Left/v.Width,r.Top/v.Height,r.Width/v.Width,r.Height/v.Height});v.Close();};
  v.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape)v.Close();};
  owner.Hide();try{v.ShowDialog();}finally{owner.Show();}
 }
 internal static RectI Zone(Bitmap b,double[] z){
  return RectI.Intersect(new RectI(0,0,b.Width,b.Height),new RectI((int)(z[0]*b.Width),(int)(z[1]*b.Height),(int)(z[2]*b.Width),(int)(z[3]*b.Height)));
 }
 internal static double[] GaugeZone{get{return layout.gauge;}}
 internal static bool Detail{get{return layout.density==2;}}
 internal static int CostLitre{get{return layout.price;}}
}
partial class Overlay {
 DateTime dialAt,bagAt,passAt;
 internal string Sensors{get{return "Приборы   "+Fish.Age(dialAt)+"     Инвентарь   "+Fish.Age(bagAt)+"\nНаграда   "+Fish.Age(passAt)+"     Рейсы   "+trips.Count;}}
 static int SpeedAt(Bitmap b,int x,int y,int w,int h){
  try{
   string raw=Fish.Read(b,new RectI(x,y,w,h),1,true).Trim().Replace(" ","").Replace('О','0').Replace('O','0');
   int n;
   if(Regex.IsMatch(raw,@"^\d{3}$")&&int.TryParse(raw,out n)&&n<=500)return n;
  }catch(Exception e){Fish.RoadTrace("Скорость "+e.GetType().Name);}
  return -1;
 }
 readonly List<double> samples=new List<double>();
 double runKm,moving,stopped,peak,idleFuel,totalFuel;
 Vehicle runCar;
 void Sample(double dt,Vehicle v){
  if(runCar!=car){
   runCar=car;runKm=moving=stopped=peak=idleFuel=totalFuel=0;
  }
  double km=Math.Max(0,v.odo-car.odo),used=car.litres-v.litres;
  runKm+=km;totalFuel+=used;
  if(runKm>0){
   samples.Add(totalFuel/runKm);if(samples.Count>24)samples.RemoveAt(0);
  }
  if(!v.wholeKm||v.speed>=0){
   if(v.speed>0||v.speed<0&&km>0){moving+=dt;if(v.speed>0&&car.speed>0&&Math.Abs(v.speed-car.speed)<=35)
     peak=Math.Max(peak,Math.Max(v.speed,car.speed));}
   else{stopped+=dt;idleFuel+=used;}
  }
 }
 internal double PerKm{get{return car!=null&&car.km>=1&&car.used>0?car.used/car.km:0;}}
 internal double Estimate(double km){
  var near=trips.Where(t=>t.seconds>0&&Math.Abs((double)t.km-km)<=Math.Max(1,km*.25)).ToList();
  return near.Count<2?0:near.Average(t=>t.seconds/60d);
 }
 void Computer(Vehicle v){
  Fish.Trend(card,samples);Field("detailDrive").Visibility=v!=null&&Fish.Detail?Visibility.Visible:Visibility.Collapsed;
  Field("range").Visibility=v!=null?Visibility.Visible:Visibility.Collapsed;
  if(v==null){Set("range","");Set("detailDrive","");return;}
  double rate=PerKm;
  string range=rate>0?"≈ "+Math.Round(v.litres/rate)+" км":"собираю данные";
  string time=v.used>0&&v.seconds>0?"  ·  "+Math.Round(v.litres*v.seconds/(60d*v.used))+" мин":"";
  Set("range","Запас хода   "+range+time);
  string money=Fish.CostLitre>0?"  ·  $"+(totalFuel*Fish.CostLitre).ToString("N0")+(rate>0?"  ·  $"+(rate*Fish.CostLitre).ToString("F1")+"/км":""):"";
  string text="Поездка   "+runKm.ToString("F2")+" км"+money;
  if(v.speed>=0)text+="\nСкорость   "+v.speed+" км/ч";
  if(moving+stopped>0)text+=string.Format("\nДвижение {0:F1} мин   ·   Простой {1:F1} мин\nСредняя ≈ {2:F0}   ·   Пик {3}\nНа холостом ходу ≈ {4} л",moving/60,stopped/60,runKm*3600/(moving+stopped),peak>0?peak.ToString("F0")+" км/ч":"—",idleFuel);
  else if(v.wholeKm)text+="\nОдометр с шагом 1 км · скорость недоступна";
  Set("detailDrive",text);
 }
 static Bitmap GaugeFrame(Bitmap src){
  var b=new Bitmap(src,W,H);var z=Fish.GaugeZone;
  // Preserve the HUD aspect ratio on ultrawide and narrow windows.
  if(z==null&&Math.Abs(src.Width/(double)src.Height-W/(double)H)>.01){
   int side=Math.Min(src.Width,(int)Math.Round(src.Height*1152d/H));
   using(var g=System.Drawing.Graphics.FromImage(b))
    g.DrawImage(src,new RectI(W-1152,H-1152,1152,1152),new RectI(src.Width-side,src.Height-side,side,side),System.Drawing.GraphicsUnit.Pixel);
  }
  if(z!=null)using(var g=System.Drawing.Graphics.FromImage(b))g.DrawImage(src,new RectI(W-600,H-600,600,600),Fish.Zone(src,z),System.Drawing.GraphicsUnit.Pixel);
  return b;
 }
}
partial class Fish {
 static Window dealer,rankingCard;
 public class ItemQuote {
  public string id,name,kind,normalized;
  public double? avg,low,high,prior;
  public long sold,at,buyerAt,askAt;
  public int ask;
  public bool buyerItem;
  public int buyerCents,lotSize;
 }
 static volatile ItemQuote[] quotes=new ItemQuote[0];
 static DateTime nextQuotes,nextOrders,rankSeen,hoverAt;
 static bool fetching;
 static string quoteStatus="Подключение к сайту…";
 static async void FetchQuotes(){
  if(fetching||DateTime.UtcNow<nextQuotes)return;
  if(string.IsNullOrEmpty(key)){quoteStatus="Нужна регистрация на сайте";return;}
  fetching=true;
  try{
   var data=await Task.Run(delegate{
    var rows=new JavaScriptSerializer{MaxJsonLength=16000000}.Deserialize<ItemQuote[]>(Send("/trade-quotes",new {includeWiki=true,includeBuyer=true}));
    if(rows==null||rows.Length==0)throw new Exception();
    foreach(var row in rows)row.normalized=Norm(row.name);
    return rows;
   });
   quotes=data;nextQuotes=DateTime.UtcNow.AddMinutes(5);quoteStatus="Наведите курсор на предмет";
  }catch{quoteStatus="Нет связи с каталогом";quotes=new ItemQuote[0];nextQuotes=DateTime.UtcNow.AddSeconds(30);}
  finally{fetching=false;}
 }
 static string Norm(string s){
  var text=Regex.Replace((s??"").ToLowerInvariant().Replace('ё','е'),@"[^\p{L}\d]","");
  // Windows RU OCR can mix Cyrillic and Latin letters in model suffixes.
  return Regex.Replace(text,@"[мm][кk](?=\d)","mk");
 }
 static ItemQuote[] MatchQuotes(string raw,ItemQuote[] all){
  if(raw.StartsWith("title:",StringComparison.Ordinal)){
   var title=Norm(raw.Substring(6));
   return all.Where(q=>q.kind=="items"&&(q.normalized??Norm(q.name))==title).ToArray();
  }
  var s=Norm(raw);string gender=s.Contains("длямуж")?"0":s.Contains("дляжен")?"1":"";
  if(gender!=""){
   int split=raw.IndexOf('\n');
   if(split>=0)s=Norm(raw.Substring(split+1));
  }
  var matches=all.Where(q=>q.name!=null&&!q.name.StartsWith("#")&&(q.kind!="clothes"&&q.kind!="wiki"||gender==""||q.id.Split('-').ElementAtOrDefault(3)==gender))
   .Select(q=>new{q,n=q.normalized??Norm(q.name)}).Where(x=>x.n.Length>=3&&s.Contains(x.n)).OrderByDescending(x=>x.n.Length).ToArray();
  if(matches.Length==0)return new ItemQuote[0];
  var best=matches.TakeWhile(x=>x.n.Length==matches[0].n.Length).Select(x=>x.q).ToArray();
  var market=best.Where(q=>q.kind!="wiki").ToArray();
  if(market.Any(x=>x.kind=="items"&&x.ask>0&&x.askAt>=(long)(DateTime.UtcNow.AddDays(-1)-new DateTime(1970,1,1)).TotalMilliseconds)&&market.All(x=>x.kind=="items"&&Norm(x.name)==Norm(market[0].name)))return market;
  var buyer=market.Where(q=>q.buyerItem).ToArray();
  if(buyer.Length==1&&market.All(q=>q.kind=="items"&&Norm(q.name)==Norm(buyer[0].name)))return buyer;
  var sold=market.Where(q=>q.sold>0&&q.avg>0).ToArray();
  if(sold.Length>0)return sold;
  return market.Length>0?market:best.Where(q=>q.kind=="wiki").ToArray();
 }
 static string Slot(ItemQuote q){
  var parts=q.id.Split('-');return parts.Length==5?parts[0]+":"+parts[4]:"";
 }
 static string SlotName(string slot){
  switch(slot){
   case "0:1":return "Головные уборы";case "1:1":return "Очки";case "2:1":return "Уши / серьги";
   case "6:1":return "Часы";case "7:1":return "Браслеты";case "1:0":return "Маски";case "3:0":return "Перчатки";
   case "4:0":return "Штаны";case "5:0":return "Рюкзаки";case "6:0":return "Обувь";case "7:0":return "Аксессуары";
   case "8:0":return "Майки";case "10:0":return "Нашивки";case "11:0":return "Верхняя одежда";default:return "Слот "+slot;
  }
 }
 static string SlotPrices(ItemQuote[] items){
  return string.Join("\n",items.GroupBy(Slot).OrderByDescending(g=>g.Sum(x=>x.sold)).Select(g=>{
   var low=g.Min(x=>x.avg.Value);var high=g.Max(x=>x.avg.Value);
   return SlotName(g.Key)+"   $"+low.ToString("N0")+(low==high?"":" – $"+high.ToString("N0"))+"   ·   "+g.Sum(x=>x.sold);
  }));
 }
 static readonly Regex Colours=new Regex(@"^(?<colour>(?:(?:светло|темно|ярко|бледно|нежно|черно|бело|красно|серо|сине|зелено|желто|розово|коричнево|золотисто|фиолетово|оранжево|голубо)-)*(?:черн|бел|сер|красн|син|голуб|зелен|желт|золот|золотист|оранжев|бордов|розов|фиолетов|коричнев|бежев|бирюзов|серебрист|серебрян|сиренев|салатов|кремов|песочн|оливков|малинов|лилов|мятн|пурпурн)(?:ый|ий|ой|ая|яя|ое|ее|ые|ие)) +(?<model>.+)$",RegexOptions.Compiled);
 static Match Colour(string name){return Colours.Match(name.ToLowerInvariant().Replace('ё','е').Replace('‑','-'));}
 static string Alternatives(ItemQuote q,ItemQuote[] all){
  if(q==null||q.kind!="clothes"&&q.kind!="wiki"||q.sold>0&&q.avg>0)return "";
  var source=Colour(q.name);if(!source.Success)return "";
  var sex=q.id.Split('-')[3];
  var groups=all.Where(x=>x.kind=="clothes"&&x.sold>0&&x.avg>0&&x.id.Split('-')[3]==sex)
   .Select(x=>new{quote=x,match=Colour(x.name)}).Where(x=>x.match.Success&&x.match.Groups["model"].Value==source.Groups["model"].Value)
   .GroupBy(x=>x.match.Groups["colour"].Value).Where(g=>g.Key!=source.Groups["colour"].Value)
   .OrderByDescending(g=>g.Sum(x=>x.quote.sold)).ThenBy(g=>g.Key).ToList();
  if(groups.Count==0)return "";
  var lines=new List<string>{"Другие цвета · средняя цена / продажи"};
  foreach(var g in groups.Take(layout.density==0?2:layout.density==1?4:8)){
   var low=g.Min(x=>x.quote.avg.Value);var high=g.Max(x=>x.quote.avg.Value);
   lines.Add(char.ToUpper(g.Key[0])+g.Key.Substring(1)+"   $"+low.ToString("N0")+(low==high?"":" – $"+high.ToString("N0"))+"   ·   "+g.Sum(x=>x.quote.sold));
  }
  if(lines.Count-1<groups.Count)lines.Add("Ещё цветов   "+(groups.Count-lines.Count+1));
  return string.Join("\n",lines);
 }
 static RectI Tooltip(Bitmap b,int x,int y,int width){
  int pad=Math.Max(4,width/32);
  Func<int,int,bool> dark=(i,j)=>{
   if(i<0||j<0||i>=b.Width||j>=b.Height)return false;
   var c=b.GetPixel(i,j);return Math.Abs(c.R-18)<=2&&Math.Abs(c.G-18)<=2&&Math.Abs(c.B-20)<=3;
  };
  for(int j=Math.Max(0,y-width);j<Math.Min(b.Height,y+width/3);j+=Math.Max(2,pad/2))
   foreach(int mid in new[]{x+width/2,x-width/2,x}){
    if(!dark(mid,j)||!dark(mid-width/3,j)||!dark(mid+width/3,j))continue;
    int l=mid,r=mid;
    while(l>0&&dark(l-1,j))l--;
    while(r<b.Width&&dark(r,j))r++;
    if(r-l<width*.84||r-l>width*1.17)continue;
    int top=j;
    while(top>0&&dark(l+pad,top-1)&&dark(r-pad,top-1))top--;
    int end=j;
    while(end<b.Height&&dark(l+pad/2,end)&&dark(r-pad/2,end))end++;
    if(end-top<width*.19)continue;
    return new RectI(l,top,r-l,end-top);
   }
  return RectI.Empty;
 }
 static string ReadTip(Bitmap b,RectI r){
  int scale=Math.Max(1,(int)Math.Round(700d/r.Width));
  var top=r;top.Height=Math.Min(r.Height,(int)(r.Width*.34));
  string raw=Read(b,top,scale,true);
  if(top.Height<r.Height){int h=Math.Min(r.Height,r.Width/7);raw+=" "+Read(b,new RectI(r.X,r.Bottom-h,r.Width,h),scale,true);}
  var normalized=Norm(raw);
  if(normalized.Contains("длямуж")||normalized.Contains("дляжен")){
   // Clothing tooltips have a generic heading above the actual item name.
   int skip=(int)(r.Width*.135);
   var desc=new RectI(r.X,r.Y+skip,r.Width,Math.Min(r.Height-skip-(int)(r.Width*.115),(int)(r.Width*.31)));
   if(desc.Height>12){
    string name=Read(b,desc,scale,true);
    if(Norm(name).Length>=3)return (normalized.Contains("длямуж")?"Для мужчин":"Для женщин")+"\n"+name;
   }
  }
  // Match inventory items by the heading, never by a shorter name inside a description.
  var titleArea=new RectI(r.X,r.Y,r.Width,Math.Min(r.Height,r.Width*14/100));
  var title=Read(b,titleArea,scale,true);
  var key=Norm(title);
  if(key.Length>=3&&quotes.Any(q=>q.kind=="items"&&(q.normalized??Norm(q.name)).StartsWith(key+"mk",StringComparison.Ordinal))){
   var second=Read(b,titleArea,scale+1,true);
   if(Norm(second)!=key)return "title:"+second;
  }
  if(key.Length>=3&&quotes.Any(q=>q.kind=="items"&&(key.StartsWith(q.normalized??Norm(q.name),StringComparison.Ordinal)|| (q.normalized??Norm(q.name)).StartsWith(key,StringComparison.Ordinal))))
   return "title:"+title;
  return raw;
 }
 class Offer{
  public string title;
  public bool approximate;
  public double pickup,route,pay,net,minutes;
  public double Total{get{return pickup+route;}}
 }
 static int lastHash;static List<Offer> lastOffers;
 static List<Offer> ReadOrders(Bitmap frame){
  var list=new List<Offer>();
  double k=frame.Height/2160d;
  var r=layout.offers==null?new RectI((int)(frame.Width/2-1187*k),(int)(487*k),(int)(1146*k),(int)(1456*k)):Zone(frame,layout.offers);
  if(r.Left<0||r.Width<180)return list;
  using(var b=new Bitmap(1146,1456)){
   using(var g=System.Drawing.Graphics.FromImage(b))g.DrawImage(frame,new RectI(0,0,b.Width,b.Height),r,System.Drawing.GraphicsUnit.Pixel);
   int hits=0;
   for(int y=0;y<1440;y+=12){var c=b.GetPixel(210,y);if(Math.Abs(c.G-26)<6&&Math.Abs(c.R-26)<6)hits++;}
   if(hits<48)return list;
   int signature=17;
   for(int y=0;y<1440;y+=5)for(int x=300;x<1110;x+=7)signature=unchecked(31*signature+b.GetPixel(x,y).R);
   if(lastOffers!=null&&signature==lastHash)return lastOffers;
   for(int y=15;y<1390;y++){
    var c=b.GetPixel(1100,y);if(Math.Abs(c.G-37)>4||Math.Abs(c.R-37)>4||b.GetPixel(910,y).R>33)continue;
    int start=y;
    while(y<1456&&Math.Abs(b.GetPixel(1100,y).R-37)<6)y++;
    if(y-start<95||y-start>120||start<70)continue;
    string name=Read(b,new RectI(289,start-48,560,55),1,true);
    name=Regex.Replace(name,@"\s+\d\S*$","");name=Regex.Replace(name,@"\s+\S*[А-ЯA-Z]{2,}\S*$","");
    string distances=Read(b,new RectI(465,start+24,186,93),2,true);
    string cash;
    using(var price=b.Clone(new RectI(939,start+6,178,50),b.PixelFormat)){
     for(int py=0;py<50;py++)for(int px=0;px<178;px++){
      var v=price.GetPixel(px,py).R;
      int val=Math.Max(0,Math.Min(255,(v-47)*3));
      price.SetPixel(px,py,System.Drawing.Color.FromArgb(val,val,val));
     }
     cash=Read(price,new RectI(0,0,178,50),2,true);
    }
    string raw=Read(b,new RectI(939,start+6,178,50),2,true);
    string unit=Read(b,new RectI(939,start+54,178,48),2,true);
    string big="";
    if(raw.Length<4){
     using(var repeated=new Bitmap(534,50)){
      using(var g=System.Drawing.Graphics.FromImage(repeated))for(int i=0;i<3;i++)g.DrawImage(b,new RectI(i*178,0,178,50),new RectI(939,start+6,178,50),System.Drawing.GraphicsUnit.Pixel);
      big=Read(repeated,new RectI(0,0,534,50),2,true).Split((char)36).FirstOrDefault(t=>t.Trim().Length>=4)??"";
     }
    }
    string nums=Regex.Replace(raw,@"\D","");
    var km=Regex.Matches(Regex.Replace(distances,@"\s",""),@"\d+(?:[.,]\d+)?");
    if(testAssist)File.AppendAllText("assist.log",start+" "+name+" | "+distances+" | "+cash+" raw "+raw+" big "+big+" unit "+unit+"\n");
    double pay;
    if(km.Count!=2)continue;
    var unitText=Regex.Replace(Regex.Replace(unit,@"[1lI]\s*[кk][мm]$","",RegexOptions.IgnoreCase),@"\D","");
    double per;
    if(!double.TryParse(unitText,out per)||per<=0)continue;
    double expected=per*Num(km[1].Value);
    pay=0;
    foreach(var s in new[]{nums,Regex.Replace(cash,@"\D",""),Regex.Replace(big,@"\D","")}){
     double amount;
     if(!double.TryParse(s,out amount))continue;
     if(Math.Abs(amount-expected)<Math.Max(12,expected*.005)){pay=amount;break;}
    }
    bool estimated=pay==0;
    if(estimated&&nums.Length>0)continue;
    if(estimated)pay=Math.Round(expected);
    if(pay<100||pay>500000)continue;
    var offer=new Offer{approximate=estimated,title=Regex.Split(name,@"\s+(БИЗНЕС|ОПАСНЫЙ|СТАНДАРТНЫЙ)")[0],pay=pay,pickup=Num(km[0].Value),route=Num(km[1].Value)};
    if(offer.route>0&&offer.Total<150)list.Add(offer);
   }
   lastHash=signature;lastOffers=list;
  }
  return list;
 }
 static double Num(string s){return double.Parse(s.Replace(',','.'),System.Globalization.CultureInfo.InvariantCulture);}
 static bool testAssist;
 static int TipTest(string path){
  using(var src=new Bitmap(path)){
   quotes=new[]{
    new ItemQuote{id="281",kind="items",name="Дефибриллятор"},
    new ItemQuote{id="573",kind="items",name="Списанный дефибриллятор"},
    new ItemQuote{id="627",kind="items",name="Дефибриллятор Mk2"}
   };
   File.WriteAllText("tip.log","");
   foreach(int w in new[]{src.Width,src.Width/2})using(var b=new Bitmap(src,w,src.Height*w/src.Width)){
    var rect=new RectI(0,0,b.Width,b.Height);
    string raw=ReadTip(b,rect);
    var hits=MatchQuotes(raw,quotes);
    File.AppendAllText("tip.log",raw+" => "+string.Join(",",hits.Select(x=>x.id))+"\n");
    if(hits.Length!=1||hits[0].id!="627")return 71;
    foreach(int scale in new[]{1,2,3,4})File.AppendAllText("tip.log",scale+" "+Read(b,new RectI(0,0,b.Width,b.Width*14/100),scale,true)+"\n");
   }
  }
  return 0;
 }
 static int AssistTest(string[] args){
  testAssist=true;
  try{
   File.WriteAllText("assist.log","");
   using(var b=new Bitmap(args[1]))foreach(int h in new[]{2160,1080})using(var img=new Bitmap(b,h*16/9,h)){
    var list=ReadOrders(img);if(!list.Select(t=>t.pay).SequenceEqual(new double[]{8108,9730,10271,7105,5540,10945})||list.OrderByDescending(t=>t.pay/t.Total).First().pay!=10945)throw new Exception("order read");File.AppendAllText("assist.log",h+" count "+list.Count+" "+string.Join(",",list.Select(t=>t.pay))+"\n");
   }
   using(var b=new Bitmap(args[2])){
    var r=Tooltip(b,64,60,624);
    var raw=ReadTip(b,r);File.AppendAllText("assist.log",r+" "+raw);
    if(Norm(raw).Contains("двойнаякобура")){
     string name="Черно-золотая двойная кобура с переливающимися элементами";
     var rows=new[]{
      new ItemQuote{kind="wiki",name=name,id="7-2158-0-0-0"},
      new ItemQuote{kind="clothes",name=name.Replace("Черно-золотая","Желтая"),id="8-2164-4-0-0",sold=1,avg=400},
      new ItemQuote{kind="clothes",name=name.Replace("Черно-золотая","Желтая"),id="8-2164-5-0-0",sold=2,avg=500},
      new ItemQuote{kind="clothes",name=name.Replace("Черно-золотая","Белая"),id="7-2159-0-0-0",sold=1,avg=600},
      new ItemQuote{kind="clothes",name=name.Replace("Черно-золотая","Синяя"),id="8-2141-0-1-0",sold=1,avg=700}
     };
     var hit=MatchQuotes(raw,rows).Single();
     var variants=Alternatives(hit,rows);File.AppendAllText("assist.log","\n"+variants);
     if(hit!=rows[0]||!variants.Contains("400 – $500")||!variants.Contains("600")||variants.Contains("700"))throw new Exception("category");
     return 0;
    }
    var matches=MatchQuotes(raw,new[]{"0","1"}.Select(g=>new ItemQuote{id="3-2134-1-"+g+"-0",kind="clothes",name="Черные закрытые перчатки с белыми вставками"}).ToArray());
    if(matches.Length!=1||matches[0].id!="3-2134-1-0-0")throw new Exception("gloves");
   }
   return 0;
  }catch(Exception e){File.AppendAllText("assist.log",e.ToString());return 2;}
 }
 static System.Drawing.Point cursorAt;
 static void ShowDealer(bool show){
  if(rankingCard!=null&&(hidden||phoneOpen||mode==3))rankingCard.Hide();
  if(!show){if(dealer!=null)dealer.Hide();return;}
  if(dealer==null){
   dealer=Card(@"<DockPanel><TextBlock DockPanel.Dock='Right' Name='dealerVersion' FontSize='11' Foreground='{DynamicResource HudVersion}'/><TextBlock FontWeight='Bold' Foreground='{DynamicResource HudAccent}'>◇   ПЕРЕКУП</TextBlock></DockPanel>
<TextBlock Name='product' TextWrapping='Wrap' Margin='0,9,0,0' FontWeight='SemiBold'/>
<TextBlock Name='average' FontSize='22' TextWrapping='Wrap' FontWeight='SemiBold' Foreground='{DynamicResource HudAmount}'/>
<TextBlock Name='tradeInfo' Foreground='{DynamicResource HudAccent}' FontSize='12' Margin='0,4' TextWrapping='Wrap'/><TextBlock Name='spread' TextWrapping='Wrap' FontSize='12' Foreground='{DynamicResource HudSecondary}'/>
<TextBlock Name='variants' TextWrapping='Wrap' LineHeight='20' FontSize='13' Foreground='{DynamicResource HudAccent}'/><TextBlock Name='stock' TextWrapping='Wrap' FontSize='12' Margin='0,8,0,0'/>");
   FieldOf(dealer,"dealerVersion").Text=VersionLabel;
  }
  if(!testAssist){FetchQuotes();DisplayQuote(null);dealer.Show();}
 }
 static string BuyerComparison(ItemQuote q){
  if(q.buyerCents<=0)return "Скупщик · цена пока неизвестна";
  decimal buyer=q.buyerCents/100m;
  string line="Скупщик   "+Catch.Money(buyer);
  if(q.sold<=0||!(q.avg>0))return line;
  decimal delta=decimal.Round((decimal)q.avg.Value,2,MidpointRounding.AwayFromZero)-buyer;
  return line+"\n"+(delta==0?"Цены равны":(delta>0?"Маркет":"Скупщик")+" выгоднее на "+Catch.Money(Math.Abs(delta)));
 }
 static void DisplayQuote(ItemQuote[] matches,string raw=""){
  if(matches!=null&&matches.Length>1&&matches.All(x=>x.kind=="items"&&Norm(x.name)==Norm(matches[0].name))){
   var fresh=matches.Where(x=>x.ask>0&&x.askAt>=(long)(DateTime.UtcNow.AddDays(-1)-new DateTime(1970,1,1)).TotalMilliseconds).ToArray();
   if(fresh.Length==1)matches=fresh;
  }
  bool grouped=matches!=null&&matches.Length>1&&matches.All(x=>x.kind=="clothes"&&x.avg>0&&x.sold>0&&Norm(x.name)==Norm(matches[0].name)&&x.id.Split('-')[3]==matches[0].id.Split('-')[3]);
  var q=matches!=null&&(matches.Length==1||grouped)?matches[0]:null;
  FieldOf(dealer,"product").Text=q!=null?q.name:matches==null?quoteStatus:matches.Length>1?"Несколько вариантов · уточните предмет":"Предмет не найден";
  bool ok=q!=null&&q.sold>0&&q.avg>0;
  FieldOf(dealer,"average").Text=ok?"$"+q.avg.Value.ToString("N0")+"  в среднем":q==null?"":q.kind=="wiki"?"Нет цены на RU9":"Нет продаж";
  FieldOf(dealer,"tradeInfo").Text=q==null?"Поиск по названию и полу персонажа":q.kind=="wiki"?"В каталоге продаж нет этой расцветки":"ID "+q.id;
  string note="";
  if(q!=null&&q.kind=="wiki")note="Majestic Wiki · точная расцветка";
  else if(q!=null){
   if(ok)note=string.Format("{0:N0} – {1:N0} $   ·   Продано {2}\n",q.low,q.high,q.sold);
   if(ok&&q.prior>0)note+="За неделю   "+(100*(q.avg.Value/q.prior.Value-1)).ToString("+0.0;-0.0;0")+"%   ·   ";
   note+="RU9   "+new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(q.at).ToLocalTime().ToString("dd.MM HH:mm");
  }
  FieldOf(dealer,"spread").Text=note;
  var variants=FieldOf(dealer,"variants");
  if(grouped){
   FieldOf(dealer,"average").Text="Цены по слотам";
   FieldOf(dealer,"tradeInfo").Text="RU9 · "+matches.Length+" вариантов";
   FieldOf(dealer,"spread").Text="Средняя цена / продажи";
  }else if(ok&&q.kind=="clothes")FieldOf(dealer,"spread").Text=SlotName(Slot(q))+"  ·  "+note;
  variants.Text=grouped?SlotPrices(matches):Alternatives(q,quotes);
  if(ok&&q.kind=="items"&&q.lotSize>1){
   bool weight=q.lotSize==1000;
   FieldOf(dealer,"average").Text="$"+q.avg.Value.ToString("N2")+(weight?" / кг":" / "+q.lotSize+" шт.");
   variants.Text="≈ $"+(q.avg.Value/q.lotSize).ToString("N3")+(weight?" / г":" / патрон");
  }
  if(q!=null&&q.buyerItem){
   FieldOf(dealer,"average").Text=ok?"Маркет   "+Catch.Money(decimal.Round((decimal)q.avg.Value,2,MidpointRounding.AwayFromZero)):"Маркет · нет продаж";
   variants.Text=BuyerComparison(q);
   var stamp=q.buyerAt>0?new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(q.buyerAt).ToLocalTime().ToString("dd.MM HH:mm"):"";
   FieldOf(dealer,"spread").Text="За 1 шт. · средняя RU9 до комиссии"+(stamp==""?"":"\nСкупщик · "+stamp+" · бонус может отличаться");
  }
  if(q!=null&&q.kind=="items"&&q.ask>0){
   var when=new DateTime(1970,1,1,0,0,0,DateTimeKind.Utc).AddMilliseconds(q.askAt).ToLocalTime();
   var scan="Скан · от $"+q.ask.ToString("N0")+" · "+when.ToString("dd.MM HH:mm");
   if(q.lotSize>1)scan+="\n≈ $"+((decimal)q.ask/q.lotSize).ToString("N3")+(q.lotSize==1000?" / г":" / патрон");
   if(when>=DateTime.Now.AddHours(-24)){
    FieldOf(dealer,"average").Text="От $"+q.ask.ToString("N0")+(q.lotSize==1000?" / кг":q.lotSize>1?" / "+q.lotSize+" шт.":"");
    FieldOf(dealer,"spread").Text="Скан "+when.ToString("dd.MM HH:mm")+(ok?" · средняя API $"+q.avg.Value.ToString("N2"):"");
    variants.Text=q.lotSize>1?scan.Substring(scan.IndexOf('\n')+1):"";
    if(q.buyerItem){
     var offer=new ItemQuote{buyerCents=q.buyerCents,avg=q.ask,sold=1};
     variants.Text=BuyerComparison(offer).Replace("выгоднее на","выше на");
     FieldOf(dealer,"spread").Text+="\nСравнение до комиссии · цена предложения";
    }
   }else variants.Text="Архив · "+scan+(variants.Text==""?"":"\n"+variants.Text);
  }
  if(ok&&q.kind=="items"&&(q.ask<=0||q.askAt<(long)(DateTime.UtcNow.AddDays(-1)-new DateTime(1970,1,1)).TotalMilliseconds))
   FieldOf(dealer,"average").Text="API · "+FieldOf(dealer,"average").Text;
  variants.Visibility=variants.Text==""?Visibility.Collapsed:Visibility.Visible;
  FieldOf(dealer,"average").FontSize=variants.Text==""?22:16;
  FieldOf(dealer,"stock").Text=driver.Footer;
  if(matches==null)Place(dealer);
 }
 static void HelperTick(){
  if(rankingCard!=null&&(!Game()||panel!=null||(DateTime.UtcNow-rankSeen).TotalSeconds>4))rankingCard.Hide();
  if(mode==3&&dealer!=null&&dealer.IsVisible){
   FetchQuotes();FieldOf(dealer,"stock").Text=driver.Footer;
   if(!Game()||(DateTime.UtcNow-hoverAt).TotalSeconds>2||Moved(cursorAt))DisplayQuote(null);
  }
 }
 static bool Moved(System.Drawing.Point pos){
  var now=CursorPos.Position;return Math.Abs(now.X-pos.X)+Math.Abs(now.Y-pos.Y)>18;
 }
 static Action InspectAssist(Bitmap b,IntPtr window){
  if(hidden||GetForegroundWindow()!=window)return null;
  if(mode==3){
   var p=CursorPos.Position;var a=GameArea(window);
   if(!a.Contains(p)||quotes.Length==0)return null;
   int x=(p.X-a.X)*b.Width/a.Width,y=(p.Y-a.Y)*b.Height/a.Height;
   var z=layout.hover;
   var r=Tooltip(b,x,y,z==null?(int)(b.Height*.289):(int)(b.Width*z[2]));
   if(r.IsEmpty&&z!=null){r=Zone(b,z);r.X=x-r.Width/2;r.Y=y-r.Height/2;r.Intersect(new RectI(0,0,b.Width,b.Height));}
   if(r.Width<60||r.Height<25)return null;
   string raw=ReadTip(b,r);var matches=MatchQuotes(raw,quotes);
   return delegate{
    if(mode!=3||hidden||phoneOpen||Moved(p)||!Game()||dealer==null||panel!=null)return;
    hoverAt=DateTime.UtcNow;cursorAt=p;lastHelp="Карточка · "+Age(hoverAt);
    DisplayQuote(matches,raw);dealer.UpdateLayout();
    var dpi=PresentationSource.FromVisual(dealer);if(dpi==null)return;
    var m=dpi.CompositionTarget.TransformFromDevice;
    double left=(a.Left+r.Left*a.Width/b.Width)*m.M11,right=(a.Left+r.Right*a.Width/b.Width)*m.M11;
    dealer.Left=right+dealer.Width+12<a.Right*m.M11?right+10:Math.Max(a.Left*m.M11,left-dealer.Width-10);
    dealer.Top=Math.Max(a.Top*m.M22,Math.Min(a.Bottom*m.M22-dealer.ActualHeight,(a.Top+r.Top*a.Height/b.Height)*m.M22));
   };
  }
  if(DateTime.UtcNow<nextOrders)return null;
  nextOrders=DateTime.UtcNow.AddMilliseconds(1200);
  if(IsMap(b))return delegate{SetMap(true);};
  var list=layout.extras?ReadOrders(b):new List<Offer>();
  return delegate{SetMap(false);if(list.Count>0&&!hidden&&mode!=3&&Game()&&panel==null)Rank(list);else if(rankingCard!=null)rankingCard.Hide();};
 }
 static bool mapOpen;
 static void SetMap(bool open){
  if(mapOpen==open)return;
  mapOpen=open;ApplyVisibility();
 }
 static bool IsMap(Bitmap b){
  int w=b.Width,h=b.Height;
  var r=new RectI(w/6,h/10,w*2/3,h/8);
  int dark=0;
  for(int x=r.Left;x<r.Right;x+=20)for(int y=r.Top;y<r.Bottom;y+=12)if(b.GetPixel(x,y).R<65)dark++;
  if(dark<r.Width*r.Height/360)return false;
  var line=Norm(Read(b,r,1,true));
  return (line.Contains("карта")||line.Contains("map"))&&(line.Contains("настройки")||line.Contains("settings")||line.Contains("игра")||line.Contains("информация"));
 }
 static void CheckLayout(){
  try{
   Action save;var w=Settings(out save);
   var choice=Get<ComboBox>(w,"density");
   choice.SelectedIndex=0;
   if(layout.density!=0||Get<Grid>(hud,"keys").Visibility!=Visibility.Collapsed)throw new Exception("compact preview");
   choice.SelectedIndex=2;
   if(layout.density!=2||FieldOf(hud,"detailFish").Visibility!=Visibility.Visible)throw new Exception("expanded preview");
   save();w.Close();
   layout=new Layout();LoadLayout();w=Settings();
   if(Get<ComboBox>(w,"density").SelectedIndex!=2)throw new Exception("layout reload");
   Get<ComboBox>(w,"density").SelectedIndex=0;w.Close();
   if(layout.density!=2)throw new Exception("layout cancel");
   var prices=new[]{"7","10"}.Select(slot=>new ItemQuote{kind="clothes",name="Черная кобура",id=slot+"-100-0-0-0",sold=1,avg=300}).ToArray();
   var devices=new[]{"Дефибриллятор","Списанный дефибриллятор","Дефибриллятор Mk2"}.Select(n=>new ItemQuote{name=n,kind="items"}).ToArray();
   foreach(var device in devices)if(MatchQuotes("title:"+device.name,devices).Single()!=device)throw new Exception("item variant");
   foreach(string suffix in new[]{"МК2","Mк 2","Мk.2","Mk-2"})
    if(MatchQuotes("title:Дефибриллятор "+suffix,devices).Single()!=devices[2])throw new Exception("mixed alphabet");
   if(MatchQuotes("title:Дефибриллятор Mk3",devices).Any())throw new Exception("unknown model");
   var hats=new[]{
    new ItemQuote{kind="wiki",name="Черная спортивная шапка",id="0-500-1-1-1"},
    new ItemQuote{kind="clothes",name="Белая спортивная шапка",id="2-28-0-1-1",avg=250,sold=1},
    new ItemQuote{kind="clothes",name="Белая спортивная шапка",id="0-88-0-0-1",avg=900,sold=1},
    new ItemQuote{kind="clothes",name="Белая зимняя шапка",id="0-89-0-1-1",avg=800,sold=1}
   };
   var similar=Alternatives(MatchQuotes("Для женщин\nЧерная спортивная шапка",hats).Single(),hats);
   if(!similar.Contains("250")||similar.Contains("900")||similar.Contains("800"))throw new Exception("cross-slot colors");
   var hits=MatchQuotes("Майки Черная кобура Для мужчин",prices);
   if(hits.Length!=2||!SlotPrices(hits).Contains("Нашивки"))throw new Exception("cross-slot lookup");
  }finally{File.Delete(LayoutFile);ApplyLayout(new Layout());}
 }
 static void CheckCards(bool render){
  testAssist=true;
  try{
   ShowDealer(true);
   DisplayQuote(new[]{new ItemQuote{kind="items",name="9x19mm",avg=340,sold=1,lotSize=50}});
   if(!FieldOf(dealer,"variants").Text.Contains(6.8.ToString("N3")))throw new Exception("Ammo price");
   var scanned=new ItemQuote{kind="items",name="Лещ",ask=1000,askAt=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds,avg=340,sold=1,lotSize=1000};
   DisplayQuote(new[]{scanned});
   if(!FieldOf(dealer,"average").Text.StartsWith("От"))throw new Exception("Scan priority");
   scanned.askAt=0;DisplayQuote(new[]{scanned});
   if(!FieldOf(dealer,"average").Text.StartsWith("API"))throw new Exception("API fallback");
   var ore=new ItemQuote{kind="items",name="Железная руда",buyerItem=true,buyerCents=5176,avg=60,sold=1};
   DisplayQuote(new[]{ore});
   if(!FieldOf(dealer,"variants").Text.Contains("Маркет выгоднее на "+Catch.Money(8.24m)))throw new Exception("Buyer market");
   ore.avg=50;
   if(!BuyerComparison(ore).Contains("Скупщик выгоднее на "+Catch.Money(1.76m)))throw new Exception("Buyer shop");
   ore.avg=51.76;
   if(!BuyerComparison(ore).Contains("равны"))throw new Exception("Buyer equal");
   ore.sold=0;
   if(BuyerComparison(ore).Contains("выгоднее"))throw new Exception("Buyer no market");
   DisplayQuote(new[]{new ItemQuote{name="Черные закрытые перчатки с белыми вставками",avg=3500000,prior=3400000,low=2000000,high=5000000,sold=15,at=(long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalMilliseconds}});
   for(int i=0;i<3;i++){
    PreviewTheme(i);layout.density=i;layout.scale=i==2?140:100;
    Rank(new List<Offer>{new Offer{title="Автозапчасти",pay=10945,pickup=1.9,route=3.95},new Offer{title="Эко-дизель",pay=9730,pickup=1.6,route=5.4}});
    foreach(var item in new[]{dealer,rankingCard,driver.ExistingCard,hud}){
     Decorate(item);if(item==driver.ExistingCard)driver.PrepareCard();
     var content=(Border)item.Content;content.Measure(new Size(item.Width,double.PositiveInfinity));
     if(content.DesiredSize.Height>1000)throw new Exception("Card height");
     if(render)Overlay.RenderJournal(item,"assist"+i+"-"+(item==dealer?"dealer":item==rankingCard?"rank":item==hud?"fish":"drive"));
    }
   }
  }finally{testAssist=false;layout=new Layout();PreviewTheme(0);Decorate(hud);Decorate(driver.ExistingCard);dealer.Close();rankingCard.Close();dealer=rankingCard=null;}
 }
 static void Rank(List<Offer> list){
  if(rankingCard==null)rankingCard=Card(@"<TextBlock FontWeight='Bold' Foreground='{DynamicResource HudAccent}'>↗   ВЫГОДНЫЕ РЕЙСЫ</TextBlock>
<TextBlock Name='basis' Margin='0,5,0,10' FontSize='12' Foreground='{DynamicResource HudSecondary}' TextWrapping='Wrap'/>
<StackPanel Name='offers'/>");
  rankSeen=DateTime.UtcNow;lastHelp="Заказов   "+list.Count+" · "+Age(rankSeen);
  double cost=CostLitre*driver.PerKm;
  foreach(var t in list){
   t.net=t.pay-t.Total*cost;t.minutes=driver.Estimate(t.route);
  }
  FieldOf(rankingCard,"basis").Text="С учётом подачи"+(cost>0?" и топлива":" · без топлива")+"   ·   "+list.Count;
  var box=Get<StackPanel>(rankingCard,"offers");box.Children.Clear();
  foreach(var t in list.OrderByDescending(x=>x.net/x.Total).Take(layout.density==0?1:3)){
   var row=new DockPanel();
   var value=new TextBlock{Text=string.Format("  ${0:N0}/км",t.net/t.Total),FontWeight=FontWeights.Bold,Foreground=ThemeBrush(box.Children.Count==0?"Amount":"Text")};
   DockPanel.SetDock(value,Dock.Right);row.Children.Add(value);
   row.Children.Add(new TextBlock{Text=t.title,TextTrimming=TextTrimming.CharacterEllipsis});box.Children.Add(row);
   box.Children.Add(new TextBlock{Text=(t.approximate?"≈ ":"")+string.Format("{0:0.##} км   ·   ${1:N0}",t.Total,t.net)+(t.minutes>0?"   ·   ≈ "+Math.Round(t.minutes)+" мин":""),FontSize=12,Foreground=ThemeBrush("Secondary"),Margin=new Thickness(0,3,0,9)});
  }
  if(testAssist)return;rankingCard.Show();rankingCard.UpdateLayout();
  var area=SystemParameters.WorkArea;
  rankingCard.Left=Math.Max(area.Left,area.Left+area.Width*.665-rankingCard.Width/2);
  rankingCard.Top=Math.Max(area.Top,area.Top+area.Height*.52-rankingCard.ActualHeight/2);
 }
}

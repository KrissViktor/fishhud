using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

partial class Fish {
 internal static void ShowJournal(Window w){if(panel!=null){panel.Activate();return;}Open(w);}
 internal static void JournalControls(Window w){
  var resources=(ResourceDictionary)System.Windows.Markup.XamlReader.Parse(@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'>
<Style TargetType='Button'>
 <Setter Property='Background' Value='{DynamicResource HudButtonFill}'/><Setter Property='Foreground' Value='{DynamicResource HudButtonText}'/>
 <Setter Property='Padding' Value='13,8'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Cursor' Value='Hand'/>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
 <Border Name='edge' BorderThickness='1' BorderBrush='Transparent' CornerRadius='8' Background='{TemplateBinding Background}' Padding='{TemplateBinding Padding}'>
 <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}'/></Border>
 <ControlTemplate.Triggers>
 <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='{DynamicResource HudAccent}'/></Trigger>
 <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='edge' Property='BorderBrush' Value='White'/></Trigger>
 <Trigger Property='IsPressed' Value='True'><Setter TargetName='edge' Property='Opacity' Value='0.75'/></Trigger>
 <Trigger Property='IsEnabled' Value='False'><Setter TargetName='edge' Property='Opacity' Value='0.58'/></Trigger>
 </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
</Style>
<Style TargetType='TextBox'>
 <Setter Property='Foreground' Value='White'/><Setter Property='CaretBrush' Value='White'/><Setter Property='Background' Value='{DynamicResource HudCanvas}'/>
 <Setter Property='BorderBrush' Value='{DynamicResource HudEdge}'/><Setter Property='Padding' Value='9,7'/>
 <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TextBox'>
 <Border CornerRadius='7' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='1'><ScrollViewer Name='PART_ContentHost'/></Border>
 </ControlTemplate></Setter.Value></Setter>
 <Style.Triggers><Trigger Property='IsKeyboardFocused' Value='True'><Setter Property='BorderBrush' Value='{DynamicResource HudAccent}'/></Trigger></Style.Triggers>
</Style></ResourceDictionary>");
  foreach(var key in resources.Keys)w.Resources[key]=resources[key];
 }
 internal static Window Journal(string title,string section,string body){
  var w=Layer(@"<Grid Name='bar' Margin='0,0,0,15'>
<StackPanel><TextBlock Foreground='{DynamicResource HudAccent}' FontSize='12' FontWeight='Bold'>"+section+@"</TextBlock>
<TextBlock FontSize='24' FontWeight='SemiBold'>"+title+@"</TextBlock></StackPanel>
<Button Name='exit' HorizontalAlignment='Right' VerticalAlignment='Center' Background='{DynamicResource HudAction}' Foreground='White'>Закрыть   Esc</Button></Grid>
<UniformGrid Columns='4' Name='totals' Margin='-4,0,-4,14'/>"+body,1080,false);
  JournalControls(w);w.Title=title;
  w.Width=Math.Min(1080,SystemParameters.WorkArea.Width-24);
  w.SizeChanged+=delegate{
   if(w.IsLoaded&&w.Top+w.ActualHeight>SystemParameters.WorkArea.Bottom)
    w.Top=Math.Max(SystemParameters.WorkArea.Top,SystemParameters.WorkArea.Bottom-w.ActualHeight-8);
  };
  Get<Grid>(w,"bar").MouseLeftButtonDown+=delegate{if(Mouse.LeftButton==MouseButtonState.Pressed)w.DragMove();};
  Get<Button>(w,"exit").Click+=delegate{w.Close();};
  return w;
 }
 internal static void Metrics(Window w,params string[] pairs){
  var strip=Get<UniformGrid>(w,"totals");
  strip.Children.Clear();
  for(int i=0;i<pairs.Length;i+=2){
   var stack=new StackPanel();
   stack.Children.Add(new TextBlock{Text=pairs[i],FontSize=12,Foreground=ThemeBrush("Hint")});
   stack.Children.Add(new TextBlock{Text=pairs[i+1],FontSize=19,FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,3,0,0),Foreground=ThemeBrush(i==0?"Amount":"Text"),TextTrimming=TextTrimming.CharacterEllipsis,ToolTip=pairs[i+1]});
   strip.Children.Add(new Border{Background=ThemeBrush("Row"),CornerRadius=new CornerRadius(10),Margin=new Thickness(4,0,4,0),Padding=new Thickness(14,9,14,10),Child=stack});
  }
 }
 internal static void StyleJournal(DataGrid table,params int[] numeric){
  table.Background=ThemeBrush("Canvas");table.RowBackground=ThemeBrush("Row");
  table.AlternatingRowBackground=ThemeBrush("Stripe");table.Foreground=ThemeBrush("Text");
  table.GridLinesVisibility=DataGridGridLinesVisibility.None;
  table.RowHeight=40;table.ColumnHeaderHeight=36;table.BorderThickness=new Thickness(0);
  table.HeadersVisibility=DataGridHeadersVisibility.Column;table.CanUserResizeRows=false;
  table.CanUserReorderColumns=false;table.IsReadOnly=true;table.FontSize=13;
  var cell=new Style(typeof(DataGridCell));
  cell.Setters.Add(new Setter(Control.BorderThicknessProperty,new Thickness(0)));
  var selected=new Trigger{Property=DataGridCell.IsSelectedProperty,Value=true};
  selected.Setters.Add(new Setter(Control.BackgroundProperty,ThemeBrush("Selection")));
  selected.Setters.Add(new Setter(Control.ForegroundProperty,Brushes.White));
  cell.Triggers.Add(selected);table.CellStyle=cell;
  var flex=table.Columns.First(c=>c.Width.IsStar);
  double fixedWidth=table.Columns.Where(c=>c!=flex).Sum(c=>c.Width.Value);
  flex.MinWidth=176;
  table.SizeChanged+=delegate{flex.Width=new DataGridLength(Math.Max(176,table.ActualWidth-fixedWidth-SystemParameters.VerticalScrollBarWidth-3));};
  var filler=new Style(typeof(DataGridColumnHeader));
  filler.Setters.Add(new Setter(Control.BackgroundProperty,ThemeBrush("Header")));
  table.ColumnHeaderStyle=filler;
  foreach(DataGridTextColumn col in table.Columns){
   bool right=numeric.Contains(table.Columns.IndexOf(col));
   var style=new Style(typeof(TextBlock));
   style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty,VerticalAlignment.Center));
   style.Setters.Add(new Setter(FrameworkElement.MarginProperty,new Thickness(10,0,10,0)));
   style.Setters.Add(new Setter(TextBlock.TextTrimmingProperty,TextTrimming.CharacterEllipsis));
   style.Setters.Add(new Setter(TextBlock.TextAlignmentProperty,right?TextAlignment.Right:TextAlignment.Left));
   style.Setters.Add(new Setter(FrameworkElement.ToolTipProperty,new Binding("Text"){RelativeSource=RelativeSource.Self}));
   col.ElementStyle=style;
   var head=new Style(typeof(DataGridColumnHeader));
   head.Setters.Add(new Setter(Control.BackgroundProperty,ThemeBrush("Header")));
   head.Setters.Add(new Setter(Control.ForegroundProperty,ThemeBrush("Text")));
   head.Setters.Add(new Setter(Control.FontWeightProperty,FontWeights.SemiBold));
   head.Setters.Add(new Setter(Control.PaddingProperty,new Thickness(10,0,10,0)));
   head.Setters.Add(new Setter(Control.HorizontalContentAlignmentProperty,right?HorizontalAlignment.Right:HorizontalAlignment.Left));
   col.HeaderStyle=head;
  }
 }
}

partial class Overlay {
 const string TableBody=@"<Grid><DataGrid Name='table' AutoGenerateColumns='False' CanUserAddRows='False'/>
<TextBlock Name='empty' IsHitTestVisible='False' HorizontalAlignment='Center' VerticalAlignment='Center' Foreground='{DynamicResource HudHint}'/></Grid>";
 static DataGrid JournalTable(Window w,string[] titles,int[] widths,params int[] numeric){
  var grid=Fish.Get<DataGrid>(w,"table");
  grid.MaxHeight=Math.Max(150,Math.Min(440,SystemParameters.WorkArea.Height-340));grid.MinHeight=160;
  for(int i=0;i<titles.Length;i++){
   grid.Columns.Add(new DataGridTextColumn{Header=titles[i],Binding=new Binding("Cells["+i+"]"),CanUserSort=false,
    Width=widths[i]==0?new DataGridLength(1,DataGridLengthUnitType.Star):new DataGridLength(widths[i]),MinWidth=widths[i]==0?165:widths[i]});
  }
  Fish.StyleJournal(grid,numeric);
  return grid;
 }
 class JournalLine {
  public string[] Cells{get;set;}
  public Vehicle vehicle;
  public Trip trip;
  public long group;
 }
 static string Distance(double km){return km.ToString("N2");}
 static string FuelRate(double used,double unit){return unit>0?(used/unit).ToString("N3"):"—";}
 static void PreviewReceipt(Window parent,Trip t){
  if(!File.Exists(t.path))return;
  try{
   var img=new BitmapImage();
   using(var stream=File.OpenRead(t.path)){
    img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.StreamSource=stream;img.EndInit();
   }
   var preview=Fish.Layer(@"<DockPanel><Button Name='back' DockPanel.Dock='Right'>Назад   Esc</Button><TextBlock Name='stamp' FontSize='18'/></DockPanel><Image Name='receipt' Margin='0,12,0,0' Stretch='Uniform'/>",Math.Min(740,(int)SystemParameters.WorkArea.Width-32),false);
   preview.Owner=parent;
   Fish.Get<Button>(preview,"back").Click+=delegate{preview.Close();};
   Fish.Get<TextBlock>(preview,"stamp").Text=Stamp(t);
   var pic=Fish.Get<Image>(preview,"receipt");pic.MaxHeight=SystemParameters.WorkArea.Height-140;pic.Source=img;
   preview.ShowDialog();
  }catch(Exception e){MessageBox.Show(parent,e.Message,"Снимок рейса");}
 }
 internal void History(){Fish.ShowJournal(TripWindow());}
 Window TripWindow(){
  var w=Fish.Journal("Журнал рейсов","ДАЛЬНОБОЙЩИК",TableBody+@"
<DockPanel Margin='0,14,0,0'><Button DockPanel.Dock='Right' Name='expand'>Развернуть все</Button>
<TextBlock VerticalAlignment='Center' Foreground='{DynamicResource HudHint}'>Выберите сессию для просмотра рейсов. Двойной щелчок по рейсу открывает снимок.</TextBlock></DockPanel>");
  var grid=JournalTable(w,new[]{"Дата и время  ·  рейсы","В пути","Путь, км","Опыт","Навык","Доход / км","Заработок","Статус / отчёт"},new[]{0,99,104,75,79,115,137,144},1,2,3,4,5,6);
  grid.SelectionMode=DataGridSelectionMode.Single;grid.FrozenColumnCount=1;
  var groups=trips.GroupBy(t=>t.session).OrderByDescending(g=>g.Key).ToList();
  Fish.Metrics(w,"Заработок","$ "+trips.Sum(t=>t.pay).ToString("N0"),"Рейсов",trips.Count.ToString(),"Пройдено",trips.Sum(t=>t.km).ToString("N2")+" км","В пути",Elapsed(trips));
  var open=new HashSet<long>();
  if(groups.Count>0)open.Add(groups[0].Key);
  else Fish.Get<TextBlock>(w,"empty").Text="Завершите доставку, чтобы увидеть первый рейс.";
  var expand=Fish.Get<Button>(w,"expand");
  expand.IsEnabled=groups.Count>0;
  Action redraw=delegate{
   var lines=new List<JournalLine>();
   foreach(var g in groups){
    bool active=open.Contains(g.Key);
    var km=g.Sum(t=>t.km);var pay=g.Sum(t=>t.pay);
    lines.Add(new JournalLine{group=g.Key,Cells=new[]{(active?"−   ":"+   ")+Stamp(g.First()).Substring(0,14)+"  ·  "+g.Count(),Elapsed(g),km.ToString("N2"),g.Sum(t=>t.xp).ToString(),g.Sum(t=>t.skill).ToString(),km>0?"$ "+(pay/km).ToString("N0"):"—","$ "+pay.ToString("N0"),session==g.Key?"Текущая":"Завершена"}});
    if(!active)continue;
    int n=g.Count();
    foreach(var t in g.Reverse()){
     lines.Add(new JournalLine{trip=t,Cells=new[]{"    № "+(n--)+"     "+Stamp(t).Substring(9),Elapsed(new[]{t}),t.km.ToString("N2"),t.xp.ToString(),t.skill.ToString(),t.km>0?"$ "+(t.pay/t.km).ToString("N0"):"—","$ "+t.pay.ToString("N0"),File.Exists(t.path)?"Снимок  ↗":"—"}});
    }
   }
   grid.ItemsSource=lines;grid.Height=Math.Min(grid.MaxHeight,Math.Max(160,lines.Count*40+42));
   expand.Content=open.Count==groups.Count&&groups.Count>0?"Свернуть все":"Развернуть все";
  };
  Action<JournalLine> toggle=line=>{
   if(line==null)return;
   if(line.trip!=null){PreviewReceipt(w,line.trip);return;}
   int index=grid.SelectedIndex;
   if(!open.Add(line.group))open.Remove(line.group);
   redraw();grid.SelectedIndex=index;
  };
  grid.LoadingRow+=(s,e)=>{
   var line=(JournalLine)e.Row.Item;
   e.Row.ClearValue(Control.BackgroundProperty);e.Row.ClearValue(Control.ForegroundProperty);
   e.Row.FontWeight=line.trip==null?FontWeights.SemiBold:FontWeights.Normal;
   if(line.trip==null){e.Row.Background=(Brush)w.Resources["HudSession"];e.Row.Foreground=(Brush)w.Resources["HudLink"];}
  };
  grid.PreviewMouseLeftButtonUp+=(s,e)=>{
   var row=ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) as DataGridRow;
   if(row==null)return;
   var line=(JournalLine)row.Item;
   if(line.trip==null||grid.CurrentColumn==grid.Columns.Last()){e.Handled=true;toggle(line);}
  };
  grid.MouseDoubleClick+=(s,e)=>{
   var row=ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) as DataGridRow;
   if(row!=null&&((JournalLine)row.Item).trip!=null&&grid.CurrentColumn!=grid.Columns.Last())toggle((JournalLine)row.Item);
  };
  grid.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;toggle(grid.SelectedItem as JournalLine);}};
  expand.Click+=delegate{bool all=open.Count==groups.Count;open.Clear();if(!all)foreach(var g in groups)open.Add(g.Key);redraw();};
  redraw();return w;
 }

 Window VehicleEditor(Vehicle v,string name){
  var w=Fish.Layer(@"<TextBlock FontSize='22' FontWeight='SemiBold'>Карточка автомобиля</TextBlock>
<TextBlock Margin='0,14,0,4'>Название или номер</TextBlock><TextBox Name='name' MaxLength='60'/>
<UniformGrid Columns='2' Margin='-5,0,-5,12' Name='fields'/>
<CheckBox Foreground='White' Name='pin'>Закрепить для этого объёма бака</CheckBox>
<TextBlock Margin='0,8,0,12' Foreground='{DynamicResource HudHint}'>Расход пересчитается после сохранения.</TextBlock>
<StackPanel Orientation='Horizontal' HorizontalAlignment='Right'>
<Button Name='cancel' Background='{DynamicResource HudAction}' Foreground='White'>Отмена</Button>
<Button Name='apply' IsDefault='True' Margin='10,0,0,0'>Сохранить</Button></StackPanel>",490,false);
  Fish.JournalControls(w);
  var title=Fish.Get<TextBox>(w,"name");title.Text=name;
  var pin=Fish.Get<CheckBox>(w,"pin");pin.IsChecked=v.pinned;
  var labels=new[]{"Бак, л","Остаток, л","Одометр, км","Учтённый путь, км","Время, мин","Потрачено, л"};
  var initial=new[]{v.capacity.ToString(),v.litres.ToString(),v.odo.ToString("0.#####"),v.km.ToString("0.#####"),(v.seconds/60).ToString("0.######"),v.used.ToString()};
  var fields=new TextBox[6];
  for(int i=0;i<6;i++){
   var stack=new StackPanel{Margin=new Thickness(5,10,5,0)};
   stack.Children.Add(new TextBlock{Text=labels[i],Margin=new Thickness(0,0,0,4)});
   fields[i]=new TextBox{Text=initial[i]};stack.Children.Add(fields[i]);Fish.Get<UniformGrid>(w,"fields").Children.Add(stack);
  }
  Fish.Get<Button>(w,"cancel").Click+=delegate{w.Close();};
  Fish.Get<Button>(w,"apply").Click+=delegate{
   try{

    var c=new Vehicle{name=title.Text.Trim(),capacity=Whole(fields[0].Text,9999),plate=v.plate,seen=v.seen,wholeKm=v.wholeKm,pinned=pin.IsChecked==true};
    c.litres=fields[1].Text==initial[1]?v.litres:Whole(fields[1].Text,c.capacity);
    c.odo=fields[2].Text==initial[2]?v.odo:Num(fields[2].Text,9999999);
    c.km=fields[3].Text==initial[3]?v.km:Num(fields[3].Text,9999999);
    c.seconds=fields[4].Text==initial[4]?v.seconds:60*Num(fields[4].Text,99999999);
    c.used=fields[5].Text==initial[5]?v.used:Whole(fields[5].Text,99999999);
    if(c.capacity<5||c.litres>c.capacity)throw new FormatException("Проверьте объём бака и остаток топлива.");
    if(c.name.Length==0||c.name.Contains("|"))throw new FormatException("Введите название без символа |.");
    if(c.pinned&&cars.Any(x=>x!=v&&x.capacity==c.capacity&&x.pinned))throw new FormatException("Для этого бака уже закреплена другая машина.");
    CommitVehicle(new[]{v},c);
    w.DialogResult=true;
   }catch(Exception ex){MessageBox.Show(w,ex.Message,"Карточка автомобиля");}
  };
  return w;
 }
 void CommitVehicle(IEnumerable<Vehicle> remove,Vehicle replacement){
  var original=cars.ToList();
  if(File.Exists(garage))File.Copy(garage,garage+".bak",true);
  int index=cars.FindIndex(remove.Contains);
  cars.RemoveAll(remove.Contains);
  cars.Insert(index<0?cars.Count:index,replacement);
  try{SaveGarage();}catch{cars.Clear();cars.AddRange(original);throw;}
  if(remove.Contains(car)||remove.Contains(pending)){car=pending=null;lastDrive=0;}
 }
 internal void GarageTable(){LoadGarage();Fish.ShowJournal(GarageWindow());}
 Window GarageWindow(){
  var w=Fish.Journal("Мои автомобили","ЗА РУЛЁМ",@"
<DockPanel Margin='0,0,0,12'>
<Button DockPanel.Dock='Right' Name='newCar'>+  Добавить машину</Button>
<TextBlock VerticalAlignment='Center' Margin='0,0,10,0' Foreground='{DynamicResource HudHint}'>Поиск</TextBlock>
<TextBox Name='filter' Width='230' HorizontalAlignment='Left' VerticalContentAlignment='Center' ToolTip='Название или номер машины'/></DockPanel>"+TableBody+@"
<DockPanel Margin='0,14,0,0'>
<Button DockPanel.Dock='Right' Name='editCar'>Изменить</Button>
<Button DockPanel.Dock='Right' Name='merge' Margin='0,0,10,0' Background='{DynamicResource HudAction}' Foreground='White'>Объединить</Button>
<TextBlock Name='tip' Foreground='{DynamicResource HudHint}' VerticalAlignment='Center' TextWrapping='Wrap'/></DockPanel>");
  var grid=JournalTable(w,new[]{"Автомобиль","В баке, л","Одометр, км","Путь, км","Минуты","Расход, л","л/км","л/мин"},new[]{0,110,128,112,96,92,90,90},1,2,3,4,5,6,7);
  grid.SelectionMode=DataGridSelectionMode.Extended;grid.FrozenColumnCount=1;
  var filter=Fish.Get<TextBox>(w,"filter");
  int sortBy=-1;bool descending=false;
  foreach(var column in grid.Columns)column.CanUserSort=true;
  Func<Vehicle,object>[] values={c=>Title(c),c=>c.litres,c=>c.odo,c=>c.km,c=>c.seconds,c=>c.used,
   c=>c.km>0?c.used/c.km:-1,c=>c.seconds>0?c.used/c.seconds:-1};
  var edit=Fish.Get<Button>(w,"editCar");var merge=Fish.Get<Button>(w,"merge");
  Action update=delegate{
   int count=grid.SelectedItems.Count;
   edit.IsEnabled=count==1;merge.IsEnabled=count>=2;
   Fish.Get<TextBlock>(w,"tip").Text=count>1?"Выбрано машин: "+count+"   ·   Объём бака должен совпадать":"★  Закреплено     ·     Двойной щелчок — правка     ·     Ctrl — выбор нескольких машин";
  };
  Action fill=delegate{
   var view=cars.Where(c=>Title(c).IndexOf(filter.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0).OrderByDescending(c=>c.pinned).ThenByDescending(c=>c.seen).ToList();
   if(sortBy>=0)view=(descending?view.OrderByDescending(values[sortBy]):view.OrderBy(values[sortBy])).ToList();
   double km=view.Sum(c=>c.km),used=view.Sum(c=>(double)c.used);
   Fish.Metrics(w,"Средний расход, л/км",FuelRate(used,km),"Машин",view.Count.ToString(),"Учтённый путь",Distance(km)+" км","Израсходовано",used.ToString("N0")+" л");
   grid.Height=Math.Min(grid.MaxHeight,Math.Max(200,cars.Count*40+42));
   grid.ItemsSource=view.Select(c=>new JournalLine{vehicle=c,Cells=new[]{(c.pinned?"★   ":"")+Title(c),c.litres+" / "+c.capacity,c.odo.ToString("N2"),Distance(c.km),(c.seconds/60).ToString("N1"),c.used.ToString("N0"),FuelRate(c.used,c.km),FuelRate(60.0*c.used,c.seconds)}}).ToList();
   Fish.Get<TextBlock>(w,"empty").Text=view.Count>0?"":cars.Count==0?"Здесь появятся машины после первой поездки.":"Машин с таким названием нет.";
   update();
  };
  Action<bool> editor=create=>{
   if(!create&&grid.SelectedItems.Count!=1)return;
   var c=create?new Vehicle{capacity=60}:((JournalLine)grid.SelectedItem).vehicle;
   var dialog=VehicleEditor(c,create?"":Title(c));dialog.Owner=w;
   if(dialog.ShowDialog()==true){filter.Clear();fill();}
  };
  grid.Sorting+=(s,e)=>{
   e.Handled=true;
   int index=grid.Columns.IndexOf(e.Column);
   descending=index==sortBy?!descending:index!=0;
   sortBy=index;
   foreach(var column in grid.Columns)column.SortDirection=null;
   e.Column.SortDirection=descending?System.ComponentModel.ListSortDirection.Descending:System.ComponentModel.ListSortDirection.Ascending;
   fill();
  };
  filter.TextChanged+=delegate{fill();};
  grid.SelectionChanged+=delegate{update();};
  grid.MouseDoubleClick+=(s,e)=>{if(ItemsControl.ContainerFromElement(grid,e.OriginalSource as DependencyObject) is DataGridRow)editor(false);};
  grid.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Enter){e.Handled=true;editor(false);}};
  edit.Click+=delegate{editor(false);};
  Fish.Get<Button>(w,"newCar").Click+=delegate{editor(true);};
  merge.Click+=delegate{
   try{
    var list=grid.SelectedItems.Cast<JournalLine>().Select(x=>x.vehicle).ToList();
    if(list.Count<2)return;
    var combined=Combine(list);
    if(MessageBox.Show(w,"Объединить машины ("+list.Count+") под названием «"+Title(list[0])+"»? Путь, расход и время суммируются.","Объединение",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
    combined=Combine(list);combined.name=Title(list[0]);CommitVehicle(list,combined);fill();
   }catch(Exception ex){MessageBox.Show(w,ex.Message,"Объединение");}
  };
  fill();return w;
 }
}

partial class Overlay {
 internal static void TestJournals(bool preview){
  using(var o=new Overlay()){
   for(int i=1;i<=5;i++){
    o.trips.Add(new Trip{session=i<3?1:2,time=DateTime.UtcNow.AddMinutes(-60+i*10).Ticks,km=17+i,xp=4,skill=18,pay=9814+i,seconds=485});
    o.cars.Add(new Vehicle{name=i==1?"Molsheim Formula":"Автомобиль №"+i,capacity=93,litres=66,km=128.1,odo=14533.72,seconds=7500,used=27,pinned=i==1});
   }
   o.session=2;
   var garage=o.GarageWindow();var rides=o.TripWindow();
   var edit=o.VehicleEditor(o.cars[0],"Molsheim Formula");
   if(Fish.Get<DataGrid>(rides,"table").Items.Count!=5)throw new Exception("Trips grouping");
   Fish.Get<TextBox>(garage,"filter").Text="formula";
   if(Fish.Get<DataGrid>(garage,"table").Items.Count!=1)throw new Exception("Garage search");
   Fish.Get<TextBox>(garage,"filter").Clear();
   if(preview){RenderJournal(edit,"edit");RenderJournal(garage,"garage");RenderJournal(rides,"truck");}
   garage.Close();rides.Close();edit.Close();
  }
 }
 internal static void RenderJournal(Window w,string file){
  var content=(FrameworkElement)w.Content;
  content.Measure(new Size(w.Width,1000));content.Arrange(new Rect(0,0,w.Width,content.DesiredSize.Height));content.UpdateLayout();
  var target=new RenderTargetBitmap((int)w.Width,(int)Math.Ceiling(content.DesiredSize.Height),96,96,PixelFormats.Pbgra32);
  content.UpdateLayout();target.Render(content);
  var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(target));
  using(var stream=File.Create("releasePreview/"+file+".png"))encoder.Save(stream);
 }
}

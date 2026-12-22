using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Text.RegularExpressions;
using System.Drawing;

partial class Fish {
 static string manual="",staticId="",seenId="",priceState="Цены · локальные";
 static int seenCount;
 static DateTime nextId;
 static string ProfilePath{get{return Path.Combine(folder,"profile.txt");}}
 static void LoadProfile(){
  if(!File.Exists(ProfilePath))return;
  var lines=File.ReadAllLines(ProfilePath);
  manual=lines.FirstOrDefault()??"";
  if(lines.Length>1&&Regex.IsMatch(lines[1],@"^[0-9]{1,10}$"))staticId=lines[1];
 }
 static void StoreProfile(string name,string id){
  File.WriteAllLines(ProfilePath+".tmp",new[]{name,id});
  if(File.Exists(ProfilePath))File.Replace(ProfilePath+".tmp",ProfilePath,null);
  else File.Move(ProfilePath+".tmp",ProfilePath);
  manual=name;staticId=id;RebuildProfile();
 }
 static string ParseStaticId(string input){
  var text=input.Trim();
  if(text=="")return "";
  var match=Regex.Match(text,@"^[#№]?\s*([0-9]{1,10})$");
  var digits=match.Groups[1].Value.TrimStart('0');
  return digits.Length==0?null:digits;
 }
 static int PurgeShots(bool all){
  int count=0;
  var cutoff=DateTime.UtcNow.AddDays(-3);
  foreach(var dir in new[]{folder,Path.Combine(folder,"Trips")}){
   if(!Directory.Exists(dir))continue;
   if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)throw new IOException("Ссылка вместо папки кэша.");
   foreach(var file in Directory.GetFiles(dir,dir==folder?"*.jpg":"*.png")){
    if(!all&&File.GetLastWriteTimeUtc(file)>cutoff)continue;
    var name=Path.GetFileNameWithoutExtension(file);
    if(dir==folder){
     Guid id;if(!Guid.TryParse(name,out id))continue;
    }else{
     if(!Regex.IsMatch(name,@"^\d+_\d+_\d+(?:\.\d+)?_\d+_\d+_\d+(?:_-?\d+)?$"))continue;
     var marker=Path.ChangeExtension(file,"trip");
     if(!File.Exists(marker))File.WriteAllText(marker,"");
    }
    File.Delete(file);count++;
   }
  }
  return count;
 }
 static void StartRetention(){
  Action prune=delegate{try{PurgeShots(false);}catch(Exception ex){RoadTrace("Очистка снимков: "+ex.Message);}};
  prune();
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(15)};
  timer.Tick+=delegate{prune();};timer.Start();
 }
 static bool ConfirmRemoval(Window w,string text){
  return MessageBox.Show(w,text,"FishHUD",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)==MessageBoxResult.Yes;
 }
 static void Uninstall(Window w){
  string exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
  if(!ConfirmRemoval(w,"Удалить оверлей с этого компьютера?\n\n"+exe+"\n"+folder+"\n\nБудут удалены локальные журналы, снимки, настройки и ключ регистрации. Данные на сайте сохранятся."))return;
  if(!ConfirmRemoval(w,"Вы уверены? Отменить удаление нельзя. При повторной установке потребуется регистрация."))return;
  try{
   var start=new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe")){
    UseShellExecute=false,CreateNoWindow=true,WorkingDirectory=Environment.SystemDirectory,
    Arguments=@"-NoProfile -NonInteractive -Command ""$ErrorActionPreference='Stop';try{
    $proc=Get-Process -Id $env:HUD_PROCESS -ErrorAction SilentlyContinue
    if($proc){$proc.WaitForExit()}
    $root=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'FishOver'
    $exe=$env:HUD_EXECUTABLE
    if((Get-FileHash -LiteralPath $exe).Hash -ne $env:HUD_HASH){throw 'Executable changed'}
    $prices=Join-Path (Split-Path -LiteralPath $exe) 'prices.csv'
    if(Test-Path -LiteralPath $root){
     if((Get-Item -LiteralPath $root).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Unexpected link'}
     if(Get-ChildItem -LiteralPath $root -Recurse -Force -Attributes ReparsePoint){throw 'Unexpected link'}
     Remove-Item -LiteralPath $root -Recurse -Force
    }
    if((Test-Path -LiteralPath $prices) -and (Get-FileHash -LiteralPath $prices).Hash -eq '2EE19C53CB08FC53298CA0C6FD0C1CBE6E091124F7B747CECF44DDE482AA7A05'){Remove-Item -LiteralPath $prices}
    if(Test-Path -LiteralPath $exe){Remove-Item -LiteralPath $exe}
    }catch{Add-Type -AssemblyName PresentationFramework;[System.Windows.MessageBox]::Show($_.Exception.Message,'Ошибка удаления FishHUD')}"""
   };
   start.EnvironmentVariables["HUD_PROCESS"]=System.Diagnostics.Process.GetCurrentProcess().Id.ToString();
   start.EnvironmentVariables["HUD_EXECUTABLE"]=exe;
   start.EnvironmentVariables["HUD_HASH"]=Digest(File.ReadAllBytes(exe));
   System.Diagnostics.Process.Start(start);
   Application.Current.Shutdown();
  }catch(Exception ex){MessageBox.Show(w,ex.Message,"Ошибка удаления");}
 }
 static Window Settings(){Action save;return Settings(out save);}
 static Window Settings(out Action commitLayout){
  var w=Layer(@"<ScrollViewer Name='scroll' VerticalScrollBarVisibility='Auto'><StackPanel>
<TextBlock FontSize='22' FontWeight='SemiBold'>Настройки FishHUD</TextBlock>
<TextBlock Margin='0,14,0,5'>Тема оверлея</TextBlock>
<ComboBox Name='themeChoice' Padding='7,5'/>
<Expander Header='Вид и расположение' Margin='0,14,0,0' Foreground='{DynamicResource HudText}'><StackPanel Margin='0,8'>
<ComboBox Name='density' Padding='6'/>
<TextBlock Margin='0,10,0,3' Text='{Binding ElementName=scale,Path=Value,StringFormat=Масштаб {0:F0}%}'/>
<Slider Name='scale' Minimum='75' Maximum='140' TickFrequency='5' IsSnapToTickEnabled='True'/>
<TextBlock Margin='0,8,0,3' Text='{Binding ElementName=alpha,Path=Value,StringFormat=Плотность фона {0:F0}%}'/>
<Slider Name='alpha' Minimum='45' Maximum='100' TickFrequency='5' IsSnapToTickEnabled='True'/>
<CheckBox Name='reverse' Margin='0,8' Foreground='{DynamicResource HudText}'>Рейсы выше топлива</CheckBox>
<CheckBox Name='footer' Foreground='{DynamicResource HudText}'>Еда, вода и награда</CheckBox>
<UniformGrid Columns='2' Margin='0,10,0,0'><Button Name='locate'>Переместить</Button><Button Name='resetLayout' Margin='6,0,0,0' Background='{DynamicResource HudAction}' Foreground='White'>По умолчанию</Button></UniformGrid>
</StackPanel></Expander>
<Expander Header='Бортовой компьютер и заказы' Margin='0,12,0,0' Foreground='{DynamicResource HudText}'><StackPanel Margin='0,8'>
<TextBlock>Цена за литр, $   ·   0 — без вычета топлива</TextBlock><TextBox Name='fuelPrice' Margin='0,6,0,8'/>
<CheckBox Name='assist' Foreground='{DynamicResource HudText}'>Сравнивать заказы дальнобойщика</CheckBox>
</StackPanel></Expander>
<Expander Header='Диагностика и калибровка' Margin='0,12,0,0' Foreground='{DynamicResource HudText}'><StackPanel Margin='0,8'>
<TextBlock Name='diag' TextWrapping='Wrap' LineHeight='21' Foreground='{DynamicResource HudSecondary}'/>
<ComboBox Name='zone' Margin='0,10,0,0' Padding='6'/>
<TextBlock Name='zoneState' Margin='0,5' Foreground='{DynamicResource HudAccent}'/>
<UniformGrid Columns='2'><Button Name='selectZone'>Выделить область</Button><Button Name='resetZone' Margin='6,0,0,0' Background='{DynamicResource HudAction}' Foreground='White'>Авто</Button></UniformGrid>
</StackPanel></Expander>
<TextBlock Margin='0,16,0,6'>Игровой ник</TextBlock><TextBox Name='nick' MaxLength='40'/>
<TextBlock Foreground='{DynamicResource HudHint}' TextWrapping='Wrap' Margin='0,5,0,15'>Оставьте поле пустым для определения по трём поимкам.</TextBlock>
<TextBlock Margin='0,0,0,6'>Статик персонажа</TextBlock><TextBox Name='player'/>
<TextBlock Foreground='{DynamicResource HudHint}' TextWrapping='Wrap' Margin='0,5,0,0'>Введите номер из правого верхнего угла игры или оставьте поле пустым для автоопределения.</TextBlock>
<TextBlock Name='pricesInfo' Margin='0,10,0,16' TextWrapping='Wrap'/>
<TextBlock Name='pcCode' Margin='0,0,0,6'/>
<Button Name='register' Margin='0,0,0,8'>Отправить заявку на регистрацию</Button>
<TextBlock Name='siteInfo' TextWrapping='Wrap' Foreground='{DynamicResource HudAccent}'/>
<CheckBox Name='sync' Margin='0,10,0,6' Foreground='White'>Синхронизировать профиль и историю работ</CheckBox>
<CheckBox Name='shots' Margin='0,0,0,6' Foreground='White'>Отправлять снимки, включая чат</CheckBox>
<TextBlock TextWrapping='Wrap' Foreground='{DynamicResource HudHint}' Margin='0,0,0,16'>Данные видны другим владельцам. Если отключить только снимки, следующая синхронизация удалит их с сайта. Общие цены обновляются отдельно.</TextBlock>
<Expander Header='Горячие клавиши · Ctrl + Shift' Foreground='White' Margin='0,0,0,12'><StackPanel Name='bindings'/></Expander>
<Button Name='ok' IsDefault='True'>Сохранить</Button>
<Button Name='update' Margin='0,12,0,0' Background='{DynamicResource HudAction}' Foreground='White'/>
<TextBlock TextWrapping='Wrap' Foreground='{DynamicResource HudHint}' Margin='0,14,0,2'>Снимки хранятся на компьютере 3 дня. Очистка оставит записи в журналах.</TextBlock>
<Button Name='cache' Margin='0,6,0,0' Background='{DynamicResource HudAction}' Foreground='White'>Очистить кэш</Button>
<Button Name='clear' Margin='0,6,0,0' Background='{DynamicResource HudAction}' Foreground='#FFBDBD'>Очистить историю рыбалки…</Button>
<Button Name='removeHud' Margin='0,6,0,0' Background='{DynamicResource HudAction}' Foreground='#FFBDBD'>Удалить оверлей</Button>
</StackPanel></ScrollViewer>",445,false);
  Get<ScrollViewer>(w,"scroll").MaxHeight=Math.Max(200,SystemParameters.WorkArea.Height-80);
  var saveLayout=Options(w);commitLayout=saveLayout;var picker=Get<ComboBox>(w,"themeChoice");
  picker.ItemsSource=ThemeNames;
  picker.SelectedIndex=theme;
  int savedTheme=theme;
  picker.SelectionChanged+=delegate{if(picker.SelectedIndex>=0)PreviewTheme(picker.SelectedIndex);};
  w.Closed+=delegate{PreviewTheme(savedTheme);};
  var choices=new ComboBox[keys.Length];
  var labels=new[]{"Записать улов","Журнал рыбалки","Скрыть / показать","Выход","История рейсов","Таблица машин"};
  for(int i=0;i<keys.Length;i++){
   var row=new DockPanel{Margin=new Thickness(0,4,0,0)};
   row.Children.Add(new TextBlock{Text=labels[i],Width=210});
   var box=choices[i]=new ComboBox{Width=100};
   foreach(int n in Enumerable.Range(1,12).Where(n=>n!=8))box.Items.Add("F"+n);
   box.SelectedItem="F"+keys[i];row.Children.Add(box);
   Get<StackPanel>(w,"bindings").Children.Add(row);
  }
  Get<TextBlock>(w,"pcCode").Text="Код ПК · "+(installation??"").Substring(0,Math.Min(10,(installation??"").Length));
  var register=Get<Button>(w,"register");
  bool ready=!string.IsNullOrEmpty(key);
  var sync=Get<CheckBox>(w,"sync");var shots=Get<CheckBox>(w,"shots");
  sync.IsEnabled=ready;sync.IsChecked=enabled;
  shots.IsEnabled=enabled;shots.IsChecked=pictures;
  sync.Click+=delegate{shots.IsEnabled=sync.IsChecked==true;};
  Action refresh=delegate{
   if(!ready&&!string.IsNullOrEmpty(key)){
    ready=true;sync.IsEnabled=true;sync.IsChecked=enabled;shots.IsEnabled=enabled;shots.IsChecked=pictures;
   }
   register.Visibility=ready?Visibility.Collapsed:Visibility.Visible;
   register.IsEnabled=!registering&&installation!=null;
   register.Content=File.Exists(PendingPath)?"Изменить и отправить заявку заново":"Отправить заявку на регистрацию";
   Get<TextBlock>(w,"siteInfo").Text=ready?url+" · "+status:registrationStatus;
   Get<TextBlock>(w,"pricesInfo").Text=priceState;
  };
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(1)};
  timer.Tick+=delegate{refresh();};
  w.Loaded+=delegate{timer.Start();};
  w.Closed+=delegate{timer.Stop();};
  refresh();
  var update=Get<Button>(w,"update");
  update.Content="Проверить обновления · v"+Build.ToString(3);
  update.Click+=delegate{w.Close();if(checkUpdates!=null)checkUpdates();};
  Get<Button>(w,"removeHud").Click+=delegate{Uninstall(w);};
  Get<Button>(w,"cache").Click+=delegate{
   if(!ConfirmRemoval(w,"Вы уверены? Все локальные снимки улова и рейсов будут удалены, включая ещё не отправленные. Журналы и данные сайта сохранятся."))return;
   try{MessageBox.Show(w,"Удалено снимков: "+PurgeShots(true),"Кэш");}catch(Exception ex){MessageBox.Show(w,ex.Message,"Ошибка очистки");}
  };
  Get<Button>(w,"clear").Click+=delegate{ClearHistory();};
  var field=Get<TextBox>(w,"nick");field.Text=manual;
  var player=Get<TextBox>(w,"player");
  string originalId=staticId;
  player.Text=originalId;
  register.Click+=async delegate{
   var id=ParseStaticId(player.Text);var name=field.Text.Trim();
   if(string.IsNullOrEmpty(id)||!Regex.IsMatch(name,@"^[\p{L}0-9_ .'-]{2,40}$")){
    MessageBox.Show(w,"Укажите игровой ник и статик персонажа.");return;
   }
   if(MessageBox.Show(w,"Отправить на majestic.vikserver.ru ник "+name+", статик #"+id+" и код ПК? После одобрения этот ПК подключится автоматически.","Регистрация",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   try{StoreProfile(name,id);await Registration(name,id);if(w.IsVisible)refresh();}
   catch(Exception ex){MessageBox.Show(ex.Message);}
  };
  Get<Button>(w,"ok").Click+=async delegate{
   var id=player.Text==originalId?staticId:ParseStaticId(player.Text);
   if(id==null){
    MessageBox.Show(w,"Введите от 1 до 10 цифр, например 123456 или #123456.");
    player.Focus();player.SelectAll();return;
   }
   var name=field.Text.Trim();
   if(name!=""&&!Regex.IsMatch(name,@"^[\p{L}0-9_ .'-]{2,40}$")){MessageBox.Show(w,"Проверьте ник");return;}
   try{
    if(ready&&id!=""&&id!=staticId){
     var ok=Get<Button>(w,"ok");ok.IsEnabled=false;
     try{await Task.Run(()=>Send("/check-static",new {staticId=id}));}
     catch(System.Net.WebException ex){
      var response=ex.Response as System.Net.HttpWebResponse;
      MessageBox.Show(response!=null&&(int)response.StatusCode==409?"Статик занят или не совпадает с выданным ключом.":response!=null&&(int)response.StatusCode==403?"Для этого ПК нужен отдельный ключ.":"Не удалось проверить статик на сайте.");
      return;
     }finally{ok.IsEnabled=true;}
     if(!w.IsVisible)return;
    }
    BindKeys(choices.Select(b=>int.Parse(b.SelectedItem.ToString().Substring(1))).ToArray(),true);
    StoreProfile(name,id);
    saveLayout();WriteTheme(theme);savedTheme=theme;
    seenId="";seenCount=0;nextId=DateTime.MinValue;
    if(ready){
     bool stop=enabled&&sync.IsChecked!=true;
     SaveSync(sync.IsChecked==true,shots.IsChecked==true);
     w.Close();await ApplySync(stop);
    }else w.Close();
   }catch(Exception ex){MessageBox.Show("Не удалось сохранить настройки. "+ex.Message);}

  };
  return w;
 }
 static string ReadNumber(Bitmap b){
  int h=b.Height;
  var region=new Rectangle(b.Width-h/6,h*7/100,h/6,h*3/100);
  if(region.X<0)return "";
  var text=Read(b,region,h<1600?4:2);
  return Regex.Match(text,@"[#№]\s*([0-9]{4,10})\b").Groups[1].Value;
 }
 static void ConfirmNumber(string id){
  if(string.IsNullOrEmpty(id)||staticId!="")return;
  seenCount=id==seenId?seenCount+1:1;seenId=id;
  if(seenCount>=3)StoreProfile(manual,id);
 }
 class Quote {public decimal askKg{get;set;}public long askAt{get;set;}public decimal marketKg{get;set;} public long marketAt{get;set;} public string name{get;set;}public int cents{get;set;} public long changed{get;set;}}
 class Snapshot {public Quote[] prices{get;set;}public string staticId{get;set;}}
 static bool exchanging;
 static Dictionary<string,decimal> pendingPrices=new Dictionary<string,decimal>();
 static Snapshot GetPrices(object changes){
  return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Snapshot>(Send("/prices",new {changes,fishMarket=true,includeMissing=true}));
 }
 static async void Exchange(Dictionary<string,decimal> observed=null){
  if(string.IsNullOrEmpty(key))return;
  if(observed!=null)foreach(var p in observed)pendingPrices[p.Key]=p.Value;
  if(exchanging)return;
  exchanging=true;
  try{
   do{
    var local=pendingPrices;pendingPrices=new Dictionary<string,decimal>();
    var snap=await Task.Run(delegate{
     var remote=GetPrices(new object[0]);
     var prior=remote.prices.ToDictionary(x=>x.name);
     var changes=local.Where(p=>!prior.ContainsKey(p.Key)||prior[p.Key].cents!=p.Value*100)
      .Select(p=>new {name=p.Key,cents=(int)(p.Value*100),@base=prior.ContainsKey(p.Key)?prior[p.Key].changed:0L}).ToArray();
     return changes.Length==0?remote:GetPrices(changes);
    });
    if(!string.IsNullOrEmpty(snap.staticId)&&staticId=="")StoreProfile(manual,snap.staticId);
    while(busy||clearing)await Task.Delay(60);
    var values=snap.prices.Where(q=>prices.ContainsKey(q.name)&&q.cents>0&&q.cents<500&&!pendingPrices.ContainsKey(q.name)).ToDictionary(q=>q.name,q=>q.cents/100m);
    fishMarket=snap.prices.Where(q=>q.marketKg>0||q.askKg>0).ToDictionary(q=>Norm(q.name));
    ApplyPrices(values);
    priceState="Общие цены · "+DateTime.Now.ToString("HH:mm")+" · "+values.Count+" видов";
   }while(pendingPrices.Count>0);
  }catch(Exception){priceState="Общий прайс недоступен · повтор через 5 минут";}
  finally{exchanging=false;}
 }
 static void StartExchange(){
  if(!File.Exists(Config))return;
  try{LoadSite();}catch{return;}
  var timer=new DispatcherTimer{Interval=TimeSpan.FromMinutes(5)};
  timer.Tick+=delegate{Exchange();};timer.Start();
  Application.Current.Dispatcher.BeginInvoke(new Action(()=>Exchange()));
 }
 static void Reprice(Trip trip,Dictionary<string,decimal> changes,Action<Catch> save){
  if(!trip.Live(DateTime.UtcNow))return;
  foreach(var c in trip){
   decimal value;
   if(string.IsNullOrEmpty(c.Name)||!changes.TryGetValue(c.Name,out value)||value==c.Rate)continue;
   var prior=c.Rate;c.Rate=value;
   try{save(c);}catch{c.Rate=prior;throw;}
   c.NotifyPrice();
  }
 }
}

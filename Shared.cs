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
 static Window Settings(){
  var w=Layer(@"<TextBlock FontSize='22' FontWeight='SemiBold'>Настройки профиля</TextBlock>
<TextBlock Margin='0,16,0,6'>Игровой ник</TextBlock><TextBox Name='nick' MaxLength='40'/>
<TextBlock Foreground='#B3CCD7' TextWrapping='Wrap' Margin='0,5,0,15'>Оставьте поле пустым для определения по трём поимкам.</TextBlock>
<TextBlock>Статик персонажа</TextBlock><TextBlock Name='player' FontSize='20' Foreground='#88EAD6'/>
<TextBlock Name='pricesInfo' Margin='0,10,0,16' TextWrapping='Wrap'/>
<Button Name='ok' IsDefault='True'>Сохранить</Button>",395,false);
  var field=Get<TextBox>(w,"nick");field.Text=manual;
  Get<TextBlock>(w,"player").Text=staticId==""?"Ожидание номера в игре":"#"+staticId;
  Get<TextBlock>(w,"pricesInfo").Text=priceState;
  Get<Button>(w,"ok").Click+=async delegate{
   var name=field.Text.Trim();
   if(name!=""&&!Regex.IsMatch(name,@"^[\p{L}0-9_ .'-]{2,40}$")){MessageBox.Show(w,"Проверьте ник");return;}
   StoreProfile(name,staticId);w.Close();if(enabled)await Sync(false);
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
 class Quote {public string name{get;set;}public int cents{get;set;} public long changed{get;set;}}
 class Snapshot {public Quote[] prices{get;set;}public string staticId{get;set;}}
 static bool exchanging;
 static Dictionary<string,decimal> pendingPrices=new Dictionary<string,decimal>();
 static Snapshot GetPrices(object changes){
  return new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<Snapshot>(Send("/prices",new {changes}));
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
   if(!changes.TryGetValue(c.Name,out value)||value==c.Rate)continue;
   var prior=c.Rate;c.Rate=value;
   try{save(c);}catch{c.Rate=prior;throw;}
   c.NotifyPrice();
  }
 }
}

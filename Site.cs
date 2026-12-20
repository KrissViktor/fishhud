using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System;
using System.IO;
using System.Net;
using System.Linq;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Forms;
using System.Web.Script.Serialization;
using System.Collections.Generic;

class Activity {
 public string id,day,job,label;
 public string sessionStart,clock;
 public decimal pay,quantity;
 public object fish;
 public int seconds;
 [ScriptIgnore] public string file;
 public bool? hasPhoto;
}
partial class Overlay {
 internal bool solo;
 string DrivePath{get{return Path.Combine(Fish.folder,"Drive");}}
 void LogDrive(double seconds,double km,int litres){
  Directory.CreateDirectory(DrivePath);

  var title=Title(car);
  string token;
  using(var sha=System.Security.Cryptography.SHA256.Create())token=BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(title))).Replace("-","").Substring(0,16).ToLowerInvariant();
  string path=Path.Combine(DrivePath,DateTime.Now.ToString("yyyy-MM-dd")+token+".json");
  if(!File.Exists(path))File.WriteAllText(path+".name",title.Substring(0,Math.Min(45,title.Length))+" · бак "+car.capacity+" л");
  var codec=new JavaScriptSerializer();
  var values=File.Exists(path)?codec.Deserialize<double[]>(File.ReadAllText(path)):new double[3];
  values[0]+=seconds;values[1]+=km;values[2]+=litres;
  File.WriteAllText(path+".tmp",codec.Serialize(values));
  if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
 }
 internal IEnumerable<Activity> Reports(){
  if(Directory.Exists(DrivePath))foreach(string path in Directory.GetFiles(DrivePath,"????-??-??*.json")){
   var day=Path.GetFileNameWithoutExtension(path);
   if(!Regex.IsMatch(day,@"^\d{4}-\d{2}-\d{2}([0-9a-f]{16})?$"))continue;
   var title=File.Exists(path+".name")?File.ReadAllText(path+".name")+" | ":"";
   var v=new JavaScriptSerializer().Deserialize<double[]>(File.ReadAllText(path));
   yield return new Activity{id="d"+day.Replace("-",""),day=day.Substring(0,10),job="drive",label=title+string.Format("{0:F2} км · {1:F0} мин · {2} л",v[1],v[0]/60,v[2])+(v[1]>0?" · "+(v[2]/v[1]).ToString("F3")+" л/км":""),quantity=(decimal)v[1],seconds=(int)v[0]};
  }
  foreach(var t in trips){
   var at=new DateTime(t.time,DateTimeKind.Utc);
   yield return new Activity{id="t"+t.time,day=at.ToLocalTime().ToString("yyyy-MM-dd"),job="truck",label="Рейс · "+t.km+" км",quantity=t.km,pay=t.pay,seconds=Math.Max(0,t.seconds),file=t.path};
  }
 }
}
partial class Fish {
 static bool revoked;
 static System.Windows.Application ApplicationInstance(){return System.Windows.Application.Current;}
 static bool directSite;
 static string url,key,status="Отключено";
 static volatile bool enabled,pictures;
 static bool sending;
 static string Config {get{return Path.Combine(folder,"site.txt");}}
 static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=8000000};
 static string deviceSecret,installation;
 static string HexBytes(byte[] bytes){return BitConverter.ToString(bytes).Replace("-","").ToLowerInvariant();}
 static void LoadDevice(){
  var path=Path.Combine(folder,"installation.bin");
  if(!File.Exists(path)){
   var random=new byte[32];
   using(var rng=RandomNumberGenerator.Create())rng.GetBytes(random);
   var encrypted=ProtectedData.Protect(random,null,DataProtectionScope.CurrentUser);
   using(var stream=new FileStream(path,FileMode.CreateNew,FileAccess.Write))stream.Write(encrypted,0,encrypted.Length);
  }
  deviceSecret=HexBytes(ProtectedData.Unprotect(File.ReadAllBytes(path),null,DataProtectionScope.CurrentUser));
  using(var sha=SHA256.Create())installation=HexBytes(sha.ComputeHash(Encoding.ASCII.GetBytes(deviceSecret)));
 }
 static string Send(string endpoint,object payload){
  var req=(HttpWebRequest)WebRequest.Create(url+endpoint);
  if(directSite)req.Proxy=null;
  req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=6000;req.Method="POST";
  req.Headers["X-Hud-Device"]=deviceSecret;
  req.ContentType="application/json";req.Headers["Authorization"]="Bearer "+key;
  var bytes=Encoding.UTF8.GetBytes(json.Serialize(payload));req.ContentLength=bytes.Length;
  using(var output=req.GetRequestStream())output.Write(bytes,0,bytes.Length);
  try{
  using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream()))return reader.ReadToEnd();
  }catch(WebException e){
   var response=e.Response as HttpWebResponse;
   if(response!=null&&(int)response.StatusCode==410&&ApplicationInstance()!=null){
    using(var reader=new StreamReader(response.GetResponseStream()))
    if(reader.ReadToEnd().Contains("owner_revoked"))ApplicationInstance().Dispatcher.BeginInvoke(new Action(delegate{
     if(revoked)return;
     revoked=true;enabled=pictures=false;
     System.Windows.MessageBox.Show("Администратор отозвал ключ FishHUD.","FishHUD");
     ApplicationInstance().Shutdown();
    }));
   }
   throw;
  }
 }
 static List<Activity> Events(){
  var data=driver.Reports().ToList();
  foreach(var t in trips)foreach(var c in t){
   data.Add(new Activity{id="f"+Path.GetFileNameWithoutExtension(c.Shot).Replace("-",""),day=c.At.ToLocalTime().ToString("yyyy-MM-dd"),job="fish",quantity=c.Grams,label=c.Name+" · "+c.Weight+" г · "+c.Kind,pay=c.Income??0,file=c.Shot,fish=new {released=c.Released,paid=c.Paid*100,estimate=c.Value*100,rate=c.Rate*100,approx=c.Approx}});
   data.Last().sessionStart=t[0].At.ToLocalTime().ToString("yyyy-MM-dd'T'HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
   data.Last().clock=c.At.ToLocalTime().ToString("HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
  }
  return data;
 }
 static async Task Sync(bool open){
  if(!enabled||sending)return;
  sending=true;
  try{
   var data=Events();
   string who=nickname,job=Modes[mode];
   bool shots=pictures;
   string ticket=await Task.Run(delegate{
    if(shots)foreach(var row in data){
     row.hasPhoto=false;
     if(!File.Exists(row.file))continue;
     try{
      var length=new FileInfo(row.file).Length;
      row.hasPhoto=length>0&&length<=3000000;
     }catch(IOException){}catch(UnauthorizedAccessException){}
    }
    var deleted=Directory.GetFiles(folder,"*.deleted").Select(p=>"f"+Path.GetFileNameWithoutExtension(p).Replace("-","")).Where(id=>Regex.IsMatch(id,"^f[a-f0-9]{32}$")).ToArray();
    string reply=Send("/sync",new {who,job,shots,open,data,staticId,deleted});
    var result=json.Deserialize<Dictionary<string,object>>(reply);
    if(shots&&!open){
     var ids=result.ContainsKey("pending")?((System.Collections.IEnumerable)result["pending"]).Cast<string>():new[]{(string)result["need"]};
     var timer=Stopwatch.StartNew();
     foreach(var id in ids.Take(8)){
      if(!enabled||!pictures||timer.ElapsedMilliseconds>=5000)break;
      var row=data.FirstOrDefault(a=>a.id==id&&a.hasPhoto==true);
      if(row==null)continue;
      try{
       var bytes=File.ReadAllBytes(row.file);
       if(bytes.Length>0&&bytes.Length<=3000000&&(bytes[0]==255||bytes[0]==137))
        Send("/image",new {id=row.id,bytes=Convert.ToBase64String(bytes)});
      }catch(IOException){}catch(UnauthorizedAccessException){}
     }
    }
    return (string)result["ticket"];
   });
   status=enabled?"Подключено":"Отключено";
   if(open&&enabled&&Regex.IsMatch(ticket,"^[a-f0-9]{64}$"))Process.Start(new ProcessStartInfo(url+"/#"+ticket){UseShellExecute=true});
  }catch(Exception ex){
   var web=ex as WebException;
   var reply=web==null?null:web.Response as HttpWebResponse;
   status=reply!=null&&(int)reply.StatusCode==403?"Ключ не разрешён для этого ПК":reply!=null&&(int)reply.StatusCode==409?"Статик уже привязан к другому профилю":"Нет связи с сайтом";
   if(open)System.Windows.MessageBox.Show(status+"\n"+ex.Message,"FishHUD");
  }finally{sending=false;}
 }
 internal static int TestSync(string config){
  var lines=File.ReadAllLines(config);
  if(lines[0]!="http://127.0.0.1:18879")return 91;
  deviceSecret=new string('a',64);url=lines[0];key=lines[1];
  var data=new[]{new Activity{id="f1234",job="fish",quantity=1338,day="2026-12-19",label="Тест",pay=12.34m,file="private"}};
  var payload=new {who="Test Player",job="Рыбалка",open=true,shots=true,data};
  if(json.Serialize(payload).Contains("private"))return 92;
  var result=json.Deserialize<Dictionary<string,object>>(Send("/sync",payload));
  if((string)result["need"]!="f1234"||((string)result["ticket"]).Length!=64)return 93;
  var initial=GetPrices(new object[0]);
  var quote=initial.prices.First(x=>x.name=="Альбула");
  var updated=GetPrices(new[]{new{name=quote.name,cents=82,@base=quote.changed}});
  if(updated.prices.First(x=>x.name=="Альбула").cents!=82)return 94;
  Send("/offline",new {});
  return 0;
 }
 static void LoadSite(){
   var lines=File.ReadAllLines(Config);
   var endpoint=new Uri(lines[0]);
   if((endpoint.Scheme!="https"&&!(endpoint.Scheme=="http"&&endpoint.IsLoopback))||!Regex.IsMatch(lines[1],"^[a-f0-9]{64}$"))throw new Exception("Проверьте адрес и ключ.");
   url=endpoint.GetLeftPart(UriPartial.Authority);key=lines[1];
   directSite=lines.Length>2&&lines[2].Trim()=="direct";
 }
 static string Preferences {get{return Path.Combine(folder,"sync.txt");}}
 static bool RestoreSync(){
  enabled=pictures=false;
  if(!File.Exists(Preferences))return false;
  var lines=File.ReadAllLines(Preferences);
  if(lines.Length!=3||lines[0]!=url)return false;
  pictures=lines[2]=="on";enabled=lines[1]=="on";
  status=enabled?"Подключение…":"Отключено";
  return true;
 }
 static void SaveSync(bool on,bool shots){
  File.WriteAllLines(Preferences+".tmp",new[]{url,on?"on":"off",shots?"on":"off"});
  if(File.Exists(Preferences))File.Replace(Preferences+".tmp",Preferences,null);
  else File.Move(Preferences+".tmp",Preferences);
  pictures=shots;enabled=on;
  status=enabled?"Подключение…":"Отключено";
 }
 static void TestPreferences(){
  var original=folder;
  folder=Path.Combine(Path.GetTempPath(),Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(folder);
  try{
   url="https://example.test";
   if(RestoreSync())throw new Exception("first launch");
   foreach(bool on in new[]{true,false})foreach(bool shots in new[]{true,false}){
    SaveSync(on,shots);
    if(!RestoreSync()||enabled!=on||pictures!=shots)throw new Exception("sync settings");
   }
   url="https://other.test";
   if(RestoreSync()||enabled||pictures)throw new Exception("site changed");
  }finally{File.Delete(Preferences);Directory.Delete(folder);folder=original;url=null;}
 }
 static async Task ApplySync(bool stop){
  while(sending)await Task.Delay(100);
  if(enabled)await Sync(false);
  else if(stop){
   status="Отключено";
   try{await Task.Run(()=>Send("/offline",new {}));}catch(WebException){}
  }
 }
 static void SiteMenu(ContextMenuStrip menu){
  var visit=menu.Items.Add("Открыть сайт",null,async delegate{await Sync(true);});
  menu.Opening+=delegate{visit.Enabled=enabled&&!sending;};
  if(!string.IsNullOrEmpty(key)){
   try{
    if(!RestoreSync()){
     var answer=System.Windows.MessageBox.Show("Включить синхронизацию с "+url+"?\n\nДругие владельцы оверлея увидят ваш ник, статик, режим, историю работ и выплат, а также все сохранённые и новые снимки, включая чат и имена игроков.\n\nДа — включить синхронизацию и снимки.\nНет — оставить их выключенными.\n\nВыбор сохранится. Изменить его можно в настройках через трей.","FishHUD · Первое подключение",MessageBoxButton.YesNo,MessageBoxImage.Information,MessageBoxResult.Yes);
     SaveSync(answer==MessageBoxResult.Yes,answer==MessageBoxResult.Yes);
    }
    if(enabled)System.Windows.Application.Current.Dispatcher.BeginInvoke(new Action(async delegate{await Sync(false);}));
   }catch(Exception ex){enabled=pictures=false;System.Windows.MessageBox.Show("Не удалось загрузить настройки синхронизации. "+ex.Message);}
  }
  var pulse=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
  pulse.Tick+=async delegate{await Sync(false);};pulse.Start();
  System.Windows.Application.Current.Exit+=delegate{
   pulse.Stop();if(enabled)try{Send("/offline",new {});}catch(Exception){}
  };
 }
}

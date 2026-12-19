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
 public int seconds;
 [ScriptIgnore] public string file;
 public bool? hasPhoto;
}
partial class Overlay {
 internal bool solo;
 string DrivePath{get{return Path.Combine(Fish.folder,"Drive");}}
 void LogDrive(double seconds,double km,int litres){
  Directory.CreateDirectory(DrivePath);
  string path=Path.Combine(DrivePath,DateTime.Now.ToString("yyyy-MM-dd")+".json");
  var codec=new JavaScriptSerializer();
  var values=File.Exists(path)?codec.Deserialize<double[]>(File.ReadAllText(path)):new double[3];
  values[0]+=seconds;values[1]+=km;values[2]+=litres;
  File.WriteAllText(path+".tmp",codec.Serialize(values));
  if(File.Exists(path))File.Replace(path+".tmp",path,null);else File.Move(path+".tmp",path);
 }
 internal IEnumerable<Activity> Reports(){
  if(Directory.Exists(DrivePath))foreach(string path in Directory.GetFiles(DrivePath,"????-??-??.json")){
   var day=Path.GetFileNameWithoutExtension(path);
   var v=new JavaScriptSerializer().Deserialize<double[]>(File.ReadAllText(path));
   yield return new Activity{id="d"+day.Replace("-",""),day=day,job="drive",label=string.Format("{0:F2} км · {1:F0} мин · {2} л",v[1],v[0]/60,v[2]),quantity=(decimal)v[1],seconds=(int)v[0]};
  }
  foreach(var t in trips){
   var at=new DateTime(t.time,DateTimeKind.Utc);
   yield return new Activity{id="t"+t.time,day=at.ToLocalTime().ToString("yyyy-MM-dd"),job="truck",label="Рейс · "+t.km+" км",quantity=t.km,pay=t.pay,seconds=Math.Max(0,t.seconds),file=t.path};
  }
 }
}
partial class Fish {
 static bool directSite;
 static string url,key,status="Отключено";
 static bool enabled,pictures,sending;
 static string Config {get{return Path.Combine(folder,"site.txt");}}
 static readonly JavaScriptSerializer json=new JavaScriptSerializer{MaxJsonLength=8000000};
 static string Send(string endpoint,object payload){
  var req=(HttpWebRequest)WebRequest.Create(url+endpoint);
  if(directSite)req.Proxy=null;
  req.AllowAutoRedirect=false;req.Timeout=req.ReadWriteTimeout=6000;req.Method="POST";
  req.ContentType="application/json";req.Headers["Authorization"]="Bearer "+key;
  var bytes=Encoding.UTF8.GetBytes(json.Serialize(payload));req.ContentLength=bytes.Length;
  using(var output=req.GetRequestStream())output.Write(bytes,0,bytes.Length);
  using(var response=req.GetResponse())using(var reader=new StreamReader(response.GetResponseStream()))return reader.ReadToEnd();
 }
 static List<Activity> Events(){
  var data=driver.Reports().ToList();
  foreach(var t in trips)foreach(var c in t){
   data.Add(new Activity{id="f"+Path.GetFileNameWithoutExtension(c.Shot).Replace("-",""),day=c.At.ToLocalTime().ToString("yyyy-MM-dd"),job="fish",quantity=c.Grams,label=c.Name+" · "+c.Weight+" г · "+c.Kind,pay=c.Paid??0,file=c.Shot});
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
    string reply=Send("/sync",new {who,job,shots,open,data,staticId});
    var result=json.Deserialize<Dictionary<string,object>>(reply);
    if(shots&&!open){
     var ids=result.ContainsKey("pending")?((System.Collections.IEnumerable)result["pending"]).Cast<string>():new[]{(string)result["need"]};
     var timer=Stopwatch.StartNew();
     foreach(var id in ids.Take(8)){
      if(timer.ElapsedMilliseconds>=5000)break;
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
   status="Подключено";
   if(open&&enabled&&Regex.IsMatch(ticket,"^[a-f0-9]{64}$"))Process.Start(new ProcessStartInfo(url+"/#"+ticket){UseShellExecute=true});
  }catch(Exception ex){
   var web=ex as WebException;
   var reply=web==null?null:web.Response as HttpWebResponse;
   status=reply!=null&&(int)reply.StatusCode==409?"Статик уже привязан к другому профилю":"Нет связи с сайтом";
   if(open)System.Windows.MessageBox.Show(status+"\n"+ex.Message,"FishHUD");
  }finally{sending=false;}
 }
 internal static int TestSync(string config){
  var lines=File.ReadAllLines(config);
  if(lines[0]!="http://127.0.0.1:18879")return 91;
  url=lines[0];key=lines[1];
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
 static void SiteMenu(ContextMenuStrip menu){
  var site=new ToolStripMenuItem("Сайт");
  menu.Items.Add(site);
  var nick=site.DropDownItems.Add("");nick.Enabled=false;
  var state=site.DropDownItems.Add("");state.Enabled=false;
  var enable=new ToolStripMenuItem("Синхронизация");
  var shots=new ToolStripMenuItem("Передавать снимки");
  site.DropDownItems.Add(enable);site.DropDownItems.Add(shots);
  var visit=site.DropDownItems.Add("Открыть сайт",null,async delegate{await Sync(true);});
  enable.Click+=async delegate{
   if(enabled){
    enabled=pictures=false;status="Отключено";
    try{await Task.Run(()=>Send("/offline",new {}));}catch(WebException){}
    return;
   }
   try{LoadSite();}catch(Exception){System.Windows.MessageBox.Show("Нужен файл владельца "+Config+" с адресом сайта и ключом.");return;}
   if(System.Windows.MessageBox.Show("Передать на "+url+" ник, режим и историю рыбалки, рейсов и вождения? Их увидят другие владельцы. Снимки включаются отдельно.","FishHUD",MessageBoxButton.YesNo)!=MessageBoxResult.Yes)return;
   enabled=true;await Sync(false);
  };
  shots.Click+=delegate{
   pictures=!pictures&&System.Windows.MessageBox.Show("Опубликовать для других владельцев все снимки, включая чат и имена игроков?","FishHUD",MessageBoxButton.YesNo)==MessageBoxResult.Yes;
  };
  site.DropDownOpening+=delegate{
   nick.Text=(nickname==""?"Ник · нужны 3 совпадения":nickname)+(staticId==""?"":" #"+staticId);
   state.Text=status;enable.Checked=enabled;shots.Checked=pictures;
   enable.Enabled=!sending;shots.Enabled=visit.Enabled=enabled&&!sending;
  };
  var pulse=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(10)};
  pulse.Tick+=async delegate{await Sync(false);};pulse.Start();
  System.Windows.Application.Current.Exit+=delegate{
   pulse.Stop();if(enabled)try{Send("/offline",new {});}catch(Exception){}
  };
 }
}

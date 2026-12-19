using System;
using System.IO;
using System.Net;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Windows;
using System.Reflection;
[assembly: AssemblyVersion("6.1.0.0")]
partial class Fish {
 static readonly Version Build=Assembly.GetExecutingAssembly().GetName().Version;
 const string Source="https://raw.githubusercontent.com/KrissViktor/fishhud/main/";
 static byte[] Fetch(string file,int limit,int timeout){
  if(file=="update.txt")file+="?check="+Guid.NewGuid().ToString("N");
  var req=(HttpWebRequest)WebRequest.Create(Source+file);
  req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
  req.UserAgent="FishHUD/"+Build;
  req.AllowAutoRedirect=false;
  req.Timeout=timeout;req.ReadWriteTimeout=timeout;
  using(var response=(HttpWebResponse)req.GetResponse())
  using(var stream=response.GetResponseStream())
  using(var data=new MemoryStream()){
   if(response.StatusCode!=HttpStatusCode.OK)throw new IOException("GitHub недоступен");
   byte[] buffer=new byte[8192];
   int n;
   while((n=stream.Read(buffer,0,buffer.Length))>0){
    if(data.Length+n>limit)throw new IOException("Превышен размер файла");
    data.Write(buffer,0,n);
   }
   return data.ToArray();
  }
 }
 static string Digest(byte[] bytes){
  using(var hash=SHA256.Create())return BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","");
 }
 static Version Newer(string manifest,out string digest){
  var parts=manifest.Trim().Split(' ');
  digest="";
  Version v;
  if(parts.Length!=2||!Version.TryParse(parts[0],out v)||v<=Build||v.Build<0||
    !System.Text.RegularExpressions.Regex.IsMatch(parts[1],"^[A-Fa-f0-9]{64}$"))return null;
  digest=parts[1].ToUpperInvariant();
  return v;
 }
 static bool CheckVersion(System.Threading.Mutex guard,bool manual=false){
  bool accepted=false;
  string temp=null;
  try{
   ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
   string digest;
   string manifest=System.Text.Encoding.ASCII.GetString(Fetch("update.txt",256,6500)).Trim();
   var version=Newer(manifest,out digest);
   if(version==null){
    if(manual){
     Version latest;
     string message=Version.TryParse(manifest.Split(' ')[0],out latest)&&latest<=Build?
      "Установлена актуальная версия "+Build.ToString(3):"Не удалось проверить файл версии на GitHub.";
     MessageBox.Show(message,"FishHUD");
    }
    return false;
   }
   accepted=MessageBox.Show("Есть обновление, обновить?\n\nFishHUD "+Build.ToString(3)+" → "+version.ToString(3),"FishHUD",MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes;
   if(!accepted)return false;
   var bytes=Fetch("updates/FishHUD-"+version.ToString(3)+".exe",16000000,15000);
   if(Digest(bytes)!=digest)throw new IOException("Контрольная сумма не совпадает.");
   string exe=Assembly.GetExecutingAssembly().Location;
   string backup=exe+"."+Guid.NewGuid().ToString("N")+".bak";
   temp=exe+"."+Guid.NewGuid().ToString("N")+".tmp";
   File.WriteAllBytes(temp,bytes);
   if(AssemblyName.GetAssemblyName(temp).Version!=version)throw new IOException("Версия файла не совпадает.");
   File.Move(exe,backup);
   try{
    File.Move(temp,exe);
    if(manual)foreach(int id in new[]{8,9,10,11})UnregisterHotKey(new System.Windows.Interop.WindowInteropHelper(hud).Handle,id);
    guard.ReleaseMutex();
    Process.Start(new ProcessStartInfo(exe,"--updated"){UseShellExecute=false});
   }catch{
    if(File.Exists(exe))File.Move(exe,temp);
    File.Move(backup,exe);
    if(manual)for(int i=8;i<=11;i++)RegisterHotKey(new System.Windows.Interop.WindowInteropHelper(hud).Handle,i,0x4006,111+i);
    throw;
   }
   return true;
  }catch(Exception ex){
   if(manual&&!accepted)MessageBox.Show("Не удалось связаться с GitHub.\n"+ex.Message,"FishHUD");
   if(accepted)MessageBox.Show("Обновление не установлено. Запускается текущая версия.\n"+ex.Message,"FishHUD");
   return false;
  }finally{if(temp!=null&&File.Exists(temp))try{File.Delete(temp);}catch(IOException){}}
 }
}


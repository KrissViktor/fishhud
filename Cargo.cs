using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Collections.Generic;
partial class Overlay {
 internal class Delivery {
  public string cargo,destination,rating;
  public int? fuel,timeBonus;
  public long? basePay,bonus;
  public int skill,xp;
 }
 static class CargoNet {
  internal static readonly string[] names;
  static readonly float[] weights;
  static CargoNet(){
   using(var s=typeof(Overlay).Assembly.GetManifestResourceStream("cargo.bin"))
   using(var r=new BinaryReader(s)){
    names=System.Text.Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32())).Split('\n');
    weights=new float[(s.Length-s.Position)/4];
    for(int i=0;i<weights.Length;i++)weights[i]=r.ReadSingle();
   }
  }
  internal static string Predict(Bitmap b,int y){
   int bias=64*1728;
   var h=new float[64];Array.Copy(weights,bias,h,0,64);
   int pos=0;
   for(int j=y-64;j<y+176;j+=10)for(int x=65;x<305;x+=10){
    var c=b.GetPixel(x,j);
    for(int k=0;k<64;k++){
     int i=1728*k+pos;h[k]+=(c.R*weights[i]+c.G*weights[i+1]+c.B*weights[i+2])/255;
    }
    pos+=3;
   }
   double[] scores=new double[names.Length];
   for(int i=0;i<names.Length;i++){
    scores[i]=weights[bias+64+64*names.Length+i];
    for(int j=0;j<64;j++)scores[i]+=Math.Max(0,h[j])*weights[bias+64+i*64+j];
   }
   double best=scores.Max();
   return scores.Sum(v=>Math.Exp(v-best))<1.12?names[Array.IndexOf(scores,best)]:null;
  }
 }
 static string WhiteText(Bitmap b,Rectangle r,int threshold,bool color){
  using(var a=new Bitmap(r.Width,r.Height)){
   for(int i=0;i<r.Width;i++)for(int j=0;j<r.Height;j++){
    var c=b.GetPixel(r.X+i,r.Y+j);
    a.SetPixel(i,j,(color?Math.Max(c.R,c.G)>threshold:c.R>threshold)?Color.White:Color.Black);
   }
   return Fish.Read(a,new Rectangle(0,0,r.Width,r.Height),2).Trim();
  }
 }
 static Delivery Decode(Bitmap b,long pay,int skill,int xp){
  int y=TextRow(b,866,36,200,326);
  if(y<0)return null;
  var info=new Delivery{skill=skill,xp=xp};
  string header=Fish.Read(b,new Rectangle(45,126,855,103),2);
  var m=Regex.Match(header,"Груз\\s*[“”«\"](.+?)[“”»\"]",RegexOptions.IgnoreCase);
  var icon=CargoNet.Predict(b,y);
  info.cargo=m.Success?m.Groups[1].Value.Trim():icon;
  if(icon!=null&&info.cargo!=null&&info.cargo.Length==icon.Length&&
     info.cargo.ToLowerInvariant().Zip(icon.ToLowerInvariant(),(a,z)=>a!=z).Count(diff=>diff)<=1)info.cargo=icon;
  var place=Regex.Match(header,@"доставлен\s+в\s+(.+)$",RegexOptions.IgnoreCase);
  if(place.Success)info.destination=Regex.Replace(place.Groups[1].Value,@"\s*Груз\s+.*$","").Trim();
  else if(m.Success)info.destination=Regex.Replace(header.Remove(m.Index,m.Length),@"доставлен\s+в","",RegexOptions.IgnoreCase).Trim();
  string fuel=DigitNet.Read(b,784,y+84,94,42,1,3);
  if(fuel=="")fuel=Regex.Match(WhiteText(b,new Rectangle(770,y+80,140,48),155,false),@"\d+").Value;
  int n;if(int.TryParse(fuel,out n)&&n<=999)info.fuel=n;
  string rating=WhiteText(b,new Rectangle(290,y+205,380,54),115,true).ToUpperInvariant();
  if(Regex.IsMatch(rating,@"^[А-ЯЁ ]{3,25}$"))info.rating=rating;
  for(int row=0;row<2;row++){
   int total=TextRow(b,55,110,710,870);
   int cy=row==0?y+335:total>0?total-100:y+393,left=900;
   for(int x=580;x<900&&left==900;x++)for(int j=cy-16;j<cy+16;j++){
    var c=b.GetPixel(x,j);
    if(c.G-c.R>70){left=x;break;}
   }
   int start=left+(row==0?34:16);
   if(start>=902)continue;
   string digits=Digits(b,start,cy-20,906-start,40,true);
   var raw=WhiteText(b,new Rectangle(600,cy-21,303,42),100,true);
   string alt=Regex.Replace(raw,@"[^0-9]","");
   if(row==0&&alt==pay.ToString())digits=alt;
   if(row==1&&digits==""){
    using(var mask=new Bitmap(150,44)){
     for(int u=0;u<150;u++)for(int j=0;j<44;j++){
      var c=b.GetPixel(759+u,cy-22+j);
      mask.SetPixel(u,j,c.G-c.R>55?Color.White:Color.Black);
     }
     digits=DigitNet.Read(mask,Math.Max(0,start-759),0,906-Math.Max(start,759),44,1,2);
    }
    if(digits=="")digits=alt;
   }
   if(!int.TryParse(digits,out n))continue;
   if(row==0&&n>0&&n<=pay&&(n==pay||alt==digits&&n>pay/2)){info.basePay=n;info.bonus=pay-n;}
   if(row==1&&n<=skill)info.timeBonus=n;
  }
  return info;
 }
 internal static Delivery Details(string path,long pay,int skill,int xp){
  if(!File.Exists(path))return null;
  try{
   string cache=path+".cargo.json";
   var json=new System.Web.Script.Serialization.JavaScriptSerializer();
   if(File.Exists(cache)&&File.GetLastWriteTimeUtc(cache)>=File.GetLastWriteTimeUtc(path)){
    try{return json.Deserialize<Delivery>(File.ReadAllText(cache));}catch(Exception){}
   }
   using(var b=new Bitmap(path)){
    var d=Decode(b,pay,skill,xp);
    if(d!=null&&d.cargo!=null&&d.destination!=null)try{File.WriteAllText(cache,json.Serialize(d));}catch(IOException){}
    return d;
   }
  }catch(Exception e){Fish.RoadTrace("Разбор груза "+e.GetType().Name);return null;}
 }
 internal static int CargoTest(string dir){
  int i=0;
  var rows=new List<object>();
  foreach(string path in Directory.GetFiles(dir,"*.png").OrderBy(x=>x))using(var b=new Bitmap(path)){
   var p=Path.GetFileNameWithoutExtension(path).Split('_');
   var d=Decode(b,long.Parse(p[5]),int.Parse(p[3]),int.Parse(p[4]));
   if(d==null)return 1;
   using(var sha=System.Security.Cryptography.SHA256.Create())
    rows.Add(new {id="t"+p[1],sha=BitConverter.ToString(sha.ComputeHash(File.ReadAllBytes(path))).Replace("-","").ToLowerInvariant(),delivery=d});
   File.AppendAllText("cargo.log",i+++" "+d.cargo+" | "+d.destination+" | "+d.fuel+" "+d.rating+" "+d.basePay+"/"+p[5]+" "+d.timeBonus+"\n");
  }
  File.WriteAllText("delivery-export.json",new System.Web.Script.Serialization.JavaScriptSerializer().Serialize(rows));
  return 0;
 }
}

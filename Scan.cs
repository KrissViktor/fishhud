using System;
using System.IO;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Text.RegularExpressions;
using Windows.Media.Ocr;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;
using System.Runtime.InteropServices.WindowsRuntime;

partial class Fish {
 static T Wait<T>(Windows.Foundation.IAsyncOperation<T> op){
  while(op.Status==Windows.Foundation.AsyncStatus.Started)System.Threading.Thread.Sleep(2);
  return op.GetResults();
 }
 static OcrEngine engine;
 static string Read(Bitmap image,Rectangle rect){
  if(engine==null)engine=OcrEngine.TryCreateFromLanguage(new Language("ru-RU"));
  if(engine==null)throw new Exception("Установите распознавание текста Windows для русского языка");
  using(var crop=new Bitmap(rect.Width,rect.Height,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(crop))g.DrawImage(image,new Rectangle(0,0,crop.Width,crop.Height),rect,GraphicsUnit.Pixel);
   using(var stream=new MemoryStream()){
    crop.Save(stream,ImageFormat.Bmp);stream.Position=0;
    using(var input=new InMemoryRandomAccessStream()){
     var writer=new DataWriter(input);writer.WriteBytes(stream.ToArray()); Wait(writer.StoreAsync());writer.DetachStream();writer.Dispose();input.Seek(0);
     var decoder=Wait(BitmapDecoder.CreateAsync(input));
     using(var pixels=Wait(decoder.GetSoftwareBitmapAsync()))
      return Wait(engine.RecognizeAsync(pixels)).Text;
    }
   }
  }
 }
 static unsafe Rectangle Locate(Bitmap b){
  var d=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{
   for(int y=2;y<b.Height;y+=6){
    int* row=(int*)((byte*)d.Scan0+y*d.Stride);
    int start=0;
    for(int x=0;x<b.Width;x++){
     if((row[x]&0xffffff)==0x121212)continue;
     int width=x-start;
     if(width>b.Height*.19&&width<b.Height*.75){
      int cx=start+width/2,top=y;
      while(top>0&&(*(int*)((byte*)d.Scan0+(top-1)*d.Stride+cx*4)&0xffffff)==0x121212)top--;
      if(top+width/22>=b.Height){start=x+1;continue;}
      int* edge=(int*)((byte*)d.Scan0+(top+width/22)*d.Stride);
      int left=cx,right=cx;
      while(left>0&&(edge[left-1]&0xffffff)==0x121212)left--;
      while(right<b.Width&&(edge[right]&0xffffff)==0x121212)right++;
      if(right-left<width||right-left>width*1.08){start=x+1;continue;}
      width=right-left;
      int height=(int)Math.Round(width*971.0/858);
      if(y-top<width*.07&&top+height<=b.Height){
       int* bottom=(int*)((byte*)d.Scan0+(top+height-width/30)*d.Stride);
       if((bottom[cx]&0xffffff)==0x121212&&(bottom[start+width/5]&0xffffff)==0x121212)
        return new Rectangle(left,top,width,height);
      }
     }
     start=x+1;
    }
   }
   return Rectangle.Empty;
  }finally{b.UnlockBits(d);}
 }
 static string Field(Bitmap b,Rectangle r,int x,int y,int w,int h){
  double k=r.Width/858.0;
  return Read(b,new Rectangle(r.X+(int)(x*k),r.Y+(int)(y*k),(int)(w*k),(int)(h*k)));
 }

 static string Clean(string s){return s.ToLowerInvariant().Replace('ё','е').Trim();}
 static Catch ParseCard(Bitmap b,Rectangle r){
  if(!Clean(Field(b,r,40,40,465,80)).Contains("поймали рыбу"))return null;
  var line=Clean(Field(b,r,90,550,630,65));
  var m=Regex.Match(line,@"^(.+?)\s+(\d{1,4}(?:[.,]\d{1,3})?)$");
  if(!m.Success)return null;
  string name=prices.Keys.FirstOrDefault(x=>Clean(x)==m.Groups[1].Value);
  decimal kg;
  if(name==null||!Number(m.Groups[2].Value,out kg)||kg<=0||kg>9999)return null;
  string badge=Field(b,r,115,192,365,51);
  var label=Regex.Match(badge,@"[А-Яа-яЁё -]+?улов",RegexOptions.IgnoreCase);
  var kind=label.Success?label.Value.Trim():Regex.Replace(badge,@"[^А-Яа-яЁё -].*$","").Trim();
  var c=new Catch{Name=name,Rate=prices[name],Kind=kind.Length>2?kind:"Не распознано",Grams=(int)(kg*1000),Approx=true};
  var note=Clean(Read(b,new Rectangle(b.Width*1530/3840,b.Height*1930/2160,b.Width*780/3840,b.Height*140/2160)));
  var exact=Regex.Match(note,@"выловить\s+"+Regex.Escape(Clean(name))+@"\s+весом\s+в\s+(\d{1,7})\s*грам");
  int grams;
  if(int.TryParse(exact.Groups[1].Value,out grams)&&grams>0&&Math.Abs(grams-c.Grams)<10){
   c.Grams=grams;c.Approx=false;
  }
  return c;
 }
 static void SaveShot(Bitmap frame,Rectangle card,string path){
  int w=frame.Width,h=frame.Height;
  if(card.IsEmpty)card=new Rectangle(w*38/100,h*26/100,w*24/100,h*47/100);
  var chat=new Rectangle(w/100,h/80,w/5,h*42/100);
  using(var combined=new Bitmap(chat.Width+8+card.Width,Math.Max(chat.Height,card.Height))){
   using(var g=Graphics.FromImage(combined)){
    g.Clear(Color.FromArgb(18,18,18));
    g.DrawImage(frame,new Rectangle(0,0,chat.Width,chat.Height),chat,GraphicsUnit.Pixel);
    g.DrawImage(frame,new Rectangle(chat.Width+8,0,card.Width,card.Height),card,GraphicsUnit.Pixel);
   }
   combined.Save(path,ImageFormat.Jpeg);
  }
 }
 static void Probe(string path){
  using(var b=new Bitmap(path)){
   var original=Locate(b);
   SaveShot(b,original,"sample.jpg");
   if(original.IsEmpty)throw new Exception("Card missing");
   foreach(int offset in new[]{0,-421,537}){
    using(var shifted=new Bitmap(b.Width,b.Height)){
     using(var g=Graphics.FromImage(shifted)){
      g.DrawImageUnscaled(b,0,0);
      g.FillRectangle(Brushes.Gray,original);
      g.DrawImage(b,new Rectangle(original.X+offset,original.Y-offset/2,original.Width,original.Height),original,GraphicsUnit.Pixel);
     }
     var r=Locate(shifted);
     var c=ParseCard(shifted,r);
     if(c==null||c.Approx||r.X!=original.X+offset||r.Y!=original.Y-offset/2)throw new Exception("Shift failed");
     File.AppendAllText("probe.log",r+" "+c.Name+" "+c.Kind+" "+c.Weight+" "+c.Estimate+Environment.NewLine);
    }
   }
  }
 }
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
 static bool Game(){
  int pid;
  GetWindowThreadProcessId(GetForegroundWindow(),out pid);
  if(pid==0)return false;
  try{
   using(var p=System.Diagnostics.Process.GetProcessById(pid))
    return Regex.IsMatch(p.ProcessName,@"^(GTA5|GTA V|Majestic|ragemp|altv)",RegexOptions.IgnoreCase);
  }catch(ArgumentException){return false;}
 }
 static bool busy;
 static Catch current;
 static int missing;
 static async void Scan(object sender,EventArgs e){
  if(clearing||busy||panel!=null||!hud.IsVisible)return;
  busy=true;
  try{
   bool active=Game();
   Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=active?"●  Автозапись включена":"Ожидание игры";
   if(!active){if(current!=null)toast.Hide();return;}
   var size=System.Windows.Forms.Screen.PrimaryScreen.Bounds;
   Rectangle r=Rectangle.Empty;
   var at=DateTime.UtcNow;
   var previous=current;
   System.Collections.Generic.Dictionary<string,decimal> found=null;
   if(requested)cacheKey=null;
   if(at<statusUntil||requested)Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=requested?"Откройте лавку продажи":marketStatus;
   var c=await System.Threading.Tasks.Task.Run(delegate{
    using(var b=new Bitmap(size.Width,size.Height)){
     using(var g=Graphics.FromImage(b))g.CopyFromScreen(0,0,0,0,size.Size);
     found=Market(b,false);
     r=Locate(b);
     if(r.IsEmpty||previous!=null)return previous;
     var item=ParseCard(b,r);
     if(item!=null){
      item.At=at;item.Shot=Path.Combine(folder,Guid.NewGuid()+".jpg");
      SaveShot(b,r,item.Shot);
      Save(item);
     }
     return item;
    }
   });
   UpdateMarket(found);
   if(r.IsEmpty){
    if(++missing>=3&&current!=null){current=null;toast.Hide();}
    return;
   }
   missing=0;
   if(c==null){Get<System.Windows.Controls.TextBlock>(hud,"auto").Text="Не удалось прочитать · ручной ввод F8";return;}
   if(current==null){current=c;Add(c);Refresh();}
   if(!hud.IsVisible||panel!=null||!Game())return;
   Get<System.Windows.Controls.TextBlock>(toast,"info").Text=c.Name+"   ·   "+c.Weight+" г   ·   "+(c.Rate.HasValue?"≈ "+c.Estimate:"нет цены");
   double sw=System.Windows.SystemParameters.PrimaryScreenWidth,sh=System.Windows.SystemParameters.PrimaryScreenHeight;
   toast.Left=Math.Max(0,Math.Min(sw-toast.Width,(r.X+r.Width*.5)*sw/size.Width-toast.Width/2));
   toast.Top=r.Bottom*sh/size.Height+8;
   if(toast.Top>sh-85)toast.Top=Math.Max(0,r.Top*sh/size.Height-85);
   until=DateTime.UtcNow.AddSeconds(2);
   if(!toast.IsVisible)toast.Show();
  }catch(Exception ex){
   Get<System.Windows.Controls.TextBlock>(hud,"auto").Text="Ошибка автозаписи · F8 вручную";
   System.Diagnostics.Debug.WriteLine(ex);
  }finally{busy=false;}
 }
}





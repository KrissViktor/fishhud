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
 [ThreadStatic] static bool cardOcr;
 static bool directOcr=true;
 static string ReadPixels(Bitmap crop,bool ordered){
  var data=crop.LockBits(new Rectangle(0,0,crop.Width,crop.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  byte[] bytes;
  try{
   bytes=new byte[checked(crop.Width*crop.Height*4)];
   System.Runtime.InteropServices.Marshal.Copy(data.Scan0,bytes,0,bytes.Length);
  }finally{crop.UnlockBits(data);}
  IBuffer buffer;
  using(var writer=new DataWriter()){writer.WriteBytes(bytes);buffer=writer.DetachBuffer();}
  using(var pixels=SoftwareBitmap.CreateCopyFromBuffer(buffer,BitmapPixelFormat.Bgra8,crop.Width,crop.Height,BitmapAlphaMode.Ignore)){
   var ocr=Wait(engine.RecognizeAsync(pixels));
   return ordered?string.Join(" ",ocr.Lines.Where(l=>l.Words.Count>0).OrderBy(l=>l.Words[0].BoundingRect.Y).Select(l=>l.Text)):ocr.Text;
  }
 }
 internal static string Read(Bitmap image,Rectangle rect,int zoom=0,bool ordered=false){
  if(engine==null)engine=OcrEngine.TryCreateFromLanguage(new Language("ru-RU"));
  if(engine==null)throw new Exception("Установите распознавание текста Windows для русского языка");
  int factor=zoom>0?zoom:Math.Max(1,(int)Math.Round(2160.0/image.Height));
  using(var crop=new Bitmap(rect.Width*factor,rect.Height*factor,PixelFormat.Format32bppArgb)){
   using(var g=Graphics.FromImage(crop))g.DrawImage(image,new Rectangle(0,0,crop.Width,crop.Height),rect,GraphicsUnit.Pixel);
   if(cardOcr&&directOcr){
    try{return ReadPixels(crop,ordered);}
    catch(Exception ex){directOcr=false;RoadTrace("OCR буфер · "+ex.GetType().Name);}
   }
   using(var stream=new MemoryStream()){
    crop.Save(stream,ImageFormat.Bmp);stream.Position=0;
    using(var input=new InMemoryRandomAccessStream()){
     var writer=new DataWriter(input);writer.WriteBytes(stream.ToArray()); Wait(writer.StoreAsync());writer.DetachStream();writer.Dispose();input.Seek(0);
     var decoder=Wait(BitmapDecoder.CreateAsync(input));
     using(var pixels=Wait(decoder.GetSoftwareBitmapAsync()))
      {
       var ocr=Wait(engine.RecognizeAsync(pixels));
       if(!ordered)return ocr.Text;
       return string.Join(" ",ocr.Lines.Where(l=>l.Words.Count>0).OrderBy(l=>l.Words[0].BoundingRect.Y).Select(l=>l.Text));
      }
    }
   }
  }
 }
 static Rectangle Locate(Bitmap b){
  var r=Locate(b,false);
  return r.IsEmpty?Locate(b,true):r;
 }
 static bool Dark(int p,bool loose){
  if(!loose)return (p&0xffffff)==0x121212;
  return Math.Abs((p&255)-18)<=6&&Math.Abs(((p>>8)&255)-18)<=6&&Math.Abs(((p>>16)&255)-18)<=6;
 }
 static unsafe Rectangle Locate(Bitmap b,bool loose,bool center=false){
  var d=b.LockBits(new Rectangle(0,0,b.Width,b.Height),ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{
   int leftLimit=center?Math.Max(0,b.Width/2-b.Height*2/5):0;
   int rightLimit=b.Width-leftLimit;
   int end=center?b.Height/2:b.Height;
   for(int y=center?2+b.Height/60*6:2;y<end;y+=6){
    int* row=(int*)((byte*)d.Scan0+y*d.Stride);
    int start=leftLimit;
    for(int x=leftLimit;x<rightLimit;x++){
     if(Dark(row[x],loose))continue;
     int width=x-start;
     if(width>b.Height*.19&&width<b.Height*.75){
      int cx=start+width/2,top=y;
      while(top>0&&Dark(*(int*)((byte*)d.Scan0+(top-1)*d.Stride+cx*4),loose))top--;
      if(top+width/22>=b.Height){start=x+1;continue;}
      int* edge=(int*)((byte*)d.Scan0+(top+width/22)*d.Stride);
      int left=cx,right=cx;
      while(left>0&&Dark(edge[left-1],loose))left--;
      while(right<b.Width&&Dark(edge[right],loose))right++;
      if(right-left<width||right-left>width*1.08){start=x+1;continue;}
      width=right-left;
      int height=(int)Math.Round(width*971.0/858);
      if(y-top<width*.07&&top+height<=b.Height){
       int* bottom=(int*)((byte*)d.Scan0+(top+height-width/30)*d.Stride);
       if(Dark(bottom[cx],loose)&&Dark(bottom[left+width/5],loose))
        return new Rectangle(left,top,width,height);
      }
     }
     start=x+1;
    }
   }
   return Rectangle.Empty;
  }finally{b.UnlockBits(d);}
 }
 static string Field(Bitmap b,Rectangle r,int x,int y,int w,int h,int zoom=0){
  double k=r.Width/858.0;
  return Read(b,new Rectangle(r.X+(int)(x*k),r.Y+(int)(y*k),(int)(w*k),(int)(h*k)),zoom>0?zoom:k<.7?5:k<.9?2:1);
 }

 static string Clean(string s){return s.ToLowerInvariant().Replace('ё','е').Trim();}
 // Locate bright text bands inside the detected panel and split at the gap before the weight.
 static unsafe Rectangle[] FindText(Bitmap b,Rectangle r){
  var fields=new Rectangle[3];
  var data=b.LockBits(r,ImageLockMode.ReadOnly,PixelFormat.Format32bppArgb);
  try{
   int first=-1;
   var columns=new int[r.Width];
   for(int y=0;y<r.Height;y++){
    int count=0;
    byte* p=(byte*)data.Scan0+y*data.Stride;
    for(int x=0;x<r.Width;x++,p+=4){
     if(p[0]<195||p[1]<195||p[2]<195)continue;
     columns[x]++;count++;
    }
    if(count>0){if(first<0)first=y;continue;}
    if(first<0)continue;
    int h=y-first;
    int l=Array.FindIndex(columns,n=>n>0),end=Array.FindLastIndex(columns,n=>n>0);
    if(h>=r.Height*.012&&h<r.Height*.065){
     int pad=Math.Max(4,h/2);
     Func<int,int,Rectangle> box=(a,z)=>Rectangle.Intersect(r,new Rectangle(r.X+a-pad,r.Y+first-pad,z-a+1+2*pad,h+2*pad));
     if(first<r.Height*.15&&end-l>r.Width*.28)fields[0]=box(l,end);
     if(first>r.Height*.43&&first<r.Height*.76&&l<r.Width*.25&&end>r.Width*.74){
      int last=l,gap=0,split=l;
      for(int x=l+1;x<=end;x++)if(columns[x]>0){
       if(x-last>gap){gap=x-last;split=x;}
       last=x;
      }
      if(gap>r.Width*.08&&split>r.Width*.59){
       fields[1]=box(l,split-gap);fields[2]=box(split,end);
      }
     }
    }
    Array.Clear(columns,0,columns.Length);first=-1;
   }
  }finally{b.UnlockBits(data);}
  return fields;
 }
 static string WeightDigits(Bitmap b,Rectangle card,Rectangle field){
  const string pattern=@"^\d{1,4}\.\d{1,3}$";
  var value=TemplateNumber(b,field,pattern);
  if(value!=""||card.Width<700)return value;
  using(var small=new Bitmap(card.Width/2,card.Height/2)){
   var area=new Rectangle(0,0,small.Width,small.Height);
   using(var g=Graphics.FromImage(small))g.DrawImage(b,area,card,GraphicsUnit.Pixel);
   return TemplateNumber(small,FindText(small,area)[2],pattern);
  }
 }
 static Catch ParseCard(Bitmap b,Rectangle r){
  cardOcr=true;
  try{return ParseCardFields(b,r);}finally{cardOcr=false;}
 }
 static Catch ParseCardFields(Bitmap b,Rectangle r){
  var fields=FindText(b,r);
  int textScale=Math.Max(1,Math.Min(6,1800/r.Width));
  if((fields[0].IsEmpty||!Clean(Read(b,fields[0],textScale)).Contains("поймали рыбу"))&&!Clean(Field(b,r,40,40,465,80)).Contains("поймали рыбу"))return null;
  string name=null, compact=null, partialName=null;
  bool needsConfirmation=false;
  decimal kg=0;
  if(!fields[1].IsEmpty&&!fields[2].IsEmpty){
   var title=Clean(Read(b,fields[1],textScale));
   name=prices.Keys.FirstOrDefault(x=>Clean(x)==title);
   if(name!=null){
    string weight=WeightDigits(b,r,fields[2]);
    if(weight=="")weight=Read(b,fields[2],textScale).Trim();
    if(Regex.IsMatch(weight,@"^\d{1,4}[.,]\d{1,3}$"))Number(weight,out kg);
    else if(Regex.IsMatch(weight,@"^\d{3,5}$")&&Read(b,fields[2],textScale+1).Trim()==weight)compact=weight;
   }
  }
  if(kg==0&&compact==null)foreach(int zoom in new[]{0,3,4,2}){
   var line=Clean(Field(b,r,90,550,630,65,zoom));
   var m=Regex.Match(line,@"^(.+?)\s+(\d{1,4}[.,]\d{1,3}|\d{3,5})$");
   if(!m.Success)continue;
   string fish=prices.Keys.FirstOrDefault(x=>Clean(x)==m.Groups[1].Value);
   if(fish==null){
    string suffix=m.Groups[1].Value.Split(' ').Last();
    var matches=prices.Keys.Where(x=>suffix.Length>=4&&Clean(x).EndsWith(" "+suffix)).ToList();
    if(matches.Count==1)partialName=matches[0];
    continue;
   }
   name=fish;
   string weight=m.Groups[2].Value;
   if(weight.Contains(".")||weight.Contains(",")){
    if(Number(weight,out kg)&&kg>0)break;
   }else{
    // A small decimal point can vanish. Confirm digits in the weight-only crop.
    string digits=Field(b,r,605,550,115,65,4).Trim();
    if(digits.Replace(".","").Replace(",","")==weight){
     compact=weight;
     break;
    }
   }
  }
  if((name==null||kg==0)&&compact==null){
   // OCR can omit a word when the name and weight are far apart.
   foreach(int zoom in new[]{6,3,2}){
    var title=Clean(Field(b,r,90,550,465,65,zoom));
    var known=prices.Keys.FirstOrDefault(x=>Clean(x)==title);
    if(known!=null){name=known;break;}
   }
   if(name==null){name=partialName;needsConfirmation=true;}
   if(name==null)return null;
   string digits=null;
   foreach(int zoom in new[]{4,6,3}){
    var isolated=Field(b,r,605,550,115,65,zoom).Trim();
    if(Regex.IsMatch(isolated,@"^\d{1,4}[.,]\d{1,3}$")&&Number(isolated,out kg))break;
    if(!Regex.IsMatch(isolated,@"^\d{3,5}$"))continue;
    if(digits==isolated){compact=digits;break;}
    digits=isolated;
   }
  }
  if(compact!=null)kg=int.Parse(compact)/100m;
  if(name==null||kg<=0||kg>9999)return null;
  string badge=Field(b,r,115,192,365,51);
  var label=Regex.Match(badge,@"[А-Яа-яЁё -]+?улов",RegexOptions.IgnoreCase);
  if(r.Width<700){
   var small=Regex.Match(Field(b,r,115,187,190,65,2),@"[А-Яа-яЁё -]+?улов",RegexOptions.IgnoreCase);
   if(small.Success&&small.Value.Trim().Length>label.Value.Trim().Length)label=small;
  }
  var kind=label.Success?label.Value.Trim():Regex.Replace(badge,@"[^А-Яа-яЁё -].*$","").Trim();
  if(kind.Length>0)kind=char.ToUpper(kind[0])+kind.Substring(1);
  var c=new Catch{Name=name,Rate=prices[name],Kind=kind.Length>2?kind:"Не распознано",Grams=(int)(kg*1000),Approx=true};
  var note=Clean(Read(b,new Rectangle(b.Width*1530/3840,b.Height*1930/2160,b.Width*780/3840,b.Height*140/2160)));
  var exact=Regex.Match(note,@"выловить\s+"+Regex.Escape(Clean(name))+@"\s+весом\s+в\s+(\d{1,7})\s*грам");
  int grams;
  if(int.TryParse(exact.Groups[1].Value,out grams)&&grams>0&&Math.Abs(grams-c.Grams)<10){
   c.Grams=grams;c.Approx=false;
  }
  {
   int scale=b.Height<=1500?2:1;
   var region=layout.chat!=null?Zone(b,layout.chat):new Rectangle(b.Width/100,b.Height*6/100,b.Width*35/100,b.Height*44/100);
   var rawChat=Read(b,region,scale,true);if(!string.IsNullOrWhiteSpace(rawChat))chatAt=DateTime.UtcNow;
   if(c.Approx){
    int rawWeight=ChatWeight(rawChat,name,c.Grams);
    if(rawWeight>0){c.Grams=rawWeight;c.Approx=false;}
   }
   if(!c.Approx)MatchAlias(c,rawChat);
   if(c.Approx||c.Alias==null)using(var mask=ChatMask(b,region)){
    string filtered=Read(mask,new Rectangle(0,0,mask.Width,mask.Height),scale,true);
    int candidate=c.Approx?ChatWeight(filtered,name,c.Grams):c.Grams;
    if(candidate>0){
     c.Grams=candidate;c.Approx=false;
     MatchAlias(c,rawChat);
     if(c.Alias==null)MatchAlias(c,filtered);
    }
   }
   if(c.Approx&&c.Grams>=100)c.Grams=c.Grams/100*100;
  }
  return needsConfirmation&&c.Approx?null:c;
 }
 static unsafe Bitmap ChatMask(Bitmap b,Rectangle region){
  var mask=b.Clone(region,PixelFormat.Format32bppArgb);
  var data=mask.LockBits(new Rectangle(0,0,mask.Width,mask.Height),ImageLockMode.ReadWrite,PixelFormat.Format32bppArgb);
  try{
   for(int y=0;y<mask.Height;y++){
    byte* p=(byte*)data.Scan0+y*data.Stride;
    for(int x=0;x<mask.Width;x++,p+=4){
     int blue=p[0],green=p[1],red=p[2];
     int intensity=blue>red+5&&red>green+3&&blue>100?Math.Min(255,(blue-green)*6):0;
     p[0]=p[1]=p[2]=(byte)intensity;p[3]=255;
    }
   }
  }finally{mask.UnlockBits(data);}
  return mask;
 }
 static int ChatWeight(string text,string name,int expected){
  var line=Regex.Replace(Clean(text),@"\s+"," ");
  string pattern=@"\b"+Regex.Escape(Clean(name))+@"\s+[сc]\s+весом\s+(\d{1,7})\s*грам";
  int best=0,delta=50;
  foreach(Match match in Regex.Matches(line,pattern)){
   int value=int.Parse(match.Groups[1].Value);
   int diff=Math.Abs(value-expected);
   if(value>0&&diff<=delta){best=value;delta=diff;}
  }
  return best;
 }
 static void SaveShot(Bitmap frame,Rectangle card,string path){
  int w=frame.Width,h=frame.Height;
  if(card.IsEmpty)card=new Rectangle(w*38/100,h*26/100,w*24/100,h*47/100);
  var chat=new Rectangle(w/100,h/80,w*35/100,h*50/100);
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
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool GetClientRect(IntPtr window,out Rectangle client);
 [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr window,ref Point point);
 static Rectangle GameArea(IntPtr window){
  Rectangle client;
  var origin=new Point();
  // GetClientRect returns (0,0,width,height), excluding borders and the title bar.
  if(!GetClientRect(window,out client)||!ClientToScreen(window,ref origin)||client.Width<320||client.Height<240)return Rectangle.Empty;
  return new Rectangle(origin,client.Size);
 }
 static Bitmap CropGame(Bitmap screen,Rectangle bounds,Rectangle area){
  var crop=Rectangle.Intersect(bounds,area);
  crop.Offset(-bounds.Left,-bounds.Top);
  return screen.Clone(crop,PixelFormat.Format32bppArgb);
 }
 static readonly System.Collections.Generic.Queue<string> trace=new System.Collections.Generic.Queue<string>();
 static string lastTrace;
 static DateTime nextTrace;
 internal static void RoadTrace(string text){
  lock(trace){
   var now=DateTime.Now;
   if(lastTrace==text&&now<nextTrace)return;
   lastTrace=text;nextTrace=now.AddSeconds(5);
   if(trace.Count>=80)trace.Dequeue();
   trace.Enqueue(now.ToString("HH:mm:ss")+"  "+text);
  }
 }
 static DateTime nextScanError;
 static void ScanError(string stage,string size,Exception error){
  string detail=stage+" · "+size+" · "+error.GetType().Name+" "+error.HResult.ToString("X8");
  RoadTrace(detail);
  var now=DateTime.UtcNow;
  if(now<nextScanError)return;
  nextScanError=now.AddSeconds(5);
  try{
   string path=Path.Combine(folder,"scan-errors.log");
   if(File.Exists(path)&&new FileInfo(path).Length>262144)File.WriteAllText(path,"");
   File.AppendAllText(path,now.ToLocalTime().ToString("s")+" "+detail+Environment.NewLine);
  }catch(Exception logError){RoadTrace("Журнал "+logError.GetType().Name);}
 }
 static bool busy;
 static Catch current;
 static int missing;
 static DateTime nextWideFish;
 static string fishTiming="—";
 static bool FocusFish(DateTime now){
  return mode==0&&!waiting&&!requested&&now>=catchAt&&(now-catchAt).TotalMinutes<4&&Last.Live(now);
 }
 static async void Scan(object sender,EventArgs e){
  if(clearing||busy||panel!=null)return;
  busy=true;
  string stage="Поиск игры",size="—";
  bool noShot=false;
  double catchBottom=0;
  Action roadUpdate=null,assist=null;
  try{
   var window=FindGame();
   bool active=window!=IntPtr.Zero;

   if(!active||missing>0||current!=null||Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=="Ожидание игры")Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=active?"●  Автозапись включена":"Ожидание игры";
   if(!active){RoadTrace("Окно игры не найдено");EndCapture();marketLayer.Hide();return;}
   if(!OcrEngine.IsLanguageSupported(new Language("ru-RU"))){
    RoadTrace("Нет русского OCR Windows");Get<System.Windows.Controls.TextBlock>(hud,"auto").Text="Нет русского OCR Windows";
    return;
   }
   bool received=false;
   Rectangle r=Rectangle.Empty;
   var at=DateTime.UtcNow;
   var previousFrame=frameAt;
   string number=null;
   bool checkNumber=staticId==""&&at>=nextId;

   var previous=current;
   bool focus=FocusFish(at);
   var watch=System.Diagnostics.Stopwatch.StartNew();
   long captured=0,located=0,parsed=0;

   int generation=scanGeneration;
   bool scanning=mode==4;
   System.Collections.Generic.List<Listing> listings=null;
   if(scanning)LoadListingCatalog();
   bool? detectedPhone=null;
   System.Collections.Generic.Dictionary<string,int> buyer=null;
   System.Collections.Generic.Dictionary<string,decimal> found=null;
   if(requested)cacheKey=null;
   if(requested)Get<System.Windows.Controls.TextBlock>(hud,"auto").Text="Откройте лавку продажи";
   var c=await System.Threading.Tasks.Task.Run(delegate{
    stage="Захват кадра";
    using(var b=Capture(window)){
     if(b==null){RoadTrace("Нет нового кадра");return previous;}
     captured=watch.ElapsedMilliseconds;
     received=true;frameAt=DateTime.UtcNow;size=resolution=b.Width+" × "+b.Height;
     stage="Проверка интерфейса";
     if(scanning){
      if(!hidden&&listingCatalog!=null)listings=ReadListings(b,false,generation);
      return previous;
     }
     Catch item=null;
     bool fishing=mode==0;
     if(fishing){
      stage="Поиск карточки улова";
      if(focus&&previous==null&&at<nextWideFish){
       r=Locate(b,false,true);
       if(r.IsEmpty)r=Locate(b,true,true);
      }else{
       r=Locate(b);
       nextWideFish=at.AddSeconds(1.5);
      }
      located=watch.ElapsedMilliseconds;
      // Confirm dismissal on fresh frames without waiting for unrelated OCR.
      if(previous!=null){detectedPhone=Overlay.HasPhone(b);checkNumber=false;return previous;}
      if(!r.IsEmpty){
       detectedPhone=Overlay.HasPhone(b);
       if(detectedPhone.Value)return previous;
       stage="Распознавание улова";
       item=ParseCard(b,r);
       parsed=watch.ElapsedMilliseconds;
      }
      if(focus&&item==null){
       checkNumber=false;
       if(!detectedPhone.HasValue)detectedPhone=Overlay.HasPhone(b);
       return null;
      }
     }
     if(item==null){
      buyer=BuyerScan(b);
      if(buyer.Count>0){detectedPhone=false;return previous;}
      if(cacheKey=="buyer")cacheKey=null;
      detectedPhone=Overlay.HasPhone(b);
      if(detectedPhone.Value){RoadTrace("Обнаружен телефон");return previous;}

      bool dark;
      try{assist=InspectAssist(b,window);}catch(Exception err){lastHelp=err.GetType().Name;}
      roadUpdate=driver.CheckDelivery(b,out dark);
      if(roadUpdate!=null)return previous;
      if(mode!=0||waiting)roadUpdate=driver.CheckRoad(b,dark);
      if(checkNumber)number=ReadNumber(b);
      found=Market(b,false);
      stage="Поиск карточки улова";
      if(!fishing)r=Locate(b);
      if(r.IsEmpty){if(roadUpdate==null&&found==null)roadUpdate=driver.CheckRoad(b,dark);return previous;}
      if(previous!=null){if(roadUpdate==null&&found==null)roadUpdate=driver.CheckRoad(b,dark);return previous;}
      stage="Распознавание улова";
      if(!fishing){located=watch.ElapsedMilliseconds;item=ParseCard(b,r);parsed=watch.ElapsedMilliseconds;}
      if(roadUpdate==null&&item==null&&found==null)roadUpdate=driver.CheckRoad(b,dark);
     }else checkNumber=false;
     if(item!=null){
      item.At=at;item.Shot=Path.Combine(folder,Guid.NewGuid()+".jpg");
      stage="Запись улова";
      catchBottom=(double)r.Bottom/b.Height;
      Save(item);
      try{SaveShot(b,r,item.Shot);}
      catch(Exception shotError){noShot=true;ScanError("Снимок улова",size,shotError);}
     }
     return item;
    }
   });
   stage="Обновление панели";
   if(generation!=scanGeneration)return;
   if(scanning){
    Phone(false);
    if(!received||hidden||panel!=null){marketLayer.Hide();return;}
    PresentListings(listings);
    return;
   }
   if(!received){marketLayer.Hide();Get<System.Windows.Controls.TextBlock>(hud,"auto").Text="Ожидание кадра игры";return;}
   if(Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=="Ожидание кадра игры")Get<System.Windows.Controls.TextBlock>(hud,"auto").Text="●  Автозапись включена";
   if(detectedPhone.HasValue)Phone(detectedPhone.Value);
   if(phoneOpen)return;
   if(assist!=null)assist();
   if(roadUpdate!=null){var update=roadUpdate;roadUpdate=null;update();}
   if(checkNumber)nextId=at.AddSeconds(5);
   ConfirmNumber(number);
   UploadBuyer(buyer);
   BuyerStatus=BuyerMessage(buyer);
   ShowMarketMarks();
   if(found!=null&&found.Count>0)shopAt=DateTime.UtcNow;UpdateMarket(found);
   if(r.IsEmpty){
    if(++missing>=3&&current!=null){current=null;}
    return;
   }
   missing=0;
   if(c==null){Get<System.Windows.Controls.TextBlock>(hud,"auto").Text="Не прочитано · "+Shortcut(0);return;}
   if(current==null){
    fishTiming=(focus?"Фокус":"Обычный")+" · кадр "+captured+" · поиск "+(located-captured)+" · OCR "+(parsed-located)+" · запись и обработка "+(watch.ElapsedMilliseconds-parsed)+" мс"+
     (previousFrame==DateTime.MinValue?"":" · интервал кадров "+(frameAt-previousFrame).TotalMilliseconds.ToString("0")+" мс");
    catchAt=DateTime.UtcNow;if(mode!=3)Switch(0);current=c;Add(c);RebuildProfile();Refresh();if(mode==0)ShowReceipt(hud,CatchMessage(c),catchBottom);Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=noShot?"Улов записан без снимка":"●  Автозапись включена";}
  }catch(Exception ex){
   if(roadUpdate!=null)try{roadUpdate();}catch(Exception roadError){RoadTrace("Транспорт "+roadError.GetType().Name);}
   ScanError(stage,size,ex);
   Get<System.Windows.Controls.TextBlock>(hud,"auto").Text=stage+" · ошибка · "+Shortcut(0);
   System.Diagnostics.Debug.WriteLine(ex);
  }finally{busy=false;}
 }
}






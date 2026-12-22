using System;
using System.IO;
using System.Windows.Forms;
using System.Globalization;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
partial class Overlay {
 // Coordinates relative to the 960px delivery receipt.
 // Each row is a bit mask, most significant pixel on the left.
 static readonly int[][] rewardShapes={
 new int[]{17,1920,8176,16376,32764,63548,61470,127006,122895,122895,122895,122895,122895,122895,122895,122895,122910,61470,61502,30844,32764,16376,4064}, // 0
 new int[]{9,15,31,63,127,255,503,487,199,7,7,7,7,7,7,7,7,7,7,7,7,7}, // 1
 new int[]{16,960,8184,32764,65534,30750,8207,15,15,15,30,62,124,248,504,1008,1984,3968,16128,32256,65535,65535,65535}, // 2
 new int[]{15,992,8184,16382,32766,30751,8207,15,15,30,1022,2040,2040,2046,31,15,7,7,28687,31775,32766,16380,4088}, // 3
 new int[]{17,504,504,1016,2040,2040,3960,7800,7800,15480,14456,30840,61560,57464,131071,131071,131071,120,120,120,120,120}, // 4
 new int[]{15,32766,32766,32766,30720,30720,30720,30720,31216,32764,32766,32767,30751,15,15,15,15,12303,30783,32766,16380,8184}, // 5
 new int[]{17,960,8184,16380,32764,64536,61440,61440,122880,123328,126968,131068,131070,127038,122910,122895,122895,57374,61470,63550,32764,16376,8176}, // 6
 new int[]{16,65535,65535,65535,30,30,60,60,124,120,248,240,240,480,480,960,960,1984,1920,3968,3840,3840}, // 7
 new int[]{17,1984,16376,32764,65534,63550,127006,122910,61470,63550,32764,8176,8176,32764,63550,61470,122895,122895,127007,129086,65534,32764,8176}, // 8
 new int[]{17,1920,16368,32760,65532,63550,127006,122910,122895,122895,127007,63551,65535,32751,8143,15,30,30,62,28796,32760,32752,16352}, // 9
 };
 static string RewardDigits(Bitmap b,int x,int y,int w,int h){
 var mask=new bool[w,h];int start=-1;
 string value="";
 for(int i=0;i<=w;i++){
 bool ink=false;
 if(i<w)for(int j=0;j<h;j++){
 var c=b.GetPixel(x+i,y+j);
 if(c.G-c.R>85){mask[i,j]=true;ink=true;}
 }
 if(ink){if(start<0)start=i;continue;}
 if(start<0)continue;
 int top=h,bottom=-1;
 for(int u=start;u<i;u++)for(int v=0;v<h;v++)if(mask[u,v]){top=Math.Min(top,v);bottom=Math.Max(bottom,v);}
 int width=i-start,height=bottom-top+1;
 if(height<19||height>25||width<6||width>21)return "";
 int best=999,second=999,digit=-1;
 for(int d=0;d<10;d++){
 var shape=rewardShapes[d];
 if(Math.Abs(width-shape[0])>3)continue;
 int score=999;
 for(int dx=-1;dx<=1;dx++)for(int dy=-1;dy<=1;dy++){
 int error=0;
 for(int v=-1;v<=height;v++)for(int u=-1;u<=width;u++){
 int row=v+dy+1,col=shape[0]-1-u-dx;
 bool refInk=row>0&&row<shape.Length&&col>=0&&col<shape[0]&&(shape[row]&(1<<col))!=0;
 bool actual=u>=0&&u<width&&v>=0&&v<height&&mask[start+u,top+v];
 if(refInk!=actual)error++;
 }
 score=Math.Min(score,error);
 }
 if(score<best){second=best;best=score;digit=d;}else second=Math.Min(second,score);
 }
 if(best>65||second-best<12)return "";
 value+=digit;start=-1;
 }
 return value;
 }
 static string Digits(Bitmap b,int x,int y,int w,int h,bool green){
 if(green){
 string matched=RewardDigits(b,x,y,w,h);
 if(matched.Length>0&&matched.Length<=8)return matched;
 }
 using(var mask=new Bitmap(w,h)){
 for(int i=0;i<w;i++)for(int j=0;j<h;j++){
 var c=b.GetPixel(x+i,y+j);
 bool ink=green?c.G>100&&c.G-c.R>55:c.R>125;
 mask.SetPixel(i,j,ink?Color.White:Color.Black);
 }
 foreach(int scale in new[]{3,2,4,1}){
 bool repeat=w<=45;using(var big=new Bitmap(w*scale*(repeat?3:1)+40,h*scale+40))using(var g=Graphics.FromImage(big)){
 g.Clear(Color.Black);g.DrawImage(mask,20,20,w*scale,h*scale);
 if(repeat)for(int k=1;k<3;k++)g.DrawImage(mask,20+k*w*scale,20,w*scale,h*scale);string t=Regex.Replace(Recognize(big,true),@"\s","").Replace(',','.');
 if(repeat){if(t.Length!=3||t[0]!=t[1]||t[1]!=t[2])continue;t=t.Substring(0,1);}if(Regex.IsMatch(t,green?@"^[0-9]{1,8}$":@"^[0-9]{1,4}(\.[0-9]{1,2})?$"))return t;
 }}
 return "";
 }}
 // Locate the title, km suffix and total label independently.
 static int TextRow(Bitmap b,int x,int width,int start,int end){
 int first=-1,last=-1;
 for(int y=start;y<end;y++){
 int n=0;
 for(int i=x;i<x+width;i++)if(b.GetPixel(i,y).R>160)n++;
 if(n>=4){if(first<0)first=y;last=y;}
 else if(first>=0&&y-last>3){
 if(last-first>=9)return (first+last+1)/2;
 first=-1;
 }
 }
 return last-first>=9?(first+last+1)/2:-1;
 }
 static string Receipt(Bitmap b){
 int title=TextRow(b,55,320,0,100);
 int kmTop=TextRow(b,866,36,140,266)-23;
 int total=TextRow(b,55,110,650,810);
 if(title<0||kmTop<0||total<0||total+22>b.Height)return "";
 var labels=ReadPart(b,40,Math.Max(0,title-30),400,60);
 if(!labels.Contains("доставлен")){
  var titleArea=new Rectangle(40,Math.Max(0,title-30),400,60);
  if(!new[]{2,3}.Any(z=>Fish.Read(b,titleArea,z).ToLowerInvariant().Contains("доставлен")))return "";
 }
 var groups=new List<Rectangle>();
 int last=-100;
 for(int x=160;x<955;x++){
 int top=810,bottom=0;
 for(int y=total-20;y<total+20;y++){
 var c=b.GetPixel(x,y);
 if(c.G>100&&c.G-c.R>55){top=Math.Min(top,y);bottom=y;}
 }
 if(bottom==0)continue;
 var col=new Rectangle(x,top,1,bottom-top+1);
 if(x-last>4)groups.Add(col);
 else groups[groups.Count-1]=Rectangle.Union(groups.Last(),col);
 last=x;
 }
 var plus=groups.Where(r=>r.Height>=12&&r.Height<=18&&r.Width>=11).ToArray();
 if(plus.Length!=3)return "";
 var dollar=groups.FirstOrDefault(r=>r.Left>plus[2].Right);
 if(dollar.Height<23||dollar.Left>925)return "";
 string km=Digits(b,663,kmTop,199,40,false);
 if(km==""){
 int left=862,right=0;
 for(int x=663;x<862;x++)for(int y=kmTop;y<kmTop+40;y++)if(b.GetPixel(x,y).R>125){left=Math.Min(left,x);right=Math.Max(right,x);}
 if(right>=left&&right-left<19)km=Digits(b,left-3,kmTop,right-left+7,40,false);
 }
 {
 foreach(int zoom in new[]{1,2,3,4}){
 var raw=Fish.Read(b,new Rectangle(650,kmTop,265,48),zoom);
 var match=Regex.Match(raw,@"(\d{1,4}(?:[.,]\d{1,2})?)\s*[кk][мm]",RegexOptions.IgnoreCase);
 if(match.Success){km=match.Groups[1].Value.Replace(',','.');break;}
 }
 }
 string skill=Digits(b,plus[0].Right,total-22,plus[1].Left-plus[0].Right,44,true);
 if(skill=="")skill=Digits(b,plus[0].Right,total-22,45,44,true);
 string xp=Digits(b,plus[1].Right,total-22,plus[2].Left-plus[1].Right,44,true);
 if(xp=="")xp=Digits(b,plus[1].Right,total-22,45,44,true);
 if(xp==""){
 var glyphs=groups.Where(r=>r.X>=plus[1].Right&&r.Right<=plus[2].Left).ToArray();
 if(glyphs.Length>0){
 int left=glyphs.First().Left,right=glyphs.Last().Right;
 if(right-left<=21)xp=Digits(b,left-4,total-22,right-left+8,44,true);
 }}
 string pay=Digits(b,(dollar.Left+18),total-22,Math.Min(955,groups.Last().Right+6)-(dollar.Left+18),44,true);
 // Check small or touching digits independently of the green glyph masks.
 var amount=new Rectangle(dollar.Left+16,total-22,955-dollar.Left-16,44);
 if(amount.Width>0){
  string first=Regex.Replace(Fish.Read(b,amount,3),@"\s","");
  if(first!=pay&&Regex.IsMatch(first,@"^\d{1,8}$")&&first==Regex.Replace(Fish.Read(b,amount,4),@"\s",""))pay=first;
 }
 return string.Join("|",km,skill,xp,pay);
 }

 static IEnumerable<string> DurationCandidates(Bitmap panel,int y){
 yield return ReadPart(panel,660,y+29,255,40);
 foreach(int threshold in new[]{140,110,170})yield return ReadMaskedStrip(panel,660,y+28,255,48,threshold,2,1);
 yield return Fish.Read(panel,new Rectangle(770,y+23,145,60),2);
 }
 static int Duration(Bitmap panel){
 int y=TextRow(panel,866,36,200,326);
 if(y<0)return -1;
 foreach(string raw in DurationCandidates(panel,y)){
 string text=Regex.Replace(raw.ToLowerInvariant(),@"\s","");
 var m=Regex.Match(text,@"^(?:(\d{1,2})[чh])?(?:(\d{1,3})[мm])?(?:(\d{1,2})[сc])?$");
 if(!m.Success||text=="")continue;
 int seconds=int.Parse("0"+m.Groups[3].Value);
 return seconds>=60?-1:3600*int.Parse("0"+m.Groups[1].Value)+60*int.Parse("0"+m.Groups[2].Value)+seconds;
 }
 return -1;
 }
 static string Elapsed(IEnumerable<Trip> items){
 long sum=0;bool missing=false;
 foreach(var t in items){if(t.seconds<0)missing=true;else sum+=t.seconds;}
 if(missing&&sum==0)return "—";
 return string.Format("{0:00}:{1:00}:{2:00}",sum/3600,sum/60%60,sum%60)+(missing?"+":"");
 }
 class Trip {
 public int seconds=-1;
 public long session,time,skill,xp,pay;
 public decimal km;
 public string path;
 public static Trip Parse(string data){
 var p=data.Split('|');var t=new Trip();
 if(p.Length!=4||!decimal.TryParse(p[0],NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out t.km)
 ||!long.TryParse(p[1],out t.skill)||!long.TryParse(p[2],out t.xp)||!long.TryParse(p[3],out t.pay))return null;
 return t;
 }
 }
 readonly List<Trip> trips=new List<Trip>();
 string folder=Path.Combine(Fish.folder,"Trips");
 internal long session;
 bool tracking,latched;
 int absent;
 string note="";
 string StatePath{get{return Path.Combine(folder,"state.txt");}}
 void SaveTrips(){
 try{
 Directory.CreateDirectory(folder);
 File.WriteAllLines(StatePath,new[]{session.ToString(),tracking.ToString(),latched.ToString()});
 }catch(Exception){note="Ошибка записи состояния";}
 }
 void LoadTrips(){
 if(!Directory.Exists(folder))return;
 try{
 foreach(string file in Directory.GetFiles(folder,"*.png").Concat(Directory.GetFiles(folder,"*.trip").Select(p=>Path.ChangeExtension(p,"png"))).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x)){
 var p=Path.GetFileNameWithoutExtension(file).Split('_');
 if(p.Length!=6&&p.Length!=7)continue;
 var t=Trip.Parse(string.Join("|",p.Skip(2).Take(4)));
 if(t==null||!long.TryParse(p[0],out t.session)||!long.TryParse(p[1],out t.time)||t.time<0||t.time>DateTime.MaxValue.Ticks)continue;
 if(p.Length==6||!int.TryParse(p[6],out t.seconds)||t.seconds<0){
 try{using(var panel=new Bitmap(file))t.seconds=Duration(panel);}catch(Exception){t.seconds=-1;}
 }
 t.path=file;trips.Add(t);
 }
 if(File.Exists(StatePath)){
 var p=File.ReadAllLines(StatePath);
 if(p.Length==3){long.TryParse(p[0],out session);bool.TryParse(p[1],out tracking);bool.TryParse(p[2],out latched);}
 }
 Expire(DateTime.UtcNow.Ticks);
 }catch(Exception){note="Ошибка чтения истории";}
 }
 internal void ResetTrips(){session=0;note="";SaveTrips();Invalidate();}
 internal void Expire(long now){
 if(session!=0&&(trips.Count==0||now-trips.Last().time>=TimeSpan.TicksPerHour))ResetTrips();
 }
 internal void SaveReceipt(Bitmap panel,string data,int duration,int key){

 if(data=="")return;
 var t=Trip.Parse(data);
 if(t==null){var fields=data.Split('|');note="Не распознано · "+string.Join(", ",new[]{"км","навык","опыт","оплата"}.Where((name,i)=>fields[i]==""));Invalidate();return;}
 if(latched&&trips.Count>0){
  var last=trips.Last();
  if(last.km==t.km&&last.pay==t.pay&&last.skill==t.skill&&last.xp==t.xp&&
     (duration<0||last.seconds<0||last.seconds==duration)){
   savedReceipt=key;
   return;
  }
 }
 long now=DateTime.UtcNow.Ticks;Expire(now);
 t.time=now;t.session=session==0?now:session;
 t.seconds=duration;
 t.path=Path.Combine(folder,t.session+"_"+now+"_"+data.Replace('|','_')+"_"+t.seconds+".png");
 try{
 Directory.CreateDirectory(folder);
 panel.Save(t.path+".tmp",System.Drawing.Imaging.ImageFormat.Png);
 File.Move(t.path+".tmp",t.path);
 }catch(Exception){note="Ошибка записи отчёта";Invalidate();return;}
 Fish.RoadTrace("Рейс сохранён · "+t.km+" км · $"+t.pay);
 session=t.session;trips.Add(t);savedReceipt=key;latched=true;note="";SaveTrips();Invalidate();Fish.Switch(1);
 }
 void DrawTrips(){
  var list=trips.Where(t=>t.session==session).ToList();
  Set("pay","$ "+list.Sum(t=>t.pay).ToString("N0"));
  Set("trips","Рейсов "+list.Count+"   ·   "+list.Sum(t=>t.km)+" км   ·   "+Elapsed(list));
  Set("xp","Опыт "+list.Sum(t=>t.xp)+"   ·   Очки навыка "+list.Sum(t=>t.skill));
  Set("details",note!=""?note:"История рейсов    "+Fish.Shortcut(4));
 }
 static string Stamp(Trip t){return new DateTime(t.time,DateTimeKind.Utc).ToLocalTime().ToString("dd.MM.yy HH:mm:ss");}
 internal void History(){
 using(var f=new Form{Text="Сессии рейсов   ·   Нажмите на рейс для просмотра отчёта",ClientSize=new Size(1070,650),StartPosition=FormStartPosition.CenterScreen,TopMost=true}){
 var grid=new DataGridView{Dock=DockStyle.Fill,ReadOnly=true,RowHeadersVisible=false,AllowUserToAddRows=false,AllowUserToDeleteRows=false,SelectionMode=DataGridViewSelectionMode.FullRowSelect,MultiSelect=false,BackgroundColor=Color.White,Font=new Font("Segoe UI",10),ColumnHeadersHeight=38};
 grid.RowTemplate.Height=36;
 foreach(var title in new[]{"","Дата и время","Рейсы","Км","Опыт","Очки навыка","Заработок","В пути","Отчёт"}){
 int i=grid.Columns.Add("c"+grid.Columns.Count,title);
 grid.Columns[i].Width=new[]{42,185,75,72,78,130,132,121,172}[i];
 grid.Columns[i].SortMode=DataGridViewColumnSortMode.NotSortable;
 }
 var expanded=new HashSet<long>();
 Action fill=delegate{
 grid.Rows.Clear();
 foreach(var group in trips.GroupBy(t=>t.session).OrderByDescending(x=>x.Key)){
 bool open=expanded.Contains(group.Key);
 var row=grid.Rows[grid.Rows.Add(open?"−":"+",Stamp(group.First()),group.Count(),group.Sum(t=>t.km),group.Sum(t=>t.xp),group.Sum(t=>t.skill),"$ "+group.Sum(t=>t.pay).ToString("N0"),Elapsed(group),session==group.Key?"Текущая":"Завершена")];
 row.Tag=group.Key;row.DefaultCellStyle.BackColor=Fish.TableColor("Session",Color.FromArgb(43,82,92));
 if(open){int n=0;foreach(var t in group)grid.Rows[grid.Rows.Add("",Stamp(t),"№ "+(++n),t.km,t.xp,t.skill,"$ "+t.pay.ToString("N0"),Elapsed(new[]{t}),"Открыть снимок")].Tag=t;}
 }};
 grid.CellClick+=delegate(object sender,DataGridViewCellEventArgs e){
 if(e.RowIndex<0)return;
 var tag=grid.Rows[e.RowIndex].Tag;
 if(tag is long){long id=(long)tag;if(!expanded.Add(id))expanded.Remove(id);fill();return;}
 var t=(Trip)tag;
 if(!File.Exists(t.path)){MessageBox.Show(f,"Файл снимка отсутствует");return;}
 using(var image=new Bitmap(t.path))using(var preview=new Form{Text=Stamp(t),ClientSize=new Size(800,Math.Min(984,Screen.FromControl(f).WorkingArea.Height-80)),StartPosition=FormStartPosition.CenterParent,BackgroundImage=image,BackgroundImageLayout=ImageLayout.Zoom,BackColor=Color.Black})preview.ShowDialog(f);
 };
 Theme(f,grid);fill();f.Controls.Add(grid);f.ShowDialog();
 }}
}









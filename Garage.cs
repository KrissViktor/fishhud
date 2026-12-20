using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
partial class Overlay {

 static void Theme(Form form,DataGridView grid){
  form.BackColor=grid.BackgroundColor=Fish.TableColor("Canvas",Color.FromArgb(13,30,42));
  form.ForeColor=Color.White;
  grid.EnableHeadersVisualStyles=false;
  grid.BorderStyle=BorderStyle.None;grid.GridColor=form.BackColor;
  grid.DefaultCellStyle.BackColor=Fish.TableColor("Row",Color.FromArgb(24,46,61));
  grid.AlternatingRowsDefaultCellStyle.BackColor=Fish.TableColor("Stripe",Color.FromArgb(32,58,74));
  grid.DefaultCellStyle.ForeColor=Color.White;grid.DefaultCellStyle.SelectionBackColor=Fish.TableColor("Selection",Color.Teal);
  grid.ColumnHeadersDefaultCellStyle.BackColor=Fish.TableColor("Header",Color.FromArgb(45,73,88));
  grid.ColumnHeadersDefaultCellStyle.ForeColor=Fish.TableColor("Link",Color.Aquamarine);
  grid.RowTemplate.Height=32;
  foreach(Button b in form.Controls.OfType<Button>()){
   b.FlatStyle=FlatStyle.Flat;b.BackColor=Fish.TableColor("ButtonFill",Color.Aquamarine);b.ForeColor=Fish.TableColor("ButtonText",form.BackColor);
  }
 }
 string Title(Vehicle c){return c.name==""?"Авто №"+(cars.IndexOf(c)+1):c.name;}
 static double Cost(Vehicle a,Vehicle v){
 double d=Math.Max(0,v.odo-a.odo);
 double expected=a.km>=5?Math.Min(2,a.used/a.km)*d:0;
 double fuel=Math.Min(10,Math.Abs(a.litres-v.litres-expected));
 double age=a.seen==0?1:Math.Min(1,Math.Max(0,(DateTime.UtcNow.Ticks-a.seen)/(double)TimeSpan.TicksPerDay));
 return Math.Log(1+d)+fuel*.45+age;
 }
 static double Num(object value,double max){
 double n;
 if(!double.TryParse(Convert.ToString(value).Replace(',','.'),NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out n)||double.IsNaN(n)||n<0||n>max)throw new FormatException("Проверьте числовые поля.");
 return n;
 }
 static int Whole(object value,int max){
 double n=Num(value,max);if(n!=(int)n)throw new FormatException("Литры указываются целым числом.");return (int)n;
 }
 static Vehicle Combine(List<Vehicle> items){
 var first=items[0];var latest=items.OrderByDescending(c=>c.seen).ThenByDescending(c=>c.odo).First();
 if(items.Any(c=>c.capacity!=first.capacity))throw new FormatException("Объёмы баков различаются.");
 return new Vehicle{name=first.name,capacity=first.capacity,litres=latest.litres,odo=latest.odo,seen=latest.seen,plate=items.Select(c=>c.plate).FirstOrDefault(p=>p!="")??"",used=items.Sum(c=>c.used),km=items.Sum(c=>c.km),seconds=items.Sum(c=>c.seconds),pinned=items.Any(c=>c.pinned)};
 }
 internal void GarageTable(){
 
 try{
 LoadGarage();
 using(var f=new Form{Text="Расход топлива   /   Машины",TopMost=true,StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(1190,520),Font=new Font("Segoe UI",10)}){
 var grid=new DataGridView{Left=15,Top=62,Width=1160,Height=375,AllowUserToAddRows=false,AllowUserToDeleteRows=false,RowHeadersVisible=false,MultiSelect=true,SelectionMode=DataGridViewSelectionMode.FullRowSelect,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,BackgroundColor=Color.White,Anchor=AnchorStyles.Top|AnchorStyles.Bottom|AnchorStyles.Left|AnchorStyles.Right};
 f.Controls.Add(grid);
 f.Controls.Add(new Label{Left=15,Top=12,Width=1160,Height=46,Text="Двойной щелчок для правки. Закрепите одну машину на объём бака. Для объединения выделите строки с Ctrl. Расход пересчитается при сохранении."});
 foreach(var title in new[]{"Имя / номер","Бак, л","Остаток, л","Пробег, км","Путь, км","Минуты","Ушло, л","л/км","л/мин"})grid.Columns.Add(title,title);
 grid.Columns.Add(new DataGridViewCheckBoxColumn{HeaderText="Закрепить"});
 foreach(DataGridViewColumn col in grid.Columns)col.SortMode=DataGridViewColumnSortMode.NotSortable;
 grid.Columns[0].FillWeight=180;grid.Columns[7].ReadOnly=grid.Columns[8].ReadOnly=true;
 Action<Vehicle> add=c=>{
 int i=grid.Rows.Add(c.name==""&&cars.Contains(c)?Title(c):c.name,c.capacity,c.litres,c.odo,c.km.ToString("0.#####"),(c.seconds/60).ToString("0.######"),c.used,c.km>0?(c.used/c.km).ToString("F3"):"—",c.seconds>0?(60*c.used/c.seconds).ToString("F3"):"—",c.pinned);
 grid.Rows[i].Tag=c;
 };
 foreach(var c in cars)add(c);
 Func<DataGridViewRow,Vehicle> read=row=>{
 var a=row.Cells;var old=(Vehicle)row.Tag;
 var v=new Vehicle{name=Convert.ToString(a[0].Value).Trim(),capacity=Whole(a[1].Value,9999),odo=Num(a[3].Value,9999999),km=Num(a[4].Value,9999999),seconds=60*Num(a[5].Value,99999999),used=Whole(a[6].Value,99999999),pinned=Convert.ToBoolean(a[9].Value),plate=old.plate,seen=old.seen};
 v.litres=Whole(a[2].Value,v.capacity);
 if(v.capacity<5||v.name.IndexOfAny(new[]{'|','\n','\r'})>=0)throw new FormatException("Проверьте имя и объём бака.");
 return v;
 };
 Action<string,int,Action> button=(label,x,fn)=>{
 var btn=new Button{Text=label,Left=x,Top=453,Width=265,Height=48,Anchor=AnchorStyles.Bottom|AnchorStyles.Left};
 btn.Click+=delegate{try{grid.EndEdit();fn();}catch(Exception ex){MessageBox.Show(f,ex.Message);}};f.Controls.Add(btn);
 };
 button("Добавить машину",15,()=>add(new Vehicle{name="Новое авто"}));
 button("Объединить выбранные",305,()=>{
 var rows=grid.SelectedRows.Cast<DataGridViewRow>().OrderBy(r=>r.Index).ToList();
 if(rows.Count<2)throw new FormatException("Выделите несколько строк с Ctrl.");
 var merged=Combine(rows.Select(read).ToList());
 foreach(var row in rows)grid.Rows.Remove(row);add(merged);
 });
 button("Отмена",610,()=>f.Close());
 button("Сохранить",910,()=>{
 var updated=grid.Rows.Cast<DataGridViewRow>().Select(read).ToList();
 if(updated.Where(c=>c.pinned).GroupBy(c=>c.capacity).Any(g=>g.Count()>1))throw new FormatException("Оставьте одну закреплённую машину на каждый объём бака.");
 if(File.Exists(garage))File.Copy(garage,garage+".bak",true);
 var original=cars.ToList();cars.Clear();cars.AddRange(updated);
 try{SaveGarage();}catch{cars.Clear();cars.AddRange(original);throw;}
 car=pending=null;lastDrive=0;f.Close();
 });
 Theme(f,grid);f.ShowDialog();
 }
 }finally{}
 }
}



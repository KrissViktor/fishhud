using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
partial class Overlay {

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
}

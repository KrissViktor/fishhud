using System;
using System.Drawing;
using System.IO;
using System.Text.RegularExpressions;
using System.Linq;
partial class Overlay {
 // CPU inference for training/gauges.py. Planar channels, zero padding, ReLU.
 static class GaugeNet {
  static readonly float[] weights;
  static GaugeNet(){
   using(var s=typeof(Overlay).Assembly.GetManifestResourceStream("gauges.bin"))
   using(var r=new BinaryReader(s)){
    weights=new float[s.Length/4];
    Buffer.BlockCopy(r.ReadBytes((int)s.Length),0,weights,0,(int)s.Length);
   }
  }
  static float[] Layer(float[] a,int n,int channels,int count,int k,int stride,int dilation,ref int offset){
   int m=n/stride, bias=offset+channels*count*k*k;
   var result=new float[m*m*count];
   for(int f=0;f<count;f++){
    int start=f*m*m;
    for(int i=start;i<start+m*m;i++)result[i]=weights[bias+f];
    for(int c=0;c<channels;c++)for(int j=0;j<k;j++)for(int i=0;i<k;i++){
     float factor=weights[offset++];
     int dy=(j-k/2)*dilation,dx=(i-k/2)*dilation;
     int left=Math.Max(0,(-dx+stride-1)/stride),right=Math.Min(m,(n-dx+stride-1)/stride);
     for(int y=Math.Max(0,(-dy+stride-1)/stride);y<m&&y*stride+dy<n;y++){
      int p=c*n*n+(y*stride+dy)*n+dx+left*stride;
      for(int q=start+y*m+left,end=start+y*m+right;q<end;q++,p+=stride)result[q]+=a[p]*factor;
     }
    }
   }
   offset=bias+count;
   if(count!=4)for(int i=0;i<result.Length;i++)if(result[i]<0)result[i]=0;
   return result;
  }
  internal static Point[] Locate(Bitmap frame,int width){
   var a=new float[25600];int offset=0;
   using(var b=new Bitmap(160,160)){
    using(var g=Graphics.FromImage(b)){
     g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
     g.DrawImage(frame,new Rectangle(0,0,160,160),new Rectangle(W-width,H-640,width,640),GraphicsUnit.Pixel);
    }
    for(int i=0;i<a.Length;i++){var c=b.GetPixel(i%160,i/160);a[i]=(299*c.R+587*c.G+114*c.B)/255000f;}
   }
   float mean=a.Average();for(int i=0;i<a.Length;i++)a[i]-=mean;
   a=Layer(a,160,1,12,5,2,1,ref offset);
   a=Layer(a,80,12,20,3,2,1,ref offset);
   a=Layer(a,40,20,24,3,1,1,ref offset);
   a=Layer(a,40,24,24,3,1,2,ref offset);
   a=Layer(a,40,24,24,3,1,4,ref offset);
   a=Layer(a,40,24,4,1,1,1,ref offset);
   var points=new Point[4];
   for(int f=0;f<4;f++){
    int best=-1;float score=6;
    for(int i=0;i<1600;i++)if(a[f*1600+i]>score){score=a[f*1600+i];best=i;}
    if(best>=0)points[f]=new Point(W-width+best%40*width/40,H-640+best/40*16);
   }
   return points;
  }
 }
 static Vehicle NeuralMeter(Bitmap b,bool test=false){
  foreach(int width in new[]{640,1152}){
   var p=GaugeNet.Locate(b,width);
   if(test)File.AppendAllText("gauge.log",string.Join(" ",p)+"\n");
   if(p.Take(3).Any(t=>t.IsEmpty))continue;
   bool wide=width==1152;
   if(Math.Abs(p[1].Y-p[2].Y)>25||p[2].X-p[1].X<30||p[2].X-p[1].X>140)continue;
   if(wide? p[1].X-p[0].X<250 : Math.Abs(p[0].X-p[1].X)>110)continue;
   int x=(p[1].X+p[2].X)/2,y=(p[1].Y+p[2].Y)/2;
   if(x<150||x>W-100||y>H-42||p[0].X<W-width+130||p[0].X>W-130||p[0].Y>H-60)continue;
   string fuel=Fish.Read(b,new Rectangle(x-148,y-36,Math.Min(296,W-x+148),72),2,true).Replace(" ","");
   if(!wide){
    int start=x-56;
    for(int z=1;z<=4;z++){
     var raw=Fish.Read(b,new Rectangle(start,y-26,123,42),z,true).Replace(" ","");
     raw=raw.Replace('О','0').Replace('O','0').Replace('о','0').Replace('o','0');
     if(test)File.AppendAllText("gauge.log",raw+";");
     if(Regex.IsMatch(raw,@"^\d{1,4}/\d{1,4}")){fuel=raw;break;}
    }
   }
   string speed=Fish.Read(b,new Rectangle(p[0].X-122,p[0].Y-57,244,114),2,true).Replace(" ","");
   if(test)File.AppendAllText("gauge.log",speed+" | "+fuel+"\n");
   var m=Regex.Match(fuel,@"(?<!\d)(\d{1,4})[/⁄](\d{1,4})(?!\d)");
   var s=Regex.Match(speed.ToUpperInvariant().Replace('O','0').Replace('О','0'),@"(?<!\d)(\d{1,3})(?!\d)");
   if(!m.Success||!s.Success)continue;
   int l=int.Parse(m.Groups[1].Value),cap=int.Parse(m.Groups[2].Value),v=int.Parse(s.Groups[1].Value);
   if(cap>=5&&cap<=5000&&l<=cap&&v<=500)return new Vehicle{capacity=cap,litres=l,speed=v,estimated=true};
  }
  return null;
 }
 static Vehicle ReadDashboard(Bitmap b,Bitmap a,bool dial,bool test){
  var value=dial?(Meter(a)??ClassicMeter(b)):(ClassicMeter(b)??Meter(a));
  return value??NeuralMeter(b,test);
 }
 internal static int GaugeTest(string path){
  using(var src=new Bitmap(path))using(var b=GaugeFrame(src))
  using(var a=b.Clone(new Rectangle(3400,1800,340,270),b.PixelFormat)){
   var v=ReadDashboard(b,a,DialVisible(b,a),true);
   File.AppendAllText("gauge.log",v==null?"missing\n":v.speed+" "+v.litres+"/"+v.capacity+" "+v.odo+"\n");
   return v==null?1:0;
  }
 }
}

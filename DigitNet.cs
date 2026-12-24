using System;
using System.IO;
using System.Drawing;
using System.Linq;
using System.Collections.Generic;
partial class Overlay {
 static class DigitNet {
  static readonly float[] weights=new float[192*48+48+480+10];
  static DigitNet(){
   using(var r=new BinaryReader(typeof(Overlay).Assembly.GetManifestResourceStream("digits.bin")))
    for(int i=0;i<weights.Length;i++)weights[i]=r.ReadSingle();
  }
  static int Predict(int[,] a,int l,int t,int w,int h,int threshold){
   var hidden=new float[48];
   Array.Copy(weights,9216,hidden,0,48);
   for(int j=0;j<16;j++)for(int i=0;i<12;i++)
    if(a[l+(2*i+1)*w/24,t+(2*j+1)*h/32]>threshold)
     for(int k=0;k<48;k++)hidden[k]+=weights[192*k+j*12+i];
   float best=-10000,next=best;int result=-1;
   for(int d=0;d<10;d++){
    float s=weights[9744+d];
    for(int k=0;k<48;k++)s+=Math.Max(0,hidden[k])*weights[9264+d*48+k];
    if(s>best){next=best;best=s;result=d;}else next=Math.Max(next,s);
   }
   return best-next>=1.6f?result:-1;
  }
  internal static string Read(Bitmap b,int x,int y,int w,int h,int min,int max){
   if(x<0||y<0||x+w>b.Width||y+h>b.Height)return "";
   var a=new int[w,h];
   for(int i=0;i<w;i++)for(int j=0;j<h;j++){
    var c=b.GetPixel(x+i,y+j);a[i,j]=Math.Min(c.R,Math.Min(c.G,c.B));
   }
   var votes=new List<string>();
   foreach(int threshold in new[]{235,220,205,190,175,160,145,130,115}){
    string s="";
    for(int i=0;i<w;i++){
     int l=i,t=h,d=-1;
     for(;i<w;i++){
      bool ink=false;
      for(int j=0;j<h;j++)if(a[i,j]>threshold){ink=true;t=Math.Min(t,j);d=Math.Max(d,j);}
      if(!ink)break;
     }
     if(d-t<h*.34)continue;
     if(i==w||l==0||i-l>1.1*(d-t+1)||i-l<3){s="";break;}
     int digit=Predict(a,l,t,i-l,d-t+1,threshold);
     if(digit<0){s="";break;}
     s+=digit;
    }
    if(s.Length>=min&&s.Length<=max)votes.Add(s);
   }
   var groups=votes.GroupBy(v=>v).OrderByDescending(g=>g.Count()).ToArray();
   return groups.Length>0&&groups[0].Count()>=2&&(groups.Length==1||groups[0].Count()>groups[1].Count())?groups[0].Key:"";
  }
 }
 static int RoundSpeed(Bitmap b,Bitmap a){
  int y=Divider(a);
  if(y<0)return -1;
  string digits=DigitNet.Read(b,3428,1800+y-106,195,118,1,3);
  int speed;
  if(int.TryParse(digits,out speed)&&speed<=500)return speed;
  return SpeedAt(b,3428,1800+y-106,195,118);
 }
}

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

using System.Text;
using System.Text.RegularExpressions;

partial class Fish {
 delegate bool VisitWindow(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(VisitWindow visit,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int size);
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

 static IntPtr target;
 static int targetPid;

 static bool GameProcess(string process){
  return Regex.IsMatch(process,@"^(GTA5(_Enhanced|_Legacy)?|GTA V|Majestic( Multiplayer)?|ragemp(_v)?|altv)$",RegexOptions.IgnoreCase);
 }
 static bool GameTitle(string title){
  return Regex.IsMatch(title,@"^(Majestic Multiplayer|Grand Theft Auto V|GTA V|GTA5|RAGE Multiplayer|alt:V)(\b|$)",RegexOptions.IgnoreCase);
 }
 static bool IsGameWindow(IntPtr hwnd,out int pid){
  GetWindowThreadProcessId(hwnd,out pid);
  if(pid==0||!IsWindowVisible(hwnd))return false;
  try{
   using(var p=System.Diagnostics.Process.GetProcessById(pid)){
    if(!GameProcess(p.ProcessName))return false;
    var name=new StringBuilder(256);
    GetWindowText(hwnd,name,name.Capacity);
    return GameTitle(name.ToString());
   }
  }catch(Exception){return false;}
 }
 static bool Game(){return target!=IntPtr.Zero&&GetForegroundWindow()==target;}
 static IntPtr FindGame(){
  int pid;
  if(target!=IntPtr.Zero&&IsGameWindow(target,out pid)&&pid==targetPid)return target;
  target=IntPtr.Zero;
  EnumWindows(delegate(IntPtr h,IntPtr unused){
   int id;
   if(!IsGameWindow(h,out id))return true;
   target=h;targetPid=id;return false;
  },IntPtr.Zero);
  return target;
 }

 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
 [DllImport("user32.dll")] static extern bool IsHungAppWindow(IntPtr window);
 static long previousFrame;
 static Bitmap Capture(IntPtr h){
  int pid;
  if(h==IntPtr.Zero||!IsGameWindow(h,out pid)||pid!=targetPid||IsHungAppWindow(h))return null;
  var old=SetThreadDpiAwarenessContext(new IntPtr(-4));
  Bitmap frame=null;
  try{
   Rectangle client;
   if(!GetClientRect(h,out client)||client.Width<320||client.Height<240)return null;
   frame=new Bitmap(client.Width,client.Height,PixelFormat.Format32bppRgb);
   using(var g=Graphics.FromImage(frame)){
    var dc=g.GetHdc();
    try{
     // PW_CLIENTONLY | PW_RENDERFULLCONTENT. Never sample the desktop.
     if(!PrintWindow(h,dc,3))return null;
    }finally{g.ReleaseHdc(dc);}
   }
   if(!IsGameWindow(h,out pid)||pid!=targetPid)return null;
   long hash=17;
   bool visible=false;
   for(int y=12;y<client.Height;y+=48)
    for(int x=12;x<client.Width;x+=48){
     var color=frame.GetPixel(x,y);
     if(color.R>32||color.G>32||color.B>32)visible=true;
     hash=unchecked(hash*31+color.ToArgb());
    }
   if(!visible||(IsIconic(h)&&previousFrame==hash))return null;
   previousFrame=hash;
   var result=frame;frame=null;return result;
  }finally{
   if(frame!=null)frame.Dispose();
   SetThreadDpiAwarenessContext(old);
  }
 }
}

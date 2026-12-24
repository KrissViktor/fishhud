using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.RegularExpressions;
using Windows.Graphics.Capture;
using Windows.Graphics.DirectX;
using Windows.Graphics.DirectX.Direct3D11;
using Windows.Graphics.Imaging;

partial class Fish {
 delegate bool VisitWindow(IntPtr hwnd,IntPtr data);
 [DllImport("user32.dll")] static extern bool EnumWindows(VisitWindow visit,IntPtr data);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr hwnd);
 [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder title,int size);
 [DllImport("user32.dll")] static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
 [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out Rectangle bounds,int bytes);
 static IntPtr target;
 static int targetPid;
 static WindowStream stream;
 static DateTime lastFrame;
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
 static void EndCapture(){
  if(stream!=null){stream.Dispose();stream=null;}
 }
 static bool legacyCapture=Environment.GetEnvironmentVariable("FISHHUD_USE_WGC")!="1";
 [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr window,IntPtr dc,uint flags);
 static Bitmap CaptureClient(IntPtr h){
  if(IsIconic(h)||GetForegroundWindow()!=h)return null;
  var area=GameArea(h);
  if(area.IsEmpty)return null;
  var image=new Bitmap(area.Width,area.Height,PixelFormat.Format32bppRgb);
  try{
   using(var g=Graphics.FromImage(image)){
    var dc=g.GetHdc();
    try{if(!PrintWindow(h,dc,3))return null;}
    finally{g.ReleaseHdc(dc);}
   }
   int pid;
   if(GetForegroundWindow()!=h||!IsGameWindow(h,out pid)||pid!=targetPid)return null;
   for(int y=8;y<area.Height;y+=32)for(int x=8;x<area.Width;x+=32){
    if((image.GetPixel(x,y).ToArgb()&0xe0e0e0)==0)continue;
    var result=image;image=null;return result;
   }
   return null;
  }finally{if(image!=null)image.Dispose();}
 }
 static bool OptionalCaptureSetting(string name,Action set){
  try{set();return true;}
  catch(Exception e){RoadTrace(name+" недоступно · "+e.GetType().Name);return false;}
 }
 static void TestCaptureSettings(){
  bool continued=false;
  if(OptionalCaptureSetting("test",delegate{throw new MissingMethodException();})||
     OptionalCaptureSetting("test",delegate{throw new UnauthorizedAccessException();}))throw new Exception("Border fallback");
  OptionalCaptureSetting("test",delegate{continued=true;});
  if(!continued||Capture(IntPtr.Zero)!=null)throw new Exception("Capture compatibility");
 }
 static Bitmap Capture(IntPtr h){
  int pid;
  if(h==IntPtr.Zero||!IsGameWindow(h,out pid)||pid!=targetPid){EndCapture();return null;}
  if(legacyCapture){
   var client=CaptureClient(h);
   RoadTrace(client==null?"Без рамки · нет кадра активной игры":"Без рамки · кадр получен");
   return client;
  }
  try{return CaptureStream(h,pid);}
  catch(BorderUnavailableException){
   legacyCapture=true;
   RoadTrace("Без рамки · захват активного окна игры");
   return CaptureClient(h);
  }
  catch(MissingMethodException e){
   ScanError("Захват окна Windows",e.Message.Replace('\r',' ').Replace('\n',' '),e);
   legacyCapture=true;
   RoadTrace("Резервный захват · окно игры должно быть активно");
   return CaptureClient(h);
  }
 }
 [MethodImpl(MethodImplOptions.NoInlining)]
 static Bitmap CaptureStream(IntPtr h,int pid){
  try{
   if(stream==null||stream.Handle!=h||stream.Pid!=pid){
    EndCapture();
    stream=new WindowStream(h,pid);lastFrame=DateTime.UtcNow;
   }
   var frame=stream.Read();
   if(frame!=null)lastFrame=DateTime.UtcNow;
   else if(!IsIconic(h)&&(DateTime.UtcNow-lastFrame).TotalSeconds>10){
    RoadTrace("Перезапуск захвата окна");
    EndCapture();
   }
   return frame;
  }catch{EndCapture();throw;}
 }
 [ComImport,Guid("3628E81B-3CAC-4C60-B7F4-23CE0E0C3356"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
 interface CaptureInterop{
  IntPtr CreateForWindow(IntPtr h,ref Guid iid);
 }
 [DllImport("d3d11.dll")] static extern int D3D11CreateDevice(IntPtr adapter,int type,IntPtr software,uint flags,IntPtr levels,int count,uint sdk,out IntPtr device,out int level,out IntPtr context);
 [DllImport("d3d11.dll")] static extern int CreateDirect3D11DeviceFromDXGIDevice(IntPtr dxgi,out IntPtr device);
 static IDirect3DDevice CreateDevice(){
  IntPtr d=IntPtr.Zero,ctx=IntPtr.Zero,dxgi=IntPtr.Zero,winrt=IntPtr.Zero;
  try{
   int level;
   Marshal.ThrowExceptionForHR(D3D11CreateDevice(IntPtr.Zero,1,IntPtr.Zero,32,IntPtr.Zero,0,7,out d,out level,out ctx));
   var iid=new Guid("54EC77FA-1377-44E6-8C32-88FD5F44C84C");
   Marshal.ThrowExceptionForHR(Marshal.QueryInterface(d,ref iid,out dxgi));
   Marshal.ThrowExceptionForHR(CreateDirect3D11DeviceFromDXGIDevice(dxgi,out winrt));
   return (IDirect3DDevice)Marshal.GetObjectForIUnknown(winrt);
  }finally{foreach(var p in new[]{winrt,dxgi,ctx,d})if(p!=IntPtr.Zero)Marshal.Release(p);}
 }
 sealed class BorderUnavailableException:Exception{}
 sealed class WindowStream:IDisposable{
  internal readonly IntPtr Handle;
  internal readonly int Pid;
  IDirect3DDevice device;
  Direct3D11CaptureFramePool pool;
  GraphicsCaptureSession session;
  GraphicsCaptureItem item;
  Windows.Graphics.SizeInt32 size;
  Rectangle crop;
  [ComImport,Guid("905A0FEF-BC53-11DF-8C49-001E4FC686DA"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
  interface BufferAccess{IntPtr Buffer();}
  Windows.Storage.Streams.Buffer pixels;
  TimeSpan last=TimeSpan.MinValue;
  const DirectXPixelFormat Format=DirectXPixelFormat.B8G8R8A8UIntNormalized;
  // Keep optional WinRT setters outside the constructor's JIT compilation unit.
  [MethodImpl(MethodImplOptions.NoInlining)]
  void HideCursor(){session.IsCursorCaptureEnabled=false;}
  [MethodImpl(MethodImplOptions.NoInlining)]
  void HideBorder(){
   session.IsBorderRequired=false;
   if(session.IsBorderRequired)throw new BorderUnavailableException();
  }
  internal WindowStream(IntPtr h,int pid){
   Handle=h;Pid=pid;
   var factory=(CaptureInterop)WindowsRuntimeMarshal.GetActivationFactory(typeof(GraphicsCaptureItem));
   var iid=new Guid("79C3F95B-31F7-4EC2-A464-632EF5D30760");
   var ptr=factory.CreateForWindow(h,ref iid);
   try{item=(GraphicsCaptureItem)Marshal.GetObjectForIUnknown(ptr);}finally{Marshal.Release(ptr);}
   try{
    size=item.Size;
    if(size.Width<1||size.Height<1)throw new InvalidOperationException("Окно игры ещё не готово");
    device=CreateDevice();
    pool=Direct3D11CaptureFramePool.CreateFreeThreaded(device,Format,2,size);
    session=pool.CreateCaptureSession(item);
    OptionalCaptureSetting("IsCursorCaptureEnabled",HideCursor);
    if(!OptionalCaptureSetting("IsBorderRequired",HideBorder))throw new BorderUnavailableException();
    UpdateCrop();
    session.StartCapture();
   }catch{Dispose();throw;}
  }
  void UpdateCrop(){
   if(IsIconic(Handle))return;
   Rectangle area;
   var old=SetThreadDpiAwarenessContext(new IntPtr(-4));
   try{area=GameArea(Handle);}finally{if(old!=IntPtr.Zero)SetThreadDpiAwarenessContext(old);}
   Rectangle outer;
   if(area.IsEmpty||DwmGetWindowAttribute(Handle,9,out outer,16)!=0)return;
   // DWM returns a RECT (right and bottom, not width and height).
   var rect=new Rectangle(area.X-outer.X,area.Y-outer.Y,area.Width,area.Height);
   if(new Rectangle(0,0,size.Width,size.Height).Contains(rect))crop=rect;
  }
  internal Bitmap Read(){
   var frame=pool.TryGetNextFrame();
   if(frame==null)return null;
   var newer=pool.TryGetNextFrame();
   if(newer!=null){frame.Dispose();frame=newer;}
   using(frame){
    var actual=frame.ContentSize;
    if(actual.Width<320||actual.Height<240)return null;
    if(actual.Width!=size.Width||actual.Height!=size.Height){
     size=actual;crop=Rectangle.Empty;
     pool.Recreate(device,Format,2,size);
     return null;
    }
    if(frame.SystemRelativeTime<=last)return null;
    last=frame.SystemRelativeTime;
    UpdateCrop();
    using(var copy=Wait(SoftwareBitmap.CreateCopyFromSurfaceAsync(frame.Surface))){
     uint bytes=checked((uint)(size.Width*size.Height*4));
     if(pixels==null||pixels.Capacity!=bytes)pixels=new Windows.Storage.Streams.Buffer(bytes);
     copy.CopyToBuffer(pixels);
     if(pixels.Length!=bytes)return null;
    }
    var ptr=((BufferAccess)(object)pixels).Buffer();
    bool lit=false;
    for(int i=0;i<pixels.Length;i+=4*997)if((Marshal.ReadInt32(ptr,i)&0xe0e0e0)!=0){lit=true;break;}
    if(!lit)return null;
    var r=crop.IsEmpty?new Rectangle(0,0,size.Width,size.Height):crop;
    using(var source=new Bitmap(size.Width,size.Height,size.Width*4,PixelFormat.Format32bppRgb,ptr))
     return source.Clone(r,PixelFormat.Format32bppArgb);
   }
  }
  public void Dispose(){
   if(session!=null)session.Dispose();
   if(pool!=null)pool.Dispose();
   if(device!=null)device.Dispose();
  }
 }
}

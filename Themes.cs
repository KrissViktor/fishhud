using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

partial class Fish {
 static int theme;
 static readonly string[] ThemeNames={"Классическая · бирюзовая","Majestic · чёрная с красным","Сиреневая ночь · фиолетовая"};
 static readonly Dictionary<string,string[]> Palette=new Dictionary<string,string[]>{
  {"Text",new[]{"#F4FAFF","#FFFFFF","#FCF8FF"}},
  {"ButtonFill",new[]{"#88EAD6","#EF185C","#CEB4FF"}},
  {"ButtonText",new[]{"#10252B","#FFFFFF","#221336"}},
  {"Edge",new[]{"#537C9AA5","#88B15A76","#888D73CC"}},
  {"Icon",new[]{"#71EAD1","#FF3878","#C6A1FF"}},
  {"Accent",new[]{"#85EFD6","#FF719E","#D6BCFF"}},
  {"Amount",new[]{"#87F0D4","#FF6294","#E1CAFF"}},
  {"Toast",new[]{"#88F1D9","#FF91B3","#E6D6FF"}},
  {"Hint",new[]{"#B3CCD7","#CCCCCC","#CDC3E9"}},
  {"Version",new[]{"#B3B7D4DC","#CCCCCCCC","#CCD9CEFF"}},
  {"Caption",new[]{"#ACC4D1","#CBCBCB","#C9BCE4"}},
  {"Secondary",new[]{"#BAD1DB","#DADADA","#DED3F0"}},
  {"Shortcut",new[]{"#A9C6D4","#D2D2D2","#CFC2E9"}},
  {"Divider",new[]{"#354C5E","#464646","#55456F"}},
  {"Action",new[]{"#254556","#383838","#4D366B"}},
  {"Canvas",new[]{"#132434","#131313","#171329"}},
  {"Row",new[]{"#192E3D","#202020","#241C3C"}},
  {"Stripe",new[]{"#203848","#2B2B2B","#30244A"}},
  {"Header",new[]{"#304959","#3A3336","#483663"}},
  {"Session",new[]{"#1D3742","#35222A","#3A2855"}},
  {"Link",new[]{"#7FFFD4","#FF86AC","#DCC5FF"}},
  {"Selection",new[]{"#008080","#B51146","#6C4599"}},
  {"Top",new[]{"#F215303A","#F2252325","#F2362458"}},
  {"Bottom",new[]{"#F309111F","#F30D0D0E","#F3131028"}},
 };
 static string ThemeFile{get{return Path.Combine(folder,"theme.txt");}}
 static int ReadTheme(){
  int n;
  try{return File.Exists(ThemeFile)&&int.TryParse(File.ReadAllText(ThemeFile),out n)&&n>=0&&n<ThemeNames.Length?n:0;}
  catch(IOException){return 0;}
  catch(UnauthorizedAccessException){return 0;}
 }
 static void WriteTheme(int n){
  File.WriteAllText(ThemeFile+".tmp",n.ToString());
  if(File.Exists(ThemeFile))File.Replace(ThemeFile+".tmp",ThemeFile,null);
  else File.Move(ThemeFile+".tmp",ThemeFile);
 }
 static Color Tone(string name){return (Color)ColorConverter.ConvertFromString(Palette[name][theme]);}
 static SolidColorBrush ThemeBrush(string name){return new SolidColorBrush(Tone(name));}
 internal static System.Drawing.Color TableColor(string name,System.Drawing.Color original){
  if(theme==0)return original;
  var c=Tone(name);
  return System.Drawing.Color.FromArgb(c.R,c.G,c.B);
 }
 static void StyleWindow(Window w,bool passive){
  if(w==null)return;
  foreach(string name in Palette.Keys)w.Resources["Hud"+name]=ThemeBrush(name);
  ((Border)w.Content).Background=new LinearGradientBrush(Tone("Top"),Tone("Bottom"),new Point(0,0),new Point(1,1)){Opacity=passive ? .95 : 1};
 }
 static void TestThemes(){
  panel=Settings();
  var picker=Get<ComboBox>(panel,"themeChoice");
  try{
   for(int i=0;i<ThemeNames.Length;i++){
    picker.SelectedIndex=i;
    WriteTheme(i);
    if(ReadTheme()!=i||theme!=i||
       Get<TextBlock>(hud,"sum").Foreground.ToString()!=Tone("Amount").ToString()||
       Get<TextBlock>(driver.ExistingCard,"tank").Foreground.ToString()!=Tone("Amount").ToString()||
       Get<Button>(panel,"ok").Background.ToString()!=Tone("ButtonFill").ToString())
     throw new Exception("Theme preview "+i);
   }
   panel.Close();
   if(theme!=0)throw new Exception("Theme cancel");
  }finally{File.Delete(ThemeFile);}
 }
 static void PreviewTheme(int index){
  if(theme==index)return;
  theme=index;
  StyleWindow(hud,true);StyleWindow(idle,true);StyleWindow(dealer,true);StyleWindow(rankingCard,true);
  if(driver!=null)StyleWindow(driver.ExistingCard,true);
  foreach(var item in new[]{hud,idle,dealer,rankingCard,driver==null?null:driver.ExistingCard})if(item!=null)((Border)item.Content).Background.Opacity=.95*layout.opacity/100d;
  if(panel!=null)StyleWindow(panel,false);
 }
}
partial class Overlay {
 internal Window ExistingCard{get{return card;}}
}

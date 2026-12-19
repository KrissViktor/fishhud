using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
partial class Fish {
 static string nickname="";
 static void MatchAlias(Catch c,string text){
  var matches=Regex.Matches(Regex.Replace(text,@"\s+"," "),
   @"(?:(?<stamp>\d\d:\d\d:\d\d)\]?\s+)?(?<nick>[A-Za-zА-Яа-яЁё]{2,20}[ _][A-Za-zА-Яа-яЁё]{2,20})\s+выловил[аи]?\s+"+Regex.Escape(Clean(c.Name))+@"\s+[сc]\s+весом\s+(?<g>\d+)\s*грам",RegexOptions.IgnoreCase);
  var candidates=matches.Cast<Match>().Where(m=>m.Groups["g"].Value==c.Grams.ToString()).ToList();
  if(candidates.Count!=1)return;
  var hit=candidates[0];
  c.Alias=Regex.Replace(hit.Groups["nick"].Value.Replace('_',' '),@"(?<=[A-Za-z])I(?=[a-z])","l");
  c.Alias=Regex.Replace(c.Alias,@"\b[a-z]",m=>m.Value.ToUpperInvariant());
  if(Regex.IsMatch(c.Alias,"[A-Za-z]")&&Regex.IsMatch(c.Alias,"[А-Яа-яЁё]")){c.Alias=null;return;}
  c.ChatStamp=hit.Groups["stamp"].Value;
 }
 static string Confirm(IEnumerable<Catch> history){
  var seen=new HashSet<string>();
  var recent=new Dictionary<string,DateTime>();
  string confirmed="",last="";
  int n=0;
  foreach(var c in history){
   if(string.IsNullOrEmpty(c.Alias)||c.Approx)continue;
   string key=c.Name+"|"+c.Grams;
   if(!string.IsNullOrEmpty(c.ChatStamp)&&!seen.Add(c.At.ToString("yyyyMMdd")+c.ChatStamp+key))continue;
   DateTime prev;
   if(recent.TryGetValue(key,out prev)&&c.At-prev<TimeSpan.FromMinutes(10))continue;
   recent[key]=c.At;
   n=string.Equals(last,c.Alias,StringComparison.OrdinalIgnoreCase)?n+1:1;
   last=c.Alias;
   if(n>=3)confirmed=last;
  }
  return confirmed;
 }
 static void RebuildProfile(){nickname=manual!=""?manual:Confirm(trips.SelectMany(t=>t));}
 static void ProfileTest(){
  var list=new List<Catch>();
  for(int i=0;i<6;i++){
   var c=new Catch{Name="Альбула",Grams=1597,At=DateTime.UtcNow.AddMinutes(11*i)};
   MatchAlias(c,"[20:01:00] Other Player выловил Альбула с весом 1601 грамм [20:02:0"+i+"] "+(i<3?"First Player":"New Player")+" выловила Альбула с весом 1597 грамм");
   list.Add(c);list.Add(c);
   if(Confirm(list)!=(i<2?"":i<5?"First Player":"New Player"))throw new Exception("Nickname confirmation");
  }
 }
}




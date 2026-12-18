using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
class Note {
 public string Name, File, Rel, Text; public DateTime Date;
 public Note(string name,string text,int days=0){Name=name;Rel=name+".md";Text=text;Date=DateTime.Today.AddDays(-days);}
}
class Piece {
 public Note Note; public int Line; public string Text; public double Score;
 public string Format(){return "【"+Note.Rel+" · 第 "+Line+" 行起】\n"+Text;}
}
class Vault {
 public string Root=@"E:\obsidian\1";
 public List<Note> All=new List<Note>();
 public int Skipped;
 public bool Demo;
 public void Load(){
  if(Demo){
   All=new List<Note>{
    new Note("日语语法 · のに 和 ので","雨が降っているのに、傘を持っていない。\nのに 表示前后两件事不符合通常预期。ので 表示原因。"),
    new Note("德语 B1 的口语练习计划","每周挑一个日常主题，录音复述。",1),
    new Note("插画构图与光影观察","缩小画面，观察第一眼看到的区域。",3),
    new Note("作品集首页设计草图","突出作品，弱化导航。",5),
    new Note("读书笔记 · 城市的尺度","从街道和步行者的观察出发。",8)
   };return;
  }
  if(!Directory.Exists(Path.Combine(Root,".obsidian")))throw new Exception("未找到仓库。请点左下角文件夹，选择 Obsidian 仓库。");
  if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)throw new Exception("请直接选择原始仓库目录。");
  var list=new List<Note>();var dirs=new Stack<string>();dirs.Push(Root);Skipped=0;
  while(dirs.Count>0){
   string dir=dirs.Pop();string[] entries;
   try{entries=Directory.GetFileSystemEntries(dir);}catch{Skipped++;continue;}
   foreach(string f in entries){
    string n=Path.GetFileName(f);
    if(n.StartsWith(".")||n=="node_modules"||Regex.IsMatch(n,@"^agents(\.override)?\.md$",RegexOptions.IgnoreCase))continue;
    try{
     FileAttributes a=File.GetAttributes(f);
     if((a&(FileAttributes.Hidden|FileAttributes.ReparsePoint|FileAttributes.System))!=0)continue;
     if((a&FileAttributes.Directory)!=0){dirs.Push(f);continue;}
     if(!n.EndsWith(".md",StringComparison.OrdinalIgnoreCase))continue;
     if(new FileInfo(f).Length>16*1024*1024){Skipped++;continue;}
     string text=File.ReadAllText(f,Encoding.UTF8).Replace("\r\n","\n").Replace('\r','\n');
     list.Add(new Note(Path.GetFileNameWithoutExtension(f),text){File=f,Rel=f.Substring(Root.TrimEnd('\\').Length+1),Date=File.GetLastWriteTime(f)});
    }catch{Skipped++;}
   }
  }
  All=list.OrderByDescending(x=>x.Date).ToList();
 }
 public static int Pos(string s,string q){return s.IndexOf(q,StringComparison.OrdinalIgnoreCase);}
 public List<Note> Search(string q){
  var terms=q.Trim().Split(new[]{' ','　','\t'},StringSplitOptions.RemoveEmptyEntries);
  return All.Where(n=>terms.All(k=>Pos(n.Rel,k)>=0||Pos(n.Text,k)>=0)).OrderByDescending(n=>terms.Count(k=>Pos(n.Name,k)>=0)).ToList();
 }
 static string[] Terms(string q){
  var terms=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(Match m in Regex.Matches(q,@"[\p{IsCJKUnifiedIdeographs}\u3040-\u30ff]+|[\p{L}\d]+")){
   var s=m.Value;
   if(s.Length<=36)terms.Add(s);
   if(s.Length>2 && s[0]>0x3000)for(int j=0;j<s.Length-1;j++)terms.Add(s.Substring(j,2));
  }
  return terms.Where(t=>t.Length>1||t[0]>0x3000).Take(40).ToArray();
 }
 public List<Piece> Select(string query,Note chosen){
  var terms=Terms(query);
  var groups=new List<List<Piece>>();
  foreach(Note n in chosen==null?All:new List<Note>{chosen}){
   if(n.Text.Trim().Length==0)continue;
   var candidates=new List<Piece>();int start=0,line=1;
   double boost=terms.Where(t=>Pos(n.Name,t)>=0).Sum(t=>(double)Math.Min(12,t.Length+1));
   while(start<n.Text.Length){
    int end=Math.Min(n.Text.Length,start+1250);
    if(end<n.Text.Length){
     int br=n.Text.LastIndexOf('\n',end-1,end-start);
     if(br>start+600)end=br+1;
     if(char.IsHighSurrogate(n.Text[end-1]))end--;
    }
    string raw=n.Text.Substring(start,end-start);
    var score=terms.Where(t=>Pos(raw,t)>=0).Sum(t=>(double)Math.Min(16,t.Length))+boost+(start==0?.1:0);
    if(raw.Trim().Length>0)candidates.Add(new Piece{Note=n,Text=raw.TrimEnd(),Line=line,Score=score});
    line+=raw.Count(c=>c=='\n');start=end;
   }
   if(candidates.Count>0)groups.Add(candidates.OrderByDescending(c=>c.Score).ToList());
  }
  var picked=new List<Piece>();
  if(groups.Count==0)return picked;
  var ranked=groups.OrderByDescending(g=>g[0].Score).ToList();
  var relevant=ranked.Where(g=>g[0].Score>=2).ToList();
  if(relevant.Count>0)ranked=relevant;
  foreach(var g in ranked.Take(8))picked.Add(g[0]);
  picked.AddRange(ranked.SelectMany(g=>g.Skip(1)).OrderByDescending(c=>c.Score).Take(8-picked.Count));
  return picked;
 }
}
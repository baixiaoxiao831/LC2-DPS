using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace LC2Dps;

public sealed class Point {
 public double Damage,Ice;
 public int Hits,Crits;
}
public sealed class Track {
 public string Name;
 public readonly Dictionary<int,Point> Data=new();
 public double Total;
 public Point At(int t){
    if(!Data.TryGetValue(t,out var p))Data[t]=p=new Point();
    return p;
 }
}
public sealed class Tape {
 public long Stamp=DateTime.Now.Ticks;
 public int End;
 public readonly Dictionary<string,Track> Team=new();
 public readonly List<(int time,string label,bool item)> Marks=new();
 public readonly HashSet<int> Combat=new();
 public bool HasData=>Team.Count>0;
 public const int Limit=86400;
 public void Mark(int t,string label,bool item=false){
    if(t<0||t>=Limit||string.IsNullOrWhiteSpace(label)||Marks.Count>=4096)return;
    Marks.Add((t,label,item));End=Math.Max(End,t);
 }
 public void Hit(int t,string key,string name,double damage,double ice,bool? crit){
    if(t<0||t>=Limit||!double.IsFinite(damage+ice)||damage<0||ice<0||damage+ice<=0)return;
    if(!Team.TryGetValue(key,out var row)){
        if(Team.Count>=128)return;
        Team[key]=row=new Track();
    }
    row.Name=name;row.Total+=damage;
    var point=row.At(t);point.Damage+=damage;point.Ice+=ice;
    if(crit.HasValue){point.Hits++;if(crit.Value)point.Crits++;}
    Combat.Add(t);End=Math.Max(t,End);
 }
 public Tape Snapshot(){
    using var buffer=new MemoryStream();
    Write(buffer);buffer.Position=0;return Read(buffer);
 }
 public void Write(Stream stream){
    using var b=new BinaryWriter(stream,System.Text.Encoding.UTF8,true);
    b.Write(0x4C433201);b.Write(Stamp);b.Write(End);b.Write(Team.Count);
    foreach(var entry in Team){
       b.Write(entry.Key);b.Write(entry.Value.Name);b.Write(entry.Value.Data.Count);
       foreach(var pair in entry.Value.Data){
          var p=pair.Value;b.Write(pair.Key);b.Write(p.Damage);b.Write(p.Ice);b.Write(p.Hits);b.Write(p.Crits);
       }
    }
    b.Write(Marks.Count);
    foreach(var m in Marks){b.Write(m.time);b.Write(m.label);b.Write(m.item);}
    b.Write(Combat.Count);foreach(int t in Combat)b.Write(t);
 }
 public static Tape Read(Stream stream){
    using var b=new BinaryReader(stream,System.Text.Encoding.UTF8,true);
    int Num(int max){int v=b.ReadInt32();return v>=0&&v<=max?v:throw new InvalidDataException();}
    if(b.ReadInt32()!=0x4C433201)throw new InvalidDataException();
    var a=new Tape{Stamp=new DateTime(b.ReadInt64()).Ticks,End=Num(Limit-1)};
    int count=Num(128);
    for(int i=0;i<count;i++){
       string key=b.ReadString(),name=b.ReadString();
       var tr=a.Team[key]=new Track{Name=name};
       for(int j=Num(Limit);j>0;j--){
          var p=tr.At(Num(a.End));p.Damage=b.ReadDouble();p.Ice=b.ReadDouble();
          if(!double.IsFinite(p.Damage+p.Ice)||p.Damage<0||p.Ice<0)throw new InvalidDataException();
          tr.Total+=p.Damage;p.Hits=Num(int.MaxValue);p.Crits=Num(p.Hits);
       }
    }
    for(int j=Num(4096);j>0;j--)a.Mark(Num(a.End),b.ReadString(),b.ReadBoolean());
    for(int j=Num(Limit);j>0;j--)a.Combat.Add(Num(a.End));
    if(!a.HasData)throw new InvalidDataException();
    a.JoinLegacyPartners();
    return a;
 }
 // Older files stored only Unity IDs and labels. Require distinct marked
 // levels for every fragment. The original file and human tracks stay intact.
 void JoinLegacyPartners(){
    var starts=Marks.Where(m=>!m.item&&m.label.StartsWith("第 ",StringComparison.Ordinal)
        &&m.label.EndsWith(" 关",StringComparison.Ordinal)&&m.label.Length>4
        &&int.TryParse(m.label[2..^2],out int n)&&n>0)
        .Select(m=>m.time).Distinct().OrderBy(t=>t).ToArray();
    if(starts.Length<2)return;
    int Stage(int time){
        int i=Array.BinarySearch(starts,time);
        return i>=0?i:~i-1;
    }
    var groups=Team.Where(e=>e.Key.StartsWith("A:",StringComparison.Ordinal)
        &&int.TryParse(e.Key.AsSpan(2),out _)&&e.Value.Data.Count>0)
        .GroupBy(e=>Sources.UniquePartner(e.Value.Name)).ToArray();
    foreach(var group in groups){
        if(group.Key==null||group.Count()<2)continue;
        var tracks=group.OrderBy(e=>e.Value.Data.Keys.Min()).ToArray();
        int previous=-1;
        bool ambiguous=false;
        foreach(var entry in tracks){
            if(Stage(entry.Value.Data.Keys.Min())<=previous){ambiguous=true;break;}
            previous=Stage(entry.Value.Data.Keys.Max());
        }
        if(ambiguous)continue;
        var first=tracks[0].Value;
        foreach(var entry in tracks.Skip(1)){
            foreach(var p in entry.Value.Data)first.Data.Add(p.Key,p.Value);
            first.Total+=entry.Value.Total;
            Team.Remove(entry.Key);
        }
    }
 }
 public static string[] Files(string dir)=>Directory.Exists(dir)?Directory.GetFiles(dir,"round-*.lc2r")
   .Where(f=>long.TryParse(Path.GetFileNameWithoutExtension(f).Substring(6),out _)).OrderByDescending(f=>f,StringComparer.Ordinal).ToArray():Array.Empty<string>();
 public void Save(string dir){
    if(!HasData)return;
    Directory.CreateDirectory(dir);
    var path=Path.Combine(dir,"round-"+Stamp+".lc2r");
    using(var f=File.Create(path+".tmp"))Write(f);
    File.Move(path+".tmp",path,true);
    foreach(var f in Files(dir).Skip(20))File.Delete(f);
 }
}
public sealed class Chart {
 public readonly List<(string key,string name,double[] values)> Lines=new();
 public readonly int[] Times;
 public readonly int[] Map;
 public Chart(Tape tape,int metric,bool skip){
    var times=new List<int>();Map=new int[tape.End+1];
    var marked=new HashSet<int>(tape.Marks.Select(m=>m.time));
    int last=-8;
    for(int t=0;t<=tape.End;t++){
       if(tape.Combat.Contains(t))last=t;
       if(!skip||t-last<=2||marked.Contains(t)||t==tape.End)times.Add(t);
       Map[t]=Math.Max(0,times.Count-1);
    }
    Times=times.ToArray();
    var totals=new double[Times.Length];
    foreach(var e in tape.Team.OrderByDescending(k=>k.Value.Total)){
       if(metric==3&&e.Key!=Ledger.Self)continue;
       double damage=0,ice=0,hits=0,crits=0;
       var v=new double[Times.Length];
       for(int i=0;i<v.Length;i++){
          double one=0;
          if(e.Value.Data.TryGetValue(Times[i],out var p)){
             one=p.Damage;damage+=one;ice+=p.Ice;hits+=p.Hits;crits+=p.Crits;
          }
          totals[i]+=damage;
          v[i]=metric switch{0=>one,1=>damage,2=>ice,3=>hits>0?100*crits/hits:double.NaN,_=>damage};
       }
       Lines.Add((e.Key,e.Value.Name,v));
    }
    if(metric==4)foreach(var l in Lines)for(int i=0;i<totals.Length;i++)l.values[i]=totals[i]>0?100*l.values[i]/totals[i]:0;
 }
}

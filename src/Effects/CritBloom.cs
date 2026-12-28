using System.Globalization;
using System;
using UnityEngine;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using static System.MathF;
namespace LC2Dps;

public static class BloomArt {
 public static int Rune(int id,string source)=>id switch{
    >=1500 and <=1503=>1,1510=>2,>=1520 and <=1532=>3,
    _=>source switch{"R"=>1,"G"=>2,"B"=>3,_=>0}
 };
 public static bool Valid(string s){
  if(string.IsNullOrEmpty(s)||s.Length>12)return false;
  int i=s[0]=='-'?1:0;
  if(i==s.Length)return false;
  for(;i<s.Length;i++)if(s[i]<'0'||s[i]>'9')return false;
  return true;
 }
 public static float ScreenHeight(int screen)=>Math.Clamp(screen/1080f*46f,34f,96f);
 public const int Size=72, Count=1;

 // Screen coordinates, top row first. Signed distance to a heart with rounded lobes.
 static float Heart(float x,float y){
  x=Abs(x)*.77f;y=.49f-y*.77f;
  if(x+y>1)return Sqrt((x-.25f)*(x-.25f)+(y-.75f)*(y-.75f))-.35355f;
  float t=.5f*Max(x+y,0);
  return Sqrt(Min(x*x+(y-1)*(y-1),(x-t)*(x-t)+(y-t)*(y-t)))*Sign(x-y);
 }
 static float Sat(float v)=>Math.Clamp(v,0f,1f);
 public static uint Pixel(int kind,int i,int j){
  float x=(i+.5f)*2/Size-1,y=(j+.5f)*2/Size-1;
  float rim=Abs(Heart(x*.91f-y*.14f,x*.14f+y*.91f)+.026f);
  float alpha=Sat((.061f-rim)*45);
  uint color=rim>.044f?0x923d65u:0xffa2c3u;
  return (color<<8)|(uint)(alpha*236);
 }
 public static float HeartSize(float width,float height)=>Min(Max(width*1.05f,height*1.95f),height*2.55f);
}
// Snapshot only. No pooled game objects survive a hit.
public sealed class BurstQueue {
 public const float Lifetime=.68f;
 public struct Entry {public float x,y,z,start; public string digits; public int rune;}
 public readonly Entry[] Items=new Entry[12];
 int next;
 public void Clear(){Array.Clear(Items,0,Items.Length);next=0;}
 public bool Add(float now,float damage,float x,float y,float z)=>Add(now,damage,x,y,z,0);
 public bool Add(float now,float damage,float x,float y,float z,int rune){
  if(!(damage>0)||!float.IsFinite(damage)||!float.IsFinite(now)||!float.IsFinite(x)||!float.IsFinite(y)||!float.IsFinite(z))return false;
  string digits=Max(1,Round(damage)).ToString("0",CultureInfo.InvariantCulture);
  if(!BloomArt.Valid(digits))return false;
  Items[next]=new Entry{x=x,y=y,z=z,start=now,digits=digits,rune=rune};
  next=(next+1)%Items.Length;
  return true;
 }
 public bool Active(float now){
  bool any=false;
  for(int i=0;i<Items.Length;i++){
   if(Items[i].digits==null)continue;
   float age=now-Items[i].start;
   if(age<0||age>=Lifetime)Items[i]=default;
   else any=true;
  }
  return any;
 }
}
internal static class CritBloom {
 internal static readonly BurstQueue Queue=new();
 // Do not use DrawTextureWithTexCoords. Its generated wrapper passes
 // an address of a managed reference as Internal_DrawTextureArguments.
 static readonly Texture2D[] glyphs=new Texture2D[11];
 static Texture2D heart;
 static readonly Texture2D[] red=new Texture2D[11],green=new Texture2D[11],blue=new Texture2D[11];
 static readonly Texture2D[] ink=new Texture2D[11],slash=new Texture2D[11];
 static void LoadSet(Texture2D[] set,string prefix){
  for(int i=0;i<11;i++){
   using var stream=typeof(CritBloom).Assembly.GetManifestResourceStream(prefix+(i==10?"Back":i.ToString())+".png");
   using var bytes=new System.IO.MemoryStream();stream.CopyTo(bytes);
   var tex=set[i]=new Texture2D(2,2,TextureFormat.RGBA32,false);
   if(!ImageConversion.LoadImage(tex,bytes.ToArray(),true)||tex.height<128||tex.width<128)throw new Exception("Bad crit resource");
   Configure(tex);
  }
 }
 static bool loaded;
 internal static bool Ready;
 static bool logged;
 internal static void ResetBursts()=>Queue.Clear();
 internal static bool TryShow(Vector3 pos,float change,int rune){
  if(!Ready || !heart || !(change<0) || !float.IsFinite(change))return false;
  var cam=Camera.main;
  if(!cam)return false;
  var p=cam.WorldToScreenPoint(pos);
  if(!(p.z>0)||!float.IsFinite(p.x)||!float.IsFinite(p.y)||p.x<0||p.x>Screen.width||p.y<0||p.y>Screen.height)return false;
  return Queue.Add(Time.time,-change,pos.x,pos.y,pos.z,rune);
 }
 internal static void Init(){
  try{
   for(int i=0;i<glyphs.Length;i++){
    using var stream=typeof(CritBloom).Assembly.GetManifestResourceStream($"digit{i}.png");
    using var bytes=new System.IO.MemoryStream();
    stream.CopyTo(bytes);
    var tex=glyphs[i]=new Texture2D(2,2,TextureFormat.RGBA32,false);
    if(!ImageConversion.LoadImage(tex,bytes.ToArray(),true)||tex.width!=112||tex.height!=128)
     throw new Exception("Invalid glyph "+i);
    Configure(tex);
   }
   const int n=BloomArt.Size;
   var pixels=new Il2CppStructArray<Color32>(n*n);
   for(int y=0;y<n;y++)for(int x=0;x<n;x++){
    uint v=BloomArt.Pixel(0,x,y);
    pixels[(n-1-y)*n+x]=new Color32((byte)(v>>24),(byte)(v>>16),(byte)(v>>8),(byte)v);
   }
   heart=new Texture2D(n,n,TextureFormat.RGBA32,false);
   heart.SetPixels32(pixels);heart.Apply(false,true);
   Configure(heart);
   LoadSet(ink,"ink");LoadSet(slash,"slash");
   LoadSet(red,"red");LoadSet(green,"green");LoadSet(blue,"blue");
   loaded=true;
   Plugin.Logger.LogInfo("Crit glyphs loaded; awaiting GUI repaint");
  }catch(Exception e){Dispose();Plugin.Fail("crit atlas",e);}
 }
 static void Configure(Texture2D tex){
  tex.hideFlags=HideFlags.HideAndDontSave;
  tex.wrapMode=TextureWrapMode.Clamp;
  tex.filterMode=FilterMode.Bilinear;
 }
 internal static void Dispose(){
  loaded=Ready=false;ResetBursts();
  if(heart)UnityEngine.Object.Destroy(heart);
  heart=null;
  for(int i=0;i<glyphs.Length;i++){
   if(glyphs[i])UnityEngine.Object.Destroy(glyphs[i]);
   glyphs[i]=null;
   if(ink[i])UnityEngine.Object.Destroy(ink[i]);
   if(slash[i])UnityEngine.Object.Destroy(slash[i]);
   ink[i]=slash[i]=null;
   foreach(var set in new[]{red,green,blue}){
    if(set[i])UnityEngine.Object.Destroy(set[i]);
    set[i]=null;
   }
  }
 }
 internal static void Draw(){
  try{
   if(!loaded||Event.current.type!=EventType.Repaint)return;
   if(!Ready){
    // Only take over after a complete transparent draw on the Unity GUI thread.
    var saved=GUI.color;
    try{
     GUI.color=new Color(1,1,1,0);
     var rect=new Rect(0,0,1,1);
     GUI.DrawTexture(rect,heart);
     foreach(var set in new[]{glyphs,ink,slash,red,green,blue})foreach(var glyph in set)GUI.DrawTexture(rect,glyph);
    }finally{GUI.color=saved;}
    Ready=true;
    Plugin.Logger.LogInfo("Crit repaint OK: three styles, separate textures");
    return;
   }
   if(!Plugin.Bloom.Value){ResetBursts();return;}
   int style=Plugin.CritStyle.Value;
   var common=style==2?ink:style==6?slash:glyphs;
   float now=Time.time;
   if(!Queue.Active(now))return;
   var cam=Camera.main;
   if(!cam||!heart)return;
   int depth=GUI.depth;var color=GUI.color;
   try{
    GUI.depth=-9900;
    float baseHeight=BloomArt.ScreenHeight(Screen.height);
    for(int i=0;i<Queue.Items.Length;i++){
     var b=Queue.Items[i];
     string s=b.digits;
     if(s==null)continue;
     var p=cam.WorldToScreenPoint(new Vector3(b.x,b.y,b.z));
     if(!float.IsFinite(p.x)||!float.IsFinite(p.y)||!(p.z>0))continue;
     float t=(now-b.start)/BurstQueue.Lifetime;
     float a=Math.Clamp((1-t)*3,0,1);
     float h=baseHeight*(1+.24f*Max(0,1-t*5));
     p.x+=h*((i%3)-1)*.45f*t;
     int rune=Plugin.RuneCrit.Value?b.rune:0;
     var active=rune switch{1=>red,2=>green,3=>blue,_=>common};
     float gw=h*(rune==1?1.02f:rune==2?.88f:rune==3?1.1f:style==2?1.02f:style==6?1.12f:.875f);
     float step=h*(rune==1?.735f:rune==2?.77f:rune==3?.78f:style==2?.72f:style==6?.73f:.63f),w=step*(s.Length-1)+gw;
     p.x=Math.Clamp(p.x,w*.5f,Max(w*.5f,Screen.width-w*.5f));
     float x=p.x-w*.5f,y=Math.Clamp(Screen.height-p.y-h*1.6f*t,h,Max(h,Screen.height-h));
     float side=BloomArt.HeartSize(w,h*.76f);
float bw=style==2?h*2.45f:style==6?Min(4*h,Max(2.35f*h,w*1.15f)):side;
     float bh=style==2?h*2.25f:style==6?1.96f*h:side;
     if(rune!=0){
      bw=Min(3.95f*h,Max(1.65f*h,w*1.1f));bh=.84f*h;
     }
     GUI.color=new Color(1,1,1,active==glyphs?a*.68f:a);
     GUI.DrawTexture(new Rect(p.x-bw/2,rune!=0?y+.32f*h:y-bh/2,bw,bh),active==glyphs?heart:active[10]);
     GUI.color=new Color(1,1,1,a);
     for(int j=0;j<s.Length;j++){
      int cell=s[j]=='-'?10:s[j]-'0';
      GUI.DrawTexture(new Rect(x+step*j,y-h/2,gw,h),active[cell]);
     }
     if(!logged){logged=true;Plugin.Logger.LogInfo($"First replacement drawn digits={s} routed={Plugin.Replacements}");}
    }
   }finally{GUI.depth=depth;GUI.color=color;}
  }catch(Exception e){loaded=Ready=false;ResetBursts();Plugin.Fail("crit overlay",e);}
 }
}

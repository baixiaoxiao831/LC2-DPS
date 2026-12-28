$ErrorActionPreference="Stop"
$d=Get-Content "$PSScriptRoot/../src/Meter/Dps.cs" -Raw
$c=Get-Content "$PSScriptRoot/../src/Effects/CritBloom.cs" -Raw
$hooks=$d.Substring($d.IndexOf("    public static void EnterWord"),$d.IndexOf("    internal static GamePauseUI pause")-$d.IndexOf("    public static void EnterWord"))
$queue=$c.Substring($c.IndexOf("public static class BloomArt"),$c.IndexOf("internal static class CritBloom")-$c.IndexOf("public static class BloomArt"))
$show=$c.Substring($c.IndexOf(" internal static bool TryShow"),$c.IndexOf(" internal static void Init")-$c.IndexOf(" internal static bool TryShow"))
$draw=$c.Substring($c.IndexOf(" internal static void Draw()"),$c.LastIndexOf('}')-$c.IndexOf(" internal static void Draw()")).Replace('Plugin.','')
Add-Type -TypeDefinition @"
using System;
using System.Globalization;
using static System.MathF;
$queue
public class RouteTest {
 public class Entity {public int Pointer;public static bool operator !(Entity e)=>e==null;}
 public class DisposeHitInfo {public Entity mAtker,mAtkerInHierarchy;public DisposeHitInfo mDamageInfo=>this;public bool mBeCrit;public object _baseDataCache=new object();public int mSpecialAttackType;public DisposeHitInfo mDamageSource=>this;public string mType="Other";}
 public class GlobalManager {public static GlobalManager PlayerMgr=new GlobalManager();public GlobalManager LocalPlayer=>this;public Entity OwnerHero=new Entity{Pointer=1};}
 public struct Vector3{public Vector3(float a,float b,float c){x=a;y=b;z=c;}public float x,y,z;}
 public class FloatingWordMgr{public enum FloatingWordType{Normal,Crit,Special,Custom}}
 static class Logger{public static void LogInfo(string x){}}
 static class Bloom{public static bool Value=true;}
 static class RuneCrit{public static bool Value=true;}
 static class CritStyle{public static int Value=1;}
 static class Screen{public static int width=1920,height=1080;}
 static class Time{public static float time=1;}
 class Camera{public static Camera main=new Camera(); public static bool operator !(Camera c)=>c==null;public Vector3 WorldToScreenPoint(Vector3 p)=>p;}
 enum EventType{Repaint}
 class Event{public static Event current=new Event();public EventType type=EventType.Repaint;}
 struct Rect{public Rect(float x,float y,float w,float h){if(!(w>0&&h>0))throw new Exception("rect");}}
 struct Color{public float alpha;public Color(float r,float g,float b,float a){alpha=a;}}
 static class GUI{
  public static int depth=123;
  public static Color color=new Color(1,1,1,1);
  public static string sequence="";
  public static void DrawTexture(Rect r,object tex){sequence+=tex is bool?"H":tex.ToString();}
 }
 static class CritBloom{
 public static bool Ready=false,loaded=true,heart=true;
 static bool logged;
 static readonly object[] glyphs={0,1,2,3,4,5,6,7,8,9,10},ink={"i0","i1","i2","i3","i4","i5","i6","i7","i8","i9","I"},slash={"s0","s1","s2","s3","s4","s5","s6","s7","s8","s9","S"};
 static readonly object[] red={"r0","r1","r2","r3","r4","r5","r6","r7","r8","r9","R"},green={"g0","g1","g2","g3","g4","g5","g6","g7","g8","g9","G"},blue={"b0","b1","b2","b3","b4","b5","b6","b7","b8","b9","B"};
 static void ResetBursts()=>Queue.Clear();
 $draw
 public static BurstQueue Queue=new BurstQueue();
 $show
 }
 static void Fail(string x,Exception e){throw e;}
 [ThreadStatic] static int personalCrit;
 static int displaySamples,critSamples,replacements;
 $hooks
 static void Route(int type,bool replace,float dmg=-158){
  bool result=false;
  bool original=ReplaceCrit(new Vector3{x=100,y=100,z=1},dmg,(FloatingWordMgr.FloatingWordType)type,ref result);
  if(original==replace||result!=replace)throw new Exception("bad routing "+type);
 }
 public static string Test(){
  var self=new DisposeHitInfo{mAtker=new Entity{Pointer=1},mBeCrit=true};
  var other=new DisposeHitInfo{mAtker=new Entity{Pointer=2},mBeCrit=true};
  EnterWord(self,out var cold);Route(1,false);LeaveWord(cold);
  CritBloom.Draw();
  if(!CritBloom.Ready||GUI.sequence!="H012345678910i0i1i2i3i4i5i6i7i8i9Is0s1s2s3s4s5s6s7s8s9Sr0r1r2r3r4r5r6r7r8r9Rg0g1g2g3g4g5g6g7g8g9Gb0b1b2b3b4b5b6b7b8b9B"||GUI.color.alpha!=1)throw new Exception("preflight");
  GUI.sequence="";
  for(int i=0;i<10000;i++){
   EnterWord(null,out var empty);Route(1,false);LeaveWord(empty);
   EnterWord(self,out var outer);
   EnterWord(other,out var inner);Route(1,false);LeaveWord(inner);
   Route(0,false);Route(2,false);Route(3,false);Route(1,false,50);Route(1,false,float.NaN);
   CritBloom.heart=false;Route(1,false);CritBloom.heart=true;
   Camera.main=null;Route(1,false);Camera.main=new Camera();
   Route(1,true);Route(1,false);LeaveWord(outer);Route(1,false);
  }
  if(replacements!=10000||CritBloom.Queue.Items[0].digits!="158")throw new Exception();
  CritBloom.Draw();
  if(GUI.sequence!=new string('X',12).Replace("X","H158")||GUI.depth!=123||GUI.color.alpha!=1)throw new Exception("render");
  foreach(var style in new[]{2,6,1}){
    CritStyle.Value=style;GUI.sequence="";CritBloom.Draw();
    string expected=style==2?"Ii1i5i8":style==6?"Ss1s5s8":"H158";
    if(GUI.sequence!=new string('X',12).Replace("X",expected))throw new Exception("switch "+style);
  }
  Bloom.Value=false;GUI.sequence="";CritBloom.Draw();
  if(GUI.sequence!=""||CritBloom.Queue.Active(Time.time))throw new Exception("toggle");
  Bloom.Value=true;
  EnterWord(self,out var again);Route(1,true);LeaveWord(again);
  Time.time+=1;GUI.sequence="";CritBloom.Draw();
  if(GUI.sequence!="")throw new Exception("expiry");
  CritBloom.Queue.Clear();
  void Word(int id,string source){
   self.mSpecialAttackType=id;self.mType=source;
   EnterWord(self,out var state);Route(1,true);LeaveWord(state);
  }
  Word(1500,"Other");Word(1510,"Other");Word(1532,"R");Word(0,"Other");Word(0,"B");
  GUI.sequence="";CritBloom.Draw();
  if(GUI.sequence!="Rr1r5r8Gg1g5g8Bb1b5b8H158Bb1b5b8")throw new Exception(GUI.sequence);
  RuneCrit.Value=false;Word(1520,"B");GUI.sequence="";CritBloom.Draw();
  if(GUI.sequence!=new string('X',6).Replace("X","H158"))throw new Exception("rune off");
  RuneCrit.Value=true;CritBloom.Queue.Clear();
  self.mSpecialAttackType=1501;EnterWord(self,out var redOuter);Word(1522,"B");Route(1,true);LeaveWord(redOuter);
  GUI.sequence="";CritBloom.Draw();if(GUI.sequence!="Bb1b5b8Rr1r5r8")throw new Exception("nested");
  return "PASS rune mixed, nested, fallback; styles 1/2/6, off/on, mocked repaint, H158 draw order, GUI restore, expiry, 10k nested scopes, normal, special, nonlocal, invalid, fallback, one replacement";
 }
}
"@
[RouteTest]::Test()

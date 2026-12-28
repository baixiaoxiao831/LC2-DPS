$ErrorActionPreference="Stop"
$s=Get-Content "$PSScriptRoot/../src/Meter/Placement.cs" -Raw
$s=$s.Substring($s.IndexOf("public readonly struct HudRect"))
$s=$s.Substring(0,$s.IndexOf(" static void Fill("))
$s=$s.Remove($s.IndexOf(" internal static void Open()"),$s.IndexOf(" static void Commit()")-$s.IndexOf(" internal static void Open()"))
$s=$s.Replace("static GameObject shield;","static bool shield;static void Close(){shield=false;drag=0;}")
$stub=@"
using System;
struct Rect(float x,float y,float w,float h){
 public bool Contains(Vector2 v)=>v.x>=x&&v.y>=y&&v.x<x+w&&v.y<y+h;
}
struct Vector2(float a,float b){
 public float x=a,y=b;
 public static Vector2 zero=>default;
 public float sqrMagnitude=>x*x+y*y;
 public static Vector2 operator+(Vector2 a,Vector2 b)=>new(a.x+b.x,a.y+b.y);
}
class Device{
 public Device leftButton=>this;public Device position=>this;public Device buttonEast=>this;public Device buttonSouth=>this;
 public Device dpad=>this;public Device leftStick=>this;public Device upArrowKey=>this;public Device downArrowKey=>this;
 public Device leftArrowKey=>this;public Device rightArrowKey=>this;public Device escapeKey=>this;public Device enterKey=>this;
 public bool wasPressedThisFrame,isPressed;public Vector2 point;public Vector2 ReadValue()=>point;
}
class Keyboard{public static Device current=>null;}
class Gamepad{public static Device current=>null;}
class Mouse{public static Device current=new();}
class Screen{public static int width=1920,height=1080;}
class Time{public static int frameCount=1;public static float unscaledDeltaTime=.016f;}
class Application{public static bool isFocused=true;}
class Plugin{ public static (bool Value,int dummy) Grip=(true,0);
 public static Plugin Scale=new(){Value=1},Right=new(){Value=26},Top=new(){Value=128};
 public float Value;public Plugin ConfigFile=>this;public bool SaveOnConfigSet=true;public int saved;public void Save(){saved++;}
}
"@
Add-Type -TypeDefinition ($stub+$s+@"
 public static string Run(){
   int count=0;
   foreach(float ww in new float[]{800,1280,1920,3440,3840})
   foreach(float hh in new float[]{600,720,1080,1440,2160})
   foreach(float h in new float[]{126,218,632})
   foreach(float sc in new float[]{.65f,1,1.5f})
   foreach(float x in new float[]{-100,26,1800,9999})
   foreach(float y in new float[]{-100,128,9999}){
      var q=new HudRect(ww,hh,h,sc,x,y);
      if(q.x<3||q.y<3||q.x+q.w>ww-2.9||q.y+q.h>hh-2.9)throw new Exception("clip");
      count++;
   }
   void Step(float x,float y,bool press,bool held,bool show=true){
      var m=Mouse.current;m.point=new(x,1080-y);m.wasPressedThisFrame=press;m.isPressed=held;
      Time.frameCount++;Tick(show,218);
   }
   shield=true;Read();Step(1500,160,true,true);Step(154,282,false,false);
   if(Bounds(218).x!=100||Bounds(218).y!=250)throw new Exception("move");
   Step(1260,1020,true,false);
   if(Active||Plugin.Scale.saved!=0||Bounds(218).x!=1446)throw new Exception("cancel");
   shield=true;Read();Step(1500,160,true,true);Step(154,282,false,false);Step(1400,1020,true,false);
   if(Active||Plugin.Scale.saved!=1||Bounds(218).x!=100)throw new Exception("save");
   Step(540,460,true,true);Step(900,460,false,true);
   if(Plugin.Scale.saved!=1)throw new Exception("disk writes");
   Step(900,460,false,false);
   if(Plugin.Scale.Value!=1.5f||Plugin.Scale.saved!=2)throw new Exception("resize");
   Step(766,570,true,true,false);Step(100,100,false,false);
   if(Plugin.Scale.saved!=2)throw new Exception("hidden");
   Step(766,570,true,true);Step(100,100,false,false);
   if(Plugin.Scale.Value!=.65f)throw new Exception("min");
   return "PASS "+count+" bounds, drag, cancel, save, live resize, single commit, hidden, min & max";
 }
}
public class LayoutTest{public static string Test()=>Placement.Run();}
"@)
[LayoutTest]::Test()

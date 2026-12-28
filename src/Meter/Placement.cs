using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Il2CppInterop.Runtime;
namespace LC2Dps;
public readonly struct HudRect {
 public readonly float x,y,k,w,h;
 public HudRect(float sw,float sh,float height,float scale,float right,float top){
    k=Math.Min(Math.Clamp(sh/1080,.77f,2.2f)*Math.Clamp(scale,.65f,1.5f),Math.Min((sh-8)/height,(sw-8)/448));
    w=k*448;h=k*height;
    x=Math.Clamp(sw-w-right*k,3,Math.Max(3,sw-w-3));
    y=Math.Clamp(top*k,3,Math.Max(3,sh-h-3));
 }
 public static float Resize(float start,float dx,float dy,float baseWidth,float baseHeight){
    float a=dx/baseWidth,b=dy/baseHeight;
    return Math.Clamp(start*(1+(Math.Abs(a)>Math.Abs(b)?a:b)),.65f,1.5f);
 }
}
internal static class Placement {
 static GameObject shield;
 static int frame=-1,closed=-1,drag;
 static float scale,right,top,px,py,start,sw,sh,originX,originY,mx,my;
 static HudRect initial;
 static Rect save,cancel,reset,bar;
 internal static bool Active=>shield;
 internal static bool Blocking=>Active||closed==Time.frameCount;
 static float W=>Screen.width;
 static float H=>Screen.height;
 internal static bool Hot;
 internal static HudRect Bounds(float height)=>Active||drag!=0?new(W,H,height,scale,right,top):new(W,H,height,Plugin.Scale.Value,Plugin.Right.Value,Plugin.Top.Value);
 static void Read(){scale=Math.Clamp(Plugin.Scale.Value,.65f,1.5f);right=Plugin.Right.Value;top=Plugin.Top.Value;}
 internal static void Open(){
    if(Active||Replay.Active)return;
    Read();drag=0;frame=Time.frameCount;
    try{
      shield=new GameObject("DPS placement",new Il2CppSystem.Type[]{Il2CppType.Of<RectTransform>()});
      var c=shield.AddComponent<Canvas>();c.renderMode=RenderMode.ScreenSpaceOverlay;c.sortingOrder=32760;
      shield.AddComponent<GraphicRaycaster>();
      var obj=new GameObject("Block settings",new Il2CppSystem.Type[]{Il2CppType.Of<RectTransform>()});
      var r=obj.transform.Cast<RectTransform>();r.SetParent(shield.transform,false);
      r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
      var bg=obj.AddComponent<Image>();bg.color=new Color(0,0,0,.01f);bg.raycastTarget=true;
    }catch(Exception e){Close();Plugin.Fail("layout",e);}
 }
 internal static void Close(){
    drag=0;Hot=false;
    if(shield){shield.SetActive(false);UnityEngine.Object.Destroy(shield);closed=Time.frameCount;}
    shield=null;
 }
 static void Commit(){
    var cfg=Plugin.Scale.ConfigFile;
    bool auto=cfg.SaveOnConfigSet;
    try{
       cfg.SaveOnConfigSet=false;
       Plugin.Scale.Value=scale;Plugin.Top.Value=top;Plugin.Right.Value=right;
       cfg.Save();
    }finally{cfg.SaveOnConfigSet=auto;}
 }
 static bool Over(Rect r)=>r.Contains(new Vector2(mx,my));
 static void Move(float x,float y,HudRect b){
    right=(W-b.w-Math.Clamp(x,3,W-b.w-3))/b.k;
    top=Math.Clamp(y,3,H-b.h-3)/b.k;
 }
 static void Toolbar(HudRect b){
    float s=Math.Min(W/780,H/560);s=Math.Min(s,1.5f);
    float x=(W-744*s)/2,y=b.y+b.h*.5f<H/2?H-72*s:12*s;
    bar=new Rect(x,y,744*s,60*s);
    save=new Rect(x+636*s,y+8*s,100*s,44*s);
    cancel=new Rect(x+536*s,y+8*s,92*s,44*s);
    reset=new Rect(x+436*s,y+8*s,92*s,44*s);
 }
 internal static void Tick(bool shown,float height){
    Hot=false;
    if(!Active&&(!shown||!Plugin.Grip.Value)||W<32||H<32||!Application.isFocused){drag=0;return;}
    if(Active&&frame==Time.frameCount)return;
    if(drag==0&&!Active)Read();
    var mouse=Mouse.current;var pad=Gamepad.current;var keys=Keyboard.current;
    if(mouse!=null){var p=mouse.position.ReadValue();mx=p.x;my=H-p.y;}else mx=my=-1;
    var b=Bounds(height);
    bool press=mouse?.leftButton.wasPressedThisFrame==true;
    if(Active){
       Toolbar(b);
       if(keys?.escapeKey.wasPressedThisFrame==true||pad?.buttonEast.wasPressedThisFrame==true||press&&Over(cancel)){Close();return;}
       if(keys?.enterKey.wasPressedThisFrame==true||pad?.buttonSouth.wasPressedThisFrame==true||press&&Over(save)){Commit();Close();return;}
       if(press&&Over(reset)){drag=0;scale=1;right=26;top=128;return;}
       if(drag==0){
          var v=pad?.leftStick.ReadValue()??Vector2.zero;
          var d=pad?.dpad.ReadValue()??Vector2.zero;
          v+=d;
          if(keys?.leftArrowKey.isPressed==true)v.x--;
          if(keys?.rightArrowKey.isPressed==true)v.x++;
          if(keys?.upArrowKey.isPressed==true)v.y++;
          if(keys?.downArrowKey.isPressed==true)v.y--;
          if(v.sqrMagnitude>.03f){float step=H*.55f*Math.Min(.05f,Time.unscaledDeltaTime);Move(b.x+v.x*step,b.y-v.y*step,b);}
       }
    }
    float grip=Math.Max(19,24*b.k);
    Hot=Over(new Rect(b.x+b.w-grip,b.y+b.h-grip,grip,grip))||drag==2;
    if(press&&drag==0&&(Hot||Active&&Over(new Rect(b.x,b.y,b.w,b.h)))){
       drag=Hot?2:1;px=mx;py=my;initial=b;start=scale;sw=W;sh=H;originX=b.x;originY=b.y;
    }
    if(drag==0)return;
    if(mouse==null||W!=sw||H!=sh){drag=0;return;}
    float dx=mx-px,dy=my-py;
    if(drag==1)Move(originX+dx,originY+dy,b);
    else{
       scale=HudRect.Resize(start,dx,dy,initial.w,initial.h);
       Move(originX,originY,Bounds(height));
    }
    if(!mouse.leftButton.isPressed){drag=0;if(!Active)Commit();}
 }
 static void Fill(Rect r,Color c){GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);}
 internal static void Draw(HudRect b,GUIStyle style){
    if(!Active&&!Plugin.Grip.Value)return;
    float g=Math.Max(19,24*b.k);
    var mint=new Color(.34f,.92f,.8f);var dark=new Color(.07f,.09f,.14f,.96f);
    float x=b.x+b.w-g,y=b.y+b.h-g;
    Fill(new Rect(x,y,g,g),Hot?mint:dark);
    for(int i=0;i<3;i++)Fill(new Rect(x+g*(.68f-.21f*i),y+g*(.24f+.21f*i),g*.095f,g*(.55f-.21f*i)),Hot?dark:mint);
    if(!Active&&!Hot)return;
    var old=style.alignment;int size=style.fontSize;
    try{
       style.alignment=TextAnchor.MiddleCenter;
       if(!Active){
         var hint=new Rect(x+g-156,y-31,156,29);Fill(hint,dark);GUI.color=mint;style.fontSize=14;
         GUI.Label(hint,drag==2?DpsText.T("大小  ","Size  ")+scale.ToString("P0"):DpsText.T("按住拖动调整大小","Drag to resize"),style);return;
       }
       Toolbar(b);float s=bar.height/60;
       style.fontSize=Math.Max(10,(int)(18*s));Fill(bar,dark);
       GUI.color=Color.white;
       string hintText=DpsText.T("拖动面板或用摇杆定位    右下角缩放   ","Drag or use stick • Resize at corner   ")+scale.ToString("P0");
       GUI.Label(new Rect(bar.x,bar.y,432*s,bar.height),hintText,style);
       void Button(Rect r,string title,bool primary=false){
          Fill(r,primary?mint:Over(r)?new Color(.39f,.27f,.37f):new Color(.19f,.2f,.28f));
          GUI.color=primary?dark:Color.white;GUI.Label(r,title,style);
       }
       Button(reset,DpsText.T("默认","Reset"));Button(cancel,DpsText.T("取消 B","Cancel B"));Button(save,DpsText.T("保存 A","Save A"),true);
    }finally{style.alignment=old;style.fontSize=size;}
 }
}

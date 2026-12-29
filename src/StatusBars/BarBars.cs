using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Configuration;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using CodeStage.AntiCheat.ObscuredTypes;
using LC2;
using UnityEngine;
using UnityEngine.UI;
using UObj=UnityEngine.Object;

namespace LC2ElementBars;
internal static class Plugin {
 internal static ConfigEntry<bool> bosses,elites,enabled;
 internal static ConfigEntry<bool>[] elements;
 internal static ConfigEntry<float> scale,offset;
 internal static BepInEx.Logging.ManualLogSource logger;
 internal static void Bind(ConfigFile config,BepInEx.Logging.ManualLogSource log){
  logger=log;
  ConfigFile old=null;
  string path=System.IO.Path.Combine(Paths.ConfigPath,"lc2.local.elementbars.cfg");
  try{
   if(System.IO.File.Exists(path))old=new ConfigFile(path,false){SaveOnConfigSet=false};
  }catch(Exception e){log.LogWarning(e.Message);}
  T Previous<T>(string key,T fallback){
   try{return old==null?fallback:old.Bind("Display",key,fallback,"Legacy").Value;}catch{return fallback;}
  }
  enabled=config.Bind("Bars","Enabled",true,"Show enemy bars");
  bosses=config.Bind("Bars","Boss",true,"Boss defense, elemental status resistance and buildup");
  elites=config.Bind("Bars","Elite",true,"Elite health and buildup");
  scale=config.Bind("Bars","Scale",1f,"Size multiplier");
  offset=config.Bind("Bars","BossOffset",4f,"Gap below boss HP");
  var migrated=config.Bind("Bars","Imported",false,"Legacy bar settings imported.");
  if(!migrated.Value){
    if(old!=null){
      enabled.Value=Previous("Enabled",true);
      elites.Value=!Previous("BossOnly",false);
      scale.Value=Math.Clamp(Previous("Scale",1f),.6f,2f);
      offset.Value=Math.Clamp(Previous("BossOffset",4f),-80,160);
    }
    migrated.Value=true;
  }
  elements=Array.ConvertAll(new[]{"Ice","Electric","Fire","Poison"},k=>config.Bind("Bars",k,true,"Show "+k+" status resistance and buildup"));
 }
}
public sealed class Overlay:MonoBehaviour {
 public Overlay(IntPtr ptr):base(ptr){}
 sealed class Target {
  public Monster unit;
  public BossSingleUI panel;
  public bool boss;
  public readonly float[] levels=new float[4];
  public BossStyle.Status defense;
  public bool hasDefense;
  public int rows;
  public float health;
 }
 static readonly AttrType[] kinds={AttrType.Ice,AttrType.Electric,AttrType.Fire,AttrType.Poison};
 readonly List<Target> tracked=new();
 readonly HashSet<int> seen=new();
 readonly int[] resist=new int[4];
 Il2CppStructArray<ObscuredFloat> scratch;
 Il2CppStructArray<Vector3> corners;

 float nextScan,nextSample;
 int errors;
 bool paused,defenseWarning;
 public void Update(){
  if(paused || !Plugin.enabled.Value)return;
  try{
   float now=Time.unscaledTime;
   if(now<nextSample)return;
   nextSample=now+.10f;
   if(now>=nextScan){ nextScan=now+.65f; Discover(); }
   foreach(var t in tracked){
    t.rows=0;t.health=0;t.hasDefense=false;Array.Clear(t.levels,0,4);
    try{Read(t);}catch(Exception e){t.rows=0; Warn(e);}
    if(paused)break;
   }
  }catch(Exception e){Warn(e);}
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void Warn(Exception e){
  if(++errors<=3)Plugin.logger.LogWarning(e.GetBaseException().Message);
  if(errors>=24){paused=true; Plugin.logger.LogWarning("Overlay paused after repeated errors.");}
 }
 void Discover(){
  tracked.Clear(); seen.Clear();
  scratch??=new Il2CppStructArray<ObscuredFloat>(16);
  corners??=new Il2CppStructArray<Vector3>(4);
  foreach(var obj in UObj.FindObjectsByType(Il2CppType.Of<BossSingleUI>(),FindObjectsSortMode.None)){
   var ui=obj.TryCast<BossSingleUI>();
   if(!ui || !ui.isActiveAndEnabled)continue;
   Monster m=ui._monster;
   if(!m)m=ui._boss;
   if(m && seen.Add(m.GetInstanceID()))Track(m,ui);
  }
  foreach(var obj in UObj.FindObjectsByType(Il2CppType.Of<Monster>(),FindObjectsSortMode.None)){
   var m=obj.TryCast<Monster>();
   if(!m || !seen.Add(m.GetInstanceID()))continue;
   Track(m,null);
   if(tracked.Count>=96)break;
  }
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void Track(Monster m,BossSingleUI panel){
  if(!m.isActiveAndEnabled)return;
  var data=m.RuntimeData;
  if(data==null)return;
  bool boss=data.IsBoss || m.TryCast<Boss>()!=null;
  if((!boss||Plugin.bosses.Value)&&Logic.Eligible(boss,data.IsElite,!Plugin.elites.Value))
   tracked.Add(new Target{unit=m,boss=boss,panel=panel});
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void WarnDefense(Exception e){
  if(defenseWarning)return;
  defenseWarning=true;
  Plugin.logger.LogWarning("Boss defense display unavailable: "+e.GetBaseException().Message);
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void ReadDefense(Target t,CreatureRuntimeData data){
  int mask=0;
  for(int i=0;i<4;i++){
   if(!Plugin.elements[i].Value)continue;
   mask|=1<<i;
   resist[i]=data.GetAttrTypeLevel(kinds[i]);
  }
  float rate=Logic.NetReduction(
   data.GetData(StatValueType.FinalReduceDmg,false),data.GetData(StatValueType.ReduceDmg,false),
   data.GetData(StatValueType.FinalDamageScale,false),data.GetData(StatValueType.TakeMoreDmg,false),
   CreatureRuntimeData.TotalMaxReduceDmgRate);
  float flat=data.GetData(StatValueType.ExReduceDmg,false);
  if(!float.IsFinite(rate)||!float.IsFinite(flat))return;
  t.defense??=new BossStyle.Status();
  float def=float.NaN;
  try{
   var agent=data.StatValueAgent;
   if(agent!=null&&!agent.IsDisposed)def=agent.GetFinalValue(StatValueType.Def);
  }catch(Exception e){WarnDefense(e);}
  t.defense.Sample(mask,resist,rate,(int)flat,def);
  t.hasDefense=true;
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void Read(Target t){
  if(!t.unit || !t.unit.isActiveAndEnabled)return;
  var data=t.unit.RuntimeData;
  if(data==null||data.IsNotMonster||data.GetCurrentHpValue()<=0)return;
  t.boss=data.IsBoss || t.unit.TryCast<Boss>()!=null;
  if(t.boss&&!Plugin.bosses.Value||!Logic.Eligible(t.boss,data.IsElite,!Plugin.elites.Value))return;
  if(!t.boss)t.health=EliteStyle.Health(data.GetCurrentHpValue(),data.GetMaxHpValue());
  else if(t.panel && t.panel.isActiveAndEnabled){
   // Immunity and zero buildup can both leave the counter dictionary empty.
   try{ReadDefense(t,data);}catch(Exception e){WarnDefense(e);}
  }
  var map=data._attrCounterDic;
  if(map==null||map.Count==0)return;
  for(int i=0;i<4;i++){
   t.levels[i]=0;
   if(!Plugin.elements[i].Value||!map.TryGetValue(kinds[i],out var bySource)||bySource==null)continue;
   int count=bySource.Count;
   if(count<1||count>128)continue;
   if(scratch.Length<count)scratch=new Il2CppStructArray<ObscuredFloat>(count);
   bySource.Values.CopyTo(scratch,0);
   float peak=0;
   for(int j=0;j<count;j++)peak=Logic.Peak(peak,scratch[j]);
   if(peak<=0)continue;
   float f=Logic.Fraction(peak,data.GetAttrCountLimit(kinds[i]));
   if(f<=0)continue;
   t.levels[i]=f;
   t.rows++;
  }
 }
 public void OnGUI(){
  if(paused||!Plugin.enabled.Value||LC2Dps.Placement.Active||LC2Dps.Replay.Active||Event.current.type!=EventType.Repaint||tracked.Count==0)return;
  var saved=GUI.color;
  try{
   float s=Math.Clamp(Screen.height/1080f,.8f,2f)*Math.Clamp(Plugin.scale.Value,.6f,2f);
   Camera cam=null;
   foreach(var t in tracked){
    if(!(t.boss?Plugin.bosses.Value:Plugin.elites.Value)||!t.unit||!t.unit.isActiveAndEnabled||
       (t.boss?t.rows==0&&!t.hasDefense:t.health<=0))continue;
    Image anchor=t.boss && t.panel && t.panel.isActiveAndEnabled?t.panel.ActiveHpBar:null;
    bool anchored=anchor && anchor.isActiveAndEnabled && anchor.canvas && anchor.canvas.isActiveAndEnabled;
    // Unanchored boss parts keep the old, buildup-only world-space fallback.
    bool header=t.hasDefense && anchored;
    if(t.boss&&!header&&t.rows==0)continue;
    int width=header?t.defense.TotalWidth(t.rows):t.boss?BossStyle.Width(t.rows):EliteStyle.Width;
    float height=header?BossStyle.StatusHeight(t.rows):t.boss?BossStyle.Height(t.rows):EliteStyle.Height(t.rows);
    float k=header?Math.Min(s,Math.Max(1,Screen.width-4)/(float)width):s;
    float x,y,w=width*k,h=height*k;
    if(anchored){
     var canvas=anchor.canvas;
     var uiCam=canvas.renderMode==RenderMode.ScreenSpaceOverlay?null:canvas.worldCamera;
     anchor.rectTransform.GetWorldCorners(corners);
     var a=RectTransformUtility.WorldToScreenPoint(uiCam,corners[0]);
     var b=RectTransformUtility.WorldToScreenPoint(uiCam,corners[2]);
     x=Math.Max(a.x,b.x)-w;
     y=Logic.Top(Screen.height-a.y+Plugin.offset.Value*s,Screen.height-b.y-4*s,h,Screen.height);
    }else{
     if(!cam)cam=Camera.main;
     if(!cam)continue;
     var p=cam.WorldToScreenPoint(t.unit.TestCenterPos);
     if(p.z<=0 || p.x<0 || p.x>Screen.width || p.y<0 || p.y>Screen.height)continue;
     float above=48*s;
     if(!t.boss){
      var foot=cam.WorldToScreenPoint(t.unit.BottomPos);
      above=Math.Max(38*s,p.y-foot.y)+12*s;
     }
     x=p.x-w/2;y=Math.Max(3,Screen.height-p.y-h-above);
    }
    x=Math.Clamp(x,2,Math.Max(2,Screen.width-w-2));
    pixelX=x;pixelY=y;pixelScale=k;
    drawPixel??=PixelRect;
    if(header){
     try{
      drawLabel??=PixelLabel;
      t.defense.DrawHeader(drawPixel,drawLabel,t.rows);
     }catch(Exception e){WarnDefense(e);}
     if(t.rows>0)BossStyle.DrawBars(drawPixel,t.levels,t.rows,width-BossStyle.Width(t.rows),BossStyle.StatusHeight(0)+2);
    }else if(t.boss)BossStyle.Draw(drawPixel,t.levels);
    else EliteStyle.Draw(drawPixel,t.health,t.levels);
   }
  }catch(Exception e){Warn(e);}finally{GUI.color=saved;}
 }
 float pixelX,pixelY,pixelScale;
 Action<float,float,float,float,uint> drawPixel;
 Action<float,float,float,float,string,uint> drawLabel;
 GUIStyle label;
 Font font;
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void PixelLabel(float dx,float dy,float w,float h,string value,uint rgba){
  int size=Math.Max(6,(int)MathF.Round(12*pixelScale));
  if(label==null){
   label=new GUIStyle(GUI.skin.label);
   try{font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",size);if(font)label.font=font;}catch{}
   label.padding=new RectOffset(0,0,0,0);label.alignment=TextAnchor.MiddleCenter;
   label.normal.textColor=Color.white;label.richText=false;label.wordWrap=false;label.clipping=TextClipping.Clip;
  }
  if(label.fontSize!=size)label.fontSize=size;
  GUI.color=new Color32((byte)(rgba>>24),(byte)(rgba>>16),(byte)(rgba>>8),(byte)rgba);
  GUI.Label(new Rect(MathF.Round(pixelX+dx*pixelScale),MathF.Round(pixelY+dy*pixelScale),
                     MathF.Round(w*pixelScale),MathF.Round(h*pixelScale)),value,label);
 }
 [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
 void PixelRect(float dx,float dy,float w,float h,uint rgba){
  float x=MathF.Round(pixelX+dx*pixelScale),y=MathF.Round(pixelY+dy*pixelScale);
  Box(x,y,MathF.Max(1,MathF.Round(pixelX+(dx+w)*pixelScale)-x),MathF.Max(1,MathF.Round(pixelY+(dy+h)*pixelScale)-y),
      new Color32((byte)(rgba>>24),(byte)(rgba>>16),(byte)(rgba>>8),(byte)rgba));
 }
 static void Box(float x,float y,float w,float h,Color color){
  GUI.color=color;GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture);
 }
}

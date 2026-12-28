using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using BepInEx;
using LC2;
using UnityEngine;
using HarmonyLib;
namespace LC2Dps;
internal static class Recorder {
 internal static readonly string Folder=Path.Combine(Paths.BepInExRootPath,"LC2-Replays");
 internal static Tape live=new();
 static float origin=-1,scan,checkpoint;
 static int stage;
 static bool boss,done,dirty,baseline;
 static readonly HashSet<int> seen=new();
 static int Second=>Math.Clamp((int)(Time.time-origin),0,Tape.Limit-1);
 internal static void Begin(){
    Save();live=new Tape();stage=0;origin=-1;boss=done=dirty=baseline=false;scan=0;seen.Clear();
 }
 internal static void Save(){
    if(!dirty||!live.HasData)return;
    try{live.Save(Folder);dirty=false;}
    catch(Exception e){Plugin.Fail("replay save",e);}
 }
 internal static void Finish(){if(done)return;Clear(false);Save();done=true;}
 internal static void Clear(bool level){
    if(!Plugin.RecordRuns.Value||done||origin<0)return;
    if(level||boss){
       string label="第 "+stage+" 关结束";
       if(!live.Marks.Any(m=>!m.item&&m.label==label))live.Mark(Second,label);
       dirty=true;boss=false;
    }
 }
 internal static void Room(){boss=false;scan=0;}
 static bool Ready(){
    var mgr=GlobalManager.StageMgr;
    if(done||mgr==null||mgr.LoadingStage||mgr.CurRoom==null||mgr.CurStageLevel==StageLevel.Camp)return false;
    int lvl=(int)mgr.CurStageLevel;
    if(lvl<=0)return false;
    if(origin<0){origin=Time.time;checkpoint=Time.unscaledTime+45;live.Stamp=DateTime.Now.Ticks;}
    if(stage!=lvl){
       if(stage>0)Clear(true);
       stage=lvl;boss=false;live.Mark(Second,"第 "+stage+" 关");dirty=true;
    }
    if(!boss&&mgr.CurRoom.RoomType is RoomType.Boss or RoomType.Boss_Nightmare){
       boss=true;
       if(!live.Marks.Any(m=>!m.item&&m.label=="首领战 · 第 "+stage+" 关"))live.Mark(Second,"首领战 · 第 "+stage+" 关");
    }
    return true;
 }
 internal static void Record(string key,string name,double damage,double ice,bool? crit){
    try{
       if(!Plugin.RecordRuns.Value)return;
       if(done&&Plugin.Stats.Report==null&&!Plugin.Stats.Closed)Begin();
       if(done||origin<0||stage!=Plugin.Stats.LevelNumber){
          if(!Ready())return;
       }
       live.Hit(Second,key,name,damage,ice,crit);dirty=true;
    }catch(Exception e){Plugin.Fail("replay hit",e);}
 }
 internal static void Pickup(BagSystem bag,PassiveProps item){
    if(!Plugin.RecordRuns.Value||!Plugin.Treasures.Value||!bag||!bag.IsLocalPlayerBagSystem||!item||!Ready())return;
    var items=bag.GetPassivePropsList();
    if(items==null)return;
    for(int i=0;i<items.Count;i++)if(items[i]&&items[i].Pointer==item.Pointer){Remember(item);return;}
    scan=0;
 }
 static void Remember(PassiveProps item,bool initial=false){
    if(!item)return;
    int id=item.GetInstanceID();
    if(seen.Contains(id))return;
    var data=item.RuntimeData;
    if(data==null)return;
    string name=data.NameText;
    if(string.IsNullOrWhiteSpace(name))return;
    name=System.Text.RegularExpressions.Regex.Replace(name,"<[^>]*>","").Replace("\n"," ").Replace("\r"," ").Trim();
    if(name.Length==0)return;
    seen.Add(id);
    live.Mark(Second,initial?"初始 · "+name:name,true);dirty=true;
 }
 internal static void Tick(){
    if(!Plugin.RecordRuns.Value||done||Time.unscaledTime<scan)return;
    scan=Time.unscaledTime+.65f;
    try{
       if(!Ready())return;
       int t=Second;
       if(t>=Tape.Limit-1)return;
       live.End=Math.Max(t,live.End);
       if(GlobalManager.StageMgr.CurRoom.CurRoomStatus==Stage.RoomStatus.Battle)live.Combat.Add(t);
       if(Time.unscaledTime>=checkpoint){checkpoint=Time.unscaledTime+45;Save();}
       if(!Plugin.Treasures.Value){baseline=false;return;}
       var player=GlobalManager.PlayerMgr?.LocalPlayer;
       if(!player||!player.IsLocal)return;
       var bag=player.OwnBagSystem;
       if(!bag||!bag.IsLocalPlayerBagSystem)return;
       var items=bag.GetPassivePropsList();
       if(items!=null){for(int i=0;i<items.Count;i++)Remember(items[i],!baseline);baseline=true;}
    }catch(Exception e){Plugin.Fail("treasure scan",e);}
 }
}

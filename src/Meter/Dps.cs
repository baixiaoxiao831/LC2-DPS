using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using BepInEx;
using BepInEx.Unity.IL2CPP;
using BepInEx.Configuration;
using HarmonyLib;
using LC2;
using UnityEngine;
using static LC2Dps.Sources;
using static LC2Dps.DpsText;
namespace LC2Dps;

[BepInPlugin("lc2.local.dps","LC2 DPS","0.1.44")]
[BepInDependency("lc2.local.elementbars",BepInDependency.DependencyFlags.SoftDependency)]
[BepInProcess("LostCastle2.exe")]
public sealed class Plugin : BasePlugin {
    internal static readonly Meter Stats=new();
    internal static ConfigEntry<float> Scale,Top,Right;
    internal static ConfigEntry<int> CritStyle;
    internal static ConfigEntry<bool> Show,Run,CombatDps,Bloom,RuneCrit,SourceRows,CritRate,IceColumn,Grip,RecordRuns,Treasures,Footer;
    internal static BepInEx.Logging.ManualLogSource Logger;
    internal static int faults;
    [ThreadStatic] static Hit current;
    static readonly Harmony hooks=new("lc2.local.dps");
    static readonly Dictionary<int,(string key,string name,float retry,int level)> companions=new();
    static readonly PartnerRoster roster=new();
    static int count;
    public override void Load(){
        Logger=Log;
        SourceRows=Config.Bind("HUD","Sources",true,"Show source breakdown");
        CritRate=Config.Bind("HUD","CritRate",true,"Show critical rate");
        IceColumn=Config.Bind("HUD","IceColumn",true,"Show ice share");
        Grip=Config.Bind("HUD","Grip",true,"Enable live resize handle");
        Footer=Config.Bind("HUD","Footer",true,"Show shortcut hints");
        RecordRuns=Config.Bind("History","Record",true,"Record combat timelines");
        Treasures=Config.Bind("History","Treasures",true,"Record treasure timestamps");
        try{
            LC2ElementBars.Plugin.Bind(Config,Log);
            if(!BepInEx.Unity.IL2CPP.IL2CPPChainloader.Instance.Plugins.ContainsKey("lc2.local.elementbars"))
                AddComponent<LC2ElementBars.Overlay>();
            else Log.LogWarning("Remove LC2ElementBars.dll to use the integrated overlay and its controls.");
        }catch(Exception ex){Fail("element bars",ex);}
        Bloom=Config.Bind("Effects","CritBloom",true,"Replace local critical damage numbers.");
        RuneCrit=Config.Bind("Effects","RuneCrit",true,"Use dedicated red, green and blue rune critical effects.");
        CritStyle=Config.Bind("Effects","CritStyle",1,"1 Sweetheart / 2 Ink / 6 Crimson");
        Scale=Config.Bind("HUD","Scale",1f,"Size, 0.65 to 1.5.");
        Top=Config.Bind("HUD","Top",128f,"Top margin at 1080p.");
        Right=Config.Bind("HUD","Right",26f,"Right margin at 1080p.");
        Show=Config.Bind("HUD","Visible",true,"Show DPS panel. F8 toggles.");
        Run=Config.Bind("HUD","StartInWholeRun",false,"Start in run view. F5 toggles scope.");
        CombatDps=Config.Bind("HUD","CombatDps",false,"False: global DPS over each room's first-to-last hit interval. True: count only seconds with damage for each actor and the team.");
        if(!Install(typeof(BeHitExecutor_Creature),"DamageProcess",nameof(Begin),nameof(End)))return;
        InstallDirectScope();
        try{ReplayNames.Load(Application.streamingAssetsPath);}
        catch(Exception ex){Fail("passive source catalog",ex);}
        InstallIce();
        Install(typeof(BagSystem),"PickUp_PassiveProps",null,nameof(Collected));
        try{
            foreach(var m in typeof(GameSettlementUI).GetMethods(BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly))
                if(m.Name=="UpdateMenuInput"||m.Name=="UpdateMenuInput_LocalMulti")
                    hooks.Patch(m,prefix:new HarmonyMethod(typeof(Plugin),nameof(AllowMenu)));
        }catch(Exception e){Fail("replay input",e);}
        Install(typeof(PlayerManager),"OnGameRoundStart",null,nameof(Round));
        Install(typeof(PlayerManager),"OnChangeRoomStart",null,nameof(Room));
        Install(typeof(StageMgr),"OnClearRoom",null,nameof(ClearRoom));
        Install(typeof(PlayerManager),"OnLevelEnd",null,nameof(LevelEnd));
        Install(typeof(GameSettlementUI),"Show",null,nameof(Settlement));
        Install(typeof(GameSettlementUI),"Hide",null,nameof(LeaveSettlement));
        AddComponent<Panel>();
        Logger.LogInfo("DPS panel registered");
        InstallCrit();
        Install(typeof(PerkChooseUI),"Show",null,nameof(OpenEnchant));
        Install(typeof(PerkChooseUI),"Hide",null,nameof(CloseEnchant));
        Install(typeof(PerkChooseUI_LocalMulti),"Show",null,nameof(OpenSplitEnchant));
        Install(typeof(PerkChooseUI_LocalMulti),"Hide",null,nameof(CloseSplitEnchant));
        Install(typeof(GamePauseUI),"Show",null,nameof(Menu));
        Install(typeof(PlayerBagUI),"Show",null,nameof(Bag));
        Install(typeof(PlayerBagUI),"Hide",null,nameof(CloseBag));
    }
    [ThreadStatic] static int personalCrit;
    static int displaySamples,critSamples,replacements;
    static void InstallCrit(){
        try{
            var source=typeof(BeHitExecutor).GetMethod("ShowBeHitFloatingWord",new[]{typeof(DisposeHitInfo)});
            var render=typeof(FloatingWordMgr).GetMethod("TryGpuFloating",new[]{
                typeof(Vector3),typeof(float),typeof(FloatingWordMgr.FloatingWordType),typeof(AttrType),
                typeof(float),typeof(SpecialAttackType),typeof(float),typeof(FloatingWordMgr.CustomSpecialFloatingWordType),typeof(int)});
            if(source==null||source.IsStatic||source.ReturnType!=typeof(void)||
               render==null||render.IsStatic||render.ReturnType!=typeof(bool))throw new MissingMethodException("crit signatures");
            HarmonyMethod H(string n)=>new(typeof(Plugin).GetMethod(n));
            hooks.Patch(source,prefix:H(nameof(EnterWord)),postfix:H(nameof(LeaveWord)));
            hooks.Patch(render,prefix:H(nameof(ReplaceCrit)));
            Logger.LogInfo("Crit routing: ShowBeHitFloatingWord -> TryGpuFloating");
        }catch(Exception ex){Fail("crit routing",ex);}
    }
    // Scope ownership to synchronous dispatch, including nested damage. Never retain a hit object.
    public static void EnterWord(DisposeHitInfo __0,out int __state){
        __state=personalCrit;personalCrit=0;
        try{
            if(!CritBloom.Ready || !Bloom.Value || __0==null)return;
            if(displaySamples++==0)Logger.LogInfo("First damage word dispatched");
            if(__0.mDamageInfo?.mBeCrit!=true)return;
            var hero=GlobalManager.PlayerMgr?.LocalPlayer?.OwnerHero;
            if(!hero)return;
            if(__0.mAtkerInHierarchy?.Pointer!=hero.Pointer && __0.mAtker?.Pointer!=hero.Pointer)return;
            personalCrit=1;
            if(RuneCrit.Value){
                try{
                    var d=__0.mDamageInfo;
                    int id=d._baseDataCache==null?0:(int)d.mSpecialAttackType;
                    personalCrit=1+BloomArt.Rune(id,d.mDamageSource?.mType.ToString());
                }catch(Exception e){Fail("rune tag",e);}
            }
            if(critSamples++<4)Logger.LogInfo($"Critical word local={personalCrit}");
        }catch(Exception ex){personalCrit=0;Fail("crit scope",ex);}
    }
    public static void LeaveWord(int __state)=>personalCrit=__state;
    // The caller only emits legacy text if TryGpuFloating returns false.
    public static bool ReplaceCrit(Vector3 __0,float __1,FloatingWordMgr.FloatingWordType __2,ref bool __result){
        if(__2!=FloatingWordMgr.FloatingWordType.Crit || personalCrit==0 || !CritBloom.Ready)return true;
        try{
            if(!CritBloom.TryShow(__0,__1,personalCrit-1))return true;
        }catch(Exception ex){Fail("crit replacement",ex);return true;}
        personalCrit=0;
        __result=true;
        if(++replacements==1)Logger.LogInfo("First local crit queued");
        return false;
    }
    internal static int Replacements=>replacements;
    internal static GamePauseUI pause;
    // One player closing a split-screen panel must not clear another player's panel.
    static readonly List<Behaviour> enchanting=new();
    static void TrackEnchant(Behaviour panel,bool shown){
        try{
            for(int i=enchanting.Count-1;i>=0;i--)
                if(!enchanting[i]||enchanting[i]==panel)enchanting.RemoveAt(i);
            if(shown&&panel)enchanting.Add(panel);
        }catch(Exception e){Fail("enchant panel",e);}
    }
    public static void OpenEnchant(PerkChooseUI __instance)=>TrackEnchant(__instance,true);
    public static void CloseEnchant(PerkChooseUI __instance)=>TrackEnchant(__instance,false);
    public static void OpenSplitEnchant(PerkChooseUI_LocalMulti __instance)=>TrackEnchant(__instance,true);
    public static void CloseSplitEnchant(PerkChooseUI_LocalMulti __instance)=>TrackEnchant(__instance,false);
    internal static bool Enchanting(){
        for(int i=enchanting.Count-1;i>=0;i--){
            var u=enchanting[i];
            if(u&&u.isActiveAndEnabled)return true;
        }
        return false;
    }
    internal static PlayerBagUI bag;
    public static void Menu(GamePauseUI __instance)=>pause=__instance;
    public static void Bag(PlayerBagUI __instance)=>bag=__instance;
    public static void CloseBag(PlayerBagUI __instance){if(bag==__instance)bag=null;}
    public void OpenReplay()=>Replay.Open(true);
    public void OpenPlacement()=>Placement.Open();
    public bool InReplay()=>Replay.Blocking||Placement.Blocking;
    public void CloseReplay(){Placement.Close();Replay.Close();}
    public static bool AllowMenu()=>!Replay.Blocking&&!Placement.Blocking;
    public static void Collected(BagSystem __instance,PassiveProps __0){
        try{Recorder.Pickup(__instance,__0);}catch(Exception e){Fail("replay pickup",e);}
    }
    static int iceSamples;
    static void InstallIce(){
        try{
            var m=typeof(CreatureRuntimeData).GetMethod("SetAttrCounterDicVal",
                new[]{typeof(AttrType),typeof(Entity),typeof(CodeStage.AntiCheat.ObscuredTypes.ObscuredFloat)});
            if(m==null||m.IsStatic||m.ReturnType!=typeof(void))throw new MissingMethodException("ice signature");
            hooks.Patch(m,prefix:new HarmonyMethod(typeof(Plugin),nameof(IceBefore)),postfix:new HarmonyMethod(typeof(Plugin),nameof(IceAfter)));
            Logger.LogInfo("Ice buildup listener ready");
        }catch(Exception ex){Logger.LogWarning("Ice unavailable "+ex.GetBaseException().Message);}
    }
    // Keep the caster before the game merges online counters. Read back the actual stored change.
    static float ReadIce(CreatureRuntimeData data,Entity caster){
        if(!data.TryGetAttrCounterDicVal(AttrType.Ice,caster,out var value))return 0;
        return value;
    }
    public static void IceBefore(CreatureRuntimeData __instance,AttrType __0,Entity __1,out float __state){
        __state=-1;
        if(__0!=AttrType.Ice)return;
        try{
            if(!__1||__instance==null||__instance.IsNotMonster||Stats.Report!=null||Stats.Closed)return;
            var target=__instance.OwnerCreature;
            if(!target||!target.TryCast<Monster>()||target.IsAIHero||target.IsPLSummonCreature||target.TeamID==Entity.TeamIDType.Player)return;
            __state=ReadIce(__instance,__1);
        }catch(Exception e){Fail("ice before",e);}
    }
    public static void IceAfter(CreatureRuntimeData __instance,Entity __1,float __state){
        if(__state<0)return;
        try{
            if(!__1||__instance==null)return;
            double amount=IceDelta(__state,ReadIce(__instance,__1));
            if(amount<=0)return;
            var stage=GlobalManager.StageMgr;
            if(stage==null||stage.LoadingStage||stage.CurRoom==null||stage.CurStageLevel==StageLevel.Camp)return;
            bool pet=false;
            var (key,name)=Actor(__1,null,ref pet);
            bool closing=clearedFrame==Time.frameCount;
            if(!closing||Stats.LevelNumber==0)Stats.OnHitLevel((int)stage.CurStageLevel);
            Stats.AddIce(key,name,amount,closing);
            Recorder.Record(key,name,0,amount,null);
            if(++iceSamples<=6)Logger.LogInfo($"Ice role={key.Split(':')[0]} delta={amount:0.##}");
        }catch(Exception e){Fail("ice after",e);}
    }
    static bool Install(Type type,string key,string pre,string post){
        try{
            var m=type.GetMethod(key,BindingFlags.Public|BindingFlags.Instance|BindingFlags.DeclaredOnly);
            if(m==null||m.ReturnType!=typeof(void))throw new MissingMethodException(key);
            if(pre!=null && !m.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new Type[]{typeof(bool),typeof(DisposeHitInfo),typeof(AtkBox),typeof(BeAtkBox),typeof(Entity),typeof(Creature),typeof(int)}))throw new InvalidOperationException("Changed damage signature");
            HarmonyMethod Bind(string name)=>name==null?null:new HarmonyMethod(typeof(Plugin).GetMethod(name));
            hooks.Patch(m,prefix:Bind(pre),postfix:Bind(post));
            Logger.LogInfo("Listening to "+key);return true;
        }catch(Exception e){Logger.LogWarning(key+" skipped. "+e.GetBaseException().Message);return false;}
    }
    internal static void Fail(string step,Exception e){
        if(++faults<=5)Logger.LogWarning(step+" "+e.GetBaseException().Message);
    }
    static int clearedFrame=-1;
    public static void ClearRoom(){
        clearedFrame=Time.frameCount;Stats.Clear();Recorder.Clear(false);
        CheckBossClear();
    }
    static void CheckBossClear(){
        try{
            var room=GlobalManager.StageMgr?.CurRoom;
            if(room && room.RoomType is RoomType.Boss or RoomType.Boss_Nightmare)Stats.CompleteBoss();
        }catch(Exception e){Fail("boss room",e);}
    }
    public static void LevelEnd(){Recorder.Clear(true);clearedFrame=Time.frameCount;Stats.CompleteLevel();CheckBossClear();}
    internal static GameSettlementUI result;
    public static void Settlement(GameSettlementUI __instance){
        CritBloom.ResetBursts();
        if(!__instance||Stats.Run.All.Total<=0)return;
        result=__instance;Stats.Settle();Recorder.Finish();
        Logger.LogInfo($"Settlement shown: total={Stats.Run.All.Total:0.#}");
        try{
            if(Stats.Run.Actors.TryGetValue(Ledger.Self,out var self)){
                var totals=Enumerable.Range(0,self.Parts.Length).Where(i=>self.Parts[i]>0)
                    .Select(i=>$"{(Channel)i}={self.Parts[i]:0.##}");
                Logger.LogInfo($"Local sources total={self.Total:0.##} "+string.Join(" ",totals));
                foreach(var entry in unknown.Groups.OrderByDescending(e=>e.Value.Damage))
                    Logger.LogInfo($"Local unknown damage={entry.Value.Damage:0.##} hits={entry.Value.Count} {entry.Key}");
            }
        }catch(Exception e){Fail("source totals",e);}
    }
    public static void LeaveSettlement(GameSettlementUI __instance){
        CritBloom.ResetBursts();
        if(result && result==__instance){result=null;Stats.CloseSettlement();Logger.LogInfo("Settlement closed");}
    }
    // DamageAddTo uses the same four-argument dispatch as directly dealt
    // damage. Read the definition only inside a matching attack's scope.
    public readonly record struct DirectScope(IntPtr Box,LC2.Power.PFAL_DoDirectlyDamage Action,int Frame);
    [ThreadStatic] static DirectScope directScope;
    static void InstallDirectScope(){
        try{
            var m=typeof(LC2.Power.PFAL_DoDirectlyDamage).GetMethod("DamageHappen",
                new[]{typeof(Entity),typeof(AtkBox),typeof(Entity),typeof(BeAtkBoxInfo)});
            if(m==null||m.IsStatic||m.ReturnType!=typeof(void))throw new MissingMethodException("DamageHappen(4)");
            hooks.Patch(m,prefix:new HarmonyMethod(typeof(Plugin),nameof(EnterDirect)),postfix:new HarmonyMethod(typeof(Plugin),nameof(LeaveDirect)));
            Logger.LogInfo("Direct damage source tracking active");
        }catch(Exception e){Fail("direct source",e);}
    }
    public static void EnterDirect(LC2.Power.PFAL_DoDirectlyDamage __instance,AtkBox __1,out DirectScope __state){
        __state=directScope;directScope=default;
        try{if(__1!=null)directScope=new(__1.Pointer,__instance,Time.frameCount);}
        catch(Exception e){Fail("direct source enter",e);}
    }
    public static void LeaveDirect(DirectScope __state)=>directScope=__state;
    static string PowerOf(AtkBox box){
        try{
            var s=directScope;
            if(s.Box==IntPtr.Zero||s.Action==null||s.Frame!=Time.frameCount||s.Box!=box?.Pointer)return null;
            var type=s.Action._powerBase?.PowerData?.mPowerType;
            return string.IsNullOrEmpty(type)?s.Action._powerType:type;
        }catch(Exception e){Fail("direct source read",e);return null;}
    }
    static readonly LocalUnknown unknown=new();
    static readonly HashSet<string> samples=new();
    public static void Round(){CritBloom.ResetBursts();Logger.LogInfo("DPS new run");bag=null;pause=null;clearedFrame=-1;Recorder.Begin();Stats.BeginRound();if(Stats.Report==null)result=null;companions.Clear();roster.Reset();samples.Clear();unknown.Groups.Clear();directScope=default;count=0;current=null;}
    public static void Room(){
        CritBloom.ResetBursts();
        var prior=Stats.Room;clearedFrame=-1;
        Recorder.Room();Stats.NewRoom();current=null;
        try{
            if(prior.All.Total>0)Logger.LogInfo($"Room done. Recorded={prior.All.Total:0.#} ice={prior.All.Ice:0.##} buckets={prior.Actors.Count} unknownSource={prior.All.Parts[(int)Channel.Unknown]:0.#} seconds={prior.Duration:0.#}");
        }catch{}
    }
    public static void Begin(bool __0,Creature __5,out Hit __state){
        __state=null;
        try{
            if(!__0 || !__5 || !__5.TryCast<Monster>() || __5.IsAIHero || __5.IsPLSummonCreature || __5.TeamID==Entity.TeamIDType.Player)return;
            var data=__5.RuntimeData;
            if(data==null || data.IsNotMonster)return;
            float hp=data.GetCurrentHpValue();
            if(hp>0)current=__state=new Hit(__5.GetInstanceID(),Time.frameCount,hp,current);
        }catch(Exception e){Fail("before",e);}
    }
    public static void End(DisposeHitInfo __1,Entity __4,Creature __5,Hit __state){
        if(__state==null)return;
        current=__state.Parent;
        try{
            if(!__5||__5.GetInstanceID()!=__state.Target)return;
            float damage=__state.Finish(__5.RuntimeData.GetCurrentHpValue());
            if(!(damage>0))return;
            (string key,string display) who=("?","归属未明");bool pet=false;
            try{who=Actor(__4,__1,ref pet);}catch(Exception ex){Fail("actor",ex);}
            Channel source=Channel.Unknown;
            string detail=null;
            try{source=Identify(__1?.mDamageInfo,pet);}catch(Exception ex){Fail("source",ex);}
            if(source is Channel.Unknown or Channel.Motion or Channel.Passive or Channel.Special or Channel.Element){
                try{source=Refine(source,__1,__4,damage,out detail);}catch(Exception ex){Fail("detail",ex);}
            }
            bool? critical=null;
            if(who.key==Ledger.Self && !pet){
                try{critical=ReadCrit(__1?.mDamageInfo);}catch(Exception ex){Fail("crit",ex);}
            }
            bool closing=clearedFrame==Time.frameCount;
            bool stale=Stats.Report!=null||Stats.Closed;
            if(!closing||Stats.LevelNumber==0||stale){
                try{
                    var stage=GlobalManager.StageMgr;
                    if(stale && stage!=null && (stage.CurStageLevel==StageLevel.Camp || stage.LoadingStage))return;
                    if(stale && !closing && Stats.Report!=null && result && result.isActiveAndEnabled &&
                       stage?.CurRoom?.CurRoomStatus!=Stage.RoomStatus.Battle)return;
                    if(stage!=null && (!closing||Stats.LevelNumber==0))Stats.OnHitLevel((int)stage.CurStageLevel);
                }catch(Exception e){Fail("level",e);}
            }
            Stats.Add(Time.time,who.key,who.display,source,damage,closing,critical);
            Recorder.Record(who.key,who.display,damage,0,critical);
            unknown.Add(who.key,source,damage,detail);
            if(Stats.Report==null)result=null;
            if(stale&&Stats.Report==null&&!Stats.Closed){Logger.LogInfo("Combat resumed after settlement UI");}
            if(++count<=6)Logger.LogInfo($"Sample {count} role={who.key.Split(':')[0]} source={source} hp={damage:0.##}");
        }catch(Exception e){Fail("after",e);}
    }
    static bool? ReadCrit(DamageInfo d){
        if(d==null)return null;
        var data=d.data;
        bool actual=d.mBeCrit,unlocked=false;
        // Mirror CalculateCritical's CheckFixToCanCritical without rolling again.
        if(!actual && data._canNotCritical && !data._mustCritical &&
           DamageInfo._spAtkTypeFixToCanCrit.TryGetValue(d.mSpecialAttackType,out var stat)){
            var agent=d.StatValueAgent;
            var owner=agent?.Owner;
            if(owner && (owner.IsPLSummonCreature||owner.mIsSummonCreature))
                agent=owner.Master?.TryCast<Hero>()?.RuntimeData?.StatValueAgent;
            unlocked=owner && agent!=null && agent.GetValueOrDefault0(stat)>0;
        }
        return CritSample(actual,data._canNotCritical,data._mustCritical,unlocked);
    }
    static (string,string) PartnerActor(Creature c,int id){
        float now=Time.unscaledTime;
        if(companions.TryGetValue(id,out var old) && now<old.retry && old.level==Stats.LevelNumber)return (old.key,old.name);
        string name=null,identity=null;
        try{
            var ai=c.GetAIHero();
            if(ai){
                name=CleanName(ai.NpcName)??CleanName(ai.GetNickName());
            }
        }catch(Exception ex){Fail("partner name",ex);}
        try{
            var data=c.RuntimeData;
            identity=PartnerIdentity(data?.ID)??PartnerIdentity(c.EntityDataAssetID)??PartnerIdentity(data?.IdentifyID)
                ??PartnerIdentity(c.AssetName)??PartnerIdentity(c.name)??PartnerIdentity(data?.ManualID);
            name??=PartnerId(identity)??CleanName(data?.NameText);
            if(name==null && old.name==null && companions.Count<18)
                Logger.LogInfo($"Partner unresolved manual={data?.ManualID} id={data?.ID} asset={c.AssetName} entity={c.EntityDataAssetID}");
        }catch(Exception ex){Fail("partner id",ex);}
        string tag=name??old.name??((c.IsAIHero?"AI ":"伙伴 ")+Math.Abs(id%10000));
        int level=Stats.LevelNumber;
        try{
            var stage=GlobalManager.StageMgr;
            if(stage!=null&&!stage.LoadingStage&&clearedFrame!=Time.frameCount)level=(int)stage.CurStageLevel;
        }catch(Exception ex){Fail("partner stage",ex);}
        var key=roster.Resolve(id,level,identity??UniquePartner(tag));
        companions[id]=(key,tag,now+(name==null?1f:10f),level);
        return (key,tag);
    }
    static (string,string) Actor(Entity raw,DisposeHitInfo info,ref bool pet){
        var c=raw?raw.TryCast<Creature>():null;
        if(!c && info!=null)c=info.mAtkerInHierarchy?.TryCast<Creature>();
        if(!c && raw)c=raw.OwnerEntityInHierarchy?.TryCast<Creature>();
        for(int i=0;c && i<4;i++){
            int id=c.GetInstanceID();
            bool ai=c.IsAIHero;
            bool partner=c.IsHeroPartner;
            bool flagged=c.IsPLSummonCreature||c.mIsSummonCreature;
            if(IsPet(ai,flagged,!ai&&(partner||flagged)?c.EntityDataAssetID:null)){
                pet=true;
                Entity master=c.Master;
                if(!master || master.GetInstanceID()==id)master=c.OwnerEntityInHierarchy;
                if(!master || master.GetInstanceID()==id)break;
                c=master.TryCast<Creature>();
                continue;
            }
            if(ai||partner){
                return PartnerActor(c,id);
            }
            var hero=c.TryCast<Hero>();
            if(hero){
                var p=c.OwnerPlayer;
                if(!p)return ("H:"+id,"英雄 "+Math.Abs(id%10000));
                if(p.IsLocal)return (Ledger.Self,"自己");
                string name=p.NickName;
                if(string.IsNullOrWhiteSpace(name))name="队友 "+p.Index;
                name=name.Replace("\r"," ").Replace("\n"," ").Replace("\t"," ");
                if(name.Length>10)name=name[..(char.IsHighSurrogate(name[9])?9:10)]+"…";
                return ("P:"+p.GetInstanceID(),name);
            }
            Entity root=c.OwnerEntityInHierarchy;
            if(!root || root.GetInstanceID()==id)break;
            c=root.TryCast<Creature>();
        }
        return pet?("SUMMON","召唤物"):("?","归属未明");
    }
    static Channel Refine(Channel prior,DisposeHitInfo hit,Entity raw,float damage,out string detail){
        detail=null;
        var d=hit?.mDamageInfo;
        string origin=d?.mDamageSource?.mStr, special=d?.mSpecialAttackType.ToString();
        // Only the hit's own passive source identifies a resonance strike.
        // Never inherit this label from a projectile or an enclosing power.
        if(prior==Channel.Passive && origin=="Item#LC2BladeResonance")return Channel.BladeResonance;
        var direct=Detail(prior,origin,null,null);
        if(direct!=prior)return direct;
        var box=hit?.mAtkBox;
        var owner=box?box.Owner:null;
        string asset=null,fly=null;
        for(int i=0;i<2;i++){
            var entity=i==0?owner:raw;
            if(!entity || (i==1 && raw==owner))continue;
            if(entity.TryCast<Creature>())continue;
            asset=entity.AssetName;
            try{
                var projectile=entity.GetComponent<LC2.FlyObject.Independent_FlyObject>();
                if(projectile)fly=projectile.mFlyObjectDamageSource?.mStr;
            }catch(Exception ex){Fail("projectile",ex);}
            var match=Detail(prior,fly,asset,null);
            if(match==prior)match=Detail(prior,null,entity.EntityDataAssetID,null);
            if(match==prior)match=Detail(prior,null,entity.name,null);
            if(match!=prior)return match;
        }
        var result=Detail(prior,origin,asset,special);
        string power=null;
        if(result is Channel.Unknown or Channel.Motion){
            power=PowerOf(box);
            int flags=d==null?0:(int)d.mAttackType;
            var key=string.IsNullOrEmpty(power)?origin:power;
            result=Extra(result,special,key,asset,flags);
            if(result==Channel.Unknown&&!string.IsNullOrEmpty(origin)&&origin!=key)
                result=Extra(result,special,origin,asset,flags);
            if(result==Channel.Unknown&&!string.IsNullOrEmpty(fly)&&fly!=origin&&fly!=key)
                result=Extra(result,special,fly,asset,flags);
        }
        if(result==Channel.Unknown || (samples.Count<48 && result is Channel.Explosion or Channel.Passive or Channel.Motion)){
            string motion=null;
            if(result==Channel.Unknown&&box)try{motion=box.SourceMotionName;}catch(Exception ex){Fail("source motion",ex);}
            detail=$"{result} type={d?.mDamageSource?.mType} origin={origin} power={power} fly={fly} asset={asset} motion={motion} special={special} flags={d?.mAttackType}";
            if(samples.Count<48&&samples.Add(detail))Logger.LogInfo($"Source sample {detail} hit={hit?.ID} hp={damage:0.##}");
        }
        return result;
    }
    static Channel Identify(DamageInfo d,bool pet){
        if(pet)return Channel.Summon;
        if(d==null)return Channel.Unknown;
        var flags=d.mAttackType;
        bool Has(AttackType value)=>(flags&value)!=0;
        return Pick(d.mDamageSource?.mType.ToString()??"",d.mSpecialAttackType.ToString(),
            Has(AttackType.EmulateSummonAttack),Has(AttackType.RuneAttack_Ethreal),Has(AttackType.ActivePropAttack),
            Has(AttackType.SkillAttack|AttackType.SpellsAttack),Has(AttackType.ThrowAttack),
            Has(AttackType.StrongAttack|AttackType.ChargeAttack|AttackType.HeavyAttack),Has(AttackType.CommonAttack|AttackType.LightAttack));
    }
}

internal static partial class DpsText {
    static float nextCheck;
    internal static bool Sync(){
        float now=Time.unscaledTime;
        if(now<nextCheck)return false;
        nextCheck=now+.4f;
        try{
            var data=GameSettingsMgr.Instance?.SettingsData;
            if(data==null)return false;
            var lang=data.mLanguage;
            ReplayNames.Language=lang.ToString();
            bool en=lang!=Hunter.Utils.Language.SimplifiedChinese && lang!=Hunter.Utils.Language.TraditionalChinese;
            if(en==English)return false;
            English=en;
            return true;
        }catch(System.Exception){return false;}
    }
}

public sealed class Panel:MonoBehaviour {
    public Panel(IntPtr p):base(p){}
    bool visible,run,keyError,finalView,inTower;
    float retryAt;
    int uiErrors;
    string reason="";
    [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
    void Status(string state){
        if(reason==state)return;
        reason=state;
        Plugin.Logger.LogInfo("HUD "+state);
    }
    [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
    void Recover(string where,Exception ex){
        blocked=true;retryAt=Time.unscaledTime+1;refresh=rescan=0;
        pickup=null;split=null;choice=null;splitChoice=null;
        text=end=bold=null;
        if(++uiErrors<=4)Plugin.Logger.LogWarning(where+" retry: "+ex);
    }
    string focus=Ledger.Self;
    Ledger lastLedger;
    GUIStyle text,end,bold;
    GUIContent measure;
    Font font;
    float refresh;
    bool combatDps;
    readonly HashSet<long> otherSeconds=new();
    BossRecap lastRecap;
    bool loadingRecap;
    static readonly Color teal=new(.29f,.89f,.78f),blue=new(.46f,.75f,1),amber=new(1,.72f,.35f),muted=new(.72f,.78f,.84f);
    readonly List<(string label,string total,string rate,string pct,string ice,float amount,Color tint,bool chosen)> players=new(),parts=new();
    string heading,summary,lastCrit,totals;
    public void Awake(){visible=Plugin.Show.Value;run=Plugin.Run.Value;}
    FocusUI pickup;
    FocusUI_LocalMulti split;
    ForgeAltarChooseUI choice;
    ForgeAltarChooseUI_LocalMulti splitChoice;
    float rescan;
    bool blocked;
    [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
    static T Locate<T>() where T:UI_PanelBase_Owner {
        T fallback=null;
        foreach(var o in UnityEngine.Object.FindObjectsByType(Il2CppInterop.Runtime.Il2CppType.Of<T>(),FindObjectsInactive.Include,FindObjectsSortMode.None)){
            var u=o.TryCast<T>();
            if(!u || (u._player && !u._player.IsLocal))continue;
            if(u.isActiveAndEnabled)return u;
            fallback??=u;
        }
        return fallback;
    }
    [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
    static bool Open(Behaviour unit)=>unit && unit.isActiveAndEnabled;
    [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
    void CheckPickup(){
        if(Time.unscaledTime>=rescan){
            rescan=Time.unscaledTime+1.5f;
            if(!Open(pickup))pickup=Locate<FocusUI>();
            if(!Open(split))split=Locate<FocusUI_LocalMulti>();
            if(!Open(choice))choice=Locate<ForgeAltarChooseUI>();
            if(!Open(splitChoice))splitChoice=Locate<ForgeAltarChooseUI_LocalMulti>();
        }
        blocked=(pickup && pickup.isActiveAndEnabled && (!pickup._canvasGroup || pickup._canvasGroup.alpha>.01f)
                && (pickup.LastEntity || Open(pickup._itemUnit) || Open(pickup._exhaustPropsUnit)
                    || Open(pickup._passivePropsUnit) || Open(pickup._simpleUnitUI) || Open(pickup._curseSimpleUnitUI)
                    || Open(pickup._newArmor) || Open(pickup._newWeapon)))
            || (split && split.isActiveAndEnabled && (split.LastEntity || Open(split._exhaustPropsUnit) || Open(split._passivePropsUnit) || Open(split._simpleUnitUI)))
            || (choice && choice.isActiveAndEnabled && choice._cacheItemList!=null && choice._cacheItemList.Count>0)
            || (splitChoice && splitChoice.isActiveAndEnabled && splitChoice._cacheItemList!=null && splitChoice._cacheItemList.Count>0);
    }
    public void Update(){
        if(DpsText.Sync())refresh=0;
        Recorder.Tick();
        if(Placement.Blocking){
            try{if(Placement.Active)Placement.Tick(true,PreviewHeight());}
            catch(Exception e){Placement.Close();Plugin.Fail("position",e);}
            return;
        }
        try{
            Replay.Tick(Open(Plugin.result));
            if(Replay.Blocking)return;
        }catch(Exception e){Replay.Error(e);}
        if(Time.unscaledTime<retryAt)return;
        visible=Plugin.Show.Value;
        var stats=Plugin.Stats;
        bool report=stats.Report!=null;
        int towerLevel=0;
        loadingRecap=false;
        try{
            var stage=report||stats.Closed?null:GlobalManager.StageMgr;
            loadingRecap=!report&&stats.Recap!=null&&(stage==null||stage.LoadingStage);
            if(!report&&!loadingRecap&&stats.Recap?.LeftRoom==true&&stage?.CurRoom?.CurRoomStatus==Stage.RoomStatus.Battle)
                stats.ResumeCombat();
            bool tower=!report&&!stats.Closed&&(stage!=null&&stage.CurScenario==Scenario.MageTower
                ||inTower&&(stage==null||stage.LoadingStage));
            if(tower&&stage!=null&&!stage.LoadingStage&&stage.CurRoom!=null)towerLevel=(int)stage.CurStageLevel;
            if(inTower!=tower){
                inTower=tower;
                players.Clear();parts.Clear();lastLedger=null;focus=Ledger.Self;refresh=0;
            }
        }catch(Exception ex){Recover("combat scope",ex);return;}
        var ledger=stats.HudView(run,inTower,towerLevel);
        var recap=stats.Recap;
        if(recap!=null&&ledger!=null)ledger=recap.Current;
        if(!keyError){
            try{
                var keys=UnityEngine.InputSystem.Keyboard.current;
                if(keys!=null && keys.f8Key.wasPressedThisFrame)Plugin.Show.Value=visible=!visible;
                if(!inTower&&keys!=null&&keys.f5Key.wasPressedThisFrame){
                    if(recap!=null&&ledger!=recap.Run){
                        recap.Skip();ledger=recap.Run;
                    }else if(!report){
                        stats.EndRecap();recap=null;
                        run=ledger!=stats.Run;ledger=stats.View(run);
                    }
                }
                if(visible && ledger!=null && keys!=null && keys.f4Key.wasPressedThisFrame){
                    var actors=ledger.Ranking();
                    int index=0;
                    for(int i=0;i<actors.Length;i++)if(actors[i].Key==focus){index=i+1;break;}
                    focus=index>=actors.Length?"ALL":actors[index].Key;
                    refresh=0;
                }
            }catch(Exception ex){keyError=true;Plugin.Fail("keys",ex);}
        }
        try{
            if(!visible){Status("hidden by F8/config");return;}
            if(stats.Closed){blocked=true;Status("settlement closed");return;}
            if(ledger==null){blocked=true;Status("tower waiting for damage");return;}
            if(report){
                blocked=!Open(Plugin.result);
            }else{
                if(Open(Plugin.pause) && Plugin.pause.mIsShow){blocked=true;Status("pause");return;}
                if(Open(Plugin.bag)){blocked=true;Status("bag");return;}
                CheckPickup();
            }
            if(blocked){Status(report?"waiting for result":"pickup/treasure");return;}
            bool boss=recap!=null&&ledger==recap.Boss;
            bool level=ledger==stats.Level||ledger==recap?.Stage;
            bool whole=ledger==stats.Run||ledger==stats.Report;
            Status(ledger.All.Total<=0?"waiting for damage":boss?"boss":level?"level":report?"settlement":whole?"run":"room");
            if(lastLedger==ledger && lastRecap==recap && finalView==report && combatDps==Plugin.CombatDps.Value && Time.unscaledTime<refresh)return;
            combatDps=Plugin.CombatDps.Value;
            lastRecap=recap;
            finalView=report;
            refresh=Time.unscaledTime+.2f;
            players.Clear();parts.Clear();
            if(ledger.All.Total<=0)return;
            if(lastLedger!=ledger){lastLedger=ledger;focus=Ledger.Self;}
            var selected=ledger.SelectSource(focus);
            focus=selected.Key;
            var ordered=ledger.Ranking();
            double more=0,moreIce=0;
            otherSeconds.Clear();
            foreach(var row in ordered){
                if(players.Count>=7 && row!=selected){
                    more+=row.Total;moreIce+=row.Ice;
                    if(combatDps)otherSeconds.UnionWith(row.ActiveSlots);
                    continue;
                }
                Color c=row.Key=="?"?amber:row.Key.StartsWith("A:")?blue:teal;
                players.Add((DpsText.Actor(row.Key,row.Display),Value(row.Total),Value(ledger.Rate(row.Total,row,combatDps)),Share(row.Total,ledger.All.Total),IceText(row.Ice,ledger.All.Ice),(float)(row.Total/ledger.All.Total),c,row==selected));
            }
            if(more>0||moreIce>0)players.Add((T("其他成员","Others"),Value(more),Value(combatDps?more/Math.Max(1,otherSeconds.Count):ledger.Dps(more)),Share(more,ledger.All.Total),IceText(moreIce,ledger.All.Ice),(float)(more/ledger.All.Total),muted,false));
            string title=boss?T("首领战","Boss fight"):DpsText.Scope(finalView&&whole,whole,level,recap?.Number??stats.LevelNumber,stats.Previous);
            bool aggregate=boss||level||whole;
            var teamRate=Value(ledger.Rate(ledger.All.Total,ledger.All,combatDps));
            var teamTime=ledger.Seconds(ledger.All,combatDps).ToString("0.#");
            totals=aggregate?DpsText.Total(Value(ledger.All.Total),teamRate,teamTime,combatDps):null;
            heading=aggregate?title:title+"  "+Value(ledger.All.Total)+" / "+teamRate+" DPS"+(combatDps?" · "+teamTime+T("秒","s"):"");
            lastCrit=boss?T("首领战暴击率 ","Boss crit ")+ledger.Crit:
                DpsText.Crit(!aggregate,whole,aggregate?ledger.Crit:stats.PreviousCrit);
            summary=DpsText.Breakdown(focus,selected.Display,selected.Total==0);
            if(combatDps&&selected.Total>0)summary+=T(" · 输出 "," · Active ")+selected.ActiveSeconds+T(" 秒","s");
            foreach(int i in Enumerable.Range(0,selected.Parts.Length).OrderByDescending(i=>selected.Parts[i])){
                double n=selected.Parts[i];
                if(n<=0)continue;
                var key=(Channel)i;
                parts.Add((Label(key),Value(n),Value(ledger.Rate(n,selected,combatDps)),Share(n,selected.Total),null,(float)(n/selected.Total),key==Channel.Unknown?amber:blue,false));
            }
        }catch(Exception ex){Recover("snapshot",ex);}
    }
    [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
    float PreviewHeight()=>players.Count==0?218:77+(Plugin.SourceRows.Value?26+23*parts.Count:0)+(totals==null?0:23)+23*players.Count;
    public void LateUpdate(){
        if(Placement.Blocking)return;
        try{Placement.Tick(visible&&!blocked&&players.Count>0&&!Plugin.Enchanting()&&!Replay.Blocking,PreviewHeight());}
        catch(Exception e){Placement.Close();Plugin.Fail("resize",e);}
    }
    public void Start(){CritBloom.Init();}
    public void OnDestroy(){Placement.Close();Replay.Close();Recorder.Save();CritBloom.Dispose();}
    public void OnApplicationQuit(){Recorder.Save();}
    public void OnGUI(){
        if(Replay.Active){Replay.Draw();return;}
        bool editing=Placement.Active;
        if(!editing)CritBloom.Draw();
        if(Event.current.type!=EventType.Repaint || !editing&&(!visible || blocked || players.Count==0 || Plugin.Enchanting()))return;
        Color previous=GUI.color;
        try{
            float extra=totals==null?0:23;
            var rect=Placement.Bounds(PreviewHeight());
            float k=rect.k;
            if(k<=0)return;
            int size=Math.Max(9,(int)Math.Round(k*13));
            if(text==null){
                text=new GUIStyle(GUI.skin.label);
                measure=new GUIContent("");
                try{font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",size);if(font)text.font=font;}catch{}
                text.richText=false;text.wordWrap=false;text.clipping=TextClipping.Clip;
                text.padding=new RectOffset(0,0,0,0);text.alignment=TextAnchor.MiddleLeft;text.normal.textColor=Color.white;
                end=new GUIStyle(text);end.alignment=TextAnchor.MiddleRight;
                bold=new GUIStyle(text);bold.fontStyle=FontStyle.Bold;
            }
            if(text.fontSize!=size){text.fontSize=size;end.fontSize=size;bold.fontSize=size+1;}
            float x=rect.x,y=rect.y;
            // Capturing Panel fields can produce instance methods taking a
            // managed display class by ref. Only OnGUI belongs in IL2CPP.
            [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
            void Fill(float dx,float dy,float w,float h,Color c){
                GUI.color=c;GUI.DrawTexture(new Rect(x+dx*k,y+dy*k,w*k,h*k),Texture2D.whiteTexture);
            }
            [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
            void Put(float dx,float dy,float w,string s,Color c,GUIStyle style,bool fit=false){
                int old=0;
                if(fit&&s!=null&&(English||s=="战斗DPS"||s=="全局DPS")){
                    int point=style.fontSize;
                    measure.text=s;
                    float width=style.CalcSize(measure).x;
                    if(width>w*k){
                        old=point;
                        style.fontSize=Math.Max(7,(int)Math.Floor(point*w*k/width));
                    }
                }
                float shadow=Math.Max(1,MathF.Round(k));
                GUI.color=new Color(0,0,0,.85f);
                GUI.Label(new Rect(x+dx*k+shadow,y+dy*k+shadow,w*k,21*k),s,style);
                GUI.color=c;GUI.Label(new Rect(x+dx*k,y+dy*k,w*k,21*k),s,style);
                if(old>0)style.fontSize=old;
            }
            if(editing){
                GUI.color=new Color(.03f,.035f,.06f,.85f);
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
                Fill(0,0,448,rect.h/k,new Color(.065f,.08f,.12f,.97f));
            }
            Fill(0,0,448,2,teal);
            if(editing&&players.Count==0){
                Put(12,8,410,T("DPS 统计    /    位置预览","DPS meter    /    Position preview"),teal,bold,true);
                [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]
                void Example(int y0,string label,string damage,string rate,string share,Color color){
                    Put(14,y0,124,label,color,text,true);
                    Put(145,y0,80,damage,color,end);
                    Put(232,y0,80,rate,color,end);
                    Put(320,y0,94,share,color,end);
                }
                Example(34,T("成员","Player"),T("伤害","Damage"),DpsText.Mode(Plugin.CombatDps.Value),T("伤害占比","Share"),muted);
                Fill(10,60,328,22,new Color(.27f,.86f,.73f,.22f));
                Example(60,T("玩家 1","Player 1"),"12.4k","620","75%",teal);
                Fill(10,85,110,22,new Color(.35f,.6f,1,.25f));
                Example(85,T("玩家 2","Player 2"),"4.1k","205","25%",blue);
                Fill(10,118,428,1,muted);Put(12,125,410,T("玩家 1 · 来源占比","Player 1 · Damage sources"),blue,bold,true);
                Example(151,T("直接攻击","Direct hits"),"9.3k","465","75%",teal);
                Put(12,190,411,T("示例数据    /    拖动此处移动面板","Sample data    /    Drag to move the meter"),muted,text,true);
                Placement.Draw(rect,text);return;
            }
            float available=300*k;
            int titleSize=bold.fontSize;
            while(bold.fontSize>8 && bold.CalcSize(new GUIContent(heading)).x>available)bold.fontSize--;
            Put(11,6,303,heading,teal,bold);
            bold.fontSize=titleSize;
            if(Plugin.CritRate.Value)Put(317,6,120,lastCrit,new Color(1,.62f,.76f),end,true);
            if(totals!=null){
                int oldSize=text.fontSize;
                while(text.fontSize>8 && text.CalcSize(new GUIContent(totals)).x>424*k)text.fontSize--;
                Put(11,29,426,totals,Color.white,text);
                text.fontSize=oldSize;
            }
            Put(11,29+extra,115,T("成员","Player"),muted,text);
            Put(132,29+extra,61,T("伤害","DMG"),muted,end);Put(196,29+extra,62,DpsText.Mode(combatDps),muted,end,true);Put(259,29+extra,60,T("伤害占比","Share"),muted,end);
            var frost=new Color(.58f,.87f,1f);
            if(Plugin.IceColumn.Value)Put(324,29+extra,113,T("冰冻累积（占比）","Freeze (share)"),frost,end,true);
            float py=51+extra;
            for(int section=0;section<(Plugin.SourceRows.Value?2:1);section++){
                if(section==1){Fill(10,py+1,428,1,new Color(.5f,.62f,.7f,.38f));Put(11,py+4,424,summary,blue,bold,true);py+=26;}
                foreach(var row in section==0?players:parts){
                    Color c=row.tint;c.a=row.chosen?.33f:.15f;
                    Fill(9,py,430*row.amount,20,c);Fill(9,py,2,20,row.tint);
                    Put(15,py,116,row.label,row.tint,text,k<.85f||row.label?.Length>=10); Put(132,py,61,row.total,Color.white,end);
                    Put(196,py,62,row.rate,Color.white,end);Put(259,py,60,row.pct,row.tint,end);
                    if(section==0&&Plugin.IceColumn.Value){
                        Put(324,py,113,row.ice,frost,end,true);
                    }
                    py+=23;
                }
            }
            if(Plugin.Footer.Value)Put(11,py,410,DpsText.Footer(finalView,inTower),muted,text,true);
            Placement.Draw(rect,text);
            if(!editing&&!loadingRecap)lastRecap?.Drawn(lastLedger,Time.frameCount,Time.unscaledDeltaTime);
        }catch(Exception ex){Placement.Close();Recover("draw",ex);}finally{GUI.color=previous;}
    }
}

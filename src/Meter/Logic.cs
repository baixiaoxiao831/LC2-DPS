using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
namespace LC2Dps;

public enum Channel {
    Basic, Heavy, Skill, Passive, Equipment, Active, Rune, Summon, Element,
    Throw, Inscription, Alchemy, Special, Environment, Motion,
    Sulfur, Phosphor, Detonation, Fireball, Explosion, Lightning, PoisonSpring, Soul,
    BlackHole, FlameCoat, DodgeSlash, Bleed, Wave, Ground, Shadow, ElectricFlower,
    AmbushBlade, RealShadow, Afterimage, ShadowFollowup, DodgeAttack, Thorns, ChainLightning, Trap,
    BladeResonance, FrostBlade, UnmeltingIce, IceboundWand, SwordCasket, FallenHorn, CalamityEye, DawnBell,
    GroundFire, HeadAttack, Unknown
}
public static class Sources {
    // Item# also occurs on non-treasure effects. Index only actual passive IDs.
    static readonly HashSet<string> passiveIds=new(StringComparer.Ordinal);
    internal static void RegisterPassive(string id){
        const string prefix="PassiveProps_";
        if(id==null||!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length<=prefix.Length)return;
        passiveIds.Add(id);
        passiveIds.Add("Item#"+id[prefix.Length..]);
    }
    static Channel Treasure(string id)=>id switch{
        "Item#Curse_FrostBlade" or "PassiveProps_Curse_FrostBlade"=>Channel.FrostBlade,
        "Item#IceDirectAtk" or "PassiveProps_IceDirectAtk"=>Channel.UnmeltingIce,
        "Item#BigMonsterArmor" or "PassiveProps_BigMonsterArmor"=>Channel.IceboundWand,
        "Item#LC2Solo39" or "PassiveProps_LC2Solo39"=>Channel.SwordCasket,
        "Item#LC2Solo40" or "PassiveProps_LC2Solo40"=>Channel.FallenHorn,
        "Item#LC2Solo41" or "PassiveProps_LC2Solo41"=>Channel.CalamityEye,
        "Item#LC2Solo42" or "PassiveProps_LC2Solo42"=>Channel.DawnBell,
        _=>Channel.Unknown
    };
    public static bool? CritSample(bool actual,bool blocked,bool forced,bool unlocked)=>
        actual || forced || !blocked || unlocked ? actual : null;
    static string Key(string s){
        if(string.IsNullOrEmpty(s))return "";
        s=s.Substring(1+Math.Max(s.LastIndexOf('/'),s.LastIndexOf('\\'))).Trim();
        if(s.EndsWith("(Clone)",StringComparison.Ordinal))s=s[..^7].TrimEnd();
        if(s.EndsWith(".prefab",StringComparison.OrdinalIgnoreCase))s=s[..^7];
        return s;
    }
    public static Channel Detail(Channel prior,string origin,string asset,string special){
        if(prior is not (Channel.Unknown or Channel.Passive or Channel.Special or Channel.Motion or Channel.Element))return prior;
        var named=Treasure(origin);
        if(named!=Channel.Unknown)return named;
        switch(Key(origin)){
            case "Item#SulfurCrystal":case "PassiveProps_SulfurCrystal":case "SulfurCrystal":return Channel.Sulfur;
            case "Item#PhosphoriteFragment":case "PassiveProps_PhosphoriteFragment":case "PhosphoriteFragment":return Channel.Phosphor;
            case "Item#DetonationAgent":case "PassiveProps_DetonationAgent":case "DetonationAgent":return Channel.Detonation;
        }
        switch(Key(asset)){
            case "idp_FlyObject_PassiveFireBall":case "idp_FlyObject_PassiveFireBallExplosion":case "idp_FlyObject_PassiveFireBallS":return Channel.Fireball;
            case "prop_idp_Thunderbolt_LowDetail":case "prop_idp_Thunderbolt_Hyper":return Channel.Lightning;
            case "idp_FlyObject_CommonPoisonSpring":case "idp_FlyObject_CommonPoisonSpring_NoGroundEffect":return Channel.PoisonSpring;
            case "idp_FlyObject_MuramasaDebris_SoulBullet":return Channel.Soul;
            case "idp_item_BlackHole_Small":case "idp_item_BlackHole_Big":return Channel.BlackHole;
            case "idp_FlyObject_FlameCoatFireGround":return Channel.FlameCoat;
            case "idp_FlyObject_Hideyoshi_DodgeSlash":return Channel.DodgeSlash;
            case "idp_Item_ElectricFlower":return Channel.ElectricFlower;
        }
        if(prior is not (Channel.Unknown or Channel.Motion))return prior;
        if(Key(asset)=="idp_FlyObject_GroundFire")return Channel.GroundFire;
        if(Key(asset)=="idp_Staff_Skill_001_FireBallExplosion")return Channel.Skill;
        return special switch{
            "Un_Common_HeadAttack"=>Channel.HeadAttack,
            "Un_Common_ExplosionDamage"=>Channel.Explosion,"Un_Common_SpecialLightning"=>Channel.Lightning,
            "Un_Common_CommonPoisonSpring"=>Channel.PoisonSpring,"Un_Common_Bleed"=>Channel.Bleed,
            "Un_Common_BladeWave"=>Channel.Wave,"Un_Common_GroundDamage"=>Channel.Ground,
            "Gem_ShadowsHit"=>Channel.Shadow,_=>prior
        };
    }
    // A shared special identifies the kind of hit, but only the originating
    // power can distinguish the dual-blade shadow from the gem's extra hit.
    public static Channel Extra(Channel prior,string special,string power,string asset,int flags){
        if(prior is not (Channel.Unknown or Channel.Motion))return prior;
        const int Dodge=4,Trap=524288,Indirect=1073741824;
        switch(special){
            case "DB_Backstab":return Channel.AmbushBlade;
            case "DB_ShadowsHitTwice_Atk":
                return power switch {
                    "Battle#Battle_DB_ShadowsHitTwice"=>Channel.RealShadow,
                    "Gem#X_004"=>Channel.Afterimage,
                    _=>Channel.ShadowFollowup
                };
            case "BeHitDoDmg_SpAtk":return Channel.Thorns;
            case "None":
                if((flags&Trap)!=0)return Channel.Trap;
                if((flags&Dodge)!=0)return Channel.DodgeAttack;
                // The same projectile is also used by blue runes and skills.
                if(flags==Indirect&&Key(asset)=="idp_FlyObject_HeroArrow_Perfect_NoFragment"
                    &&(string.IsNullOrEmpty(power)||power=="Item#LighteningChain"))return Channel.ChainLightning;
                break;
        }
        if(string.IsNullOrEmpty(power))return prior;
        if(power.StartsWith("Inscription#",StringComparison.Ordinal))return Channel.Inscription;
        if(power.StartsWith("Equipment#",StringComparison.Ordinal)&&power.Length>10)return Channel.Equipment;
        if(power.StartsWith("Item#",StringComparison.Ordinal)||power.StartsWith("PassiveProps_",StringComparison.Ordinal)){
            var match=Detail(prior,power,null,null);
            if(match!=prior)return match;
            if(prior==Channel.Unknown&&passiveIds.Contains(power))return Channel.Passive;
        }
        return prior;
    }
    // Map the primary origin first; modifiers and sub-sources are not extra hits.
    public static Channel Pick(string source, string special, bool pet, bool rune, bool active, bool spell, bool thrown, bool heavy, bool basic){
        if(pet || source=="Summon")return Channel.Summon;
        switch(source){
            case "PassiveProps":return Channel.Passive;
            case "WeaponArmor":return Channel.Equipment;
            case "Skill":return Channel.Skill;
            case "ActiveProps":case "ExhaustProps":return Channel.Active;
            case "R":case "G":case "B":return Channel.Rune;
            case "Attr":return Channel.Element;
            case "Throw":return Channel.Throw;
            case "Breakable":return Channel.Environment;
            case "Inscription":return Channel.Inscription;
            case "Alchemy":return Channel.Alchemy;
            case "PowerDamageSource_Thunder":case "PowerDamageSource_Ability_AkhilProbability":return Channel.Special;
        }
        if(rune || special.StartsWith("Rune_",StringComparison.Ordinal))return Channel.Rune;
        if(special.StartsWith("Equipment_",StringComparison.Ordinal))return Channel.Equipment;
        if(special is "Un_Common_FireDamage" or "Un_Common_ElectricDamage" or "Un_Common_IceDamage" or "Un_Common_PoisonDamage")return Channel.Element;
        if(active)return Channel.Active;
        if(spell)return Channel.Skill;
        if(thrown)return Channel.Throw;
        if(heavy)return Channel.Heavy;
        if(basic)return Channel.Basic;
        if(source=="Motion")return Channel.Motion;
        return Channel.Unknown;
    }
    // Keep labels short enough for the source column. Language can change mid-run.
    public static string Label(Channel key)=>DpsText.English?EnglishLabel(key):key switch{
        Channel.BladeResonance=>"千刃共鸣",
        Channel.FrostBlade=>"寒冰邪刃",Channel.UnmeltingIce=>"不融冰",Channel.IceboundWand=>"冰封魔杖",
        Channel.SwordCasket=>"万剑遗匣",Channel.FallenHorn=>"亡者号角",Channel.CalamityEye=>"天灾之眼",Channel.DawnBell=>"破晓圣钟",
        Channel.GroundFire=>"地火",Channel.HeadAttack=>"头击",
        Channel.AmbushBlade=>"偷袭之刃",Channel.RealShadow=>"真实之影",Channel.Afterimage=>"灵魂石·残像",
        Channel.ShadowFollowup=>"影子追击",Channel.DodgeAttack=>"闪避攻击",Channel.Thorns=>"复仇荆棘之种",
        Channel.ChainLightning=>"雷霆锁链",Channel.Trap=>"场景陷阱",
        Channel.Sulfur=>"硫磺结晶",Channel.Phosphor=>"磷石碎块",Channel.Detonation=>"诱爆试剂",
        Channel.Fireball=>"爆燃火球",Channel.Explosion=>"爆炸",Channel.Lightning=>"雷击",
        Channel.PoisonSpring=>"毒泉",Channel.Soul=>"灵魂弹",Channel.BlackHole=>"湮灭之爪",
        Channel.FlameCoat=>"火焰风衣",Channel.DodgeSlash=>"弑魔胁差",Channel.Bleed=>"流血",
        Channel.Wave=>"剑气",Channel.Ground=>"地面伤害",Channel.Shadow=>"灵魂石·暗影",Channel.ElectricFlower=>"电弧花",
        Channel.Basic=>"普攻 / 轻击", Channel.Heavy=>"重击 / 蓄力", Channel.Skill=>"技能 / 法术",
        Channel.Passive=>"被动宝藏", Channel.Equipment=>"武器 / 护甲", Channel.Active=>"主动 / 消耗品",
        Channel.Rune=>"符文合计", Channel.Summon=>"召唤", Channel.Element=>"属性效果",
        Channel.Throw=>"投掷", Channel.Inscription=>"铭刻", Channel.Alchemy=>"炼金",
        Channel.Special=>"特殊效果", Channel.Environment=>"可破坏物", Channel.Motion=>"其他动作",
        _=>"来源未明"
    };
    static string EnglishLabel(Channel key)=>key switch{
        Channel.BladeResonance=>"Blade Resonance",
        Channel.FrostBlade=>"Glacial Blade",Channel.UnmeltingIce=>"Unmelting Ice",Channel.IceboundWand=>"Icebound Wand",
        Channel.SwordCasket=>"Sword Casket",Channel.FallenHorn=>"Horn of the Dead",Channel.CalamityEye=>"Calamity Eye",Channel.DawnBell=>"Dawn Bell",
        Channel.GroundFire=>"Ground Fire",Channel.HeadAttack=>"Head Attack",
        Channel.AmbushBlade=>"Sneak Blade",Channel.RealShadow=>"Shadow of Truth",Channel.Afterimage=>"Afterimage",
        Channel.ShadowFollowup=>"Shadow Strike",Channel.DodgeAttack=>"Dodge Attack",Channel.Thorns=>"Vengeful Thorn",
        Channel.ChainLightning=>"Thunder Chain",Channel.Trap=>"Traps",
        Channel.Sulfur=>"Sulfur Crystal",Channel.Phosphor=>"Phosphor Shard",Channel.Detonation=>"Detonation",
        Channel.Fireball=>"Fireball",Channel.Explosion=>"Explosion",Channel.Lightning=>"Lightning",
        Channel.PoisonSpring=>"Poison Spring",Channel.Soul=>"Soul Bolt",Channel.BlackHole=>"Annihilation",
        Channel.FlameCoat=>"Flame Coat",Channel.DodgeSlash=>"Wakizashi",Channel.Bleed=>"Bleed",
        Channel.Wave=>"Blade Wave",Channel.Ground=>"Ground DMG",Channel.Shadow=>"Shadow Gem",Channel.ElectricFlower=>"Arc Flower",
        Channel.Basic=>"Basic / Light",Channel.Heavy=>"Heavy / Charged",Channel.Skill=>"Skills / Spells",
        Channel.Passive=>"Treasures",Channel.Equipment=>"Weapon / Armor",Channel.Active=>"Active Items",
        Channel.Rune=>"Runes",Channel.Summon=>"Summons",Channel.Element=>"Elements",
        Channel.Throw=>"Thrown Items",Channel.Inscription=>"Inscriptions",Channel.Alchemy=>"Alchemy",
        Channel.Special=>"Special Effects",Channel.Environment=>"Breakables",Channel.Motion=>"Other Moves",
        _=>"Unknown"
    };
    // NpcLoc.json partner IDs and unambiguous aliases. NPC-SP-005 is shared by different companions.
    public static bool IsPet(bool ai,bool flagged,string entity){
        if(ai)return false;
        if(string.IsNullOrEmpty(entity))return flagged;
        string key=Key(entity);
        if(key.Equals("DemonSpider_Ally",StringComparison.OrdinalIgnoreCase))return true;
        return flagged && PartnerId(key)==null;
    }
    // NPC-SP-005 is ambiguous. Use the actual partner asset where available.
    public static string PartnerIdentity(string value){
        string key=Key(value);
        if(key.EndsWith(".asset",StringComparison.OrdinalIgnoreCase))key=key[..^6];
        if(key.StartsWith("EntityData_",StringComparison.OrdinalIgnoreCase))key=key[11..];
        if(Partners.ContainsKey(key))return key.ToLowerInvariant();
        return Alias.GetValueOrDefault(key);
    }
    static readonly Dictionary<string,string> Partners=new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,string> Alias=new(StringComparer.OrdinalIgnoreCase);
    static readonly Dictionary<string,string> UniqueLabels=new(StringComparer.Ordinal);
    static Sources(){
        void Add(string id,string label,string alias=null){
            Partners.Add(id,label);
            if(alias!=null)Alias.Add(alias,id);
            if(!UniqueLabels.TryAdd(label,id))UniqueLabels[label]=null;
        }
        Add("partner_hero_bow","瑟林","npc-sp-003");
        Add("partner_hero_dachi","霞");
        Add("partner_hero_db","玄影","npc-sp-004");
        Add("partner_hero_fd","布莱泽利","npc-sp-006");
        Add("partner_hero_shw","艾娜","npc-sp-007");
        Add("partner_hero_staff","雷文","npc-sp-008");
        Add("partner_hero_staff_magiccraft","“穿越勇者”","npc-sp-010");
        Add("partner_hero_thw","纳瓦尔","npc-sp-009");
        Add("partner_herop_chuhe","楚仙子","npc-player-004");
        Add("partner_herop_delta","德塔","npc-player-001");
        Add("partner_herop_fuchia","芙卡希","npc-player-002");
        Add("partner_herop_haste","哈斯特","npc-player-007");
        Add("partner_herop_kiwi","基维","npc-player-008");
        Add("partner_herop_luegong","略攻","npc-player-006");
        Add("partner_herop_starknows","星星知多少","npc-player-005");
        Add("partner_herop_yeloong","野龙","npc-player-003");
        Add("partner_herosp_furry","“武器大师”");
        Add("partner_herosp_furryfight","“武器大师”");
        Add("partner_herosp_nadia","娜迪亚","npc-sp-001");
        Add("partner_herosp_nia","尼娅","npc-sp-002");
        Add("partner_herosp_weaponmaster","“武器大师”","npc-013");
    }
    public static string PartnerId(string value)=>PartnerIdentity(value) is string id?Partners[id]:null;
    // NpcLoc.json display names only. Partner matching and recordings use the
    // original labels; never pass a player's nickname through this lookup.
    internal static string EnglishPartner(string name)=>name switch{
        "瑟林"=>"Seren","霞"=>"Kasumi","玄影"=>"Shadow","布莱泽利"=>"Blazeley",
        "艾娜"=>"Elena","雷文"=>"Raven","“穿越勇者”"=>"Otherworld Hero","纳瓦尔"=>"Navarre",
        "楚仙子"=>"Chu Xianzi","德塔"=>"Delta","芙卡希"=>"Fuchia","哈斯特"=>"Hasta",
        "基维"=>"Kiwi","略攻"=>"Luegong","星星知多少"=>"Star Knows","野龙"=>"Yeloong",
        "“武器大师”"=>"Weapon Master","娜迪亚"=>"Nadia","尼娅"=>"Nia",
        _=>name
    };
    internal static string UniquePartner(string label)=>label==null?null:UniqueLabels.GetValueOrDefault(label);
    public static string CleanName(string value){
        if(string.IsNullOrWhiteSpace(value))return null;
        string name=System.Text.RegularExpressions.Regex.Replace(value,"<[^>]*>","").Replace("\r"," ").Replace("\n"," ").Replace("\t"," ").Trim();
        if(name.Contains("Partner_Hero",StringComparison.OrdinalIgnoreCase)||
           name.StartsWith("NPC-Player-",StringComparison.OrdinalIgnoreCase)||
           name.StartsWith("NPC-SP-",StringComparison.OrdinalIgnoreCase)||
           name.Equals("NPC-013",StringComparison.OrdinalIgnoreCase))return PartnerId(name);
        if(name.Length==0||System.Text.RegularExpressions.Regex.IsMatch(name,@"^AI\s*\d*$",System.Text.RegularExpressions.RegexOptions.IgnoreCase))return null;
        return name;
    }
    public static string Value(double n){
        var (d,u)=n>=1e9?(1e9,"B"):n>=1e6?(1e6,"M"):n>=1e3?(1e3,"k"):(1.0,"");
        return (n/d).ToString(d>1?"0.##":"0.#",CultureInfo.InvariantCulture)+u;
    }
    public static double IceDelta(double before,double after)=>
        double.IsFinite(before)&&double.IsFinite(after)&&before>=0&&after>before?after-before:0;
    public static string IceText(double amount,double total)=>total<=0?"—":Value(amount)+DpsText.T("（"," (")+Share(amount,total)+DpsText.T("）",")");
    public static string Share(double n,double all){
        if(all<=0 || n<=0)return "0%";
        double percent=n/all*100;
        return percent<.05?"<0.1%":percent.ToString("0.#",CultureInfo.InvariantCulture)+"%";
    }
}
// A partner is recreated on level load. Reserve a single actor per stage for
// each identity. Never fold a second instance in the same stage into the first.
public sealed class PartnerRoster {
    readonly Dictionary<int,string> keys=new();
    readonly Dictionary<string,string> primary=new();
    readonly Dictionary<(string,int),int> occupied=new();
    public void Reset(){keys.Clear();primary.Clear();occupied.Clear();}
    public string Resolve(int instance,int stage,string identity){
        bool seen=keys.TryGetValue(instance,out string key);
        key??="A:unit:"+instance;
        if(stage>0&&!string.IsNullOrEmpty(identity)){
            if(primary.TryGetValue(identity,out string shared)){
                if(!seen&&!occupied.ContainsKey((identity,stage)))key=shared;
            }else{
                if(!seen)key="A:"+identity;
                primary.Add(identity,key);
            }
            occupied.TryAdd((identity,stage),instance);
        }
        return keys[instance]=key;
    }
}
// Per-run diagnostic totals use exactly the net damage credited to the local
// player. Keep the number of keys bounded, including on modded maps.
public sealed class LocalUnknown {
    public readonly Dictionary<string,(int Count,double Damage)> Groups=new();
    public void Add(string key,Channel source,double amount,string tag){
        if(key!=Ledger.Self||source!=Channel.Unknown||!double.IsFinite(amount)||amount<=0)return;
        if(string.IsNullOrEmpty(tag))tag="no metadata";
        if(Groups.Count>=48&&!Groups.ContainsKey(tag))tag="other";
        var prior=Groups.GetValueOrDefault(tag);
        Groups[tag]=(prior.Count+1,prior.Damage+amount);
    }
}
public sealed class Row {
    public readonly string Key;
    public string Display;
    public readonly double[] Parts=new double[(int)Channel.Unknown+1];
    public double Total,Ice;
    // A slot is shared by every actor in the same second of the same room.
    // Retain the keys so a collapsed group can use their union as well.
    internal readonly HashSet<long> ActiveSlots=new();
    public int ActiveSeconds=>ActiveSlots.Count;
    public Row(string key,string display){Key=key;Display=display;}
    public void Add(Channel c,double damage){Parts[(int)c]+=damage;Total+=damage;}
}
public sealed class Ledger {
    public Row All=new("ALL","全部来源");
    public const string Self="LOCAL";
    readonly Row emptySelf=new(Self,"自己");
    public Row SelectSource(string key)=>key=="ALL"?All:Actors.GetValueOrDefault(key)??Actors.GetValueOrDefault(Self)??emptySelf;
    public readonly Dictionary<string,Row> Actors=new();
    double first=-1,last,finished;
    int room;
    int hits,crits;
    public string Crit=>hits==0?"—":Sources.Share(crits,hits);
    public void RecordCrit(bool critical){hits++;if(critical)crits++;}
    public double Duration=>finished+(first<0?0:Math.Max(1,last-first));
    public double Dps(double n)=>n/Math.Max(1,Duration);
    public double Seconds(Row row,bool combat)=>combat?row.ActiveSeconds:Duration;
    public double Rate(double n,Row row,bool combat)=>n/Math.Max(1,Seconds(row,combat));
    public void Next(){
        if(first>=0)room++;
        finished=Duration;first=-1;last=0;
    }
    public void Credit(double now,string key,string display,Channel part,double amount){
        if(!double.IsFinite(now)||!double.IsFinite(amount)||amount<=0)return;
        if(first<0)first=now;
        last=Math.Max(last,now);
        if(!Actors.TryGetValue(key,out var row))Actors[key]=row=new(key,display);
        if(key.StartsWith("A:",StringComparison.Ordinal))row.Display=display;
        // The first positive hit starts the room's 1s buckets. Ice-only
        // samples and zero/invalid hits never open a bucket.
        long slot=((long)room<<32)|(uint)Math.Max(0,now-first);
        row.ActiveSlots.Add(slot);All.ActiveSlots.Add(slot);
        row.Add(part,amount); All.Add(part,amount);
    }
    public void CreditIce(string key,string name,double amount){
        if(!Actors.TryGetValue(key,out var row))Actors[key]=row=new(key,name);
        if(key.StartsWith("A:",StringComparison.Ordinal))row.Display=name;
        row.Ice+=amount;All.Ice+=amount;
    }
    public Row[] Ranking()=>Actors.Values.OrderByDescending(x=>x.Total).ToArray();
}
// Keep the ledgers by reference. The killing hit may be credited after the
// clear callback, and the next run can preload while results are still open.
internal sealed class BossRecap {
    internal readonly Ledger Boss,Stage,Run;
    internal readonly int Number;
    internal bool LeftRoom;
    const double Seconds=15;
    double shown;
    int lastFrame=-2;
    internal BossRecap(Meter meter){
        Boss=meter.Room;Stage=meter.Level;Run=meter.Run;Number=meter.LevelNumber;
    }
    internal Ledger Current=>shown<Seconds?Boss:shown<2*Seconds?Stage:Run;
    internal void Skip()=>shown=2*Seconds;
    internal void Drawn(Ledger ledger,int frame,float delta){
        if(ledger!=Current||ledger==Run||frame==lastFrame)return;
        // No time spent in a hidden HUD, replay, loading gap or menu.
        if(frame==lastFrame+1 && delta>0 && delta<=.5f)shown+=delta;
        lastFrame=frame;
    }
}
public sealed class Meter {
    public Ledger Room=new(),Level=new(),Run=new();
    public int LevelNumber {get;private set;}
    public bool LevelDone {get;private set;}
    public bool Settling {get;private set;}
    public bool Closed {get;private set;}
    // A camp preload may start another round before the final UI closes.
    public Ledger Report {get;private set;}
    internal BossRecap Recap {get;private set;}
    public Ledger View(bool run)=>Report??(run?Run:LevelDone?Level:Room);
    // The tower is optional. During entry Room can still belong to the
    // castle boss until the first tower sample, so do not present it yet.
    public Ledger HudView(bool run,bool tower,int stage){
        if(Report!=null||!tower)return View(run);
        return stage>0&&LevelNumber==stage&&Room.All.Total>0?Room:null;
    }
    public void BeginRound(){
        var displayed=Report;
        var recap=Recap;
        NewRun();
        Report=displayed;
        if(displayed!=null&&recap?.Run==displayed)Recap=recap;
    }
    public void OnHitLevel(int number){
        if(number<=0)return;
        Settling=Closed=false;
        if(LevelNumber>0 && number!=LevelNumber){
            Recap=null;
            NewRoom();
            Level=new();
            LevelDone=false;
        }
        LevelNumber=number;
    }
    public void CompleteLevel(){LevelDone=true;Clear();}
    internal void CompleteBoss(){
        CompleteLevel();
        if(Recap?.Boss!=Room)Recap=new BossRecap(this);
    }
    internal void EndRecap()=>Recap=null;
    internal void ResumeCombat(){
        if(Recap==null||!Recap.LeftRoom||Report!=null)return;
        Recap=null;
        // NewRoom has already closed both duration counters. Prepare an
        // empty live room even if its very first hit will also clear it.
        Room=new();Previous=false;LevelDone=false;
    }
    public void Settle(){
        // Unity may set up and hide the results UI while loading a new run.
        if(Run.All.Total<=0)return;
        Report=Run;Settling=true;Closed=false;
    }
    public void CloseSettlement(){if(Report!=null)Recap=null;Report=null;if(Settling){Settling=false;Closed=true;}}
    public bool Previous {get;private set;}
    public string PreviousCrit {get;private set;}="—";
    public void Clear(){
        Previous=Room.All.Total>0||Room.All.Ice>0;
        if(Previous)PreviousCrit=Room.Crit;
    }
    public void AddIce(string key,string name,double amount,bool closing){
        if(!double.IsFinite(amount)||amount<=0||Closed||Report!=null)return;
        if(!closing)Recap=null;
        if(Previous&&!closing){Room=new();Previous=false;Run.Next();Level.Next();LevelDone=false;}
        Room.CreditIce(key,name,amount);Level.CreditIce(key,name,amount);Run.CreditIce(key,name,amount);
        if(closing)Clear();
    }
    public void Add(double now,string key,string display,Channel part,double amount)=>Add(now,key,display,part,amount,false);
    public void Add(double now,string key,string display,Channel part,double amount,bool closing)=>Add(now,key,display,part,amount,closing,null);
    public void Add(double now,string key,string display,Channel part,double amount,bool closing,bool? critical){
        if(!double.IsFinite(now)||!double.IsFinite(amount)||amount<=0)return;
        if(!closing)Recap=null;
        // Only the combat hook admits damage. UI callbacks must never veto it.
        if(!closing || Report!=Run)Report=null;
        if(!closing||Closed){Closed=false;Settling=false;}
        if(Previous && !closing){Room=new();Previous=false;Run.Next();Level.Next();LevelDone=false;}
        if(key==Ledger.Self && part!=Channel.Summon && critical.HasValue){
            Room.RecordCrit(critical.Value);Level.RecordCrit(critical.Value);Run.RecordCrit(critical.Value);
        }
        Room.Credit(now,key,display,part,amount); Level.Credit(now,key,display,part,amount); Run.Credit(now,key,display,part,amount);
        if(closing)Clear();
    }
    public void NewRoom(){
        if(Recap!=null)Recap.LeftRoom=true;
        Clear();Run.Next();Level.Next();
    }
    public void NewRun(){Recap=null;Report=null;Run=new();Level=new();Room=new();Previous=false;LevelNumber=0;LevelDone=Settling=Closed=false;PreviousCrit="—";}
}

$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom("$env:LC2_GAME_DIR/BepInEx/core/Mono.Cecil.dll")
$game=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$env:LC2_GAME_DIR/BepInEx/interop/LC2.Core.dll")
$flags=($game.MainModule.GetType('LC2.AttackType').Fields | Where-Object HasConstant | ForEach-Object {"$($_.Name)=$($_.Constant)"}) -join ','
$game.Dispose()
$src=Get-Content "$PSScriptRoot/../src/Meter/Dps.cs" -Raw
$start=$src.IndexOf('    static Channel Refine(')
$end=$src.IndexOf('internal static partial class DpsText',$start)
$methods=$src.Substring($start,$end-$start).TrimEnd().TrimEnd('}')
$logic=Get-Content "$PSScriptRoot/../src/Meter/Logic.cs" -Raw
$net=(Get-Content "$PSScriptRoot/../src/Meter/NetHit.cs" -Raw).Replace('namespace LC2Dps;','').Replace('using System;','')
Add-Type -TypeDefinition @"
using static LC2Dps.Sources;
$logic
$net
static class DpsText {public static bool English=false; public static string T(string zh,string en)=>zh;}
class Fly { public class Independent_FlyObject:BladeTest.Entity {public BladeTest.Source mFlyObjectDamageSource=>null;} }
public class BladeTest {
    enum AttackType { $flags }
    public class Entity {
        public string AssetName; public string EntityDataAssetID=>null; public string name=>null;
        public static implicit operator bool(Entity e)=>e!=null;
        public T TryCast<T>() where T:class=>null;
        public T GetComponent<T>() where T:class=>null;
        public Entity Owner=>null; public string SourceMotionName=>null;
    }
    class Creature:Entity{}
    public record Source(string mType,string mStr);
    record DamageInfo(Source mDamageSource,AttackType mAttackType,string mSpecialAttackType="None");
    record DisposeHitInfo(DamageInfo mDamageInfo,Entity mAtkBox=null,int ID=1);
    static HashSet<string> samples=new();
    static class Logger {public static void LogInfo(string s){}}
    static void Fail(string why,Exception e)=>throw new Exception(why,e);
    static string PowerOf(Entity box)=>throw new Exception("PFAL lookup");
    $($methods.Replace('LC2.FlyObject.','Fly.'))
    static void Check(bool ok,string why){if(!ok)throw new Exception(why);}
    public static void Test(){
        const string id="Item#LC2BladeResonance";
        var flags=AttackType.SecondaryAttack|AttackType.AOEAttack;
        var d=new DamageInfo(new Source("PassiveProps",id),flags);
        var prior=Identify(d,false);
        Check(prior==Channel.Passive && Identify(d,true)==Channel.Summon,"parent");
        var blade=Refine(prior,new(d),new Entity{AssetName="idp_item_BlackHole_Big"},10,out _);
        Check(blade==Channel.BladeResonance,"origin before projectile");
        foreach(string s in new[]{null,"Item#LC2BladeResonanceExtra","Item#LC2FeverHeart"}){
            var other=new DamageInfo(new Source("PassiveProps",s),flags);
            Check(Refine(prior,new(other),null,5,out _)==Channel.Passive,"false positive");
        }
        Check(Extra(Channel.Unknown,"None",id,null,(int)flags)==Channel.Unknown,"scope alone");
        var meter=new Meter();
        var outer=new Hit(1,10,200,null);
        var gravity=new Hit(1,10,180,outer);
        float hp=170;
        for(int i=0;i<6;i++){
            foreach(int target in new[]{1,2}){
                var h=new Hit(target,10,hp,gravity);
                var amount=h.Finish(hp-10);
                Check(amount==10 && h.Finish(hp-10)==0,"per target");
                meter.Add(i,"LOCAL","self",blade,amount,false,i%2==0);
            }
            hp-=10;
        }
        meter.Add(6,"LOCAL","self",Channel.BlackHole,gravity.Finish(hp));
        meter.Add(6,"LOCAL","self",Channel.Basic,outer.Finish(hp));
        meter.Add(6,"P:2","other",blade,new Hit(3,10,3,null).Finish(-50),false,true);
        meter.Add(6,"LOCAL","self",blade,new Hit(4,10,50,null).Finish(50),false,true);
        foreach(var ledger in new[]{meter.Room,meter.Level,meter.Run}){
            var local=ledger.Actors["LOCAL"];
            var p=local.Parts;
            Check(p[(int)blade]==120 && p[(int)Channel.Passive]==0 && p[(int)Channel.Basic]==20 &&
                p[(int)Channel.BlackHole]==10 && local.Total==150 && p.Sum()==150,"nested totals");
            Check(ledger.Actors["P:2"].Parts[(int)blade]==3 && ledger.All.Total==153 &&
                ledger.All.Parts.Sum()==153 && ledger.Crit=="50%","owner, overkill, crit");
        }
    }
}
"@
[LC2Dps.BladeTest]::Test()
'PASS passive origin, no PFAL dependency, 6 x 2 AoE, nested basic and gravity, overkill, zero damage, crit, owner and team totals'

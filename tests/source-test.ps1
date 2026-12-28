$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom("$env:LC2_GAME_DIR/BepInEx/core/Mono.Cecil.dll")
$path=$env:LC2_PLUGIN
[void][Reflection.Assembly]::LoadFrom($path)
$game=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$env:LC2_GAME_DIR/BepInEx/interop/LC2.Core.dll").MainModule
$plugin=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($path).MainModule.GetType('LC2Dps.Plugin')
$direct='LC2.Power.PFAL_DoDirectlyDamage'
if($game.GetType('LC2.Power.PFAL_Battle_DamageAddTo').BaseType.FullName -ne $direct){throw 'changed followup class'}
$hook=@($game.GetType($direct).Methods | Where-Object {$_.IsPublic -and !$_.IsStatic -and $_.Name -eq 'DamageHappen' -and $_.Parameters.Count -eq 4})
if($hook.Count -ne 1 -or $hook[0].ReturnType.FullName -ne 'System.Void' -or
   ($hook[0].Parameters.ParameterType.FullName -join ',') -cne 'LC2.Entity,LC2.AtkBox,LC2.Entity,LC2.BeAtkBoxInfo'){throw 'dispatch signature'}
$pre=$plugin.Methods | Where-Object Name -eq EnterDirect
$post=$plugin.Methods | Where-Object Name -eq LeaveDirect
if(!$pre.IsStatic -or !$post.IsStatic -or $pre.Parameters[0].ParameterType.FullName -ne $direct -or
   $pre.Parameters[1].ParameterType.FullName -ne 'LC2.AtkBox' -or $pre.Parameters[2].ParameterType.FullName -ne ($post.Parameters[0].ParameterType.FullName+'&')){throw 'scope signatures'}
$flags=@{DodgeAttack=4;TrapAttack=524288;NotExactlyAttack=1073741824;RecoverMPAttack=536870912;WeakAttack=4096}
foreach($f in $flags.Keys){
 if(($game.GetType('LC2.AttackType').Fields|Where-Object Name -eq $f).Constant -ne $flags[$f]){throw "flag $f"}
}
$values=@{DB_Backstab=7009;DB_ShadowsHitTwice_Atk=7000;BeHitDoDmg_SpAtk=1600}
foreach($k in $values.Keys){
 if(($game.GetType('LC2.SpecialAttackType').Fields|Where-Object Name -eq $k).Constant -ne $values[$k]){throw "special $k"}
}
'PASS native damage source signatures, attack types and special IDs'
$shadow='DB_ShadowsHitTwice_Atk'
$arrow='idp_FlyObject_HeroArrow_Perfect_NoFragment'
$cases=@(
 @('None','Item#Curse_FrostBlade','',1073741824,'FrostBlade'),
 @('None','Item#IceDirectAtk','',1073741824,'UnmeltingIce'),
 @('None','Item#BigMonsterArmor','',1073741824,'IceboundWand'),
 @('None','Item#LC2Solo39','',1073741824,'SwordCasket'),
 @('None','Item#LC2Solo41','',1073741824,'CalamityEye'),
 @('None','Item#LC2Solo42','',1073741824,'DawnBell'),
 @('None','Item#IceDirectAtk_fake','',1073741824,'Unknown'),
 @('DB_Backstab','','',536870912,'AmbushBlade'),
 @($shadow,'','',4096,'ShadowFollowup'),
 @('None','','',536870916,'DodgeAttack'),
 @($shadow,'Gem#X_004','',4096,'Afterimage'),
 @($shadow,'Battle#Battle_DB_ShadowsHitTwice','',4096,'RealShadow'),
 @($shadow,'Gem#X_004_fake','',4096,'ShadowFollowup'),
 @('BeHitDoDmg_SpAtk','','',1073741824,'Thorns'),
 @('None','',$arrow,1073741824,'ChainLightning'),
 @('None','Buff#SparkHold',$arrow,1073741824,'Unknown'),
 @('Rune_Blue_SparkAtk2','',$arrow,1073741824,'Unknown'),
 @('None','',$arrow,512,'Unknown'),
 @('None','','sc_ci_sp_trap01_collider_Variant',17301504,'Trap'),
 @('None','','',1073741824,'Unknown'),
 @('None','','',536870912,'Unknown'),
 @('None','','',4096,'Unknown')
)
$meter=[LC2Dps.Meter]::new()
$audit=[LC2Dps.LocalUnknown]::new()
$i=0
foreach($p in $cases){
 $result=[LC2Dps.Sources]::Extra('Unknown',$p[0],$p[1],$p[2],$p[3])
 if($result.ToString() -cne $p[4]){throw "$p got $result"}
 if($result -ne 'Unknown' -and [LC2Dps.Sources]::Label($result) -eq '来源未明'){throw "missing title $result"}
 foreach($prior in 'Rune','Basic','Summon','Skill','DodgeSlash','Heavy','Explosion','Passive','Active'){
  if([LC2Dps.Sources]::Extra($prior,$p[0],$p[1],$p[2],$p[3]).ToString() -cne $prior){throw "priority $prior"}
 }
 $i++
 $meter.Add($i,'LOCAL','自己',$result,100)
 $audit.Add('LOCAL',$result,100,$p[0])
 $audit.Add('P:1','Unknown',1000,'remote')
 $audit.Add('A:1','Unknown',1000,'ai')
}
$self=$meter.Run.Actors['LOCAL']
if($self.Total -ne 100*$cases.Count -or $meter.Run.All.Total -ne $self.Total -or
   ($self.Parts|Measure-Object -Sum).Sum -ne $self.Total -or $audit.Groups.ContainsKey('ai') -or
   $audit.Groups.ContainsKey('remote') -or ($audit.Groups.Values.Item2|Measure-Object -Sum).Sum -ne $self.Parts[[int][LC2Dps.Channel]::Unknown]){throw 'permission, unknown or total'}
foreach($i in 1..500){$audit.Add('LOCAL','Unknown',1,"tag-$i")}
if($audit.Groups.Count -gt 49 -or ($audit.Groups.Values.Item2|Measure-Object -Sum).Sum -ne (500+$self.Parts[[int][LC2Dps.Channel]::Unknown])){throw 'overflow'}
'PASS treasure power fallback, shadow ambiguity, flagged projectile, priority, local-only diagnostic totals and cap'
$cs=Get-Content "$PSScriptRoot/../src/Meter/Dps.cs" -Encoding UTF8 -Raw
$start=$cs.IndexOf('    public static void EnterDirect(')
$methods=$cs.Substring($start,$cs.IndexOf('    static readonly LocalUnknown',$start)-$start)
Add-Type -TypeDefinition @"
using System;
public class DirectTest {
    public class LC2 { public class Power { public class PFAL_DoDirectlyDamage {
        public PFAL_DoDirectlyDamage _powerBase=>this;
        public PFAL_DoDirectlyDamage PowerData=>this;
        public string mPowerType,_powerType;
    }}}
    public class AtkBox {public IntPtr Pointer;}
    public readonly record struct DirectScope(IntPtr Box,LC2.Power.PFAL_DoDirectlyDamage Action,int Frame);
    [ThreadStatic] static DirectScope directScope;
    static class Time { public static int frameCount=1; }
    static void Fail(string message,Exception e)=>throw new Exception(message,e);
$methods
    public static void Test(){
        var a=new AtkBox{Pointer=(IntPtr)1};var b=new AtkBox{Pointer=(IntPtr)2};
        var outer=new LC2.Power.PFAL_DoDirectlyDamage{mPowerType="Gem#X_004"};
        var inner=new LC2.Power.PFAL_DoDirectlyDamage{_powerType="Battle#Battle_DB_ShadowsHitTwice"};
        EnterDirect(outer,a,out var old);
        if(PowerOf(a)!=outer.mPowerType||PowerOf(b)!=null||PowerOf(null)!=null)throw new Exception("outer");
        EnterDirect(inner,b,out var tmp);
        if(PowerOf(b)!=inner._powerType||PowerOf(a)!=null)throw new Exception("inner");
        LeaveDirect(tmp);
        if(PowerOf(a)!=outer.mPowerType)throw new Exception("restore");
        Time.frameCount++;
        if(PowerOf(a)!=null)throw new Exception("stale");
        LeaveDirect(old);
        if(PowerOf(a)!=null)throw new Exception("leak");
    }
}
"@
[DirectTest]::Test()
'PASS nested dispatch, box match, fallback, restoration and stale frame'

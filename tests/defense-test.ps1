$ErrorActionPreference='Stop'
$file=$env:LC2_PLUGIN
[void][Reflection.Assembly]::LoadFrom($file)
$logic=[LC2ElementBars.Logic]
$style=[LC2ElementBars.BossStyle]
foreach($case in @(
 @(0,0,0,0,0,'0%'), @(.3,.2,0,0,.44,'44%'), @(.6,.7,0,0,.8,'80%'),
 @(.6,.7,-.5,0,.9,'90%'), @(0,0,.2,0,0,'0%'), @(0,0,-2,0,1,'100%'),
 @(0,0,0,.2,-.2,'易伤20%'), @(.1,.25,0,0,.325,'32.5%'),
 @(.2,0,-.25,.25,.25,'25%'), @(-.2,0,0,0,0,'0%')
)){
 $rate=$logic::NetReduction($case[0],$case[1],$case[2],$case[3],.8)
 if([math]::Abs($rate-$case[4]) -gt .000001 -or $logic::Reduction($rate) -cne $case[5]){throw "rate $case"}
}
if($logic::Reduction([float]::NaN) -ne '—' -or $logic::Reduction(-0.00001) -ne '0%'){throw 'invalid/rounding'}
if(((-2,-1,0,1,2,3,4,9 | ForEach-Object {$logic::Resistance($_)}) -join ',') -cne '-2,-1,0,1,2,3,免疫,免疫'){throw 'resistance'}
'PASS net and flat reduction inputs, caps, final scaling, vulnerability, signed levels and immunity'
$cases=0
foreach($mask in 0..15){
 foreach($active in 0..15){
  if(($active -band $mask) -ne $active){continue}
  $levels=[float[]]@(0,0,0,0)
  $resist=[int[]]@(-2,0,3,4)
  $def=if(!$active){0}elseif($active%2){-3.25}else{20}
  $expect=@("防御 $def")
  if($active -eq 0){$rate=0;$flat=0;$expect+='0%'}
  elseif($active % 2){$rate=-.2;$flat=8;$expect+=@('易伤20%','固定减8')}
  else{$rate=.325;$flat=-5;$expect+=@('32.5%','固定增5')}
  if($mask){$expect+='异常抗性'}
  $count=0
  foreach($i in 0..3){
   if($active -band (1 -shl $i)){$levels[$i]=.25*($i+1);$count++}
   if($mask -band (1 -shl $i)){$expect+=$logic::Resistance($resist[$i])}
  }
  $wide=$style::StatusWidth($count,$mask,$resist,$rate,$flat,$def)
  $high=$style::StatusHeight($count)
  $state=@{bars=0;bottom=0;right=0;last=0;labels=@();shield=0}
  $pixel=[Action[float,float,float,float,uint32]]{
   param($px,$py,$pw,$ph,$rgba)
   if($px -lt 0 -or $py -lt 0 -or $pw -le 0 -or $ph -le 0 -or ($px+$pw) -gt $wide -or ($py+$ph) -gt $high){throw "pixel bounds $mask $active"}
   if($pw -eq 77 -and $ph -eq 11){$state.bars++;if($py -lt 23){throw 'bar overlaps header'}}
   if($rgba -eq 0xffc261ffu){$state.shield++}
   if($px+$pw -gt $state.right){$state.right=$px+$pw}
   if($py+$ph -gt $state.bottom){$state.bottom=$py+$ph}
  }
  $label=[Action[float,float,float,float,string,uint32]]{
   param($px,$py,$pw,$ph,$value,$rgba)
   if($px -lt $state.last -or $px+$pw -gt $wide -or $py -ne 0 -or $ph -ne 21){throw "label bounds $value"}
   $state.last=$px+$pw;$state.labels+=$value
  }
  $style::DrawStatus($pixel,$label,$levels,$mask,$resist,$rate,$flat,$def)
  if($state.shield -le 0 -or $state.bars -ne $count -or $state.right -ne $wide -or $state.bottom -ne $high -or ($state.labels -join '|') -cne ($expect -join '|')){throw "layout $mask $active"}
  $cases++
 }
}
if($cases -ne 81){throw 'coverage'}
'PASS 81 defense layouts including zero buildup, all elemental toggle combinations, signed flat amounts and original buildup'
[void][Reflection.Assembly]::LoadFrom("$env:LC2_GAME_DIR/BepInEx/core/Mono.Cecil.dll")
$module=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($file).MainModule
$attr=$module.GetType('LC2Dps.Plugin').CustomAttributes | Where-Object {$_.AttributeType.FullName -eq 'BepInEx.BepInPlugin'}
if(($attr.ConstructorArguments.Value -join '/') -ne 'lc2.local.dps/LC2 DPS/0.1.44'){throw 'plugin metadata'}
$overlay=$module.GetType('LC2ElementBars.Overlay')
$read=($overlay.Methods | Where-Object Name -eq 'Read').Body.Instructions -join "`n"
if($read -notmatch '(?s)GetCurrentHpValue.*ReadDefense.*_attrCounterDic'){throw 'zero buildup ordering'}
$defense=($overlay.Methods | Where-Object Name -eq 'ReadDefense').Body.Instructions
if((($defense | Where-Object {$_.OpCode.Name -eq 'ldc.i4'}).Operand -join ',') -ne '2022,2020,4900,2023,2021,2025'){throw 'defense keys'}
$refs=@($defense | Where-Object {$_.Operand.DeclaringType.Namespace -eq 'LC2'} | ForEach-Object {$_.Operand.Name})
if(($refs -join ',') -ne 'GetAttrTypeLevel,GetData,GetData,GetData,GetData,get_TotalMaxReduceDmgRate,GetData,get_StatValueAgent,get_IsDisposed,GetFinalValue'){throw "unexpected game references $refs"}
'PASS DLL identity, read-only stat calls and before-empty-counter ordering'

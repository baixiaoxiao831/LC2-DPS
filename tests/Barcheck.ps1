$ErrorActionPreference='Stop'
$dll=(Resolve-Path $env:LC2_PLUGIN).Path
$asm=[Reflection.Assembly]::LoadFrom($dll)
$logic=$asm.GetType('LC2ElementBars.Logic',$true)
$peak=0
foreach($v in @(18,72,31,[float]::NaN,[float]::PositiveInfinity,-1)){$peak=$logic::Peak($peak,$v)}
if($peak -ne 72){throw 'source selection'}
foreach($case in @(@(72,100,72),@(0,100,0),@(1,0,0),@(3,-5,0),@(95,100,95),@(222,100,100),@(99.9,100,99),@(23,50,46),@(50,200,25))){
 $f=$logic::Fraction($case[0],$case[1])
 if($logic::Percent($f) -ne $case[2]){throw "ratio $case"}
}
if($logic::Fraction(0,100) -ne 0 -or $logic::Fraction(0.2,100) -le 0){throw 'zero'}
if($logic::Top(1050,1020,72,1080) -ne 948 -or $logic::Top(35,0,72,1080) -ne 35){throw 'anchor'}
[void][Reflection.Assembly]::LoadFrom("$env:LC2_GAME_DIR/BepInEx/core/Mono.Cecil.dll")
$module=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll).MainModule
$gameCalls=$module.GetMemberReferences() | Where-Object {$_.DeclaringType.Namespace -eq 'LC2'} | ForEach-Object Name
if($gameCalls -match 'set_|Rpc|^Add|^Set|^Send'){throw 'unexpected method'}
$gameCalls -join ', '
"PASS"
foreach($i in 0..7){
 $actual=$logic::Eligible([bool]($i -band 1),[bool]($i -band 2),[bool]($i -band 4))
 if($actual -ne ($i -in 1,2,3,5,7)){throw "filter $i"}
}
if('get_IsElite' -notin $gameCalls -or 'get_IsBoss' -notin $gameCalls){throw 'filter API'}
'PASS 8 filter cases'
if([LC2ElementBars.EliteStyle]::Health(0,100) -ne 0 -or [LC2ElementBars.EliteStyle]::Health(50,0) -ne 0 -or [LC2ElementBars.EliteStyle]::Health(50,100) -ne .5 -or [LC2ElementBars.EliteStyle]::Health(120,100) -ne 1){throw 'HP'}
"PASS hp"
$style=[LC2ElementBars.BossStyle]
foreach($mask in 0..15){
 $levels=[float[]]@(0,0,0,0)
 $count=0
 foreach($k in 0..3){if($mask -band (1 -shl $k)){$levels[$k]=1;$count++}}
 $width=$style::Width($count);$height=$style::Height($count)
 $bounds=@{right=0;bottom=0;bars=0}
 $verify=[Action[float,float,float,float,uint32]]{
  param($dx,$dy,$dw,$dh,$rgba)
  if($dx -lt 0 -or $dy -lt 0 -or $dw -le 0 -or $dh -le 0){throw "invalid rectangle $mask"}
  if($dx+$dw -gt $bounds.right){$bounds.right=$dx+$dw}
  if($dy+$dh -gt $bounds.bottom){$bounds.bottom=$dy+$dh}
  if($dw -eq 77 -and $dh -eq 11){$bounds.bars++}
 }
 $style::Draw($verify,$levels)
 if($bounds.right -ne $width -or $bounds.bottom -ne $height -or $bounds.bars -ne $count){throw "boss layout $mask"}
}
'PASS 16 boss layouts'

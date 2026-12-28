$ErrorActionPreference="Stop"
[void][Reflection.Assembly]::LoadFrom("$env:LC2_GAME_DIR/BepInEx/core/Mono.Cecil.dll")
$dll=(Resolve-Path $env:LC2_PLUGIN).Path
$mod=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($dll).MainModule
$lc=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$env:LC2_GAME_DIR/BepInEx/interop/LC2.Core.dll").MainModule
$hooks=@(@("StageMgr","OnClearRoom","ClearRoom"),@("BeHitExecutor_Creature","DamageProcess","Begin","End"),@("PlayerManager","OnChangeRoomStart","Room"),@("PlayerManager","OnGameRoundStart","Round"))
$hooks+=@(@("PlayerManager","OnLevelEnd","LevelEnd"),@("GameSettlementUI","Show","Settlement"),@("GameSettlementUI","Hide","LeaveSettlement"))
foreach($h in $hooks){
 $m=@($lc.GetType("LC2.$($h[0])").Methods | Where-Object Name -eq $h[1])
 if($m.Count -ne 1 -or !$m[0].IsPublic -or $m[0].IsStatic -or $m[0].ReturnType.FullName -ne "System.Void"){throw $h[1]}
 foreach($name in $h[2..($h.Length-1)]){
  $method=$mod.GetType('LC2Dps.Plugin').Methods | Where-Object Name -eq $name
  if(!$method.IsStatic -or $method.ReturnType.FullName -ne "System.Void"){throw $name}
  foreach($param in $method.Parameters){
   $type=switch -Regex ($param.Name){
    '^__(\d+)$' {$m[0].Parameters[[int]$Matches[1]].ParameterType.FullName}
    '^__state$' {if($name -eq 'Begin'){'LC2Dps.Hit&'}else{'LC2Dps.Hit'}}
    "^__instance$" {$m[0].DeclaringType.FullName}
    default {throw $param.Name}
   }
   if($param.ParameterType.FullName -ne $type){throw $name}
  }
 }
 "OK $($h[1])"
}
$refs=$mod.GetMemberReferences() | Where-Object {$_.DeclaringType.Namespace -eq 'LC2'} | ForEach-Object Name
if($refs -match 'set_|Rpc|^Add|^Set|^Send|^Change'){throw 'game write'}
[void][Reflection.Assembly]::LoadFrom($dll)
$meter=[LC2Dps.Meter]::new()
$outer=[LC2Dps.Hit]::new(1,50,100,$null)
$other=[LC2Dps.Hit]::new(2,50,20,$outer)
$nested=[LC2Dps.Hit]::new(1,50,70,$other)
if($nested.Finish(45) -ne 25 -or $nested.Finish(45) -ne 0 -or $other.Finish(-21) -ne 20 -or $outer.Finish(45) -ne 30){throw 'nested'}
if([LC2Dps.Hit]::new(4,1,100,$null).Finish(118) -ne 0){throw 'healing'}
$meter.Add(2,'me','self','Skill',40)
$meter.Add(3,'me','self','Basic',10)
$meter.Add(5,'ai','AI','Summon',30)
$meter.Add(6,'?','?','Unknown',20)
$meter.Add(7,'me','self','Basic',[double]::NaN)
if ($meter.Run.All.Total -ne 100 -or $meter.Run.Dps(100) -ne 25 -or $meter.Run.Actors['me'].Total -ne 50){throw 'total'}
if ([LC2Dps.Sources]::Share($meter.Run.Actors['me'].Parts[2],$meter.Run.Actors['me'].Total) -ne '80%' -or [LC2Dps.Sources]::Share(50,100) -ne '50%'){throw 'share'}
$meter.NewRoom();$meter.Add(55,'me','self','Skill',100)
if ($meter.Run.All.Total -ne 200 -or $meter.Room.All.Total -ne 100 -or $meter.Run.Duration -ne 5){throw 'room'}
$meter.NewRun()
if($meter.Run.All.Total -ne 0){throw 'reset'}
if([LC2Dps.Sources]::Pick('PassiveProps','None',$false,$false,$false,$true,$false,$false,$true) -ne 'Passive'){throw 'passive'}
if([LC2Dps.Sources]::Pick('Other','None',$false,$false,$false,$false,$false,$false,$false) -ne 'Unknown'){throw 'unknown'}
foreach($i in 1..40000){$meter.Add($i/10,"u$($i%4)","u$($i%4)",[LC2Dps.Channel]($i%16),1)}
if($meter.Run.All.Total -ne 40000 -or $meter.Run.Actors.Count -ne 4 -or ($meter.Run.All.Parts|Measure-Object -Sum).Sum -ne 40000){throw 'stress'}
foreach($row in $meter.Run.Ranking()){
 if($row.Total -ne 10000 -or ($row.Parts|Measure-Object -Sum).Sum -ne 10000){throw 'row'}
}
"PASS nested hit and overkill, shares, source priority, resets, 40k simulated hits"

$meter.NewRun()
$meter.Add(1,'me','self','Basic',75)
$meter.Clear()
$meter.Add(4,'ai','AI','Skill',25,$true)
if(!$meter.Previous -or $meter.Room.All.Total -ne 100){throw 'last hit'}
$meter.NewRoom();$meter.NewRoom()
$meter.Add(20,'me','self','Basic',0)
if(!$meter.Previous -or $meter.Room.All.Total -ne 100){throw 'lost previous'}
$meter.Add(60,'me','self','Heavy',35)
if($meter.Previous -or $meter.Room.All.Total -ne 35 -or $meter.Room.Actors.Count -ne 1 -or $meter.Run.All.Total -ne 135){throw 'battle start'}
$meter.Clear()
$meter.Add(70,'me','self','Basic',22)
if($meter.Room.All.Total -ne 22 -or $meter.Run.Duration -ne 5){throw 'same room'}
'PASS previous battle, killing hit, empty rooms, new fight'
$ledger=[LC2Dps.Ledger]::new()
$ledger.Credit(1,'A:1','AI','Basic',120)
$ledger.Credit(2,'P:7','自己','Rune',50)
if($ledger.SelectSource('LOCAL').Total -ne 0){throw 'teammate first'}
$ledger.Credit(3,'LOCAL','自己','Skill',30)
$ledger.Credit(4,'LOCAL','自己','Heavy',70)
$self=$ledger.SelectSource('LOCAL')
if($self.Total -ne 100 -or [LC2Dps.Sources]::Share($self.Parts[2],$self.Total) -ne '30%' -or $ledger.SelectSource('ALL').Total -ne 270 -or $ledger.SelectSource('A:1').Total -ne 120 -or $ledger.SelectSource('gone').Total -ne 100){throw 'source scope'}
'PASS local only, teammate first, duplicate nickname, shares and manual scope'
if([LC2Dps.Sources]::CleanName('<color=#FF0000>霞</color>') -ne '霞' -or [LC2Dps.Sources]::CleanName(' ')){throw 'name cleanup'}
$meter.NewRun()
$meter.Add(1,'A:2','AI 1','Basic',30)
$meter.Add(3,'A:2','霞','Skill',70)
$meter.Add(4,'A:3','霞','Heavy',50)
foreach($scope in @($meter.Run,$meter.Room)){
 if($scope.Actors['A:2'].Display -ne '霞' -or $scope.Actors.Count -ne 2 -or $scope.Actors['A:2'].Total -ne 100){throw 'AI identity'}
}
'PASS late partner name and separate same-name actors'
$ball='Assets/idp_FlyObject_PassiveFireBallExplosion.prefab(Clone)'
foreach($pair in @(@('','Fireball'),@('Item#SulfurCrystal','Sulfur'),@('Item#DetonationAgent','Detonation'),@('Item#PhosphoriteFragment','Phosphor'))){
 if([LC2Dps.Sources]::Detail('Unknown',$pair[0],$ball,'Un_Common_ExplosionDamage').ToString() -ne $pair[1]){throw 'fireball'}
}
foreach($kind in 'Skill','Rune','Summon','Equipment'){
 if([LC2Dps.Sources]::Detail($kind,'Item#SulfurCrystal',$ball,'').ToString() -ne $kind){throw 'priority'}
}
if([LC2Dps.Sources]::Detail('Unknown','','','Un_Common_ExplosionDamage') -ne 'Explosion' -or [LC2Dps.Sources]::Detail('Unknown','','idp_FlyObject_PassiveFireBallFake','') -ne 'Unknown'){throw 'false match'}
'PASS shared projectile and fallback'
$battle=[LC2Dps.Meter]::new()
$battle.Add(1,'LOCAL','自己','Basic',300,$false,$false)
$battle.Add(2,'LOCAL','自己','Summon',100,$false,$true)
$battle.Add(3,'A:2','AI','Skill',20,$false,$true)
$battle.Add(4,'LOCAL','自己','Basic',0,$false,$true)
if($battle.PreviousCrit -ne '—'){throw 'first fight'}
$battle.Clear()
$battle.Add(5,'LOCAL','自己','Skill',1,$true,$true)
$battle.NewRoom()
$battle.NewRoom()
$battle.Add(6,'LOCAL','自己','Heavy',10,$false,$false)
if($battle.PreviousCrit -ne '50%'){throw $battle.PreviousCrit}
$battle.Clear()
if($battle.PreviousCrit -ne '0%'){throw 'zero'}
$battle.Add(7,'A:2','AI','Skill',20,$false,$true)
$battle.Clear()
if($battle.PreviousCrit -ne '—'){throw 'empty'}
$battle.Add(8,'LOCAL','自己','Skill',5,$false,$true)
$battle.NewRoom()
if($battle.PreviousCrit -ne '100%'){throw 'room end'}
$battle.NewRun()
if($battle.PreviousCrit -ne '—'){throw 'reset'}
'PASS last personal crit, unweighted, closing hit, AI, summons, empty, next room and run'
$loc=Get-Content "$env:LC2_GAME_DIR/LostCastle2_Data/StreamingAssets/Localization/PartnerLoc.json" -Raw|ConvertFrom-Json
foreach($row in $loc){
 if(!$row.SimplifiedChinese_name){continue}
 if([string][LC2Dps.Sources]::PartnerId("Assets/EntityData_$($row.Manual_ID).asset") -ne $row.SimplifiedChinese_name){throw $row.Manual_ID}
}
if([LC2Dps.Sources]::CleanName('AI 4') -or [LC2Dps.Sources]::CleanName('Partner_Hero_Bow(Clone)') -ne '瑟林'){throw 'fallback'}
'PASS PartnerLoc names and placeholder filtering'
foreach($width in 14,72,110){
 $size=[LC2Dps.BloomArt]::HeartSize($width,29)
 if($size -gt 74 -or $size -lt 56){throw "width"}
}
if(([LC2Dps.BloomArt]::Pixel(0,36,36) -band 255) -ne 0){throw "heart center"}
"PASS transparent center and text width"
foreach($pair in @(@('PerkChooseUI','Show',2),@('PerkChooseUI','Hide',0),@('PerkChooseUI_LocalMulti','Show',2),@('PerkChooseUI_LocalMulti','Hide',0),@('GamePauseUI','Show',2),@('PlayerBagUI','Show',2),@('PlayerBagUI','Hide',0))){
 $method=@($lc.GetType("LC2.$($pair[0])").Methods|Where-Object Name -eq $pair[1])
 if($method.Count -ne 1 -or !$method[0].IsPublic -or $method[0].Parameters.Count -ne $pair[2]){throw $pair[1]}
}
'PASS menu signatures'


$test=[LC2Dps.Meter]::new()
$skip=[LC2Dps.Sources]::CritSample($false,$true,$false,$false)
if($null -ne $skip){throw 'blocked'}
$test.Add(1,'LOCAL','自己','Rune',500,$false,$skip)
$test.Clear()
if($test.PreviousCrit -ne '—' -or $test.Room.All.Total -ne 500){throw 'no eligible'}
$test.Add(2,'LOCAL','自己','Rune',300,$false,$skip)
$test.Add(3,'LOCAL','自己','Rune',80,$false,[LC2Dps.Sources]::CritSample($false,$true,$false,$true))
$test.Add(4,'LOCAL','自己','Basic',20,$false,[LC2Dps.Sources]::CritSample($true,$false,$false,$false))
$test.Add(5,'LOCAL','自己','Rune',15,$false,[LC2Dps.Sources]::CritSample($true,$true,$true,$false))
$test.Add(6,'LOCAL','自己','Rune',400,$true,$skip)
if($test.PreviousCrit -ne '66.7%' -or $test.Room.All.Total -ne 815){throw 'eligible denominator'}
'PASS blocked, crit unlock, forced crit, final hit and damage totals'


$campaign=[LC2Dps.Meter]::new()
$campaign.OnHitLevel(1)
$campaign.Add(1,'LOCAL','自己','Skill',100,$false,$true)
$campaign.Add(5,'A:1','霞','Basic',100)
$campaign.Clear()
if($campaign.View($false) -ne $campaign.Room){throw 'ordinary room'}
$campaign.NewRoom()
$campaign.NewRoom()
$campaign.OnHitLevel(1)
$campaign.Add(90,'P:2','队友','Skill',80)
$campaign.CompleteLevel()
$campaign.Add(92,'LOCAL','自己','Skill',20,$true,$false)
$campaign.CompleteLevel()
$campaign.NewRoom()
$stage=$campaign.View($false)
if($stage -ne $campaign.Level -or $stage.Crit -ne '50%' -or $stage.All.Total -ne 300 -or $stage.Duration -ne 6 -or $stage.Dps(300) -ne 50 -or $stage.Actors['LOCAL'].Total -ne 120 -or $stage.Actors.Count -ne 3){throw 'level totals'}
$campaign.OnHitLevel(2)
$campaign.Add(180,'LOCAL','自己','Skill',200,$false,$true)
$campaign.Add(184,'LOCAL','自己','Skill',100,$false,$true)
if($campaign.View($false) -ne $campaign.Room -or $campaign.Level.All.Total -ne 300 -or $campaign.Level.Crit -ne '100%' -or $campaign.LevelNumber -ne 2){throw 'new stage'}
$campaign.Settle()
$campaign.Settle()
$all=$campaign.View($false)
if($all -ne $campaign.Run -or $all.Duration -ne 10 -or $all.Dps($all.All.Total) -ne 60 -or $all.Crit -ne '75%' -or $all.Actors['LOCAL'].Total -ne 420 -or $all.Actors['LOCAL'].Parts[[int][LC2Dps.Channel]::Skill] -ne 420){throw 'settlement totals'}
$campaign.CloseSettlement()
if(!$campaign.Closed -or $campaign.Run.All.Total -ne 600){throw 'close'}
$campaign.NewRun()
if($campaign.Closed -or $campaign.Settling -or $campaign.LevelDone -or $campaign.Level.All.Total -or $campaign.Run.All.Total -or $campaign.Run.Crit -ne '—'){throw 'reset'}
$campaign.OnHitLevel(3)
$campaign.CompleteLevel()
$campaign.Add(20,'LOCAL','自己','Skill',100,$true,$true)
if($campaign.View($false).All.Total -ne 100 -or $campaign.Level.Crit -ne '100%'){throw 'single killing hit'}
'PASS stage, last hit, transition, 3 members, weighted crit, defeat, end and reset'

foreach($mode in 'empty','closed','stale'){
 $campaign.NewRun()
 if($mode -eq 'empty'){$campaign.Settle();$campaign.CloseSettlement()}
 if($campaign.Closed -or $campaign.Settling){throw 'empty settlement'}
 $campaign.OnHitLevel(1)
 $campaign.Add(1,'LOCAL','自己','Skill',100)
 if($mode -ne 'empty'){$campaign.Settle();if($mode -eq 'closed'){$campaign.CloseSettlement()}}
 $campaign.OnHitLevel(1)
 $campaign.Add(3,'A:2','霞','Skill',50)
 if($campaign.Closed -or $campaign.Settling -or $campaign.Room.All.Total -ne 150){throw $mode}
 $campaign.Settle();$campaign.CloseSettlement();$campaign.NewRun();$campaign.CloseSettlement()
 $campaign.Add(1,'LOCAL','自己','Skill',99)
 if($campaign.View($false).All.Total -ne 99){throw 'late hide'}
}
'PASS empty settlement, delayed hide, repeated runs, closed and stale UI recovery'
if(![LC2Dps.Sources]::IsPet(0,0,'DemonSpider_Ally') -or ![LC2Dps.Sources]::IsPet(0,1,'Other') -or [LC2Dps.Sources]::IsPet(1,1,'') -or [LC2Dps.Sources]::IsPet(0,1,'Partner_Hero_Dachi') -or [LC2Dps.Sources]::IsPet(0,0,'DemonSpider')){throw 'summon priority'}
$group=[LC2Dps.Ledger]::new()
foreach($n in 1..10){$group.Credit($n,'SUMMON','召唤物','Summon',12)}
$group.Credit(11,'A:1','霞','Summon',50)
$group.Credit(12,'LOCAL','自己','Summon',30)
if($group.Actors.Count -ne 3 -or $group.All.Total -ne 200 -or $group.Actors['SUMMON'].Total -ne 120 -or $group.Actors['LOCAL'].Parts[7] -ne 30){throw 'summon grouping'}
'PASS allied spiders, AI, summon grouping and totals'
foreach($mode in 'close','combat','onehit'){
 $m=[LC2Dps.Meter]::new()
 $m.Add(1,'LOCAL','自己','Skill',400,$false,$true)
 $m.Add(5,'A:1','霞','Basic',200)
 $m.Settle()
 $m.BeginRound()
 $m.BeginRound()
 $m.NewRoom()
 $m.Settle()
 $old=$m.View($false)
 if($old.All.Total -ne 600 -or $old.Dps(600) -ne 150 -or $old.Crit -ne '100%' -or $old.SelectSource('A:1').Total -ne 200 -or $m.View($true) -ne $old -or $m.Run.All.Total -ne 0 -or $m.Settling){throw 'preload'}
 if($mode -eq 'close'){$m.CloseSettlement();if($m.Report -or $m.Closed){throw 'hide after preload'}}
 $m.OnHitLevel(1)
 $m.Add(20,'LOCAL','自己','Basic',20,($mode -eq 'onehit'),$false)
 $m.CloseSettlement()
 if($m.Report -or $m.View($false).All.Total -ne 20 -or $old.All.Total -ne 600 -or $m.Run.Crit -ne '0%'){throw 'cross-run'}
}
'PASS settlement across two round starts, hide, first hit, one-hit room, isolated totals and crit'

$boundKeys=@($mod.GetMemberReferences() | Where-Object {$_.DeclaringType.FullName -eq 'UnityEngine.InputSystem.Keyboard' -and $_.Name -match '^get_f\d+Key$'} | ForEach-Object Name | Sort-Object -Unique)
if(($boundKeys -join ',') -ne 'get_f11Key,get_f4Key,get_f5Key,get_f8Key'){throw "Unexpected hotkeys $boundKeys"}
'PASS DPS keys F4/F5/F8/F11'

foreach($v in '0','-86','1284','25736'){if(![LC2Dps.BloomArt]::Valid($v)){throw $v}}
foreach($v in '','-','-123a','1.2','<b>4</b>'){if([LC2Dps.BloomArt]::Valid($v)){throw 'fallback'}}
foreach($h in 720,1080,1440,2160){$px=[LC2Dps.BloomArt]::ScreenHeight($h);if($px -lt 34 -or $px -gt 96){throw 'height'}}
Add-Type -AssemblyName System.Drawing
$atlas=[Drawing.Bitmap]::new("$PSScriptRoot/fixtures/Digits.png")
try{
 foreach($n in 0..10){
  $asset=$mod.Resources | Where-Object Name -eq "digit$n.png"
  $stream=[IO.MemoryStream]::new($asset.GetResourceData())
  $glyph=[Drawing.Bitmap]::new($stream)
  try{
   if($glyph.Width -ne 112 -or $glyph.Height -ne 128){throw "size $n"}
   for($x=0;$x -lt 112;$x++){for($y=0;$y -lt 128;$y++){
    if($glyph.GetPixel($x,$y).ToArgb() -ne $atlas.GetPixel(($x+112*$n),$y).ToArgb()){throw "pixel $n $x $y"}
   }}
  }finally{$glyph.Dispose();$stream.Dispose()}
 }
}finally{$atlas.Dispose()}
$draws=@($mod.GetMemberReferences()|Where-Object {$_.DeclaringType.FullName -eq 'UnityEngine.GUI' -and $_.Name -like 'DrawTexture*'})
if($draws.Count -ne 1 -or $draws[0].FullName -ne 'System.Void UnityEngine.GUI::DrawTexture(UnityEngine.Rect,UnityEngine.Texture)'){throw "unexpected draw $draws"}
$gui=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$env:LC2_GAME_DIR/BepInEx/interop/UnityEngine.IMGUIModule.dll").MainModule
$native=$gui.GetType('UnityEngine.GUI').Methods|Where-Object FullName -eq $draws[0].FullName
if($native.Body.Instructions.Operand.Name -notcontains 'il2cpp_runtime_invoke'){throw 'unexpected interop wrapper'}
'PASS all 11 glyphs pixel-exact, only native two-argument GUI.DrawTexture'
if($mod.GetTypeReferences().FullName -match 'OnFloatingWord_Dmg|FloatingWord$|MeshRenderer|TMPro' -or $mod.GetMemberReferences().Name -match 'GetDisposeHitInfo|forceRenderingOff'){throw 'unsafe visual reference'}
$q=[LC2Dps.BurstQueue]::new()
[void]$q.Add(1,0,1,2,3)
[void]$q.Add(1,12,[float]::NaN,2,3)
if($q.Active(1)){throw 'invalid'}
[void]$q.Add(1,158,1,2,3)
if(!$q.Active(1) -or $q.Items[0].digits -ne '158' -or $q.Active(1.7)){throw 'first crit'}
foreach($i in 1..40000){[void]$q.Add(5,$i,1,2,3)}
if(!$q.Active(5.5) -or $q.Items.Length -ne 12 -or $q.Items.digits -notcontains '40000' -or $q.Active(4)){throw 'burst cap'}
[void]$q.Add(10,15,1,2,3)
$q.Clear()
if($q.Active(10)){throw 'room'}
'PASS no event struct or renderer access, glyphs, first crit, expiry, 40k bursts and reset'

foreach($spec in @(@('BeHitExecutor','ShowBeHitFloatingWord','EnterWord','LeaveWord'),@('FloatingWordMgr','TryGpuFloating','ReplaceCrit'))){
 $m=@($lc.GetType('LC2.'+$spec[0]).Methods | Where-Object Name -eq $spec[1])
 if($m.Count -ne 1 -or $m[0].IsStatic -or !$m[0].IsPublic){throw $spec[1]}
 foreach($hook in $spec[2..($spec.Length-1)]){
  $method=$mod.GetType('LC2Dps.Plugin').Methods | Where-Object Name -eq $hook
  if(!$method.IsStatic -or !$method.IsPublic){throw $hook}
  foreach($arg in $method.Parameters){
   $type=switch -Regex ($arg.Name){
    '^__(\d+)$' {$m[0].Parameters[[int]$Matches[1]].ParameterType.FullName}
    '^__result$' {$m[0].ReturnType.FullName+'&'}
    '^__state$' {if($hook -eq 'EnterWord'){'System.Int32&'}else{'System.Int32'}}
    default {throw $arg.Name}
   }
   if($arg.ParameterType.FullName -ne $type){throw $hook}
  }
 }
}
if(($mod.GetType('LC2Dps.Plugin').Methods | Where-Object Name -eq End).Body.Instructions.Operand.Name -contains 'Add' -and (($mod.GetType('LC2Dps.Plugin').Methods | Where-Object Name -eq End).Body.Instructions -join ' ') -match 'BurstQueue'){throw 'double draw'}
'PASS game signatures and no DPS overlay'


$ice=[LC2Dps.Meter]::new()
$ice.OnHitLevel(1)
$ice.Add(1,'me','自己','Basic',80)
$ice.Add(3,'ai','霞','Skill',20)
$ice.AddIce('me','自己',[LC2Dps.Sources]::IceDelta(0,15),$false)
$ice.AddIce('ai','霞',[LC2Dps.Sources]::IceDelta(15,80),$false)
$ice.AddIce('me','自己',[LC2Dps.Sources]::IceDelta(80,0),$false)
$ice.AddIce('ai','霞',[LC2Dps.Sources]::IceDelta(0,20),$false)
$ice.AddIce('ai','霞',[LC2Dps.Sources]::IceDelta(20,9),$false)
$ice.AddIce('me','自己',[LC2Dps.Sources]::IceDelta(9,9),$false)
if($ice.Run.All.Ice -ne 100 -or $ice.Room.Ranking()[0].Key -ne 'me' -or $ice.Level.Actors['ai'].Ice -ne 85 -or $ice.Run.Dps(80) -ne 40 -or $ice.Run.All.Total -ne 100){throw 'shared buildup'}
if([LC2Dps.Sources]::IceText(85,100) -cne '85（85%）' -or [LC2Dps.Sources]::IceText(0,0) -cne '—' -or [LC2Dps.Sources]::IceText(1200,4000) -cne '1.2k（30%）'){throw 'format'}
$ice.Clear();$ice.AddIce('me','自己',4,$true)
if($ice.Room.All.Ice -ne 104){throw 'kill'}
$ice.AddIce('ai','霞',2,$false);$ice.Add(6,'me','自己','Basic',10)
if($ice.Room.All.Ice -ne 2 -or $ice.Level.All.Ice -ne 106 -or $ice.Room.Ranking()[0].Key -ne 'me'){throw 'new room'}
$ice.OnHitLevel(2);$ice.AddIce('me','自己',5,$false);$ice.Add(7,'me','自己','Basic',20)
if($ice.Room.All.Ice -ne 5 -or $ice.Level.All.Ice -ne 5 -or $ice.Run.All.Ice -ne 111){throw 'stage'}
$ice.Settle();$ice.BeginRound()
if($ice.Report.All.Ice -ne 111 -or $ice.Run.All.Ice -ne 0){throw 'report'}
$setter=$lc.GetType("LC2.CreatureRuntimeData").Methods|Where-Object Name -eq SetAttrCounterDicVal
if($setter.FullName -ne 'System.Void LC2.CreatureRuntimeData::SetAttrCounterDicVal(LC2.AttrType,LC2.Entity,CodeStage.AntiCheat.ObscuredTypes.ObscuredFloat)' -or !$setter.IsPublic){throw 'ice setter'}
$strings=$mod.GetType('LC2Dps.Plugin').Module.Types.Methods.Body.Instructions | Where-Object {$_.OpCode.Name -eq 'ldstr'} | ForEach-Object Operand
if($strings -notcontains '冰冻累积（占比）' -or $strings -notcontains '其他成员'){throw 'labels'}
'PASS ice shares, unchanged DPS order and duration, reset, decay, stage and settlement, hook signature and Chinese labels'
$npcs=(Get-Content "$env:LC2_GAME_DIR/LostCastle2_Data/StreamingAssets/Localization/NpcLoc.json" -Raw|ConvertFrom-Json)|Where-Object ID -like 'Partner_Hero*'
foreach($r in $npcs){
 foreach($v in $r.ID,"Assets/EntityData_$($r.ID).asset","$($r.ID)(Clone)","<color=#FFFF00>$($r.ID)</color>"){
 if([LC2Dps.Sources]::CleanName($v) -cne $r.SimplifiedChinese_name){throw $v}
 }
 if($r.Manual_ID -ne 'NPC-SP-005' -and [LC2Dps.Sources]::CleanName($r.Manual_ID) -cne $r.SimplifiedChinese_name){throw $r.Manual_ID}
}
if([LC2Dps.Sources]::CleanName('NPC-SP-005') -or [LC2Dps.Sources]::CleanName('Partner_HeroP_New') -or [LC2Dps.Sources]::CleanName('curry') -cne 'curry'){throw 'fallback'}
if([LC2Dps.Sources]::CleanName('Partner_HeroP_Starknows') -cne '星星知多少'){throw 'screenshot'}
"PASS $($npcs.Count) NPC name rows, aliases, duplicate ID, fallback and screenshot"

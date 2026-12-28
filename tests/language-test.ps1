param([string]$Game=$env:LC2_GAME_DIR,[string]$History)
$ErrorActionPreference='Stop'
$asm=[Reflection.Assembly]::LoadFrom($env:LC2_PLUGIN)
$flags=[Reflection.BindingFlags]'Static,NonPublic'
$dt=$asm.GetType('LC2Dps.DpsText',$true)
$rt=$asm.GetType('LC2Dps.ReplayText',$true)
$rn=$asm.GetType('LC2Dps.ReplayNames',$true)
function Select-DpsTestLanguage([string]$locale){
    $dt.GetField('English',$flags).SetValue($null,($locale -eq 'English'))
    $rn.GetField('Language',$flags).SetValue($null,$locale)
}
function Test-DpsEquals($actual,$expected,[string]$why){
    if($actual -cne $expected){throw "Mismatch in $why"}
}
$assets="$Game/LostCastle2_Data/StreamingAssets"
$rn.GetMethod('Load',$flags).Invoke($null,@($assets))
$actor=$dt.GetMethod('Actor',$flags)
$phase=$rt.GetMethod('Phase',$flags)
$item=$rt.GetMethod('Treasure',$flags)
$mode=$rt.GetMethod('Mode',$flags)
$npcs=Get-Content -LiteralPath "$assets/Localization/NpcLoc.json" -Raw -Encoding utf8 | ConvertFrom-Json | Where-Object ID -like 'Partner_Hero*'
$channels=[Enum]::GetValues([LC2Dps.Channel])
foreach($locale in 'SimplifiedChinese','English','TraditionalChinese','English','SimplifiedChinese'){
    Select-DpsTestLanguage $locale
    $english=$locale -eq 'English'
    foreach($c in $channels){
        $name=[LC2Dps.Sources]::Label($c)
        if(!$name -or ($name -match '[\u3400-\u9fff]') -eq $english){throw "channel $c"}
    }
    foreach($n in $npcs){
        $id=$n.ID
        $cn=$n.SimplifiedChinese_name
        $expected=if($english){$n.English_name}else{$cn}
        Test-DpsEquals ($actor.Invoke($null,@("A:$id",$cn))) $expected 'non-player name'
        Test-DpsEquals ($actor.Invoke($null,@('P:12',$cn))) $cn 'nickname preserved'
    }
    foreach($i in 0..4){
        $text=$mode.Invoke($null,@([int]$i))
        if(!$text -or ($text -match '[\u3400-\u9fff]') -eq $english){throw "metric $i"}
    }
    $cases=@{'第 12 关'='Stage 12';'第 12 关结束'='Stage 12 cleared';'首领战 · 第 2 关'='Stage 2 boss';'custom text'='custom text'}
    foreach($key in $cases.Keys){
        $expected=if($english){$cases[$key]}else{$key}
        Test-DpsEquals ($phase.Invoke($null,@($key))) $expected 'timeline'
    }
    Test-DpsEquals ($item.Invoke($null,@('Custom treasure'))) 'Custom treasure' 'unknown item preserved'
    $blade=if($english){'Blade Resonance'}else{'千刃共鸣'}
    Test-DpsEquals ([LC2Dps.Sources]::Label('BladeResonance')) $blade 'blade source'
    foreach($name in '千刃共鸣','Blade Resonance','PassiveProps_LC2BladeResonance'){
        Test-DpsEquals ($item.Invoke($null,@($name))) $blade 'blade pickup'
    }
    foreach($sample in @(@('39','万剑遗匣','Sword Casket','SwordCasket'),@('40','亡者号角','Horn of the Dead','FallenHorn'),@('41','天灾之眼','Calamity Eye','CalamityEye'),@('42','破晓圣钟','Dawn Bell','DawnBell'))){
        $expected=if($english){$sample[2]}else{$sample[1]}
        Test-DpsEquals ([LC2Dps.Sources]::Label($sample[3])) $expected 'custom source'
        foreach($name in $sample[1],$sample[2],("PassiveProps_LC2Solo"+$sample[0])){
            Test-DpsEquals ($item.Invoke($null,@($name))) $expected 'custom marker'
        }
    }
    if($english){
        Test-DpsEquals ($item.Invoke($null,@('初始 · 红石指虎'))) 'Start · Redstone Knuckles' 'initial item'
        Test-DpsEquals ($item.Invoke($null,@('残缺的游侠兜帽'))) "Broken Ranger's Hood" 'duplicate rows'
        Test-DpsEquals ([LC2Dps.Sources]::IceText(1200,4000)) '1.2k (30%)' 'freeze share'
        Test-DpsEquals ($actor.Invoke($null,@('LOCAL','自己'))) 'You' 'self'
        Test-DpsEquals ($actor.Invoke($null,@('P:14','队友 1'))) 'Player 1' 'slot fallback'
        Test-DpsEquals ($actor.Invoke($null,@('P:14','队友 1！'))) '队友 1！' 'nickname prefix'
        Test-DpsEquals ($actor.Invoke($null,@('SUMMON','召唤物'))) 'Summons' 'summons'
    }elseif($locale -eq 'SimplifiedChinese'){
        Test-DpsEquals ($item.Invoke($null,@('Redstone Knuckles'))) '红石指虎' 'Chinese lookup'
        Test-DpsEquals ([LC2Dps.Sources]::IceText(1200,4000)) '1.2k（30%）' 'freeze share'
    }
}
"PASS $($channels.Count) damage sources, $($npcs.Count) companion IDs, 5 metrics, language switching, names and timeline markers"
if(!$History){return}
$count=0;$hits=0;$fallback=0;$events=0
foreach($path in [LC2Dps.Tape]::Files($History)){
    $inputStream=[IO.File]::Open($path,'Open','Read','ReadWrite')
    try{$t=[LC2Dps.Tape]::Read($inputStream)}finally{$inputStream.Dispose()}
    $count++
    $before=[IO.MemoryStream]::new()
    $t.Write($before)
    Select-DpsTestLanguage English
    foreach($m in $t.Marks){
        if($m.Item3){
            $hits++
            if($item.Invoke($null,@($m.Item2)) -match '[\u3400-\u9fff]'){$fallback++}
        }else{
            $events++
            if($phase.Invoke($null,@($m.Item2)) -match '[\u3400-\u9fff]'){throw 'untranslated stage'}
        }
    }
    foreach($i in 0..4){
        $chart=[LC2Dps.Chart]::new($t,$i,$false)
        foreach($l in $chart.Lines){[void]$actor.Invoke($null,@($l.Item1,$l.Item2))}
    }
    Select-DpsTestLanguage SimplifiedChinese
    $after=[IO.MemoryStream]::new()
    $t.Write($after)
    if(![Linq.Enumerable]::SequenceEqual[byte]($before.ToArray(),$after.ToArray())){throw 'replay mutated'}
    $before.Dispose();$after.Dispose()
}
"PASS $count read-only local replays, $events stage markers, $hits item markers, $fallback original item names retained, no change to serialized data"

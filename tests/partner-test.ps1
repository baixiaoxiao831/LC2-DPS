param(
    # Optional existing .lc2r file. The recording may still be active.
    [Alias('ReplayPath','Path')][string]$Replay
)
$ErrorActionPreference = 'Stop'
[void][Reflection.Assembly]::LoadFrom(($env:LC2_PLUGIN))

function Assert-PartnerValue([double]$Actual, [double]$Expected, [string]$Label) {
    if (![double]::IsFinite($Actual) -or [Math]::Abs($Actual-$Expected) -gt 1e-8*[Math]::Max(1.0,[Math]::Abs($Expected))) {
        throw "$Label expected $Expected, got $Actual"
    }
}

function Get-PartnerNumbers($Tape) {
    $damage=0.0; $ice=0.0; $hits=0; $crits=0
    foreach ($track in $Tape.Team.Values) {
        $sub=0.0
        foreach ($point in $track.Data.Values) {
            $sub+=$point.Damage; $ice+=$point.Ice; $hits+=$point.Hits; $crits+=$point.Crits
        }
        Assert-PartnerValue $track.Total $sub 'Track.Total'
        $damage+=$sub
    }
    return @($damage,$ice,$hits,$crits)
}

function Assert-PartnerTape($Tape, $Expected) {
    $values=Get-PartnerNumbers $Tape
    foreach ($i in 0..3) { Assert-PartnerValue $values[$i] $Expected[$i] "replay field $i" }
}

$dachi=[LC2Dps.Sources]::PartnerIdentity('Partner_Hero_Dachi')
$delta=[LC2Dps.Sources]::PartnerIdentity('Partner_HeroP_Delta')
if (!$dachi -or !$delta -or $dachi -ceq $delta) { throw 'Missing canonical companion identity' }
foreach ($alias in 'partner_hero_dachi','EntityData_Partner_Hero_Dachi','Assets/Npc/EntityData_PARTNER_HERO_DACHI.asset') {
    if ([LC2Dps.Sources]::PartnerIdentity($alias) -cne $dachi) { throw "Unresolved Dachi alias $alias" }
}
if ([LC2Dps.Sources]::PartnerIdentity('NPC-Player-001') -cne $delta) { throw 'NPC player ID alias' }
if ($null -ne [LC2Dps.Sources]::PartnerIdentity('NPC-SP-005')) { throw 'Unmapped NPC-SP-005' }
$masters=foreach ($id in 'Furry','FurryFight','WeaponMaster') {
    $key=[LC2Dps.Sources]::PartnerIdentity("Partner_HeroSP_$id")
    if (!$key) { throw "Missing master identity $id" }
    $key
}
if (($masters | Sort-Object -Unique).Count -ne 3) { throw 'Distinct weapon master IDs collapsed' }

$roster=[LC2Dps.PartnerRoster]::new()
$key1=$roster.Resolve(-10,1,$dachi)
$key2=$roster.Resolve(-11,1,$dachi)
if (!$key1 -or !$key2 -or $key1 -ceq $key2 -or $roster.Resolve(-10,1,$dachi) -cne $key1) {
    throw 'Repeated hits must be stable while same-stage instances stay distinct'
}
$roster.Reset()
$meter=[LC2Dps.Meter]::new()
foreach ($stage in 1..5) {
    $meter.OnHitLevel($stage)
    $id=$roster.Resolve(-100*$stage,$stage,$dachi)
    if ($stage -eq 1) { $first=$id }
    if (!$id -or $id -cne $first) { throw "Stage $stage split a unique companion" }
    $meter.Add($stage*10,$id,'霞','Basic',$stage*100)
    $meter.AddIce($id,'霞',$stage*20,$false)
    $meter.Add($stage*10+1,'P:2','霞','Skill',50)
    $meter.CompleteLevel()
    if ($meter.Level.Actors.Count -ne 2 -or $meter.Level.Actors[$id].Total -ne $stage*100) { throw 'Level view polluted' }
}
$meter.Settle()
$report=$meter.Report
if (!$report -or $report.Actors.Count -ne 2 -or $report.Ranking()[0].Key -cne $first) { throw 'Settlement ranking' }
Assert-PartnerValue $report.All.Total 1750 'settlement damage'
Assert-PartnerValue $report.All.Ice 300 'settlement ice'
Assert-PartnerValue $report.Actors[$first].Total 1500 'settlement companion damage'
Assert-PartnerValue $report.Actors[$first].Ice 300 'settlement companion ice'
Assert-PartnerValue $report.Actors['P:2'].Total 250 'same-name player'
$meter.BeginRound()
$roster.Reset()
$reused=$roster.Resolve(-500,1,$delta)
if (!$reused -or $roster.Resolve(-600,2,$delta) -cne $reused -or $roster.Resolve(-100,2,$dachi) -ceq $reused) { throw 'Roster reset' }
if ($meter.Run.Actors.Count -ne 0 -or $meter.Report.All.Total -ne 1750) { throw 'Round preload changed results' }
$meter.CloseSettlement()
'PASS canonical IDs, roster, five stages, same-name player, ice and settlement'

# Match the old writer, including negative Unity instance IDs, and exercise
# the file-reader and in-memory snapshot paths independently.
$old=[LC2Dps.Tape]::new()
$old.Mark(0,'第 1 关')
$old.Hit(1,'A:-12','霞',15,5,$null)
$old.Hit(1,'LOCAL','自己',15,0,$true)
$old.Hit(3,'P:23','霞',7,11,$null)
$old.Mark(4,'第 1 关结束')
$old.Mark(30,'第 2 关')
$old.Mark(31,'冰晶饰片',$true)
$old.Hit(32,'A:15','霞',25,0,$null)
$old.Hit(33,'A:15','霞',0,9,$null)
$old.Hit(33,'LOCAL','自己',38,0,$false)
$old.Mark(34,'首领战 · 第 2 关')
$old.Mark(35,'第 2 关结束')
$memory=[IO.MemoryStream]::new()
try {
    $old.Write($memory)
    $memory.Position=0
    $decoded=[LC2Dps.Tape]::Read($memory)
} finally { $memory.Dispose() }
foreach ($copy in @($decoded,$old.Snapshot(),$decoded.Snapshot())) {
    Assert-PartnerTape $copy @(100,25,2,1)
    if ($copy.Team.Count -ne 3 -or $copy.Team['P:23'].Total -ne 7 -or $copy.Marks.Count -ne 6) { throw 'Legacy merge or mark loss' }
    foreach ($skip in $false,$true) {
        foreach ($metric in 0..4) {
            $curve=[LC2Dps.Chart]::new($copy,$metric,$skip)
            if ($curve.Times[$curve.Map[31]] -ne 31) { throw 'Treasure timeline lost' }
            if ($metric -eq 3) {
                if ($curve.Lines.Count -ne 1 -or $curve.Lines[0].Item1 -cne 'LOCAL') { throw 'Crit included partner' }
                Assert-PartnerValue $curve.Lines[0].Item3[-1] 50 'critical hit ratio'
                continue
            }
            $partners=@($curve.Lines | Where-Object { $_.Item1 -notin 'LOCAL','P:23' })
            if ($partners.Count -ne 1 -or $partners[0].Item2 -cne '霞') { throw 'Companion chart split' }
            $points=$partners[0].Item3
            Assert-PartnerValue $points[$curve.Map[1]] @(15,15,5,0,50)[$metric] 'first-stage curve'
            Assert-PartnerValue $points[$curve.Map[32]] @(25,40,5,0,(4000.0/62))[$metric] 'second-stage curve'
            Assert-PartnerValue $points[$curve.Map[33]] @(0,40,14,0,40)[$metric] 'final curve'
        }
    }
}
if ($old.Team.Count -ne 4 -or $old.Team['A:-12'].Total -ne 15) { throw 'Snapshot mutated source tracks' }

# Separate same-stage companions even when their hit times never overlap.
foreach ($case in 'same-stage','master','unknown','non-numeric','no-marks') {
    $raw=[LC2Dps.Tape]::new()
    $display=switch ($case) { 'master' {'“武器大师”'} 'unknown' {'自制伙伴'} default {'霞'} }
    if ($case -ne 'no-marks') { $raw.Mark(0,'第 1 关') }
    $raw.Hit(1,'A:-4',$display,3,0,$null)
    if ($case -eq 'same-stage') { $raw.Mark(8,'首领战 · 第 1 关'); $raw.Mark(20,'第 2 关') }
    elseif ($case -ne 'no-marks') { $raw.Mark(8,'第 2 关') }
    $other=if ($case -eq 'non-numeric') {'A:custom'} else {'A:5'}
    $raw.Hit(9,$other,$display,4,2,$null)
    $copy=$raw.Snapshot()
    if ($copy.Team.Count -ne 2) { throw "Unsafe legacy merge in $case" }
    Assert-PartnerTape $copy @(7,2,0,0)
}
'PASS legacy replay, five charts, same-stage and ambiguous names, snapshot isolation'

if ($Replay) {
    # Copy one published revision. The game can continue replacing its recording.
    $path=(Resolve-Path -LiteralPath $Replay).Path
    $memory=[IO.MemoryStream]::new()
    try {
        $file=[IO.File]::Open($path,[IO.FileMode]::Open,[IO.FileAccess]::Read,([IO.FileShare]::ReadWrite -bor [IO.FileShare]::Delete))
        try { $file.CopyTo($memory) } finally { $file.Dispose() }
        $memory.Position=0
        $actual=[LC2Dps.Tape]::Read($memory)
        $memory.Position=0
        $reader=[IO.BinaryReader]::new($memory,[Text.Encoding]::UTF8,$true)
        try {
            if ($reader.ReadInt32() -ne 0x4C433201) { throw 'Unexpected replay header' }
            $stamp=$reader.ReadInt64(); $last=$reader.ReadInt32(); $count=$reader.ReadInt32()
            $baseline=@(0.0,0.0,0,0); $xia=@(); $before=@{}
            for ($i=0; $i -lt $count; $i++) {
                $key=$reader.ReadString(); $label=$reader.ReadString(); $samples=$reader.ReadInt32()
                $times=[Collections.Generic.List[int]]::new()
                for ($j=0; $j -lt $samples; $j++) {
                    $t=$reader.ReadInt32()
                    $d=$reader.ReadDouble(); $ice=$reader.ReadDouble()
                    $baseline[0]+=$d; $baseline[1]+=$ice
                    $baseline[2]+=$reader.ReadInt32(); $baseline[3]+=$reader.ReadInt32()
                    if ($key -cmatch '^A:-?\d+$' -and $label -ceq '霞') {
                        $times.Add($t)
                        if (!$before.ContainsKey($t)) { $before[$t]=@(0.0,0.0) }
                        $before[$t][0]+=$d; $before[$t][1]+=$ice
                    }
                }
                if ($times.Count) { $xia+=,@($times.ToArray()) }
            }
        } finally { $reader.Dispose() }
    } finally { $memory.Dispose() }
    Assert-PartnerTape $actual $baseline
    Assert-PartnerTape ($actual.Snapshot()) $baseline
    if ($actual.Stamp -ne $stamp -or $actual.End -ne $last) { throw 'Replay timing changed' }
    # Demand a single Xia line only when the old tracks all occupy separate stages.
    $starts=@($actual.Marks | Where-Object { !$_.Item3 -and $_.Item2 -match '^第\s*\d+\s*关$' } | ForEach-Object { $_.Item1 } | Sort-Object -Unique)
    $distinct=$xia.Count -gt 1
    $seen=@{}
    foreach ($segment in $xia) {
        $stages=@($segment | ForEach-Object {
            $time=$_
            @($starts | Where-Object { $_ -le $time }).Count
        } | Sort-Object -Unique)
        if ($stages.Count -ne 1 -or !$stages[0] -or $seen.ContainsKey($stages[0])) { $distinct=$false; break }
        $seen[$stages[0]]=$true
    }
    if ($distinct) {
        $lines=@($actual.Team.GetEnumerator() | Where-Object { $_.Key.StartsWith('A:') -and $_.Value.Name -ceq '霞' })
        if ($lines.Count -ne 1 -or $lines[0].Value.Data.Count -ne $before.Count) { throw 'Real replay still has split Xia tracks or missing samples' }
        foreach ($time in $before.Keys) {
            $point=$lines[0].Value.Data[$time]
            if (!$point) { throw "Missing Xia sample at $time" }
            Assert-PartnerValue $point.Damage $before[$time][0] "Xia damage at $time"
            Assert-PartnerValue $point.Ice $before[$time][1] "Xia ice at $time"
        }
        "PASS real replay $($xia.Count) Xia segments merged, $($before.Count) samples preserved"
    }
    "PASS read-only replay, tracks $count -> $($actual.Team.Count), damage, ice and crit counters preserved"
}

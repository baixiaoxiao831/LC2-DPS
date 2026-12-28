$ErrorActionPreference='Stop'
[void][Reflection.Assembly]::LoadFrom($env:LC2_PLUGIN)
$a=[LC2Dps.Tape]::new()
$a.Mark(0,'第 1 关')
$a.Hit(0,'LOCAL','自己',10,0,$false)
$a.Hit(1,'LOCAL','自己',30,0,$true)
$a.Hit(1,'A','霞',20,0,$null)
$a.Hit(1,'A','霞',0,86,$null)
$a.Mark(33,'冰晶饰片',$true)
$a.Mark(33,'元素王冠',$true)
$a.Mark(65,'首领战 · 第 1 关')
$a.Hit(70,'LOCAL','自己',40,0,$null)
$a.Mark(71,'第 1 关结束')
$a.Mark(75,'第 2 关')
$a.Hit(77,'A','霞',20,0,$null)
$b=$a.Snapshot()
$a.Hit(79,'LOCAL','自己',1000,0,$true)
if($b.End -ne 77 -or $b.Marks.Count -ne 6 -or $b.Marks[1].Item2 -cne '冰晶饰片'){throw 'snapshot'}
foreach($skip in $true,$false){
 foreach($m in 0..4){
  $c=[LC2Dps.Chart]::new($b,$m,$skip)
  if($c.Times[$c.Map[33]] -ne 33 -or $c.Times[$c.Map[65]] -ne 65){throw 'mapping'}
  if($skip -and $c.Times.Count -gt 24){throw 'skip'}
  $v=$c.Lines[0].Item3
  if($m -eq 0 -and $v[$c.Map[1]] -ne 30){throw 'one second'}
  if($m -eq 1 -and $v[-1] -ne 80){throw 'damage'}
  if($m -eq 2 -and $c.Lines[1].Item3[-1] -ne 86){throw 'ice'}
  if($m -eq 3 -and ($v[-1] -ne 50 -or $c.Lines.Count -ne 1)){throw 'crit'}
  if($m -eq 4 -and [math]::Abs($v[-1]-66.6666667) -gt .001){throw 'share'}
 }
}
$dir=Join-Path "$PSScriptRoot/../artifacts" ('history-test-'+[guid]::NewGuid().ToString('N'))
foreach($n in 1..22){$b.Stamp=639100000000000000L+$n;$b.Save($dir)}
$b.Save($dir)
if([LC2Dps.Tape]::Files($dir).Count -ne 20){throw 'rotation'}
$f=[IO.File]::OpenRead([LC2Dps.Tape]::Files($dir)[0])
try{if([LC2Dps.Tape]::Read($f).Stamp -ne $b.Stamp){throw 'latest'}}finally{$f.Dispose()}
'PASS two stages, simultaneous treasures, 5 curves, skip mapping, snapshot isolation, 22 to 20 history'

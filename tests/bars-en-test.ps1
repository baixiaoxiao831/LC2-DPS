param([Reflection.Assembly]$Assembly)
$ErrorActionPreference='Stop'
if(!$Assembly){$Assembly=[Reflection.Assembly]::LoadFrom($env:LC2_PLUGIN)}
$language=$Assembly.GetType('LC2Dps.DpsText',$true).GetField('English','NonPublic,Static')
$style=$Assembly.GetType('LC2ElementBars.BossStyle',$true)
$logic=$Assembly.GetType('LC2ElementBars.Logic',$true)
$prior=$language.GetValue($null)
$measures=@{}
$cases=0
try {
 $language.SetValue($null,$true)
 if($logic::Reduction(-.2) -cne 'Vuln. 20%' -or $logic::Reduction(.325) -cne '32.5%' -or $logic::Reduction(-.00001) -cne '0%'){throw 'English net reduction'}
 if(((-1,0,1,2,3,4,5 | ForEach-Object {$logic::Resistance($_)}) -join '|') -cne '-1|0|1|2|3|Immune|Immune'){throw 'English status levels'}
 foreach($mask in 0..15){
  foreach($active in 0..15){
   if(($mask -band $active) -ne $active){continue}
   $levels=[float[]]@(0,0,0,0)
   $resist=[int[]]@(-1,0,3,4)
   if(!$active){$rate=-1.001;$flat=125;$expect=@('Vuln. 100.1%','Flat -125');$resist=[int[]]@(4,5,6,7)}
   elseif($active%2){$rate=-.2;$flat=-8;$expect=@('Vuln. 20%','Flat +8')}
   else{$rate=.325;$flat=0;$expect=@('32.5%')}
   $def=if(!$active){30}elseif($active%2){-3.25}else{0}
   $expect=@("DEF $def")+$expect
   if($mask){$expect+='Status RES'}
   $count=0
   foreach($i in 0..3){
    if($active -band (1 -shl $i)){$levels[$i]=0.5;$count++}
    if($mask -band (1 -shl $i)){$expect+=$logic::Resistance($resist[$i])}
   }
   $width=$style::StatusWidth($count,$mask,$resist,$rate,$flat,$def)
   $height=$style::StatusHeight($count)
   $state=@{labels=@();edge=0;bars=0}
   $pixel=[Action[float,float,float,float,uint32]]{
    param($x,$y,$w,$h,$rgba)
    if($x -lt 0 -or $y -lt 0 -or $x+$w -gt $width -or $y+$h -gt $height){throw "English glyph bounds $mask/$active"}
    if($w -eq 77 -and $h -eq 11){$state.bars++}
   }
   $print=[Action[float,float,float,float,string,uint32]]{
    param($x,$y,$w,$h,$value,$rgba)
    if($x -lt $state.edge -or $x+$w -gt $width -or $y -ne 0 -or $h -ne 21){throw "English label bounds $value"}
    $state.edge=$x+$w
    $state.labels+=$value
    $measures[$value]=$w
   }
   $style::DrawStatus($pixel,$print,$levels,$mask,$resist,$rate,$flat,$def)
   if($state.bars -ne $count -or ($state.labels -join '|') -cne ($expect -join '|')){throw "English status layout $mask/$active"}
   $cases++
  }
 }
 if($cases -ne 81){throw 'English filter coverage'}
 $language.SetValue($null,$false)
 if($logic::Reduction(-.2) -cne '易伤20%' -or $logic::Resistance(4) -cne '免疫'){throw 'Chinese language restoration'}
}finally{$language.SetValue($null,$prior)}

# Approximate Unity's 12px labels at different HUD scales with local font metrics.
Add-Type -AssemblyName System.Drawing
$image=[Drawing.Bitmap]::new(16,16)
$dc=[Drawing.Graphics]::FromImage($image)
$format=[Drawing.StringFormat]::GenericTypographic
$checks=0
try {
 foreach($fontName in 'Microsoft YaHei','Arial'){
  foreach($factor in .48,.55,.625,.75,.8,1,1.25,1.5,2,4){
   $size=[Math]::Max(6,[int][Math]::Round(12*$factor))
   $font=[Drawing.Font]::new($fontName,$size,[Drawing.FontStyle]::Regular,[Drawing.GraphicsUnit]::Pixel)
   try {
    foreach($word in $measures.Keys){
     $space=[Math]::Round($measures[$word]*$factor)
     $actual=$dc.MeasureString($word,$font,2000,$format).Width
     if($actual -gt $space){throw "Clipping risk for $word at $fontName $size px, $actual > $space"}
     $checks++
    }
   }finally{$font.Dispose()}
  }
 }
}finally{$format.Dispose();$dc.Dispose();$image.Dispose()}
"PASS $cases English boss layouts, locale revert and $checks approximate font width checks"

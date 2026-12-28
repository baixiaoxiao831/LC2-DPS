$ErrorActionPreference='Stop'
$logic=Get-Content "$PSScriptRoot/../src/Meter/Logic.cs" -Raw -Encoding utf8
$text=(Get-Content "$PSScriptRoot/../src/Meter/DpsText.cs" -Raw -Encoding utf8).Replace('namespace LC2Dps;','')
$src=Get-Content "$PSScriptRoot/../src/Meter/Dps.cs" -Raw -Encoding utf8
$start=$src.IndexOf('        if(Time.unscaledTime<retryAt)return;')
$end=$src.LastIndexOf('    [Il2CppInterop.Runtime.Attributes.HideFromIl2Cpp]', $src.IndexOf('    float PreviewHeight()', $start))
if($end -le $start){throw 'HUD test boundary missing'}
$body=$src.Substring($start,$end-$start)
$fields=$src.Substring($src.IndexOf('    float refresh;'),$src.IndexOf('    public void Awake(){visible=')-$src.IndexOf('    float refresh;'))
if(!$src.Contains('DpsText.Footer(finalView,inTower)')){throw 'Tower footer route'}
# Exercise the real HUD selector, keyboard and row-building code with fake
# game state. Avoid loading Unity or invoking any IL2CPP methods.
Add-Type -TypeDefinition @"
using static LC2Dps.Sources;
using static LC2Dps.DpsText;
$logic
$text
public class TowerTest {
  enum Scenario { Camp=1,MainCastle=512,MageTower=1024 }
  class Map { public Scenario CurScenario=Scenario.MainCastle; public bool LoadingStage; public int CurStageLevel=5; public object CurRoom=new(); }
  static class GlobalManager { public static Map StageMgr=new(); }
  class Panel { public bool mIsShow=true; }
  class Toggle { public bool Value=true; }
  class Key { public bool wasPressedThisFrame=false; }
  class Keys { public Key f4Key=new(),f5Key=new(),f8Key=new(); }
  class UnityEngine { public class InputSystem { public class Keyboard {public static Keys current=new();} } }
  static class Time { public static float unscaledTime=0; }
  class Plugin {
    public static Meter Stats=new();
    public static Toggle Show=new();
    public static Panel pause=null,bag=null,result=null;
    public static void Fail(string what,Exception e)=>throw new Exception(what,e);
  }
  struct Color {public Color(float r,float g,float b){}}
  bool keyError,visible,blocked,finalView,inTower,run;
  float retryAt=0;
  string focus=Ledger.Self;
  Ledger lastLedger;
  void Status(string s){}
  void Recover(string s,Exception ex)=>throw new Exception(s,ex);
  void CheckPickup(){blocked=false;}
  static bool Open(Panel p)=>p!=null;
$fields
  void Update(){
$body
  static void Expect(bool valid,string label){if(!valid)throw new Exception(label);}
  void Step(bool f4=false,bool f5=false,bool f8=false,float delta=.25f){
    Time.unscaledTime+=delta;
    var k=UnityEngine.InputSystem.Keyboard.current;
    k.f4Key.wasPressedThisFrame=f4;k.f5Key.wasPressedThisFrame=f5;k.f8Key.wasPressedThisFrame=f8;
    Update();
  }
  public void Check(bool preferRun){
    var s=Plugin.Stats=new Meter();
    var stage=GlobalManager.StageMgr=new Map();
    Plugin.Show.Value=true;Plugin.result=null;
    run=preferRun;
    s.OnHitLevel(5);
    s.Add(1,"old","主堡队友",Channel.Basic,9525437);
    s.CompleteLevel();
    Step();
    Expect(heading==(run?"本局":"第5关合计"),"outside");
    DpsText.English=true; Step();
    Expect(heading==(run?"Full run":"Stage 5 total")&&totals.StartsWith("DMG 9.53M")&&lastCrit.StartsWith(run?"Run crit":"Stage crit"),"English scope");
    DpsText.English=false;
    stage.CurScenario=Scenario.MageTower;stage.LoadingStage=true;
    Step(true,true,false,.01f);
    Expect(blocked&&players.Count==0&&run==preferRun,"load with stale stage and cached rows");
    stage.CurStageLevel=6;stage.LoadingStage=false;
    Step(true,true);
    Expect(blocked&&run==preferRun,"no castle data before tower hit");
    s.OnHitLevel(6);s.AddIce("LOCAL","自己",36,false);
    Step();Expect(blocked,"ice only");
    s.Add(30,"LOCAL","自己",Channel.Skill,1702620.8);
    s.Add(32,"A:dachi","霞",Channel.Rune,1000000);
    Step(false,true);
    Expect(!blocked&&players.Count==2&&totals==null&&heading.StartsWith("本场  2.7M")&&lastLedger==s.Room&&run==preferRun,"room instead of 12.23M");
    Expect(!lastCrit.Contains("本局")&&lastLedger.All.Ice==36&&s.Run.Actors.Count==3,"room-only counters");
    Step(true,true);Expect(focus=="A:dachi"&&summary.StartsWith("霞")&&run==preferRun,"F4 and F5");
    DpsText.English=true; Step();
    Expect(heading.StartsWith("This fight  2.7M")&&summary=="Kasumi · Damage sources"&&players[0].label=="You"&&parts[0].label=="Runes"&&lastCrit.StartsWith("Last crit"),"English tower");
    Expect(lastLedger.All.Total==2702620.8&&s.Run.Actors["A:dachi"].Display=="霞"&&focus=="A:dachi","no language side effects");
    DpsText.English=false; Step();
    Expect(summary.StartsWith("霞")&&heading.StartsWith("本场"),"Chinese restored");
    Step(false,false,true);Expect(!visible,"F8 hide");
    Step(false,false,true);Expect(visible,"F8 show");
    s.NewRoom();Step();Expect(heading.StartsWith("上一场")&&lastLedger==s.Room,"between rooms");
    s.OnHitLevel(6);s.Add(100,"LOCAL","自己",Channel.Basic,400);
    Step();Expect(heading.StartsWith("本场  400")&&players.Count==1,"next room");
    s.CompleteLevel();Step();Expect(heading.StartsWith("上一场")&&totals==null,"tower boss");
    stage.LoadingStage=true;stage.CurScenario=Scenario.Camp;Step();
    Expect(blocked,"no run flash on exit");
    s.Settle();Plugin.result=new Panel();Step();
    Expect(heading=="整局结算"&&lastLedger==s.Run&&Math.Abs(lastLedger.All.Total-12228457.8)<.001,"full final report");
    DpsText.English=true; Step();
    Expect(heading=="Run results"&&totals.StartsWith("DMG 12.23M")&&s.Run.All.Ice==36,"English settlement");
    DpsText.English=false;
    s.CloseSettlement();Plugin.result=null;s.NewRun();stage.LoadingStage=false;stage.CurScenario=Scenario.MainCastle;stage.CurStageLevel=5;
    s.OnHitLevel(5);s.Add(1,"LOCAL","自己",Channel.Skill,123);Step();
    Expect(!inTower&&run==preferRun&&lastLedger==s.View(preferRun),"restore");
    Step(false,true);Expect(run!=preferRun&&lastLedger==s.View(!preferRun),"F5 outside");
    s.Settle();Plugin.result=new Panel();Step();Expect(heading=="整局结算","normal finale");
  }
  public static void CheckFooter(){
    foreach(bool en in new[]{false,true}){
      DpsText.English=en;
      Expect(!Footer(false,true).Contains("F5")&&Footer(false,false).Contains("F5")&&Footer(true,false).Contains("F11"),"hotkeys");
    }
    DpsText.English=false;
  }
}
"@
[LC2Dps.TowerTest]::CheckFooter()
foreach($mode in $true,$false){[LC2Dps.TowerTest]::new().Check($mode)}
'PASS castle, tower entry, stale HUD, first hit, 2.70M room vs 12.23M run, F4/F5/F8, tower boss, normal and tower finale, restored view'

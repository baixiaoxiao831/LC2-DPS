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
  class Stage { public enum RoomStatus { Clear,Battle } }
  class RoomState { public Stage.RoomStatus CurRoomStatus=Stage.RoomStatus.Clear; }
  class Map { public Scenario CurScenario=Scenario.MainCastle; public bool LoadingStage; public int CurStageLevel=5; public RoomState CurRoom=new(); }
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
    public static Toggle CombatDps=new(){Value=false};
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
  int frame;
  void Step(bool f4=false,bool f5=false,bool f8=false,float delta=.25f){
    Time.unscaledTime+=delta;
    var k=UnityEngine.InputSystem.Keyboard.current;
    k.f4Key.wasPressedThisFrame=f4;k.f5Key.wasPressedThisFrame=f5;k.f8Key.wasPressedThisFrame=f8;
    Update();
    frame++;
    if(visible&&!blocked&&!loadingRecap&&players.Count>0)lastRecap?.Drawn(lastLedger,frame,delta);
  }
  void Frames(int count){for(int i=0;i<count;i++)Step();}
  public void CheckTiming(){
    var s=Plugin.Stats=new Meter();
    GlobalManager.StageMgr=new Map();
    Plugin.Show.Value=true;Plugin.result=Plugin.pause=Plugin.bag=null;
    Plugin.CombatDps.Value=false;
    s.OnHitLevel(1);
    s.Add(2.25,"LOCAL","自己",Channel.Basic,60);
    s.Add(2.5,"LOCAL","自己",Channel.Skill,40);
    s.Add(3.24,"P:2","队友 2",Channel.Basic,40);
    s.Add(3.25,"P:2","队友 2",Channel.Basic,40);
    s.AddIce("LOCAL","自己",15,false);
    s.Add(8,"LOCAL","自己",Channel.Basic,0);
    s.Add(12.25,"LOCAL","自己",Channel.Skill,100);
    Step();
    Expect(players[0].rate=="20"&&players[1].rate=="8"&&heading.EndsWith("/ 28 DPS"),"global");
    Plugin.CombatDps.Value=true;Step(delta:.01f);
    Expect(s.Room.All.ActiveSeconds==3&&players[0].rate=="100"&&players[1].rate=="40","per-player seconds");
    Expect(parts[0].rate=="70"&&parts[1].rate=="30"&&summary.EndsWith("2 秒"),"source denominator");
    Expect(heading.EndsWith("3秒")&&s.Run.Duration==10&&s.Room.All.Total==280&&s.Room.All.Ice==15,"team union");
    Plugin.CombatDps.Value=false;Step(delta:.01f);
    Expect(players[0].rate=="20"&&parts[0].rate=="14"&&heading.EndsWith("/ 28 DPS"),"switch back in same room");
    s.NewRoom();s.NewRoom();s.Add(100,"LOCAL","自己",Channel.Basic,80);
    s.CompleteBoss();s.Add(100.5,"P:2","队友 2",Channel.Skill,40,true);
    Plugin.CombatDps.Value=true;Step();
    Expect(heading=="首领战"&&totals.Contains("DPS 120")&&totals.EndsWith("输出 1 秒"),"boss and late hit");
    Expect(s.Level.All.ActiveSeconds==4&&s.Run.Actors["LOCAL"].ActiveSeconds==3&&s.Run.Duration==11,"aggregate clocks");
    Step(false,true);
    Expect(totals.Contains("DPS 100")&&totals.EndsWith("输出 4 秒"),"run recap");
    s.Settle();Plugin.result=new Panel();Step();
    Expect(totals.EndsWith("输出 4 秒")&&heading=="整局结算","results");
    s.CloseSettlement();Plugin.result=null;s.NewRun();s.OnHitLevel(1);
    for(int i=0;i<7;i++)s.Add(0,"P:"+i,"player",Channel.Basic,500+i);
    s.Add(1,"P:7","player",Channel.Skill,50);s.Add(1.5,"P:8","player",Channel.Basic,50);
    s.Add(10,"P:8","player",Channel.Basic,20);Step();
    Expect(players.Count==8&&players[7].rate=="60"&&s.Run.All.ActiveSeconds==3,"group union and reset");
    Plugin.CombatDps.Value=false;
  }
  public void CheckRecap(bool preferRun,bool settlement){
    var s=Plugin.Stats=new Meter();
    var stage=GlobalManager.StageMgr=new Map();
    Plugin.Show.Value=true;Plugin.result=Plugin.bag=Plugin.pause=null;
    run=preferRun;
    s.OnHitLevel(4);s.Add(1,"LOCAL","自己",Channel.Skill,700);s.NewRoom();
    s.OnHitLevel(5);s.Add(3,"LOCAL","自己",Channel.Basic,200,false,false);s.NewRoom();
    s.Add(7,"LOCAL","自己",Channel.Skill,80,false,true);
    Step();s.CompleteBoss();s.Add(9,"LOCAL","自己",Channel.Skill,20,true,true);
    Step();
    var recap=s.Recap;
    Expect(heading=="首领战"&&lastLedger==s.Room&&lastLedger.All.Total==100&&lastCrit.EndsWith("100%"),"boss, including last hit");
    Frames(20);s.CompleteBoss();s.NewRoom();
    Expect(recap==s.Recap,"duplicate clear callback");
    Plugin.bag=new Panel();Frames(100);Plugin.bag=null;
    Step(false,false,true);Frames(100);Step(false,false,true);
    stage.LoadingStage=true;Frames(100);stage.LoadingStage=false;Step();
    if(settlement){
      s.Settle();Plugin.result=new Panel();s.BeginRound();s.BeginRound();
      Expect(s.Recap==recap&&s.Run.All.Total==0,"isolated preload");
    }
    DpsText.English=true;Frames(40);
    Expect(heading=="Boss fight"&&lastLedger==recap.Boss,"boss still shown before 15s");
    Step();
    Expect(heading=="Stage 5 total"&&lastLedger==recap.Stage&&lastLedger.All.Total==300,"stage at 15s");
    DpsText.English=false;Frames(59);
    Expect(heading=="第5关合计"&&lastCrit.StartsWith("本关暴击率"),"stage before 30s");
    Step();
    Expect(heading==(settlement?"整局结算":"本局")&&lastLedger==recap.Run&&lastLedger.All.Total==1000,"full run at 30s");
    Frames(120);Expect(lastLedger==recap.Run&&run==preferRun,"keep full run");
    if(settlement){s.CloseSettlement();Plugin.result=null;s.NewRun();}
    s.OnHitLevel(6);s.Add(70,"LOCAL","自己",Channel.Skill,17);Step();
    Expect(s.Recap==null&&lastLedger==s.View(preferRun)&&s.Room.All.Total==17,"restore after recap");
    s.CompleteBoss();Step();Step(false,true);
    Expect(lastLedger==s.Run&&run==preferRun,"skip to run");
    s.NewRoom();s.AddIce("LOCAL","自己",20,false);Step();
    Expect(s.Recap==null&&(preferRun?lastLedger==s.Run:players.Count==0)&&s.Room.All.Ice==20,"ice interrupts recap");
    s.Add(85,"LOCAL","自己",Channel.Basic,10);s.CompleteBoss();Step();
    s.NewRoom();s.Add(88,"LOCAL","自己",Channel.Skill,5);Step();
    Expect(s.Recap==null&&lastLedger==s.View(preferRun)&&s.Room.All.Total==5,"early combat interruption");
    s.CompleteBoss();Step();s.NewRoom();stage.CurRoom.CurRoomStatus=Stage.RoomStatus.Battle;
    var total=s.Run.All.Total;Step();
    Expect(s.Recap==null&&s.Room.All.Total==0&&s.Run.All.Total==total&&!s.LevelDone,"combat before first hit");
    s.Add(100,"LOCAL","自己",Channel.Skill,77,true);Step();
    Expect(s.Room.All.Total==77&&lastLedger==s.View(preferRun),"one-hit room after boss");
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
[LC2Dps.TowerTest]::new().CheckTiming()
'PASS live DPS switching, second boundaries, team and group unions, sources, recap, final hit, reset'
foreach($mode in $true,$false){[LC2Dps.TowerTest]::new().Check($mode)}
foreach($mode in $true,$false){
    foreach($settlement in $true,$false){[LC2Dps.TowerTest]::new().CheckRecap($mode,$settlement)}
}
'PASS 15s boss + 15s stage + run, visible frames only, final hit, skip, settlement preload and combat interruption'
'PASS castle, tower entry, stale HUD, first hit, 2.70M room vs 12.23M run, F4/F5/F8, tower boss, normal and tower finale, restored view'

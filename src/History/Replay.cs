using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text.Json;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Obj=UnityEngine.Object;
using static LC2Dps.DpsText;
namespace LC2Dps;
// .lc2r files contain names only. Require an exact match and a single
// translation across all matching rows, including duplicate rune variants.
internal static class ReplayNames {
    static readonly Dictionary<string,Dictionary<string,string>> names=new(StringComparer.Ordinal);
    static bool attempted;
    internal static string Language;
    internal static void Load(string directory){
        if(attempted)return;
        attempted=true;
        string path=Path.Combine(directory,"Localization","PassivePropsLoc.json");
        if(!File.Exists(path))return;
        using var stream=File.OpenRead(path);
        using var json=JsonDocument.Parse(stream);
        foreach(var entry in json.RootElement.EnumerateArray()){
            if(entry.ValueKind!=JsonValueKind.Object)continue;
            if(entry.TryGetProperty("ID",out var id)&&id.ValueKind==JsonValueKind.String)
                Sources.RegisterPassive(id.GetString());
            var translations=new Dictionary<string,string>(StringComparer.Ordinal);
            foreach(var field in entry.EnumerateObject()){
                if(field.Value.ValueKind!=JsonValueKind.String||!field.Name.EndsWith("_name",StringComparison.Ordinal))continue;
                string value=field.Value.GetString()?.Trim();
                if(string.IsNullOrWhiteSpace(value)||value.Contains('<')||value.Contains('\n')||value.Contains('\r'))continue;
                translations[field.Name[..^5]]=value;
            }
            foreach(string value in translations.Values.Distinct(StringComparer.Ordinal)){
                if(names.TryAdd(value,translations))continue;
                var common=new Dictionary<string,string>(StringComparer.Ordinal);
                foreach(var prior in names[value]){
                    if(translations.TryGetValue(prior.Key,out var match)&&match==prior.Value)
                        common.Add(prior.Key,match);
                }
                names[value]=common;
            }
        }
    }
    internal static string Translate(string name){
        if(name is "千刃共鸣" or "Blade Resonance" or "PassiveProps_LC2BladeResonance")
            return Sources.Label(Channel.BladeResonance);
        var custom=name switch{
            "万剑遗匣" or "Sword Casket" or "PassiveProps_LC2Solo39"=>Channel.SwordCasket,
            "亡者号角" or "Horn of the Dead" or "PassiveProps_LC2Solo40"=>Channel.FallenHorn,
            "天灾之眼" or "Calamity Eye" or "PassiveProps_LC2Solo41"=>Channel.CalamityEye,
            "破晓圣钟" or "Dawn Bell" or "PassiveProps_LC2Solo42"=>Channel.DawnBell,
            _=>Channel.Unknown
        };
        if(custom!=Channel.Unknown)return Sources.Label(custom);
        if(name==null||Language==null||!names.TryGetValue(name,out var row))return name;
        return row.TryGetValue(Language,out var exact)?exact:name;
    }
}
internal static class ReplayText {
 static readonly string[] zh={"每秒伤害","累计伤害","冰冻累积","个人暴击率","伤害占比"};
 static readonly string[] en={"DPS","Total damage","Freeze buildup","My crit rate","Damage share"};
 internal static string Mode(int i)=>(English?en:zh)[i];
 // Tape.JoinLegacyPartners uses the original stage strings. Localize only
 // when drawing a marker.
 internal static string Phase(string value){
    if(string.IsNullOrEmpty(value))return T("战斗","Combat");
    if(!English)return value;
    const string boss="首领战 · ";
    bool isBoss=value.StartsWith(boss,StringComparison.Ordinal);
    string stage=isBoss?value[boss.Length..]:value;
    bool end=stage.EndsWith(" 关结束",StringComparison.Ordinal);
    if(!stage.StartsWith("第 ",StringComparison.Ordinal)||!(end||stage.EndsWith(" 关",StringComparison.Ordinal)))return value;
    int stop=stage.Length-(end?4:2);
    if(stop<=2||!int.TryParse(stage.AsSpan(2,stop-2),out int n)||n<=0)return value;
    return isBoss?"Stage "+n+" boss":end?"Stage "+n+" cleared":"Stage "+n;
 }
 internal static string Treasure(string value){
    const string prefix="初始 · ";
    return value?.StartsWith(prefix,StringComparison.Ordinal)==true
        ?T(prefix,"Start · ")+ReplayNames.Translate(value[prefix.Length..]):ReplayNames.Translate(value);
 }
}
internal static class Replay {
 static readonly int[] speeds={1,2,5,10};
 static readonly Color mint=new(.36f,.94f,.8f),pink=new(1,.65f,.78f),gold=new(1,.78f,.39f),muted=new(.72f,.76f,.86f),white=Color.white,card=new(.14f,.14f,.21f),ink=new(.065f,.069f,.11f);
 static readonly Color[] colors={mint,new(.48f,.74f,1),pink,gold,new(.75f,.59f,1),new(.62f,.92f,.43f),new(1,.48f,.36f),new(.42f,.89f,1)};
 static readonly HashSet<string> hidden=new();
 static readonly List<string> files=new();
 static GameObject shield;
 static Tape tape;
 static Chart chart;
 static int metric,speed,idx,opened,page,markPage,hover=-1,closed=-1;
 static float cursor,mx,my;
 static bool playing,skip,drag,down,viaSettings;
 static Texture2D plot;
 static GUIStyle label;
 static GUIContent measure;
 static Font font;
 static double top;
 const int W=826,H=316,X=100,Y=183;
 static float scale,ox,oy;
 internal static bool Active=>shield;
 internal static bool Blocking=>Active||Time.frameCount==closed;
 static bool Over(float x,float y,float w,float h)=>mx>=x&&mx<x+w&&my>=y&&my<y+h;
 static bool Click(float x,float y,float w,float h)=>down&&Over(x,y,w,h);
 static string Clock(int t)=>$"{t/60:00}:{t%60:00}";
 static string Num(double v)=>!double.IsFinite(v)?"—":Sources.Value(v)+(metric>=3?"%":"");
 static float Pos(int i)=>X+W*i/(float)Math.Max(1,chart.Times.Length-1);
 static int Last=>chart.Times.Length-1;
 static void Layout(){
    scale=Math.Min(Screen.width/1300f,Screen.height/800f);
    ox=(Screen.width-1260*scale)/2;oy=(Screen.height-764*scale)/2;
 }
 internal static void Open(bool settings){
    if(Active)return;
    try{ReplayNames.Load(Application.streamingAssetsPath);}
    catch(Exception ex){Plugin.Fail("replay item names",ex);}
    try{
       viaSettings=settings;opened=Time.frameCount;
       shield=new GameObject("LC2 Replay",new Il2CppSystem.Type[]{Il2CppType.Of<RectTransform>()});
       var canvas=shield.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32760;
       shield.AddComponent<GraphicRaycaster>();
       var backdrop=new GameObject("Replay input shield",new Il2CppSystem.Type[]{Il2CppType.Of<RectTransform>()});
       var rect=backdrop.transform.Cast<RectTransform>();
       rect.SetParent(shield.transform,false);rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;
       rect.offsetMin=rect.offsetMax=Vector2.zero;
       var mask=backdrop.AddComponent<Image>();mask.color=new Color(0,0,0,.01f);mask.raycastTarget=true;
       files.Clear();Recorder.Save();
       if(Recorder.live.HasData)files.Add(null);
       foreach(var f in Tape.Files(Recorder.Folder))if(!Recorder.live.HasData||Path.GetFileNameWithoutExtension(f)!="round-"+Recorder.live.Stamp)files.Add(f);
       metric=speed=0;skip=false;Select(0);
    }catch(Exception e){Error(e);}
 }
 static void Select(int index){
    playing=drag=false;hidden.Clear();page=markPage=0;hover=-1;
    tape=null;chart=null;
    while(files.Count>0){
       idx=(index+files.Count)%files.Count;
       try{
          if(files[idx]==null)tape=Recorder.live.Snapshot();
          else{using var input=File.OpenRead(files[idx]);if(input.Length>32000000)throw new InvalidDataException();tape=Tape.Read(input);}
          break;
       }catch(Exception e){Plugin.Fail("replay file",e);files.RemoveAt(idx);index=0;}
    }
    if(tape!=null){Build(tape.End);if(Last==0)playing=false;}
 }
 static void Build(int time){
    chart=new Chart(tape,metric,skip);
    cursor=chart.Map[Math.Clamp(time,0,tape.End)];hover=-1;page=0;Raster();
 }
 static void Raster(){
    if(!plot)plot=new Texture2D(W,H,TextureFormat.RGBA32,false);
    var buf=new Color32[W*H];
    top=metric>=3?100:1;
    if(metric<3)foreach(var l in chart.Lines)if(!hidden.Contains(l.key))top=Math.Max(top,l.values.Max());
    if(metric<3)top*=1.06;
    for(int n=chart.Lines.Count-1;n>=0;n--){
       var l=chart.Lines[n];if(hidden.Contains(l.key))continue;
       Color32 color=colors[n%colors.Length];
       int px=-1,py=0;
       for(int j=0;j<l.values.Length;j++){
          if(!double.IsFinite(l.values[j])){px=-1;continue;}
          int x=(int)Math.Round(j*(W-1d)/Math.Max(1,Last)),y=(int)Math.Round(l.values[j]/top*(H-3))+1;
          if(px<0){px=x;py=y;}
          int steps=Math.Max(1,Math.Max(x-px,Math.Abs(y-py)));
          for(int k=0;k<=steps;k++){
             int xx=px+(x-px)*k/steps,yy=py+(y-py)*k/steps;
             int at=yy*W+xx;
             buf[at]=buf[at+W]=color;if(xx+1<W)buf[at+1]=color;
          }
          px=x;py=y;
       }
    }
    plot.SetPixels32(buf);plot.Apply(false,false);
 }
 internal static void Error(Exception e){Close();Plugin.Fail("replay",e);}
 internal static void Close(){
    if(shield){shield.SetActive(false);Obj.Destroy(shield);}
    if(plot)Obj.Destroy(plot);
    shield=null;plot=null;playing=drag=false;chart=null;tape=null;closed=Time.frameCount;
 }
 static void Play(){if(cursor>=Last)cursor=0;playing=!playing;}
 static int ItemCount=>tape.Marks.Count(m=>m.item);
 static void Seek(int i){cursor=Math.Clamp(i,0,Last);playing=false;}
 internal static void Tick(bool settlement){
    if(!Active){
       if(settlement&&Application.isFocused&&Keyboard.current?.f11Key.wasPressedThisFrame==true)Open(false);
       return;
    }
    if(!viaSettings&&!settlement){Close();return;}
    if(!Application.isFocused||Time.frameCount==opened)return;
    var k=Keyboard.current;var pad=Gamepad.current;var mouse=Mouse.current;
    Layout();
    var pos=mouse==null?new Vector2(-100,-100):mouse.position.ReadValue();
    mx=(pos.x-ox)/scale;my=(Screen.height-pos.y-oy)/scale;down=mouse?.leftButton.wasPressedThisFrame==true;
    if(Click(1150,18,84,40)||k?.escapeKey.wasPressedThisFrame==true||k?.f11Key.wasPressedThisFrame==true||pad?.buttonEast.wasPressedThisFrame==true){Close();return;}
    if(tape==null)return;
    if(Click(808,18,46,40)||pad?.leftTrigger.wasPressedThisFrame==true){Select(idx-1);return;}
    if(Click(1076,18,46,40)||pad?.rightTrigger.wasPressedThisFrame==true){Select(idx+1);return;}
    int mode=metric;
    for(int i=0;i<5;i++)if(Click(28+i*145,85,136,42))mode=i;
    if(pad?.rightShoulder.wasPressedThisFrame==true)mode=(metric+1)%5;
    if(pad?.leftShoulder.wasPressedThisFrame==true)mode=(metric+4)%5;
    bool toggle=Click(752,85,174,42)||pad?.buttonNorth.wasPressedThisFrame==true;
    if(mode!=metric||toggle){metric=mode;if(toggle)skip=!skip;Build(chart.Times[(int)cursor]);return;}
    if(Click(28,673,106,44)||k?.spaceKey.wasPressedThisFrame==true||pad?.buttonSouth.wasPressedThisFrame==true)Play();
    if(Click(147,673,90,44)||pad?.buttonWest.wasPressedThisFrame==true)speed=(speed+1)%4;
    if(Click(248,673,60,44)||k?.leftArrowKey.wasPressedThisFrame==true||pad?.dpad.left.wasPressedThisFrame==true)Seek((int)cursor-5);
    if(Click(320,673,60,44)||k?.rightArrowKey.wasPressedThisFrame==true||pad?.dpad.right.wasPressedThisFrame==true)Seek((int)cursor+5);
    if(Click(965,85,269,42))page=(page+1)%Math.Max(1,(chart.Lines.Count+6)/7);
    for(int i=page*7;i<Math.Min(page*7+7,chart.Lines.Count);i++)if(Click(965,143+i%7*51,269,46)){
       string key=chart.Lines[i].key;if(!hidden.Add(key))hidden.Remove(key);Raster();
    }
    int pages=Math.Max(1,(ItemCount+4)/5);
    if(Click(965,520,269,40))markPage=(markPage+1)%pages;
    int r=0;
    foreach(var m in tape.Marks.Where(m=>m.item).Skip(markPage*5).Take(5)){
       if(Click(965,565+r*35,269,33))Seek(chart.Map[m.time]);r++;
    }
    bool over=Over(X,Y-33,W+1,H+36)||Over(X,543,W+1,39);
    if(down&&over)drag=true;
    if(mouse?.leftButton.isPressed!=true)drag=false;
    hover=over||drag?(int)Math.Round(Math.Clamp((mx-X)/W,0,1)*Last):-1;
    if(drag||down&&over)Seek(hover);
    if(playing){cursor=Math.Min(Last,cursor+Time.unscaledDeltaTime*speeds[speed]);if(cursor>=Last)playing=false;}
 }
 static Rect Box(float x,float y,float w,float h)=>new(ox+x*scale,oy+y*scale,w*scale,h*scale);
 static void Fill(float x,float y,float w,float h,Color c){
    GUI.color=c;GUI.DrawTexture(Box(x,y,w,h),Texture2D.whiteTexture);
 }
 static void Text(float x,float y,float w,string s,Color c,int size=17,bool center=false,bool fit=false){
    label.fontSize=Math.Max(9,(int)Math.Round(size*scale));label.alignment=center?TextAnchor.MiddleCenter:TextAnchor.MiddleLeft;
    if(fit&&English&&!string.IsNullOrEmpty(s)){
       measure??=new GUIContent();
       measure.text=s;
       float width=label.CalcSize(measure).x,limit=w*scale-3;
       if(width>limit)label.fontSize=Math.Max(9,(int)Math.Floor(label.fontSize*limit/width));
    }
    GUI.color=c;GUI.Label(Box(x,y,w,30),s,label);
 }
 static void Btn(float x,float y,float w,float h,string s,bool chosen=false){
    Fill(x,y,w,h,chosen?mint:Over(x,y,w,h)?new Color(.26f,.24f,.34f):card);
    Text(x,y+(h-30)/2,w,s,chosen?ink:white,17,true,true);
 }
 internal static void Draw(){
    if(!Active||Event.current.type!=EventType.Repaint)return;
    Color old=GUI.color;
    try{
       Layout();
       if(label==null){
          label=new GUIStyle(GUI.skin.label);font=Font.CreateDynamicFontFromOSFont("Microsoft YaHei",20);
          if(font)label.font=font;
          label.richText=false;label.wordWrap=false;label.clipping=TextClipping.Clip;label.normal.textColor=white;
          label.padding=new RectOffset(0,0,0,0);
       }
       Fill(-3000,-3000,7200,7200,new Color(0,0,0,.68f));Fill(0,0,1260,764,ink);Fill(0,0,1260,3,mint);
       Text(28,24,212,T("整局战斗回顾","Run history"),mint,28,fit:true);
       Btn(1150,18,84,40,T("关闭","Close"));
       if(tape==null){Text(230,340,800,T("暂无战斗记录   ·   从安装后的第一场战斗开始记录","No runs yet. Recording starts with your first fight."),white,23,true,true);return;}
       Text(245,24,540,new DateTime(tape.Stamp).ToString("yyyy-MM-dd   HH:mm")+T("     总伤 ","     DMG ")+Sources.Value(tape.Team.Values.Sum(t=>t.Total))+T("     时长 ","     Time ")+Clock(tape.End),muted,fit:true);
       Btn(808,18,46,40,"<");Btn(1076,18,46,40,">");
       Text(855,23,220,T("最近战局    ","Recent runs    ")+(idx+1)+" / "+files.Count,white,17,true,true);
       for(int i=0;i<5;i++)Btn(28+i*145,85,136,42,ReplayText.Mode(i),i==metric);
       Btn(752,85,174,42,skip?T("仅战斗时段","Combat only"):T("全部时段","Full run"),skip);
       Btn(965,85,269,42,T("成员   ·   点击显隐","Click a row to toggle")+(chart.Lines.Count>7?T("   换页 ","   Page ")+(page+1):""));
       int at=hover>=0?hover:(int)cursor;
       Fill(X,Y,W,H,new Color(.09f,.093f,.15f));
       for(int j=0;j<=4;j++){
          float y=Y+H*j/4f;
          Fill(X,y,W,1,new Color(.21f,.215f,.29f));
          Text(12,y-15,85,Num(top*(4-j)/4),muted,15,true);
       }
       float last=-100;
       foreach(var m in tape.Marks){
          float x=Pos(chart.Map[m.time]);
          if(m.item){Fill(x-1,Y,2,H,new Color(1,.75f,.34f,.13f));Fill(x-3,Y+H-7,6,7,gold);continue;}
          bool boss=m.label.StartsWith("首领",StringComparison.Ordinal);
          if(m.label.EndsWith("结束",StringComparison.Ordinal)){Fill(x-1,Y-8,2,8,pink);continue;}
          Fill(x,Y,1,H,boss?pink:muted);
          float start=English?Math.Min(x,874):x;
          if(start-last>(English?84:54)){
             Text(start,Y-34,English?82:85,boss?T("首领","Boss"):ReplayText.Phase(m.label),boss?pink:muted,14,fit:true);
             last=start;
          }
       }
       GUI.color=white;GUI.DrawTexture(Box(X,Y,W,H),plot);
       if(Last>0)for(int i=0;i<=5;i++)Text(X+i*W/5f-42,503,84,Clock(chart.Times[Last*i/5]),muted,15,true);
       Fill(X,559,W,5,card);Fill(X,559,Pos((int)cursor)-X,5,mint);Fill(Pos((int)cursor)-4,552,8,20,mint);
       Fill(Pos(at),Y,1.5f,H,white);
       for(int i=page*7;i<Math.Min(chart.Lines.Count,page*7+7);i++){
          var l=chart.Lines[i];int y=143+i%7*51;
          bool off=hidden.Contains(l.key);Color c=off?muted:colors[i%colors.Length];
          Fill(965,y,269,46,card);Fill(965,y,4,46,c);
          Text(980,y+8,142,Actor(l.key,l.name),c,fit:true);
          Text(1122,y+8,108,off?T("已隐藏","Hidden"):Num(l.values[at]),off?muted:white,17,true,true);
       }
       if(chart.Lines.Count==0)Text(972,152,254,T("暂无个人有效样本","No personal hit data"),muted,fit:true);
       Btn(965,520,269,40,T("我的宝藏   ","My treasures   ")+ItemCount+"    "+(ItemCount>5?T("换页 ","Page ")+(markPage+1):""));
       int row=0;
       foreach(var m in tape.Marks.Where(m=>m.item).Skip(markPage*5).Take(5)){
          int y=565+row++*35;
          Fill(965,y,269,33,Over(965,y,269,33)?card:ink);
          Text(975,y,67,Clock(m.time),gold,15,fit:true);Text(1045,y,185,ReplayText.Treasure(m.label),white,16,fit:true);
       }
       if(row==0)Text(978,575,245,T("尚无宝藏记录","No treasures recorded"),muted,fit:true);
       int sec=chart.Times[at];
       Text(28,592,118,Clock(sec),mint,24);
       var phase=tape.Marks.LastOrDefault(m=>!m.item&&m.time<=sec);
       Text(158,592,English?228:240,ReplayText.Phase(phase.label),white,18,fit:true);
       var near=tape.Marks.Where(m=>m.item).OrderBy(m=>Math.Abs(m.time-sec)).FirstOrDefault();
       if(near.item)Text(395,592,535,T("最近宝藏   ","Nearest pickup   ")+Clock(near.time)+"   "+ReplayText.Treasure(near.label),gold,18,fit:true);
       Text(28,628,910,T("金色标记为本机宝藏入包时间     粉色标记为首领战或关卡结束     点击右侧宝藏可跳转","Gold = your pickups     Pink = boss fights or stage ends     Click a treasure to jump to its pickup time."),muted,16,fit:true);
       Btn(28,673,106,44,playing?T("暂停","Pause"):T("播放","Play"),true);Btn(147,673,90,44,speeds[speed]+"×");
       Btn(248,673,60,44,"-5");Btn(320,673,60,44,"+5");
       Text(410,680,505,T("拖动时间轴定位     空格播放 / 暂停     Esc 返回","Drag to seek     Space  Play / pause     Esc  Back"),white,16,fit:true);
       Text(28,726,900,T("手柄   A 播放    X 倍速    Y 切时段    LB / RB 切曲线    LT / RT 切战局    B 返回","Controller    A  Play / pause    X  Speed    Y  Time range    LB / RB  Metric    LT / RT  Run    B  Back"),muted,15,fit:true);
    }catch(Exception e){Error(e);}finally{GUI.color=old;}
 }
}

namespace LC2Dps;

// Translate only at display time. Actor keys, names and timeline markers
// keep their original values for existing saves and partner identification.
internal static partial class DpsText {
    internal static bool English=false;
    internal static string T(string zh,string en)=>English?en:zh;
    static string Numbered(string name,string prefix,string en){
        if(name.Length<=prefix.Length||!name.StartsWith(prefix,System.StringComparison.Ordinal))return name;
        for(int i=prefix.Length;i<name.Length;i++)if(name[i]<'0'||name[i]>'9')return name;
        return en+name[prefix.Length..];
    }
    internal static string Actor(string key,string name){
        if(!English||string.IsNullOrEmpty(name))return name;
        if(key==Ledger.Self&&name=="自己")return "You";
        if(key=="ALL"&&name=="全部来源")return "Team";
        if(key=="?"&&name=="归属未明")return "Unknown";
        if(key=="SUMMON"&&name=="召唤物")return "Summons";
        if(key?.StartsWith("P:",System.StringComparison.Ordinal)==true)return Numbered(name,"队友 ","Player ");
        if(key?.StartsWith("H:",System.StringComparison.Ordinal)==true)return Numbered(name,"英雄 ","Hero ");
        if(key?.StartsWith("A:",System.StringComparison.Ordinal)==true)
            return Sources.EnglishPartner(Numbered(name,"伙伴 ","Ally "));
        return name;
    }
    internal static string Scope(bool final,bool run,bool level,int stage,bool previous){
        if(final)return T("整局结算","Run results");
        if(run)return T("本局","Full run");
        if(level)return stage>0?(English?"Stage "+stage+" total":"第"+stage+"关合计"):T("本关合计","Stage total");
        return previous?T("上一场","Last fight"):T("本场","This fight");
    }
    internal static string Mode(bool combat)=>combat?T("战斗DPS","Active DPS"):T("全局DPS","Global DPS");
    internal static string Total(string damage,string dps,string time,bool combat=false)=>English
        ?$"DMG {damage}     DPS {dps}     {(combat?"Active":"Combat")} {time}s"
        :$"总伤 {damage}     DPS {dps}     {(combat?"输出":"战斗")} {time} 秒";
    internal static string Crit(bool room,bool run,string rate)=>
        (room?T("上场暴击率 ","Last crit "):run?T("本局暴击率 ","Run crit "):T("本关暴击率 ","Stage crit "))+rate;
    internal static string Breakdown(string key,string name,bool empty)=>
        (key=="ALL"?T("全体 · 来源占比","Team · Damage sources"):Actor(key,name)+T(" · 来源占比"," · Damage sources"))+
        (empty?T("  ·  暂无伤害","  ·  No damage"):"");
    internal static string Footer(bool final,bool tower){
        if(English)return final?"F11 History     F8 Hide     F4 Player":
            tower?"F8 Hide     F4 Player":"F8 Hide     F4 Player     F5 Auto / Run";
        return final?"F11 整局回顾      F8 显隐      F4 切换成员":
            tower?"F8 显隐      F4 切换成员":"F8 显隐      F4 切换成员      F5 自动 / 本局";
    }
}

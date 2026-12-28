using System;
using System.Globalization;
using static LC2Dps.DpsText;
namespace LC2ElementBars;
public static class Logic {
 public static bool Eligible(bool boss,bool elite,bool onlyBoss)=>boss || (elite && !onlyBoss);
 public static float Peak(float current,float sample) =>
     float.IsFinite(sample) && sample>current ? sample : current;
 public static float Fraction(float peak,int limit) =>
     limit>0 && float.IsFinite(peak) ? Math.Clamp(peak/limit,0f,1f) : 0f;
 public static int Percent(float fraction) =>
     fraction>=1 ? 100 : Math.Clamp((int)(fraction*100),0,99);
 // Regular damage taken. Flat defense is removed before this multiplier.
 // Hit-specific callbacks (e.g. special shields) have no persistent rate.
 public static float NetReduction(float finalReduce,float reduce,float finalScale,float takeMore,float cap){
  float taken=Math.Clamp((1-finalReduce)*(1-reduce),1-Math.Clamp(cap,0f,1f),1f);
  return 1-taken*(1+takeMore)*Math.Clamp(1+finalScale,0f,1f);
 }
 public static string Reduction(float rate){
  if(!float.IsFinite(rate))return "—";
  float percent=MathF.Round(rate*100,1,MidpointRounding.AwayFromZero);
  return (percent<0?T("易伤","Vuln. "):"")+MathF.Abs(percent).ToString("0.#",CultureInfo.InvariantCulture)+"%";
 }
 // GetAttrTypeLevel controls status application, not direct elemental damage.
 public static string Resistance(int level)=>level>=4?T("免疫","Immune"):level.ToString(CultureInfo.InvariantCulture);
 public static float Top(float below,float above,float height,float screen) =>
     Math.Clamp(below+height>screen-4?above-height:below,4,Math.Max(4,screen-height-4));
}

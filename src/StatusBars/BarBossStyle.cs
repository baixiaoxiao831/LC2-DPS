using System;
using static LC2Dps.DpsText;
namespace LC2ElementBars;
public static class BossStyle {
 const int Size=86, Pitch=91;
 const uint Ink=0x301e38ff,Cream=0xffeddaff;
 public static int Width(int count)=>count==0?0:count==1?Size:Pitch+Size;
 public static int Height(int count)=>count==0?0:count<=2?15:31;
 static readonly uint[] edge={0xc6f5ffff,0xffefb9ff,0xffd0bdff,0xd5ffc7ff};
 static readonly uint[] mid={0x50dbffff,0xffd440ff,0xff714cff,0x8ceb59ff};
 static readonly uint[] shade={0x338bcaff,0xe19733ff,0xdb4256ff,0x44b67eff};
 static readonly string[][] icons={
  new[]{".....+.....","...+.+.+...","....+++....",".+...+...+.","..+..+..+..","+++++*+++++","..+..+..+..",".+...+...+.","....+++....","...+.+.+...",".....+....."},
  new[]{"......+++..",".....+++...","....+++....","...+++.....","..+++*****.",".+++++++...","....+++....","...+++.....","..+++......","..++.......",".+........."},
  new[]{".....+.....",".....++....","....+++....","...++++..+.","..+++++.++.","..++++++++.",".++++*++++.",".+++***+++.","..++****++.","...+***++..","....++++..."},
  new[]{"...+++++...","..+++++++..",".+++++++++.",".+++++++++.",".+..+++..+.",".+..+++..+.",".++++.++++.","..+++++++..","...+++++...","...+.+.+..."}
 };
 // The shield has a bevelled amber rim, a split blue field and a pale boss.
 static void Shield(Action<float,float,float,float,uint> r,int x,int y){
  const uint gold=0xffc261ff,light=0xffebaeff,bronze=0xcc784aff,steel=0x86c5e8ff,shadow=0x4769a4ff;
  r(x+5,y,5,15,Ink);r(x+2,y+1,11,11,Ink);r(x,y+2,15,7,Ink);
  r(x+1,y+8,13,2,Ink);r(x+3,y+12,9,1,Ink);r(x+4,y+13,7,1,Ink);
  r(x+5,y+1,5,2,light);r(x+2,y+2,11,2,light);r(x+1,y+3,13,6,gold);
  r(x+2,y+9,11,1,gold);r(x+3,y+10,9,1,gold);r(x+4,y+11,7,1,gold);
  r(x+5,y+12,5,1,bronze);r(x+6,y+13,3,1,bronze);r(x+13,y+4,1,5,bronze);
  r(x+5,y+3,5,8,Ink);r(x+3,y+4,9,5,Ink);r(x+4,y+9,7,1,Ink);r(x+6,y+11,3,1,Ink);
  r(x+4,y+5,7,4,shadow);r(x+5,y+9,5,1,shadow);r(x+6,y+10,3,1,shadow);
  r(x+4,y+5,3,4,steel);r(x+5,y+9,2,1,steel);
  r(x+7,y+4,1,7,light);r(x+5,y+6,5,1,Cream);r(x+2,y+3,3,1,Cream);
 }
 const int Header=21;
 static int TextWidth(string text){
  int width=4;
  // Allow for the two wide m's in Immune while keeping English headers compact.
  foreach(char c in text)width+=c switch {
   >= '\u0080' or 'm'=>13, '%'=>12, 'u' or 'n'=>9,
   ' ' or 'l' or 'I' or '.'=>4, '-'=>6, _=>8
  };
  return width;
 }
 // Layout and format once per sample instead of allocating labels on every repaint.
 internal sealed class Status {
  readonly string[] values=new string[4];
  string rateText,flatText,resistText,defText;
  int width,mask;
  uint rateColor;
  internal void Sample(int enabled,int[] resist,float rate,int flat,float def){
   mask=enabled&15;
   defText=float.IsFinite(def)?T("防御 ","DEF ")+MathF.Round(def,2).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture):null;
   rateText=Logic.Reduction(rate);
   rateColor=rate<0?0xff9b8aff:0xffde91ff;
   flatText=flat==0?null:(flat>0?T("固定减","Flat -"):T("固定增","Flat +"))+Math.Abs((long)flat).ToString(System.Globalization.CultureInfo.InvariantCulture);
   width=4+15+1+TextWidth(rateText)+4;
   if(defText!=null)width+=4+TextWidth(defText);
   if(flatText!=null)width+=2+TextWidth(flatText);
   if(mask==0)return;
   resistText=T("异常抗性","Status RES");
   width+=9+TextWidth(resistText);
   for(int i=0;i<4;i++){
    if((mask&(1<<i))==0)continue;
    values[i]=Logic.Resistance(resist[i]);
    width+=4+15+TextWidth(values[i]);
   }
  }
  internal int TotalWidth(int count)=>Math.Max(width,Width(count));
  internal void DrawHeader(Action<float,float,float,float,uint> r,Action<float,float,float,float,string,uint> label,int count){
   int x=TotalWidth(count)-width;
   r(x+2,0,width-4,Header,Ink);r(x,2,width,Header-4,Ink);
   r(x+2,1,width-4,1,0x795272ff);r(x+1,2,width-2,Header-4,0x241d35ff);
   r(x+3,Header-2,width-6,1,0x503450ff);
   x+=4;
   if(defText!=null){
    int span=TextWidth(defText);
    label(x,0,span,Header,defText,0xafe4ffff);x+=span+4;
   }
   Shield(r,x,3);x+=16;
   int w=TextWidth(rateText);
   label(x,0,w,Header,rateText,rateColor);x+=w;
   if(flatText!=null){
    w=TextWidth(flatText);x+=2;
    label(x,0,w,Header,flatText,Cream);x+=w;
   }
   if(mask==0)return;
   r(x+4,4,1,13,0x865a77ff);x+=9;
   w=TextWidth(resistText);
   label(x,0,w,Header,resistText,0xdacbdeff);x+=w;
   for(int i=0;i<4;i++){
    if((mask&(1<<i))==0)continue;
    x+=4;Icon(r,i,x,3);x+=15;
    w=TextWidth(values[i]);
    label(x,0,w,Header,values[i],edge[i]);x+=w;
   }
  }
 }
 public static int StatusWidth(int count,int mask,int[] resist,float rate,int flat,float def=float.NaN){
  var status=new Status();
  status.Sample(mask,resist,rate,flat,def);
  return status.TotalWidth(count);
 }
 public static int StatusHeight(int count)=>Header+(count>0?2+Height(count):0);
 public static void DrawStatus(Action<float,float,float,float,uint> r,Action<float,float,float,float,string,uint> label,float[] levels,int mask,int[] resist,float rate,int flat,float def=float.NaN){
  var status=new Status();
  status.Sample(mask,resist,rate,flat,def);
  int count=Count(levels);
  status.DrawHeader(r,label,count);
  DrawBars(r,levels,count,status.TotalWidth(count)-Width(count),Header+2);
 }
 static int Count(float[] levels){
  int count=0;
  foreach(float f in levels)if(f>0)count++;
  return count;
 }
 public static void Draw(Action<float,float,float,float,uint> r,float[] levels)=>DrawBars(r,levels,Count(levels),0,0);
 internal static void DrawBars(Action<float,float,float,float,uint> r,float[] levels,int count,int dx,int dy){
  int n=0;
  for(int i=0;i<4;i++){
   float f=levels[i]; if(!(f>0))continue;
   int x=dx+((n%2==0 && n+1<count)?0:Width(count)-Size),y=dy+n/2*16;
   n++;
   r(x+7,y+2,77,11,Ink);r(x+84,y+3,1,9,Ink);r(x+85,y+4,1,7,Ink);
   r(x+8,y+3,75,9,edge[i]);r(x+83,y+4,1,7,edge[i]);r(x+84,y+5,1,5,edge[i]);
   r(x+9,y+4,74,7,0x482c4bff);
   float len=Math.Max(1,74*f);
   r(x+9,y+4,len,7,shade[i]);r(x+9,y+4,len,5,mid[i]);r(x+9,y+4,len,2,f>=.9f?0xffffffff:edge[i]);
   if(len>8)r(x+7+len,y+4,1,6,edge[i]);
   r(x+79,y+5,1,5,Cream);r(x+78,y+6,3,3,Cream);r(x+77,y+7,5,1,Cream);
   Icon(r,i,x,y);
  }
 }
 static void Icon(Action<float,float,float,float,uint> r,int i,int x,int y){
   r(x+4,y,7,15,Ink);r(x+2,y+1,11,13,Ink);r(x+1,y+2,13,11,Ink);r(x,y+4,15,7,Ink);
   r(x+4,y+1,7,13,edge[i]);r(x+2,y+3,11,9,edge[i]);r(x+3,y+2,9,11,edge[i]);r(x+1,y+4,13,7,edge[i]);
   r(x+4,y+2,7,11,Ink);r(x+3,y+3,9,9,Ink);r(x+2,y+4,11,7,Ink);
   for(int j=0;j<icons[i].Length;j++){
    string line=icons[i][j];
    for(int k=0;k<line.Length;){
     char c=line[k];int start=k++;
     while(k<line.Length && line[k]==c)k++;
     if(c!='.')r(x+2+start,y+2+j,k-start,1,c=='*'?Cream:mid[i]);
    }
   }
 }
}

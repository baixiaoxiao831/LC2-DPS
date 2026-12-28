namespace LC2ElementBars;
public static class EliteStyle {
 public const int Width=106;
 public static float Height(int rows)=>14+rows*6;
 public static float Health(float hp,float max)=>float.IsFinite(hp)&&float.IsFinite(max)&&hp>0&&max>0?System.Math.Clamp(hp/max,0,1):0;
 public static void Draw(System.Action<float,float,float,float,uint> rect,float hp,float[] levels){
  if(!(hp>0))return;
  const uint Ink=0x301e38ff, Cream=0xffeddaff, Edge=0xffced3ff, Rose=0xff749aff;
  rect(6,2,98,11,Ink);rect(104,3,1,9,Ink);rect(105,4,1,7,Ink);
  rect(7,3,96,9,Edge);rect(103,4,1,7,Edge);rect(104,5,1,5,Edge);
  rect(8,4,95,7,0x582e50ff);
  float len=System.Math.Max(1,95*hp);
  rect(8,4,len,7,0xcb4172ff);rect(8,4,len,5,0xff739aff);rect(8,4,len,2,0xff9eb1ff);
  if(len>8)rect(8+len-2,4,1,6,0xffd7d9ff);
  rect(99,5,1,5,Cream);rect(98,6,1,3,Cream);rect(100,6,1,3,Cream);rect(97,7,5,1,Cream);
  // The heart's right lobe and tip share the bar's top and bottom trim.
  rect(2,1,9,2,Ink);rect(1,2,10,6,Ink);rect(0,3,8,4,Ink);
  rect(2,8,7,1,Ink);rect(3,9,5,1,Ink);rect(4,10,4,2,Ink);rect(5,12,2,1,Ink);
  rect(3,2,3,1,Edge);rect(7,2,3,1,Edge);
  rect(2,3,9,1,Edge);rect(1,4,11,3,Edge);
  rect(2,7,9,1,Edge);rect(3,8,7,1,Edge);rect(4,9,5,1,Edge);
  rect(5,10,3,1,Edge);rect(6,11,2,1,Edge);
  rect(3,3,3,1,Rose);rect(7,3,3,1,Rose);
  rect(2,4,9,3,Rose);rect(3,7,7,1,Rose);rect(4,8,5,1,Rose);
  rect(5,9,3,1,Rose);rect(6,10,1,1,Rose);
  int y=14;
  for(int i=0;i<4;i++){
   float v=levels[i];if(!(v>0))continue;
   uint color=i switch{0=>0x50dbffff,1=>0xffd440ff,2=>0xff663dff,_=>0x8ceb59ff};
   rect(5,y,101,5,Ink);rect(7,y+1,97,3,0x32354aff);
   float width=System.Math.Max(1,97*v);
   rect(7,y+1,width,3,color);
   if(v>=.9f)rect(7,y+1,width,1,0xffffffff);
   y+=6;
  }
 }
}

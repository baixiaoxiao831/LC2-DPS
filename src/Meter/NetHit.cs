using System;
#if LENS
namespace LootLens;
#else
namespace LC2Dps;
#endif
public sealed class Hit {
#if LENS
    public IntPtr Damage;
    public float FirstZone,SecondZone;
    public int Combo=-1;
#endif
    public readonly int Target, Frame;
    readonly float hp;
    readonly Hit parent;
    float children;
    bool complete;
    public Hit(int target,int frame,float before,Hit outer){
        Target=target;Frame=frame;hp=before;
        parent=outer?.Frame==frame?outer:null;
    }
    public Hit Parent=>parent;
    public float Finish(float after){
        if(complete || !float.IsFinite(hp) || !float.IsFinite(after))return 0;
        complete=true;
        float gross=Math.Max(0,hp-Math.Max(0,after));
        for(Hit p=parent;p!=null;p=p.parent){
            if(p.Target==Target){p.children+=gross;break;}
        }
        return Math.Max(0,gross-children);
    }
}

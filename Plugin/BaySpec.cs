using Keen.VRage.Library.Mathematics;
namespace HaxBayDoors;

internal sealed record BaySpec(bool Tools,Guid Housing,Guid Leaf,Guid Composition,bool Small)
{
    internal float Edge=>Small?1:1.5f;
    internal float Depth=>Tools?2*Edge:0;
    internal Vector3D PitCentre=>new(.125,.125-Depth*.5,.125);
    internal int Span=>Small?5:9;
    internal int Parts=>Tools?(Small?16:24):2;
    internal Vector3D PitHalf=>new(Edge+.0001,Depth*.5+.0001,Span*.5+.0001);
    internal Vector3D CrewHalf=>new(Edge+.1,Depth*.5+.3,Span*.5+.1);
    internal float ClosedY=>Tools?.473f:.444f;
    internal double HitClosed(Vector3D from,Vector3D to){
        var dz=to.Y-from.Y;
        if(Math.Abs(dz)<1e-9)return double.PositiveInfinity;
        double t=(.125+ClosedY-Math.Sign(dz)*Half.Y-from.Y)/dz;
        if(!(t>0&&t<=1))return double.PositiveInfinity;
        var p=from+(to-from)*t;
        return Math.Abs(p.X-.125)<=Edge&&Math.Abs(p.Z-.125)<=Half.Z?t:double.PositiveInfinity;
    }
    internal float Duration=>Tools?4:3;
    internal Guid Model(int i)=>Leaf;
    internal Vector3 Half=>Tools?new(.062f,.018f,Span*.5f-.003f):new(Edge*.5f+.032f,.056f,Span*.5f-.003f);
    internal Vector3[] Hull(int i)=>Enumerable.Range(0,8).Select(k=>new Vector3(
        (k&1)==0?-Half.X:Half.X,(k&2)==0?-Half.Y:Half.Y,(k&4)==0?-Half.Z:Half.Z)).ToArray();
    internal (Vector3 Offset,Quaternion Rotation) Pose(int i,float stroke){
        int s=i<Parts/2?-1:1;
        float x,y,angle;
        if(!Tools){
            angle=stroke*MathF.PI/2;
            x=Edge+.065f-Half.X*MathF.Cos(angle);
            y=ClosedY+Half.X*MathF.Sin(angle);
        }else{
            // Two trains of 125 mm slats. Travel distance follows the
            // centreline of the curved track and then the straight pocket.
            const float r=.25f;
            float run=(i%(Parts/2)+.5f)*.125f+(Edge+.713f)*stroke;
            float bend=Math.Clamp(run-Edge,0,r*MathF.PI/2);
            angle=bend/r;
            x=Math.Min(Edge,run)+r*MathF.Sin(angle);
            y=ClosedY-r*(1-MathF.Cos(angle))-Math.Max(0,run-Edge-bend);
        }
        return (new Vector3(.125f+s*x,.125f+y,.125f),Quaternion.CreateFromAxisAngle(Vector3.UnitZ,-s*angle));
    }
    internal int Obstruction(float from,float to,Func<int,float,bool> clear){
        if(!float.IsFinite(from)||!float.IsFinite(to)||from<0||from>1||to<0||to>1)return Parts;
        int steps=Math.Max(1,(int)MathF.Ceiling(MathF.Abs(to-from)*2.7f/.012f));
        for(int j=1;j<=steps;j++)for(int i=0;i<Parts;i++)
            if(!clear(i,j==steps?to:from+(to-from)*j/steps))return i;
        return -1;
    }
    internal static bool CanGrind(float stroke,bool moving,bool wholeGridInside,bool blockInside,bool protectedGrid,bool crew)
        =>!moving&&!crew&&!protectedGrid&&blockInside&&(wholeGridInside||stroke==1);
}

using Keen.VRage.Library.Mathematics;
namespace HaxBayDoors;

internal sealed record BaySpec(bool Tools,Guid Housing,Guid Leaf,Guid Composition,bool Small,bool Short)
{
    internal float Beam=>.5f;
    internal float Span=>Small?(Short?4f:6.5f):(Short?5.5f:9f);
    // Only the longitudinal span changes. The hinges and roller track retain their cross-section.
    internal float Edge=>Small?6.5f/6:1.5f;
    internal float RailWidth=>(Small?1.25f:1.75f)-Edge;
    internal float Depth=>Tools?(Small?2.5f:3):0;
    internal float EndHalfWidth=>Edge+RailWidth-Beam;
    internal float EndHeight=>2.5f;
    internal int FrameParts=>!Tools?4:Depth>EndHeight?10:8;
    internal Vector3D PitCentre=>new(.125,.125-Depth*.5,.125);
    internal float Pitch=>Edge/(Small?11:12);
    internal float SkinScale=>RailWidth/.25f;
    internal int Parts=>Tools?(Small?22:24):2;
    internal Vector3D PitHalf=>new(Edge+.0001,Depth*.5+.0001,Span*.5+.0001);
    internal Vector3D CrewHalf=>new(Edge+.1,Depth*.5+.3,Span*.5+.1);
    internal float ClosedY=>Tools?.462f:.5f-.056f*SkinScale;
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
    internal Vector3 Half=>Tools?new(Pitch*.5f-.0005f,.018f*SkinScale,Span*.5f-.003f):new(Edge*.5f+.032f*SkinScale,.056f*SkinScale,Span*.5f-.003f);
    internal Vector3[] Hull(int i)=>Enumerable.Range(0,8).Select(k=>new Vector3(
        (k&1)==0?-Half.X:Half.X,(k&2)==0?-Half.Y:Half.Y,(k&4)==0?-Half.Z:Half.Z)).ToArray();
    internal (Vector3 Offset,Quaternion Rotation) Pose(int i,float stroke){
        int s=i<Parts/2?-1:1;
        float x,y,angle;
        if(!Tools){
            angle=stroke*MathF.PI/2;
            x=Edge+.065f*SkinScale-Half.X*MathF.Cos(angle);
            y=ClosedY+Half.X*MathF.Sin(angle);
        }else{
            // Two trains of equal-width slats. Travel distance follows the
            // centreline of the curved track and then the straight pocket.
            float r=.18f*SkinScale;
            float run=(i%(Parts/2)+.5f)*Pitch+(Edge+.713f)*stroke;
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

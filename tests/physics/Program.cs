using HaxBayDoors;
using Keen.VRage.Library.Mathematics;
void Check(bool valid,string label){if(!valid)throw new InvalidOperationException(label);}
Check(Bays.All.Values.Select(s=>(s.Small,s.Tools)).Distinct().Count()==4,"both bay types in both sizes");
foreach(var spec in Bays.All.Values){
    Check(spec.Edge==(spec.Small?6.5f/6:1.5f)&&spec.Span==(spec.Small?6.5f:9),"opening dimensions");
    Check(Math.Abs(spec.Edge*6-spec.Span)<1e-6,"3:1 opening");
    Check(spec.Beam==.5f,"half-meter end beams");
    Check(spec.Span+2*spec.Beam==(spec.Small?7.5f:10),"outer frame length");
    float cube=spec.Small?2:2.5f;
    Check(spec.Edge-cube/2>=(spec.Small?.08333f:.25f)&&spec.Span/2-1.5f*cube>=(spec.Small?.25f:.75f),"three aligned cubes");
    Check(2*(spec.Edge+spec.RailWidth)==(spec.Small?2.5:3.5),"outer frame width");
    Check(spec.Depth==(spec.Tools?(spec.Small?2.5f:3):0),"pit depth");
    if(spec.Tools)Check(Math.Abs(spec.Parts*spec.Pitch-2*spec.Edge)<1e-6,"full shutter coverage");
    Check(spec.PitHalf.X-spec.Edge<.001&&spec.PitHalf.Z-spec.Span*.5<.001,"bounded tools");
    if(spec.Tools){
        Check(2*spec.EndHalfWidth==(spec.Small?1.5f:2.5f)&&spec.EndHeight==2.5f,"odd half-meter end openings");
        Check(spec.FrameParts==(spec.Small?8:10),"stationary jamb and sill capacity");
        double centre=spec.PitCentre.Y-.125;
        Check(Math.Abs(centre+spec.PitHalf.Y-.0001)<1e-6,"tools stop at door plane");
        Check(Math.Abs(centre-spec.PitHalf.Y+spec.Depth+.0001)<1e-6,"tools stop at rear edge");
        Check(Math.Abs(centre-spec.CrewHalf.Y+spec.Depth+.3)<1e-6,"crew buffer follows rear edge");
    }
    Check(spec.CrewHalf.X>spec.PitHalf.X&&spec.CrewHalf.Z>spec.PitHalf.Z,"crew exclusion outside work");
    var a=new Vector3D(.125,-1,.125);
    var b=new Vector3D(.125,2,.125);
    Check(spec.HitClosed(a,b)<1&&spec.HitClosed(b,a)<1,"closed face from either side");
    Check(!double.IsFinite(spec.HitClosed(a+new Vector3D(spec.Edge+.01,0,0),b+new Vector3D(spec.Edge+.01,0,0))),"no activation outside jamb");
    for(int sample=0;sample<=1000;sample++){
        float t=sample/1000f;
        var state=new BayState(t,0);
        Check(BayState.Read(state.Encode())==state,"save/restore");
        for(int i=0;i<spec.Parts;i++){
            var (p,q)=spec.Pose(i,t);
            var (prior,r)=spec.Pose(i,t-.001f);
            foreach(var corner in spec.Hull(i)){
                var world=p+Vector3.Transform(corner,q);
                var v=world-new Vector3(.125f);
                Check(Math.Abs(v.X)<=spec.Edge+spec.RailWidth&&Math.Abs(v.Z)<spec.Span*.5,"case and aperture");
                float inset=Math.Abs(v.X)-spec.Edge;
                if(spec.Tools){
                    Check(inset<.216f*spec.SkinScale&&v.Y<.492f,"slats clear housing and cover");
                    if(v.Y<.12f)Check(inset>.152f*spec.SkinScale,"slats clear tool tray");
                }else Check(inset<.127f*spec.SkinScale&&v.Y>.386f,"outward hinge clears rail");
                Check((world-(prior+Vector3.Transform(corner,r))).Length()<.00271f,"sweep speed");
                Check(v.Y>=0||spec.Tools&&Math.Abs(v.X)>=spec.Edge&&v.Y>-spec.Depth,"clear work volume and back");
                if(t==1)Check(Math.Abs(v.X)>=spec.Edge,"full width when open");
                if(spec.Tools)Check(v.Y<=.5,"no outward swing");
            }
        }
    }
    foreach(var pair in new[]{(0f,1f),(1f,0f)}){
        for(int i=0;i<spec.Parts;i++)
            Check(spec.Obstruction(pair.Item1,pair.Item2,(j,t)=>j!=i||Math.Abs(t-.5f)>.003)==i,"obstruction stop");
        Check(spec.Obstruction(pair.Item1,pair.Item2,(i,t)=>true)==-1,"free travel");
    }
    Console.WriteLine($"PASS {spec.Edge*2:0.###} × {spec.Span} m · {spec.Parts} moving parts · 1001 poses, open clearance, swing envelope and swept stops");
}
foreach(float stroke in new[]{0,.25f,.99999f,1})
foreach(bool moving in new[]{true,false})foreach(bool whole in new[]{true,false})
foreach(bool inside in new[]{true,false})foreach(bool host in new[]{true,false})foreach(bool crew in new[]{true,false}){
    var allowed=BaySpec.CanGrind(stroke,moving,whole,inside,host,crew);
    if(host||crew||moving||!inside)Check(!allowed,"protected");
    else if(!whole)Check(allowed==(stroke==1),"feed requires fully open doors");
    else Check(allowed,"enclosed grid");
}
Console.WriteLine("PASS 128 grinding interlock combinations");

using HaxBayDoors;
using Keen.VRage.Library.Mathematics;
void Check(bool valid,string label){if(!valid)throw new InvalidOperationException(label);}
Check(Bays.All.Values.Select(s=>(s.Small,s.Tools)).Distinct().Count()==4,"both bay types in both sizes");
foreach(var spec in Bays.All.Values){
    Check(spec.Edge==(spec.Small?1:1.5)&&spec.Span==(spec.Small?5:9),"opening dimensions");
    Check(spec.Depth==(spec.Tools?(spec.Small?2:3):0),"depth matches width of working pit");
    Check(spec.PitHalf.X-spec.Edge<.001&&spec.PitHalf.Z-spec.Span*.5<.001,"bounded tools");
    if(spec.Tools){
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
                Check(Math.Abs(v.X)<=spec.Edge+.5&&Math.Abs(v.Z)<spec.Span*.5,"case and aperture");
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
    Console.WriteLine($"PASS {spec.Edge*2} × {spec.Span} m · {spec.Parts} moving parts · 1001 poses, open clearance, swing envelope and swept stops");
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

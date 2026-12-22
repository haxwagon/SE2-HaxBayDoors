using System.Collections.Concurrent;
using System.Reflection;
using Keen.Game2.Simulation.GameSystems.EntityDetection;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.CubeGrids.Physicss;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Model;
using Keen.VRage.Game.Components.Models;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Definitions;
using Keen.VRage.Core.Game.GameSystems.Queries;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.DCS.Components;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Memory;
using Keen.VRage.Physics;
using Keen.VRage.Physics.Colliders;
using Keen.VRage.Physics.Queries;
using SE2Core;
using Instance=Keen.VRage.Physics.Colliders.ICompoundCollider.CompoundInstance;
using CatalogBlock=Keen.VRage.Physics.Colliders.ISparseGridCollider.Block;

namespace HaxBayDoors.Game;

// Each scene has its own compound. Never give Havok a mutable shape shared
// between bodies. The four fixed rails and all leaves share one grid entry.
internal sealed class BayCollider
{
    static readonly ConcurrentDictionary<Entity,BayCollider> mounted=new();
    static FieldInfo? registry,gridCollider;
    static MethodBase? invalidate,rebuild;
    internal static void Define(Feature f)
    {
        f.Prefix(typeof(RaycastEntityDetectorComponent),"ProcessHits",typeof(BayCollider),nameof(Pick));
        registry=f.NeedField(typeof(GridPhysicsComponent),"_blockToIds");
        gridCollider=f.NeedField(typeof(GridPhysicsComponent),"_sparseCollider");
        invalidate=f.NeedMethod("Keen.VRage.Physics.Havok.Colliders.Large.LargeSimdTreeGridShape","MarkBoundsDirty",args:[]);
        rebuild=f.NeedMethod(typeof(GridPhysicsComponent),"BlockColliderChangedImplementation",
            args:[typeof(CubeBlockComponent),typeof(CubeGridComponent.BlockColliderChangedSource)]);
        f.Prefix(typeof(GridPhysicsComponent),"AddCatalogColliders",typeof(BayCollider),nameof(Catalog));
        f.Postfix(typeof(BlockPhysicsUtils),"TryGetBlockCurrentCollider",typeof(BayCollider),nameof(Current));
        f.Postfix(typeof(CubeBlockComponent),"OnBeforeRemovedFromScene",typeof(BayCollider),nameof(Removed));
    }
    ModelDummy? face;
    ModelDummy? Target(){
        if(face!=null)return face;
        var source=block.Entity.TryGet<ModelComponent>()?.Definition.Dummies.FirstOrDefault(d=>d.Name?.StartsWith("BaySwitch")==true);
        if(source==null)return null;
        var d=source.DeepClone();
        d.Transform=new RelativeTransformWithEulerHint(new Vector3(.125f,.125f+spec.ClosedY,.125f),
            source.Transform.Transform.Orientation);
        d.Scale=new Vector3(2*spec.Edge,spec.Span,2*spec.Half.Y);
        return face=d;
    }
    static void Pick(RaycastEntityDetectorComponent __instance,ref ReadOnlySpan<SweepQueryHit> hits,
        in RayD worldRay,ref DetectionResult result,in DetectionArgs args){
        try{
            if(!args.Occlusion||!args.DetectDummies||mounted.IsEmpty||__instance.Entity.Scene!=Sessions.Client?.Scene)return;
            var scene=__instance.Entity.Scene;
            double nearest=1;
            BayCollider? selected=null;
            
            foreach(var (entity,port) in mounted){
                if(!port.Alive||entity.Scene!=scene||port.Fraction!=0||!scene.IsEntityAlive(entity.DEntity))continue;
                var grid=port.block.Grid;
                if(args.IgnoredEntity==entity.DEntity||args.IgnoredEntity==grid.Entity.DEntity)continue;
                if(args.LayerFilter is {} mask&&grid.Data.TryGet<EntityLayerData>(out var layer)&&
                   !EntityLayerFilter.GetSanitized(mask.Filter).Contains(layer))continue;
                var transform=port.block.Data.GetWorldTransform();
                var segment=new LineD(worldRay.Position,worldRay.Position+worldRay.Direction);
                var ray=WorldTransform.TransformInv(in segment,in transform);
                {
                    double t=port.spec.HitClosed(ray.From,ray.To);
                    if(t>=nearest)continue;
                    // A closer ship, wall or piece of equipment always wins.
                    if(!hits.IsEmpty&&hits[0].Fraction<t&&
                        (hits[0].Body!=grid.Entity.DEntity||
                         (System.Runtime.CompilerServices.Unsafe.BitCast<SubColliderKey,ulong>(hits[0].SubCollider)&uint.MaxValue)==uint.MaxValue||
                         port.body.TryGetEntityFromSubCollider(hits[0].SubCollider)!=entity))continue;
                    selected=port;nearest=t;
                }
            }
            if(selected==null||selected.Target() is not {} dummy)return;
            var block=selected.block;
            var point=worldRay.Position+nearest*worldRay.Direction;
            var normal=block.Data.GetWorldTransform().Orientation.GetUp();
            if(Vector3D.Dot(normal,worldRay.Direction)>0)normal=-normal;
            hits=hits[..0];
            if(args.DetectTopMostEntities){
                result.Hierarchies.Add((result.Entities.Count,1));
                result.Entities.Add(block.Grid.Entity);
                result.Positions.Add(point);result.Normals.Add(normal);
            }
            result.Entities.Add(block.Entity);result.Positions.Add(point);result.Normals.Add(normal);
            result.Dummies.Add(new DetectedDummy{Dummy=dummy,Entity=block.Entity,Priority=int.MaxValue});
        }catch(Exception ex){Feature.HookFailed(typeof(BayCollider),nameof(Pick),ex);}
    }
    static void Current(Entity block,ref IPhysicsCollider? __result)
    {
        try { CurrentCore(block, ref __result); }
        catch (Exception failure) { SE2Core.Feature.HookFailed(typeof(BayCollider), nameof(Current), failure); }
    }

    static void CurrentCore(Entity block,ref IPhysicsCollider? __result)
    {
        if(mounted.TryGetValue(block,out var mount) && mount.Alive)__result=mount.compound;
    }
    // Replace only the array entry at the actual point of insertion. The small
    // TryGetBlockCustomCollider helper can be inlined by the client.
    static void Catalog(GridPhysicsComponent __instance,ref ReadOnlySpan<CatalogBlock> blocks,
        Span<int> indices,Span<CubeBlockComponent> components)
    {
        try { CatalogCore(__instance, ref blocks, indices, components); }
        catch (Exception failure) { SE2Core.Feature.HookFailed(typeof(BayCollider), nameof(Catalog), failure); }
    }

    static void CatalogCore(GridPhysicsComponent __instance,ref ReadOnlySpan<CatalogBlock> blocks,
        Span<int> indices,Span<CubeBlockComponent> components)
    {
        // Placement, loading and grid splits all pass through this path.
        // Register here too, then defer any physics work to the scene tick.
        CatalogBlock[]? changed=null;
        for(int i=0;i<blocks.Length;i++){
            var candidate=components[indices[i]];
            if(Bays.All.ContainsKey(candidate.Definition.Guid))Hooks.Added(candidate);
            if(!mounted.TryGetValue(candidate.Entity,out var mount) || mount.disposed || mount.body!=__instance)continue;
            changed??=blocks.ToArray();
            var entry=blocks[i];
            changed[i]=new(entry.BlockIndex,entry.Position,entry.Orientation,mount.compound);
            mount.bound=true;
        }
        if(changed!=null)blocks=changed;
    }
    static void Removed(CubeBlockComponent __instance)
    {
        try { RemovedCore(__instance); }
        catch (Exception failure) { SE2Core.Feature.HookFailed(typeof(BayCollider), nameof(Removed), failure); }
    }

    static void RemovedCore(CubeBlockComponent __instance)
    {
        if(mounted.TryRemove(__instance.Entity,out var old))old.Release();
    }

    readonly CubeBlockComponent block;
    readonly GridPhysicsComponent body;
    readonly IPhysics world;
    readonly BaySpec spec;
    readonly ICompoundCollider compound;
    readonly List<IPhysicsCollider> owned=new();
    readonly IPhysicsCollider[] shapes;
    readonly uint[] ids;
    readonly Instance[] updates;
    bool bound,disposed,direct;
    internal string Blocker {get;private set;}="Assembly";
    internal bool Alive=>bound&&!disposed;
    internal float Fraction {get; private set;}
    bool Registered()=>registry!.GetValue(body) is Dictionary<Entity,uint> entries && entries.ContainsKey(block.Entity);
    internal static BayCollider? Mount(Session session,CubeBlockComponent block,BaySpec spec){
        if(mounted.TryGetValue(block.Entity,out var existing))return existing;
        if(block.Grid.Entity.TryGet<GridPhysicsComponent>() is not {} body||
            registry!.GetValue(body) is not Dictionary<Entity,uint> entries||!entries.ContainsKey(block.Entity))return null;
        return new BayCollider(session,block,spec,body);
    }
    BayCollider(Session session,CubeBlockComponent block,BaySpec spec,GridPhysicsComponent body){
        this.spec=spec;this.block=block;this.body=body;
        world=session.SessionComponents.Components.OfType<IPhysics>().Single();
        var original=BlockPhysicsUtils.TryGetBlockCurrentCollider(block.Entity)??throw new InvalidOperationException("Bay frame missing");
        compound=(ICompoundCollider)world.Colliders.AllocateCollider<DynamicCompoundColliderArgs>(
            new DynamicCompoundColliderArgs(spec.FrameParts+spec.Parts,animated:true));
        try{
            // Replace the SDK closed barrier with fixed rails and live leaves.
            float depth=spec.Depth;
            foreach(float side in new[]{-1f,1f}){
                void Rail(float x,float z,float width,float length,float reach,float top=.5f){
                    var centre=new Vector3(.125f+x,.125f+(top-reach)*.5f,.125f+z);
                    var half=new Vector3(width,top+reach,length)*.5f;
                    var corners=Enumerable.Range(0,8).Select(k=>new Vector3((k&1)==0?-half.X:half.X,
                        (k&2)==0?-half.Y:half.Y,(k&4)==0?-half.Z:half.Z));
                    compound.AddSubCollider(new Instance(Hull(corners),centre,Quaternion.Identity));
                }
                float end=side*(spec.Span+spec.Beam)*.5f;
                Rail(0,end,2*spec.Edge,spec.Beam,0);
                Rail(side*(spec.Edge+spec.RailWidth/2),0,spec.RailWidth,spec.Span+2*spec.Beam,depth);
                if(spec.Tools){
                    float opening=spec.EndHalfWidth;
                    foreach(float jamb in new[]{-1f,1f})
                        Rail(jamb*(spec.Edge+opening)/2,end,spec.Edge-opening,spec.Beam,depth,0);
                    if(depth>spec.EndHeight)
                        Rail(0,end,opening*2,spec.Beam,depth,-spec.EndHeight);
                }
            }
            var templates=new Dictionary<Guid,IPhysicsCollider>();
            shapes=new IPhysicsCollider[spec.Parts];
            for(int i=0;i<shapes.Length;i++){
                if(!templates.TryGetValue(spec.Model(i),out var collider))
                    templates[spec.Model(i)]=collider=Hull(spec.Hull(i));
                shapes[i]=collider;
            }
            ids=new uint[spec.Parts];updates=new Instance[spec.Parts];
            for(int i=0;i<ids.Length;i++)ids[i]=compound.AddSubCollider(At(i,0));
            if(original.TryGetMassProperties(out var mass))compound.SetMassProperties(in mass);
            if(!mounted.TryAdd(block.Entity,this))throw new InvalidOperationException("Bay door already mounted");
            block.Grid.BlockColliderChanged(block,CubeGridComponent.BlockColliderChangedSource.Door);
            if(!bound&&Registered()){
                direct=true;
                rebuild!.Invoke(body,[block,CubeGridComponent.BlockColliderChangedSource.Door]);
            }
            if(bound)Log.Write($"Collision installed {block.Definition.Guid} · {ids.Length} parts");
            if(!bound)throw new InvalidOperationException("Grid did not accept bay collision");
        }catch{
            if(bound)Detach();else {mounted.TryRemove(block.Entity,out _);Release();}
            throw;
        }
    }
    IPhysicsCollider Hull(IEnumerable<Vector3> vertices)
    {
        using Buffer<Vector4> buffer=default;
        foreach(var v in vertices)buffer.Add(new Vector4(v,0));
        var args=new ConvexColliderArgs(buffer);
        args.Parameters.ConvexRadius=.002f;
        args.Parameters.BuildMassProperties=false;
        var collider=world.Colliders.AllocateCollider<ConvexColliderArgs>(args);
        owned.Add(collider);
        return collider;
    }

    Instance At(int i,float fraction){
        var p=spec.Pose(i,fraction);
        return new(shapes[i],p.Offset,p.Rotation);
    }
    bool Clear(int i,Instance at,WorldTransform parent){
        var transform=new WorldTransform(WorldTransform.Transform((Vector3D)at.Translation,parent),parent.Orientation*at.Orientation);
        using var hits=Keen.VRage.Library.Memory.Buffer.Inline4<NearestQueryHit>("HaxBayDoors leaf");
        using var query=new ColliderQueryArgs{Collider=shapes[i],Transform=transform,MaxDistance=0};
        world.QueryCollider(hits,in query,CollisionPreset.Default);
        foreach(var hit in hits){
            if(hit.SeparatingDistance>0||hit.Body==block.Entity.DEntity)continue;
            if(hit.Body==block.Grid.Entity.DEntity){
                // Sparse-grid section hits have no leaf. Never ask Havok to
                // resolve a section as a block, even for our own grid.
                var key=System.Runtime.CompilerServices.Unsafe.BitCast<SubColliderKey,ulong>(hit.SubCollider);
                if((key&uint.MaxValue)==uint.MaxValue)return false;
                if(body.TryGetEntityFromSubCollider(hit.SubCollider)==block.Entity)continue;
            }
            return false;
        }
        return true;
    }
    internal bool Move(float next,bool check){
        if(!Alive||!Registered())return false;
        if(Fraction==next)return true;
        if(check){
            try{
                var parent=block.Data.GetWorldTransform();
                int stop=spec.Obstruction(Fraction,next,(i,f)=>Clear(i,At(i,f),parent));
                if(stop>=0){
                    Blocker=spec.Tools?"Segment "+(stop+1):stop==0?"Left leaf":"Right leaf";
                    return false;
                }
            }catch(Exception e){
                Blocker="Clearance check";
                Log.Write($"Bay sweep stopped at {Fraction:P1} · {e.Message}");
                return false;
            }
        }
        for(int i=0;i<ids.Length;i++)updates[i]=At(i,next);
        compound.UpdateSubColliderList(ids.AsSpan(),updates.AsSpan());
        var sparse=gridCollider!.GetValue(body);
        if(invalidate!.DeclaringType!.IsInstanceOfType(sparse))invalidate.Invoke(sparse,null);
        Fraction=next;
        return true;
    }
    void RefreshGrid()
    {
        if(direct)rebuild!.Invoke(body,[block,CubeGridComponent.BlockColliderChangedSource.Door]);
        else block.Grid.BlockColliderChanged(block,CubeGridComponent.BlockColliderChangedSource.Door);
    }
    internal void Detach()
    {
        if(disposed || !mounted.TryRemove(block.Entity,out _))return;
        if(Registered()){
            RefreshGrid();
        }
        Release();
    }
    void Release()
    {
        if(disposed)return;
        disposed=true;
        compound.Dispose();
        for(int i=owned.Count-1;i>=0;i--)owned[i].Dispose();
    }
}

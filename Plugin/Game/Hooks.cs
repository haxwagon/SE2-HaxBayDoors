using SE2Core;
using Keen.VRage.Render.Materials.Templates;
using Keen.Game2.Client.WorldObjects.CubeGrids;
using Keen.VRage.Core.Model;
using Keen.VRage.Library.Extensions;
using Keen.VRage.Render.Data;
using Keen.Game2.Client.WorldObjects.CubeBlocks.Render;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Library.Mathematics;
using Keen.VRage.Library.Utils;
using Keen.VRage.Render.Contracts;
using Keen.VRage.Render.EngineComponents;

using Keen.VRage.Core.Game.Components;
using Keen.VRage.Multiplayer.SecureIds;
using Keen.Game2.Simulation.GameSystems.Permissions;
using Keen.Game2.Simulation;
using Keen.Game2.Simulation.GameSystems.Identities;
using Keen.Game2.Simulation.Utils;
using Keen.VRage.Multiplayer;
using Keen.VRage.Multiplayer.Replications.InProcess;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Game.GameSystems.GameTimes;
using Keen.VRage.Core.Game.Utils;
using Keen.VRage.DCS.Scenes;
using Keen.VRage.DCS.Components;
using System.Collections.Concurrent;
using System.Runtime.CompilerServices;

namespace HaxBayDoors.Game;
[FeatureDeclarations]
internal static class Hooks
{
    internal static System.Reflection.FieldInfo? Renderer;
    static Feature feature=null!;
    internal static readonly ConcurrentDictionary<Entity,BayDrive> active=new();
    // Optional in-process telemetry. Framework and game types only, no assembly
    // reference to a consumer. The weak keys cannot retain unloaded grids.
    const string Apertures="SE2.HaxBayDoors.Server.OpenFraction.v1";
    internal static readonly ConditionalWeakTable<Entity,StrongBox<float>> Fractions=new();
    internal static void Tick(){
        if(feature?.On!=true){Stop();return;}
        if(!ReferenceEquals(AppContext.GetData(Apertures),Fractions))
            AppContext.SetData(Apertures,Fractions);
    }
    internal static void Stop(){
        if(ReferenceEquals(AppContext.GetData(Apertures),Fractions))AppContext.SetData(Apertures,null);
    }
    public static void Declare()=>feature=Feature.Define("HaxBayDoors mechanisms",f=>{
        Renderer=f.NeedField(typeof(BlockRenderComponent),"_renderer");
        BayCollider.Define(f);
        BaySave.Define(f);
        // The powered override can inline the tiny base scene callback.
        f.Postfix(typeof(PowerableBlockComponent),"OnAddedToScene",typeof(Hooks),nameof(Added),args:[]);
        f.Prefix(typeof(PowerableBlockComponent),"OnBeforeRemovedFromScene",typeof(Hooks),nameof(Removed),args:[]);
        f.Postfix(typeof(CubeBlockComponent),"OnAddedToScene",typeof(Hooks),nameof(Added),args:[]);
        f.Prefix(typeof(CubeBlockComponent),"OnBeforeRemovedFromScene",typeof(Hooks),nameof(Removed),args:[]);
        f.Prefix(typeof(GridRenderComponent),"OnBeforeRemovedFromScene",typeof(Hooks),nameof(ReleaseGrid),args:[]);
        f.Prefix(typeof(BlockRenderComponent),"Destroy",typeof(Hooks),nameof(ReleaseBlock),args:[]);
        f.Postfix(typeof(Scene),"Tick",typeof(Hooks),nameof(Step),args:[typeof(bool)]);
        BayUse.Define(f);
    });
    internal static void Added(CubeBlockComponent __instance){
        try{
            if(__instance is PowerableBlockComponent b&&Bays.All.TryGetValue(b.Definition.Guid,out var spec))
                if(!active.ContainsKey(b.Entity)&&active.TryAdd(b.Entity,new BayDrive(b,spec)))
                    Log.Write($"Bay registered {b.Definition.Guid} · {(b.Entity.Scene==Sessions.Server?.Scene?"server":"client")}");
        }catch(Exception ex){Feature.HookFailed(typeof(Hooks),nameof(Added),ex);}
    }
    static void Removed(CubeBlockComponent __instance){
        try{
            Fractions.Remove(__instance.Entity);
            if(active.TryRemove(__instance.Entity,out var drive))drive.Release();
        }
        catch(Exception ex){Feature.HookFailed(typeof(Hooks),nameof(Removed),ex);}
    }
    static void ReleaseGrid(GridRenderComponent __instance){
        try{foreach(var d in active.Values)if(d.Uses(__instance))d.Release(false);}
        catch(Exception ex){Feature.HookFailed(typeof(Hooks),nameof(ReleaseGrid),ex);}
    }
    static void ReleaseBlock(BlockRenderComponent __instance){
        try{if(active.TryGetValue(__instance.Entity,out var d))d.Release(false);}
        catch(Exception ex){Feature.HookFailed(typeof(Hooks),nameof(ReleaseBlock),ex);}
    }
    internal static void Press(Entity e){
        if(active.TryGetValue(e,out var d)&&d.Server is {} target&&active.TryGetValue(target,out var server))
            Interlocked.Exchange(ref server.Pressed,Environment.TickCount64);
    }
    static void Step(Scene __instance){
        try{
            if((active.IsEmpty&&BlockSection.Active==null)||!feature.On||!__instance.IsCurrentThreadDCS()||Sessions.Client is not {} client||
               Sessions.Server is not {} server||client.IsUnloading||server.IsUnloading)return;
            bool sim=__instance==server.Scene;
            if(!sim&&__instance!=client.Scene)return;
            var session=sim?server:client;
            var time=session.Get<IGameTime>();
            if(time.DeltaTime!=UpdateTime.TIME_PER_FRAME||session.TryGet<ILoadingPhase>()?.SyncLoading==true)return;
            Dictionary<Entity,BlockSection.Ticket>? selected=null;
            var tickets=BlockSection.Active;
            if(sim){
                var player=server.TryGet<IInProcessClientProvider>();
                var ids=server.SessionComponents.Components.OfType<IdentitiesSessionComponent>().FirstOrDefault();
                if(player==null||ids==null||!ids.LocalIdentity.IsValid()||ids.GetClientIds().Any(id=>id!=player.LocalClientId))return;
                BlockSection.RunNative(server);
                if(tickets!=null)selected=new(tickets.Length);
                if(tickets!=null)foreach(var ticket in tickets){
                    var target=server.SessionComponents.Components.OfType<SinglePlayerSecureEntityIdsSessionComponent>().FirstOrDefault()?.TryGetEntity(ticket.Id,null);
                    if(target?.TryGet<CubeBlockComponent>() is {} b&&server.SessionComponents.Components.OfType<PermissionsSessionComponent>().Any(p=>p.IsOwner(b.Grid.Entity,ids.LocalIdentity))){
                        Added(b);
                        selected![target]=ticket;
                    }
                    else ticket.State="Select an owned bay in single player.";
                }
            }
            foreach(var (entity,d) in active){
                if(entity.Scene!=__instance||!__instance.IsEntityAlive(entity.DEntity))continue;
                if(sim)d.Simulate(server,time.FrameTime.Ticks,selected?.GetValueOrDefault(entity));
                else{
                    d.Server??=session.SessionComponents.Components.OfType<IInProcessReplicationPairingProvider>().FirstOrDefault()?.GetPairedObject(entity);
                    if(d.Server!=null&&active.TryGetValue(d.Server,out var src))d.Show(client,src.Fraction);
                }
            }
        }catch(Exception ex){Feature.HookFailed(typeof(Hooks),nameof(Step),ex);}
    }
}
internal sealed class BayDrive(PowerableBlockComponent block,BaySpec spec)
{
    public Entity? Server;
    public volatile float Fraction;
    readonly StrongBox<float> aperture=new(float.NaN);
    long last;
    BlockModelRenderer? owner;
    RenderId ownerId;
    ResourceHandle<ModelAsset> original;
    BayCollider? shape;
    const RenderFlags Flags=RenderFlags.Visible|RenderFlags.IsBlockGrid|RenderFlags.ThirdPersonCharacter;
    RootEntity root;
    readonly List<ModelEntity> parts=new();
    RelativeTransform previous;
    float drawn=-1;
    ColorHSV? paint;
    bool Prepare(Session session){
        if(block.IsDestroyed||block.Grid.GridClosing||block.BuildProgress<1)return false;
        shape??=BayCollider.Mount(session,block,spec);
        return shape is {Alive:true};
    }
    int direction;
    internal long Pressed;
    readonly Workshop station=new();
    internal static bool Authorized(Session session,CubeBlockComponent block){
        var ids=session.SessionComponents.Components.OfType<IdentitiesSessionComponent>().FirstOrDefault();
        return ids!=null&&ids.LocalIdentity.IsValid()&&session.SessionComponents.Components.OfType<PermissionsSessionComponent>()
            .Any(p=>p.IsOwner(block.Grid.Entity,ids.LocalIdentity));
    }
    bool blocked,loaded;
    internal float EventStroke=>loaded?Fraction:float.NaN;
    public void Simulate(Session session,long time,BlockSection.Ticket? ticket){
        if(!loaded){
            if(!Prepare(session)){
                if(ticket!=null)ticket.State="Waiting for frame collision and construction.";
                return;
            }
            if(BaySave.Restore(block.Entity) is {} state){
                if(!shape!.Move(state.Fraction,false))return;
                Fraction=state.Fraction;direction=state.Direction;
            }
            // Publish only after the saved pose and its collision are restored.
            aperture.Value=Fraction;
            Hooks.Fractions.AddOrUpdate(block.Entity,aperture);
            loaded=true;
        }
        int op=ticket==null?0:Interlocked.Exchange(ref ticket.Order,0);
        long press=Interlocked.Exchange(ref Pressed,0);
        if(press>0&&Environment.TickCount64-press<750&&Authorized(session,block))
            op=direction!=0?2:Fraction>=.5f?3:1;
        if(op!=0)Log.Write($"Bay command {op} · enabled {block.Enabled}, powered {block.Supplied}, functional {block.Functional}, collision {shape?.Alive}");
        if(op is 1 or 2 or 3){
            direction=op==1?1:op==3?-1:0;
            blocked=false;
            if(direction>0&&Fraction==1||direction<0&&Fraction==0)direction=0;
            BaySave.Publish(block.Entity,new(Fraction,direction));
        }
        bool ready=block.Enabled&&block.Supplied&&block.Functional&&block.Grid.GridIsTurnedOn&&Prepare(session);
        if(spec.Tools){
            try{station.Update(session,block,time,op,Fraction,direction!=0,ready);}
            catch(Exception ex){station.Stop("Tool check failed");Log.Write($"Bay stopped · {ex}");}
        }
        if(ticket!=null){
            string motion=!ready?"Power or construction required":blocked?$"{shape?.Blocker} blocked":
                direction>0?"Opening":direction<0?"Closing":Fraction==1?"Open":Fraction==0?"Closed":"Held";
            ticket.Motion=direction>0?0:direction<0?2:Fraction==1?0:Fraction==0?2:1;
            ticket.Tools=station.Mode;
            ticket.State=$"{motion} · {Fraction:P0} open"+(spec.Tools?"\n"+station.Status:"");
        }
        if(time==last||!ready)return;
        float dt=(float)Math.Clamp((time-last)/(double)TimeSpan.TicksPerSecond,0,.05);
        last=time;
        float next=Math.Clamp(Fraction+(block.Functional?dt*direction:0)/spec.Duration,0,1);
        if(next==Fraction)return;
        blocked=!shape!.Move(next,true);
        if(!blocked){
            Fraction=next;
            Volatile.Write(ref aperture.Value,next);
            if(next==0||next==1)direction=0;
            BaySave.Publish(block.Entity,new(next,direction));
        }
        else {
            Log.Write($"Bay {spec.Tools} stopped · {shape.Blocker} at {Fraction:P1}");
            direction=0;
            BaySave.Publish(block.Entity,new(Fraction,0));
        }
    }
    public bool Uses(GridRenderComponent grid)=>root.IsValid&&grid.RenderRootEntity.Id.Equals(root.Id);
    public void Show(Session session,float fraction){
        if(!Prepare(session)||!shape!.Move(fraction,false))return;
        if(block.Grid.Entity.TryGet<GridRenderComponent>() is not {} render||!render.RenderRootEntity.IsValid)return;
        var component=block.Entity.Components.OfType<BlockRenderComponent>().FirstOrDefault();
        var current=component==null?null:Hooks.Renderer?.GetValue(component) as BlockModelRenderer;
        if(current==null||!current.FullRenderModel.IsValid||current.DamagedRenderModel.IsValid){Release();return;}
        var model=current.FullRenderModel;
        if(owner!=null&&(!Uses(render)||owner!=current||!model.Id.Equals(ownerId)||fraction==0))Release();
        if(fraction==0)return;
        if(owner==null){
            owner=current;ownerId=model.Id;original=current.CurrentFullModelHandle;
            model.UpdateModel(new ResourceHandle<ModelAsset>(spec.Housing));
            current.OnFullModelCreated?.Invoke(model);
        }
        var pose=block.Data.Get<RelativeTransform>();
        if(drawn==fraction&&previous.Equals(in pose)&&Nullable.Equals(paint,block.Color))return;
        root=render.RenderRootEntity;
        var contracts=RenderEngineComponent.Instance.RenderContracts;
        for(int i=0;i<spec.Parts;i++){
            var (offset,q)=spec.Pose(i,fraction);
            var transform=pose*new RelativeTransform(offset,q);
            if(i==parts.Count)parts.Add(contracts.CreateModelEntity("Bay shutter",new ResourceHandle<ModelAsset>(spec.Model(i)),transform,root,Flags));
            else parts[i].UpdateTransform(transform);
        }
        if(!Nullable.Equals(paint,block.Color)){
            paint=block.Color;
            ColoringCustomData? color=paint is {} hsv?new ColoringCustomData{PrimaryColoringHSV=hsv}:null;
            foreach(var leaf in parts)leaf.SetEntityCustomData(color);
        }
        previous=pose;drawn=fraction;
    }
    public void Release(bool restore=true){
        if(restore&&owner!=null&&owner.FullRenderModel is {IsValid:true} model&&model.Id.Equals(ownerId)){
            model.UpdateModel(original);
            owner.OnFullModelCreated?.Invoke(model);
        }
        owner=null;
        foreach(var p in parts)p.Dispose();
        parts.Clear();root=default;drawn=-1;paint=null;
    }
}

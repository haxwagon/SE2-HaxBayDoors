using Keen.Game2.Simulation;
using Keen.VRage.Core;
using Keen.VRage.Library.Localization;
using Keen.VRage.Library.Utils;
using Keen.Game2.Simulation.GameSystems.Player;
using Keen.Game2.Simulation.GameSystems.FloatingObjects;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks.MechanicalBlocks;
using Keen.Game2.Simulation.WorldObjects.CubeGrids;
using Keen.Game2.Simulation.WorldObjects.Characters;
using Keen.Game2.Simulation.WorldObjects.Items;
using Keen.Game2.Simulation.Utils;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Data;
using Keen.VRage.Core.Game.Utils;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.Accessors;
using Keen.VRage.Library.Mathematics;
using Buffer=Keen.VRage.Library.Memory.Buffer;

namespace HaxBayDoors.Game;

// All target selection, inventory accounting and progress changes happen on
// the same server simulation thread. Never carry an armed job across loads.
internal sealed class Workshop
{
    Entity? target;
    int mode;
    internal int Mode=>mode==4?0:mode==5?1:2;
    long due;
    internal string Status {get;private set;}="Tools off";
    internal void Stop(string reason){mode=0;target=null;Status=reason;}
    internal void Update(Session session,PowerableBlockComponent bay,long time,int op,float stroke,bool moving,bool ready){
        if(op==6){Stop("Tools off");return;}
        if(op is 4 or 5){
            if(moving){Stop("Hold the doors first");return;}
            if(mode!=0&&mode!=op){Stop("Tools stopped · select the new mode again");return;}
            mode=op;target=null;due=0;
        }
        if(mode==0)return;
        if(!ready||!BayDrive.Authorized(session,bay)){Stop("Check ownership and power");return;}
        if(moving){Status="Tools paused · door travel";return;}
        if(time<due)return;
        due=time+TimeSpan.TicksPerSecond/5;
        bool grind=mode==5;
        var transform=bay.Data.GetWorldTransform();
        if(!Bays.All.TryGetValue(bay.Definition.Guid,out var spec)||!spec.Tools){Stop("Invalid work bay");return;}
        var centre=WorldTransform.Transform(spec.PitCentre,transform);
        var pit=new OrientedBoundingBoxD(centre,spec.PitHalf,transform.Orientation);
        var safety=new OrientedBoundingBoxD(centre,spec.CrewHalf,transform.Orientation);
        foreach(var character in session.GetEntitiesOfType<CharacterComponent>()){
            if(!session.Scene.IsEntityAlive(character.DEntity))continue;
            var bounds=BoundingBoxData.TryGetWorldOriented(character.Data)??
                new OrientedBoundingBoxD(character.Data.GetWorldTransform().Position,new Vector3D(1,2,1),Quaternion.Identity);
            if(safety.Intersects(bounds)){Stop("Crew in bay · restart when clear");return;}
        }
        CubeBlockComponent? candidate=null;
        bool enclosed=false;
        foreach(var entity in session.GetEntitiesOfType<CubeGridComponent>()){
            if(entity==bay.Grid.Entity||target!=null&&target!=entity||!session.Scene.IsEntityAlive(entity.DEntity)||
               entity.TryGet<CubeGridComponent>() is not {} grid||grid.GridClosing)continue;
            if(BoundingBoxData.TryGetWorldOriented(grid.Data) is {} bounds&&!pit.Intersects(bounds))continue;
            var world=grid.Data.GetWorldTransform();
            var range=CubeGridCoords.WorldToGrid(pit.GetAABB(),world);
            foreach(var part in grid.CubeBlockStorage.EnumerateBlocks(range)){
                if(part==null||part.IsDestroyed||!grind&&part.EffectiveBuildProgress>=1)continue;
                var obb=CubeGridCoords.GridToWorldOriented(part.AABB,world);
                if(pit.Contains(obb)!=ContainmentType.Contains)continue;
                if(candidate!=null&&candidate.Grid!=grid){Stop("Multiple workpieces · isolate one grid");return;}
                candidate=part;
                break;
            }
            if(candidate?.Grid!=grid)continue;
            // Mechanical subgrids may carry player restraints. Never use
            // a piston or rotor head as the selected workpiece.
            foreach(var b in grid.CubeBlockStorage.GetAllCubeBlocks())if(b!=null&&
                b.Entity.Components.OfType<MechanicalBlockComponent>().Any(m=>m.ConnectedEntity?.TryGet<CubeBlockComponent>()?.Grid==bay.Grid)){
                Stop("Protected mechanical attachment");return;
            }
            if(grind&&stroke!=1){
                enclosed=true;
                foreach(var part in grid.CubeBlockStorage.GetAllCubeBlocks()){
                    if(part==null||part.IsDestroyed)continue;
                    if(pit.Contains(CubeGridCoords.GridToWorldOriented(part.AABB,world))!=ContainmentType.Contains){
                        enclosed=false;break;
                    }
                }
            }
        }
        if(candidate==null){
            Stop(target==null?"No eligible block fully inside the pit":"No eligible blocks left · tools off");
            return;
        }
        if(grind&&!BaySpec.CanGrind(stroke,moving,enclosed,true,candidate.Grid==bay.Grid,false)){
            Stop("Open fully to grind a longer grid");return;
        }
        target??=candidate.Grid.Entity;
        if(bay.Entity.Components.OfType<InventoryComponent>().FirstOrDefault() is not {} inventory){
            Stop("Bay inventory unavailable");return;
        }
        if(session.TryGet<IGameplayRules>() is not {} rules||session.TryGet<IGameMode>() is not {} game){
            Stop("Game rules unavailable");return;
        }
        float delta=Math.Min(1,.4f/Math.Max(.01f,candidate.Definition.BuildTime))*(grind?-1:1);
        var check=new IGameplayRules.IntegrityChangeContext{Target=candidate.Entity,ChangeAmount=delta};
        if(!rules.CanChangeIntegrity(in check).Allowed){Stop("Game rules refused this operation");return;}
        bool creative=game.IsCreative(session.SessionComponents);
        var problem=Apply(session,candidate,inventory,grind,creative,delta,transform);
        if(problem!=null){Stop(problem);return;}
        Status=(grind?"Grinding":"Welding")+" · "+(grind&&stroke==1?"feed enabled":"within bay");
    }

    static string? Apply(Session session,CubeBlockComponent block,InventoryComponent bag,bool grind,bool creative,
        float delta,WorldTransform origin){
        using var items=Buffer.Inline16<ItemAmount>("Bay recipe");
        var required=new Dictionary<ItemDefinition,FixedPoint>();
        var spawner=session.TryGet<IFloatingObjectSpawner>();
        if(!creative){
            block.GetItemsDelta(items,ref delta);
            foreach(var e in items)required[e.Item]=required.GetValueOrDefault(e.Item)+FixedPoint.Abs(e.Amount);
            if(grind){
                using var all=Buffer.Inline16<ItemAmount>("Bay prepaid");
                block.GetTotalItems(all);
                foreach(var row in all)required.TryAdd(row.Item,0);
                FixedPoint mass=0;
                int slots=0;
                foreach(var (item,count) in required){
                    var total=count+block.CountPrepaidItem(item);
                    if(total<=0)continue;
                    if(!item.CanFitInventoryFilter(bag))return "Salvage rejected by storage";
                    mass+=item.MassPerUnit*total;
                    if(bag.CountItem(item)==0)slots++;
                }
                if(mass>bag.Mass.Max-bag.Mass.Current||bag.Items.Length+slots>bag.Definition.MaxStacks)
                    return "Unload salvage before grinding";
                if(spawner==null)return "Salvage recovery unavailable";
            }else foreach(var (item,needed) in required)
                if(bag.CountItem(item)+block.CountPrepaidItem(item)<needed)
                    return "Need "+item.DisplayName.EvaluateText();
        }
        if(!float.IsFinite(delta)||delta==0)return "No further progress";
        var result=block.ChangeBuildProgress(delta);
        if(result!=CubeBlockComponent.IntegrityChangeResults.Success)return "Work blocked · check clearance";
        if(creative)return null;
        if(grind){
            block.DrainPrepaidItems(items);
            foreach(var e in items){
                var amount=FixedPoint.Abs(e.Amount);
                var remainder=amount-bag.AddItemByDef(e.Item,null,amount);
                if(remainder>0)spawner!.SpawnItem(new IFloatingObjectSpawner.Parameters(new ItemStack(e.Item,remainder),origin));
            }
        }else foreach(var (item,needed) in required){
            var outstanding=needed;
            while(outstanding>=1&&block.TryConsumePrepaidItem(item))outstanding-=1;
            if(outstanding>0)bag.RemoveItemByDef(item,outstanding);
        }
        return null;
    }
}

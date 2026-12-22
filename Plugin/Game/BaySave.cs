using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Keen.Game2.Game.SessionComponents;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Core.Game.Systems;
using Keen.VRage.Core.Game.Utils;
using Keen.VRage.DCS.Components;
using Keen.VRage.DCS.ObjectBuilders;
using Keen.VRage.DCS.Scenes;
using SE2Core;

namespace HaxBayDoors.Game;

// Keep world position and movement out of blueprint copies.
internal static class BaySave
{
    abstract class Context(Session session):GameEntitySerializer(session){
        internal static bool World=>CurrentSerialization?.ShouldSerializeCondition?.Target is WorldSessionComponent;
    }
    static readonly ConditionalWeakTable<Entity,BayState> saved=new();
    static readonly ConditionalWeakTable<string,object> fromWorld=new();
    static readonly HashSet<Guid> compositions=Bays.All.Values.Select(x=>x.Composition).ToHashSet();

    internal static void Define(Feature f){
        f.Postfix(typeof(WorldSessionComponentObjectBuilder),"RunDataMigrations",typeof(BaySave),nameof(Loading));
        f.Postfix(typeof(GameEntitySerializer),"SerializeComponents",typeof(BaySave),nameof(Save));
        f.Postfix(typeof(GameEntitySerializer),"BuildWithEntity",typeof(BaySave),nameof(Load));
    }
    internal static void Publish(Entity entity,BayState? state){
        if(state==null)saved.Remove(entity);
        else if(!saved.TryGetValue(entity,out var prior)||prior!=state)saved.AddOrUpdate(entity,state);
    }
    static void Loading(WorldSessionComponentObjectBuilder __instance){
        try{
            var stack=new Stack<EntityObjectBuilder>();
            var seen=new HashSet<EntityObjectBuilder>(ReferenceEqualityComparer.Instance);
            foreach(var bundle in __instance.EntityBundles)
                foreach(var root in bundle.Builders)if(root!=null)stack.Push(root);
            while(stack.TryPop(out var ob)){
                if(!seen.Add(ob))continue;
                if(compositions.Contains(ob.Definition.Guid)&&BayState.Read(ob.DebugName)!=null){
                    ob.DebugName=new string(ob.DebugName.AsSpan());
                    fromWorld.GetOrCreateValue(ob.DebugName);
                }
                foreach(var part in ob.ObjectBuilders.AsSpan())
                    if(part is HierarchyComponentObjectBuilder tree)
                        foreach(var child in tree.Children.AsSpan())if(child!=null)stack.Push(child);
            }
        }catch(Exception e){Feature.HookFailed(typeof(BaySave),nameof(Loading),e);}
    }
    static void Save(Entity entity,EntityObjectBuilder eob){
        try{
            if(!compositions.Contains(eob.Definition.Guid))return;
            if(eob.DebugName!=null)eob.DebugName=BayState.Strip(eob.DebugName);
            if(!Context.World||!saved.TryGetValue(entity,out var state))return;
            foreach(var part in eob.ObjectBuilders.AsSpan()){
                if(part is not CubeBlockObjectBuilder block||block.BuildProgress<1)continue;
                eob.DebugName+=state.Encode();break;
            }
        }catch(Exception e){Feature.HookFailed(typeof(BaySave),nameof(Save),e);}
    }
    static void Load(EntityObjectBuilder builder,Entity __result){
        try{
            if(!compositions.Contains(builder.Definition.Guid)||builder.DebugName is not {} name||
               !fromWorld.TryGetValue(name,out _)||BayState.Read(name) is not {} state)return;
            saved.AddOrUpdate(__result,state);
        }catch(Exception e){Feature.HookFailed(typeof(BaySave),nameof(Load),e);}
    }
    internal static BayState? Restore(Entity entity)=>saved.TryGetValue(entity,out var state)?state:null;
}

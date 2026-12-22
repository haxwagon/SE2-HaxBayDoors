using Keen.Game2.Client.GameSystems.Interaction;
using Keen.Game2.Client.UI.HUD.Interaction;
using Keen.Game2.Simulation.WorldObjects.CubeBlocks;
using Keen.VRage.Core.Game.Components;
using Keen.VRage.Input;
using SE2Core;

namespace HaxBayDoors.Game;

internal static class BayUse
{
    internal static void Define(Feature f)=>f.Postfix(typeof(InteractorEntityComponent),"TryCreateUseAction",typeof(BayUse),nameof(Button));
    static void Button(ref UseAction? __result){
        try{
            if(__result is UseTerminalAction src && src.Entity.TryGet<CubeBlockComponent>() is {} b &&
               Bays.All.ContainsKey(b.Definition.Guid)&&src.ModelDummy.Name?.StartsWith("Bay")==true)
                __result=new Action(src);
        }catch(Exception ex){Feature.HookFailed(typeof(BayUse),nameof(Button),ex);}
    }
    sealed class Action(UseTerminalAction src):UseTerminalAction(src.ModelDummy,src.Entity,src.Interactor,src.Definition)
    {
        public override InputContext PrepareContext(){
            var c=new InputContext(_definition.InputContextDefinition);
            c.SetHandler<bool>(_definition.InteractPrimary,(pressed,_)=>{if(pressed)InteractPrimaryStart();},ControlActivationFlags.Start);
            c.SetHandler<bool>(_definition.InteractSecondary,(pressed,_)=>{if(pressed)InteractSecondaryStart();},ControlActivationFlags.Start);
            return c;
        }
        public override void InteractPrimaryStart()=>Hooks.Press(Entity);
        public override void InteractSecondaryStart()=>OpenTerminal(Definition.PrimaryScreen);
        protected override void PopulateHint(InteractionHintScreenViewModel hint){
            base.PopulateHint(hint);
            hint.Text="F · Operate bay doors    K · Control Panel";
        }
    }
}

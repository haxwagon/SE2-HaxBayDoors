using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Keen.Game2.Client.UI.TerminalScreen.ControlPanel;
using Keen.Game2.Client.UI.TerminalScreen.ControlPanel.Views;
using Keen.VRage.Multiplayer.SecureIds;
using SE2Core;

namespace HaxBayDoors.Game;

// The stock block inspector creates its property list asynchronously. Wait for
// the model actually being inspected to agree with the resolved selection.
[FeatureDeclarations]
internal sealed partial class BlockSection
{
    static readonly ConditionalWeakTable<BlockControlsScreen,BlockSection> Hosts=new();
    static FieldInfo? inspected,pending;
    static Feature feature=null!;
    internal static bool Available=>feature?.On==true;
    readonly BlockControlsScreen screen;
    readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(100)};
    readonly Border slot=new(){IsVisible=false,Margin=new Thickness(0,0,0,14)};
    ControlPanelEntityViewModel[]? selected;
    static void Guard(Action action)=>feature.Run(action);

    public static void Declare()
    {
        feature=Feature.Define("HaxBayDoors block controls",f=>{
            inspected=f.NeedField(typeof(ControlPanelViewModel),"_inspectedBlocks");
            pending=f.NeedField(typeof(ControlPanelViewModel),"_pendingSelectionChanges");
            f.Postfix(typeof(BlockControlsScreen),"OnDataContextChanged",typeof(BlockSection),nameof(Watch));
        });
    }
    static void Watch(BlockControlsScreen __instance)
    {
        try { WatchCore(__instance); }
        catch (Exception failure) { SE2Core.Feature.HookFailed(typeof(BlockSection), nameof(Watch), failure); }
    }

    static void WatchCore(BlockControlsScreen __instance)
    {
        if(__instance.DataContext is ControlPanelViewModel)
            Hosts.GetValue(__instance,v=>new BlockSection(v));
    }
    BlockSection(BlockControlsScreen view)
    {
        screen=view;
        timer.Tick+=(_,_)=>Guard(Update);
        view.AttachedToVisualTree+=(_,_)=>timer.Start();
        view.Loaded+=(_,_)=>timer.Start();
        // Avalonia walks child lists by index during detachment. Removing a lab
        // workspace or clearing slot.Child in that traversal can crash the terminal.
        view.DetachedFromVisualTree+=(_,_)=>{
            timer.Stop();
            Dispatcher.UIThread.Post(()=>Guard(Clear),DispatcherPriority.Send);
        };
        if(view.IsLoaded)timer.Start();
    }
    List<ControlPanelEntityViewModel>? Read()
    {
        if(!screen.IsEffectivelyVisible || screen.DataContext is not ControlPanelViewModel vm ||
            vm.BlockTerminalSelection.Count==0 || pending!.GetValue(vm) is not 0 ||
            inspected!.GetValue(vm) is not List<ControlPanelEntityViewModel> {Count:>0} shown ||
            shown.Any(b=>b.VisualsDetailModel?.BlockDefinition==null)||
            !shown.Any(b=>Accepts(b.VisualsDetailModel!.BlockDefinition!.Guid)))return null;
        return shown.DistinctBy(b=>b.Model.EntityId).ToList();
    }
    bool Matches()=>selected!=null && Read() is {} shown && selected.SequenceEqual(shown);
    void Clear()
    {
        slot.Resources.Remove(Contract);sharedState=null;sendShared=null;refreshShared=null;own=[];
        Disconnect();
        selected=null;
        slot.Child=null;
        slot.IsVisible=false;
    }
    void Update()
    {
        var item=Read();
        if(item==null ? selected!=null : selected==null || !selected.SequenceEqual(item))
        {
            Clear();
            if(item==null || screen.Content is not Grid grid)return;
            var scroll=grid.Children.OfType<ScrollViewer>().FirstOrDefault(s=>Grid.GetRow(s)==4);
            if(scroll==null)return;
            if(scroll.Content is ItemsControl stock){
                var wrapper=new StackPanel{Tag="Hax.BlockControls"};
                scroll.Content=null;
                wrapper.Children.Add(stock);
                scroll.Content=wrapper;
            }
            if(scroll.Content is not StackPanel {Tag:"Hax.BlockControls"} host)return;
            if(!host.Children.Contains(slot))host.Children.Insert(0,slot);
            selected=item.ToArray();
            slot.Child=BuildSection(host);
            slot.IsVisible=true;
            scroll.Offset=default;
            Log.Write($"Control Panel opened for {selected.Length} blocks");
        }
        if(selected!=null){Refresh();refreshShared?.Invoke();}
    }
    static bool Accepts(Guid id)=>Bays.All.ContainsKey(id);
    bool CanReverse()=>false;
    bool ReadyForGroup()=>group==Active&&group!=null;
    Control BuildOwn()=>Create(own[0].Model.EntityId,own[0].VisualsDetailModel!.BlockDefinition!.Guid);
    internal sealed class Ticket(EntityId id){
        public EntityId Id=id;
        public int Order;
        public volatile int Motion=-1; public volatile int Tools=-1;
        public volatile string State="Reading bay…";
    }
    internal static volatile Ticket[]? Active;
    Ticket[]? group;
    TextBlock? status;
    Action? refreshModes;
    void Disconnect(){if(Active==group)Active=null;group=null;status=null;refreshModes=null;}
    void Refresh(){
        if(status==null||group==null)return;
        refreshModes?.Invoke();
        if(group.Length==1){status.Text=group[0].State;return;}
        var states=group.GroupBy(t=>t.State).OrderByDescending(g=>g.Count()).ToArray();
        status.Text=$"{group.Length} selected"+(states.Length>1?" · Mixed":"")+"\n"+
            string.Join("\n",states.Take(3).Select(g=>$"{g.Count()} × {g.Key}"))+
            (states.Length>3?$"\n+{states.Length-3} more states":"");
    }
    Control Create(EntityId id,Guid definition){
        var specs=own.Select(b=>Bays.All[b.VisualsDetailModel!.BlockDefinition!.Guid]).ToArray();
        var spec=specs[0];
        var tickets=group=Active=own.Select(b=>new Ticket(b.Model.EntityId)).ToArray();
        var t=tickets[0];
        void Send(int order){
            if(Active!=tickets||!Matches())return;
            foreach(var target in tickets)Interlocked.Exchange(ref target.Order,order);
        }
        sendShared=Send;
        var buttons=new StackPanel{Spacing=5};
        var motion=new Choice(buttons,"Doors",["Open","Hold","Close"],i=>Send(i+1));
        refreshModes=()=>motion.Show(Common(tickets,t=>t.Motion));
        sharedState=()=>Common(tickets,t=>t.Motion);
        if(specs.All(d=>d.Tools)){
            var tools=new Choice(buttons,"Tools",["Weld","Grind","Off"],i=>Send(i+4));
            refreshModes+=()=>tools.Show(Common(tickets,t=>t.Tools));
        }
        status=Label(t.State);
        if(tickets.Length>1)return new StackPanel{Spacing=6,Children={Label("Bay doors",19),status,buttons}};
        return new StackPanel{Spacing=6,Children={Label(spec.Tools?$"Fabrication bay · {2*spec.Edge:0.###} × {spec.Depth} × {spec.Span} m":$"Bay doors · {2*spec.Edge:0.###} × {spec.Span} m",19),status,buttons,
            Label(spec.Tools?"Load components through the conveyor ports. Keep crew clear. Fully open the doors to grind a longer grid.":"Clear the outward swing. Press F on a yellow jamb switch to operate.",15)}};
    }
    static TextBlock Label(string text,int size=16)=>new(){
        Text=text,FontSize=size,Foreground=Brush.Parse("#DDECF6"),TextWrapping=TextWrapping.Wrap
    };
    internal static Button Command(string text,Action run)=>TerminalRow.ActionButton(text,run);
}

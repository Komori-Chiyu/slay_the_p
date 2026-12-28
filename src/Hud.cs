using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Context;

namespace Tea;

// Keep controls tied to the current combat. No scene edits or persistent overlays.
internal static class Hud
{
    static Kit? owner;
    static CanvasLayer? layer;
    static readonly TeaCounterBar counters = new();
    static void RefreshGold()
    {
        if (owner is OtoKit oto && Valid(layer)) counters.Refresh(oto);
    }
    static bool Valid(Node? n)=>n!=null && GodotObject.IsInstanceValid(n) && n.IsInsideTree() && !n.IsQueuedForDeletion();
    internal static bool Owns(Kit k)=>k==owner && Valid(layer);
    static void Paint(Control c,string bg,string border)
    {
        var box=new StyleBoxFlat{BgColor=new(bg),BorderColor=new(border)};
        box.SetCornerRadiusAll(9); box.SetBorderWidthAll(2);
        box.ContentMarginLeft=14; box.ContentMarginRight=14; box.ContentMarginTop=7; box.ContentMarginBottom=7;
        c.AddThemeStyleboxOverride("panel",box);
    }
    static Label Text(string s,Color color,int font=21)
    {
        var label=new Label { Text=s,VerticalAlignment=VerticalAlignment.Center };
        label.AddThemeColorOverride("font_color",color);
        label.AddThemeFontSizeOverride("font_size",font);return label;
    }
    static Button Chip(string text,Action callback)
    {
        var b=new Button { Text=text, FocusMode=Control.FocusModeEnum.None, CustomMinimumSize=new Vector2(104,40) };
        b.AddThemeFontSizeOverride("font_size",21);
        b.Pressed+=callback;
        return b;
    }
    internal static void Show(Kit k)
    {
        if(!LocalContext.IsMe(k.P) || NCombatRoom.Instance is not {} room) return;
        Close(owner);
        var canvas=new CanvasLayer{Name="TeaCombat",Layer=2};
        room.AddChild(canvas);
        layer=canvas; owner=k;
        if (k is OtoKit) k.P.GoldChanged += RefreshGold;
        Refresh(k);
    }
    internal static void Close(Kit? k)
    {
        if(owner!=k) return;
        if (k is OtoKit) k.P.GoldChanged -= RefreshGold;
        counters.Clear();
        SupportArt.Clear();
        if(Valid(layer)) layer!.QueueFree();
        layer=null;owner=null;
    }
    internal static void RefreshEdges()
    {
        if(owner is AineKit a && Valid(layer))SupportArt.Edges(a);
    }
    internal static void Refresh(Kit k)
    {
        if(!Owns(k)) return;
        BattleArt.Refresh(k);
        SupportArt.Update(k);
        counters.Refresh(k);
    }
    internal static async Task<int> Choose(Kit k,string title,string[] options)
    {
        if(options.Length<=1) return 0;
        var player=k.P;
        bool local=LocalContext.IsMe(player);
        var run=MegaCrit.Sts2.Core.Runs.RunManager.Instance;
        if(!run.IsInProgress) return local ? await ChooseLocal(k,title,options) : 0;
        // A simulated teammate has no peer to send a choice or resume an action.
        if(!local && run.IsSingleplayerOrFakeMultiplayer) return 0;

        // Reserve before pausing the action, just like CardSelectCmd. Keep solo
        // choices blocking as before, but record their index for replay too.
        var sync=run.PlayerChoiceSynchronizer;
        var id=sync.ReserveChoiceId(player);
        var context=player.RunState.Players.Count>1 ? k.Ctx : new BlockingPlayerChoiceContext();
        await context.SignalPlayerChoiceBegun(player,MegaCrit.Sts2.Core.Entities.Multiplayer.PlayerChoiceOptions.None);
        try
        {
            if(local && run.NetService.Type!=MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType.Replay)
            {
                int choice=await ChooseLocal(k,title,options);
                sync.SyncLocalChoice(player,id,MegaCrit.Sts2.Core.GameActions.PlayerChoiceResult.FromIndex(choice));
                return choice;
            }
            int index=(await sync.WaitForRemoteChoice(player,id)).AsIndex();
            if((uint)index>=(uint)options.Length)
                throw new InvalidOperationException($"Tea choice {id} from {player.NetId}: invalid index {index} for {options.Length} options.");
            return index;
        }
        finally { await context.SignalPlayerChoiceEnded(); }
    }
    static async Task<int> ChooseLocal(Kit k,string title,string[] options)
    {
        var parent=layer;
        CanvasLayer? popup=null;
        if(!Valid(parent))
        {
            // A foreign card can present a one-off purchase or selection even
            // if the player does not have a permanent Tea status panel.
            if(NCombatRoom.Instance is not {} room)return 0;
            parent=popup=new CanvasLayer{Name="TeaCardChoice",Layer=2};
            room.AddChild(popup);
        }
        if(owner!=null)Refresh(owner);
        var completion=new TaskCompletionSource<int>();
        var overlay=new ColorRect{Color=new Color(0.03f,0.05f,0.1f,0.58f), MouseFilter=Control.MouseFilterEnum.Stop};
        var center=new CenterContainer();
        parent!.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        overlay.AddChild(center); center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var panel=new PanelContainer(); Paint(panel,"15202bfa",k.Info.Color);
        center.AddChild(panel);
        var content=new VBoxContainer();
        content.AddThemeConstantOverride("separation",14);panel.AddChild(content);
        var header=Text(title,new(k.Info.Color),26);
        header.HorizontalAlignment=HorizontalAlignment.Center;
        content.AddChild(header);
        var grid=new GridContainer{Columns=options.Length>16?4:options.Length>6?3:options.Length>2?2:1};
        if(options.Length>24)
        {
            var scroll=new ScrollContainer{CustomMinimumSize=new Vector2(1110,550)};
            content.AddChild(scroll);scroll.AddChild(grid);
        }
        else content.AddChild(grid);
        grid.AddThemeConstantOverride("v_separation",8);
        grid.AddThemeConstantOverride("h_separation",8);
        for(int i=0;i<options.Length;i++)
        {
            int slot=i;
            var b=Chip(options[i],()=>completion.TrySetResult(slot)); b.CustomMinimumSize=new Vector2(220,56);
            b.SizeFlagsHorizontal=Control.SizeFlags.ExpandFill;
            grid.AddChild(b);
        }
        overlay.TreeExiting+=()=>completion.TrySetResult(0);
        try { return await completion.Task; }
        finally
        {
            if(Valid(overlay)) overlay.QueueFree();
            if(Valid(popup)) popup!.QueueFree();
            if(owner!=null)Refresh(owner);
        }
    }
}

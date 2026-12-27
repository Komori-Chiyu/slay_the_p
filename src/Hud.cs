using Godot;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Combat;

namespace Tea;

// Keep controls tied to the current combat. No scene edits or persistent overlays.
internal static class Hud
{
    static Kit? owner;
    static CanvasLayer? layer;
    static Label? line;
    static HBoxContainer? bar;
    static string[] labels=[];
    static bool lockInput;
    static Button? route;
    static Label? boss;
    static Paryi? Opponent(Kit k)=>k.Me.CombatState?.Enemies.Select(e=>e.Monster).OfType<Paryi>().FirstOrDefault();
    static bool Valid(Node? n)=>n!=null && GodotObject.IsInstanceValid(n) && n.IsInsideTree() && !n.IsQueuedForDeletion();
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
        layer=canvas; owner=k; labels=[];
        var panel=new PanelContainer{Position=new Vector2(24,170),MouseFilter=Control.MouseFilterEnum.Ignore};
        Paint(panel,"16202de8",k.Info.Color);
        canvas.AddChild(panel);
        bar=new HBoxContainer();bar.AddThemeConstantOverride("separation",12);panel.AddChild(bar);
        bar.AddChild(Text(k.Info.Name,new Color(k.Info.Color).Lightened(.32f)));
        line=Text("",new("fff8e3"));bar.AddChild(line);
        if(TeaRoute.Available(k.P))
        {
            route=Chip("参加茶会",()=>_=Join(k));
            route.TooltipText="通关第三幕后，前往休息处、商店、裁纸刀与调色盘，最后挑战帕里。";
            bar.AddChild(route);
        }
        if(Opponent(k)!=null)
        {
            boss=Text("",new Color("ffe2be"));
            var hint=new PanelContainer {Position=new Vector2(24,232)};
            Paint(hint,"2c1837df","deaf68");hint.AddChild(boss);canvas.AddChild(hint);
        }
        Refresh(k);
    }
    internal static async Task Join(Kit k)
    {
        var cm=CombatManager.Instance;
        if(k!=owner || !k.IsInputTurn || k.Busy || lockInput || cm.PlayerActionsDisabled ||
            cm.IsOverOrEnding || cm.IsPaused || cm.IsExecutingCardOrPotionEffect(k.P) || cm.IsPlayerReadyToEndTurn(k.P)) return;
        if(await Choose(k,"保留前三幕，追加第四幕「云上茶会」挑战帕里？",["暂不决定","参加茶会"])==1)
        {
            TeaRoute.Join(k.P);
            Refresh(k);
        }
    }
    internal static void Close(Kit? k)
    {
        if(owner!=k) return;
        SupportArt.Clear();
        if(Valid(layer)) layer!.QueueFree();
        layer=null;owner=null;bar=null;line=null;route=null;boss=null;lockInput=false;
    }
    internal static void RefreshEdges()
    {
        if(owner is AineKit a && Valid(bar))SupportArt.Edges(a);
    }
    internal static void Refresh(Kit k)
    {
        if(k!=owner || !Valid(bar)) return;
        BattleArt.Refresh(k);
        SupportArt.Update(k);
        line!.Text=k.Status;
        var commands=k.Buttons;
        if(!commands.SequenceEqual(labels))
        {
            foreach(var b in bar!.GetChildren().OfType<Button>().Where(b=>b!=route)) { bar.RemoveChild(b);b.QueueFree(); }
            labels=commands;
            for(int i=0;i<commands.Length;i++)
            {
                int n=i;
                bar.AddChild(Chip(commands[i],()=> _=Press(k,n)));
            }
        }
        foreach(var b in bar!.GetChildren().OfType<Button>()) b.Disabled=!k.IsInputTurn||k.Busy||lockInput;
        if(Valid(route) && TeaRoute.Joined(k.P)) {route!.Text="已约帕里";route.Disabled=true;}
        if(Valid(boss)) boss!.Text=Opponent(k) is { } foe ? foe.Heading+" · "+foe.Hint : "茶会散场";
    }
    static async Task Press(Kit k,int n)
    {
        var cm=CombatManager.Instance;
        if(k!=owner || !k.IsInputTurn || k.Busy || lockInput || cm.PlayerActionsDisabled ||
           cm.IsOverOrEnding || cm.IsPaused || cm.IsExecutingCardOrPotionEffect(k.P) || cm.IsPlayerReadyToEndTurn(k.P)) return;
        k.Busy=true;
        try { k.Ctx=new BlockingPlayerChoiceContext(); await k.Action(n); await cm.CheckWinCondition(); }
        catch(Exception e) { GD.PushError("[TeaParty] "+e); }
        finally { k.Busy=false; Refresh(k); }
    }
    internal static async Task<int> Choose(Kit k,string title,string[] options)
    {
        if(options.Length<=1 || !LocalContext.IsMe(k.P)) return 0;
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
        lockInput=true;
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
            lockInput=false;
            if(owner!=null)Refresh(owner);
        }
    }
}

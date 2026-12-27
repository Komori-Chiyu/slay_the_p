using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace Tea;

// The illustrations follow the same combat-local counters used for resolution.
// Attach to visuals and hand holders, never to reusable card or character models.
internal static class SupportArt
{
    static readonly AtlasTexture?[] frames=new AtlasTexture?[9];
    static readonly Dictionary<int,Node2D> nodes=[];
    static Texture2D? Frame(int i)
    {
        if(frames[i] is {} f && GodotObject.IsInstanceValid(f))return f;
        if(CardArt.Load("tea-supports") is not {} t || t.GetSize()!=new Vector2(1254,1254))return null;
        ReadOnlySpan<int> cols=[10,426,826,1235],rows=[12,418,815,1229];
        int col=i%3,row=i/3;
        return frames[i]=new AtlasTexture {
            Atlas=t, FilterClip=true, Region=new Rect2(cols[col],rows[row],
                cols[col+1]-cols[col],rows[row+1]-rows[row])
        };
    }
    static bool Valid(Node? n)=>n!=null && GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion();
    static void Hide(int slot)
    {
        if(!nodes.Remove(slot,out var old) || !Valid(old))return;
        old.Visible=false;
        old.QueueFree();
    }
    internal static void Clear()
    {
        foreach(int slot in nodes.Keys.ToArray())Hide(slot);
    }
    static void Display(int slot,Node? parent,int icon,Vector2 at,int size,string caption="",bool dim=false)
    {
        if(!Valid(parent) || !parent!.IsInsideTree() || Frame(icon) is not {} texture)
        {
            Hide(slot);
            return;
        }
        if(!nodes.TryGetValue(slot,out var unit) || !Valid(unit) || unit.GetParent()!=parent)
        {
            Hide(slot);
            unit=nodes[slot]=new Node2D { Name="TeaCompanion"+slot, ZIndex=2 };
            unit.AddChild(new Sprite2D { Name="Art" });
            var label=new Label {
                Name="Caption", HorizontalAlignment=HorizontalAlignment.Center,
                MouseFilter=Control.MouseFilterEnum.Ignore, Size=new Vector2(140,32)
            };
            label.AddThemeColorOverride("font_color",new Color("fff5dc"));
            label.AddThemeColorOverride("font_outline_color",new Color("1a1228"));
            label.AddThemeConstantOverride("outline_size",7);
            label.AddThemeFontSizeOverride("font_size",23);
            unit.AddChild(label);
            parent.AddChild(unit);
        }
        unit.Position=at;
        var art=unit.GetChild<Sprite2D>(0);
        art.Texture=texture;
        art.Scale=Vector2.One*(float)size/texture.GetWidth();
        art.Modulate=dim ? new Color(.8f,.8f,.8f,.55f) : Colors.White;
        var text=unit.GetChild<Label>(1);
        text.Text=caption;
        text.Visible=caption.Length>0;
        text.Position=new Vector2(-70,size*.33f);
    }

    internal static void Update(Kit k)
    {
        if(NCombatRoom.Instance is not {} room)return;
        var player=room.GetCreatureNode(k.Me)?.Visuals;
        switch(k)
        {
            case NanoKit n:
                var (front,rear)=n.Bats;
                if(front>0) Display(0,player,0,new(175,-112),110,$"前 {front}"); else Hide(0);
                if(rear>0) Display(1,player,1,new(-170,-151),110,$"后 {rear}"); else Hide(1);
                break;
            case UruKit u:
                var pets=u.Pets;
                for(int i=0;i<6;i++)
                    if(i<pets.Length) Display(i,player,pets[i].Icon,new((i-(pets.Length-1)*.5f)*111,BattleArt.PetRow(k.Info)),87,pets[i].Text);
                    else Hide(i);
                break;
            case OtoKit o:
                if(o.Scales>0)Display(0,player,8,new(155,-105),100,$"×{o.Scales}"); else Hide(0);
                break;
            case ShioriKit s:
                int seen=0;
                foreach(var e in s.SleepingEnemies)
                    Display(seen++,room.GetCreatureNode(e)?.Visuals,2,new(-104,-88),108,"入眠");
                foreach(int slot in nodes.Keys.Where(i=>i>=seen).ToArray())Hide(slot);
                break;
            case AineKit a:
                Edges(a);
                break;
        }
    }

    internal static void Edges(AineKit a)
    {
        var cards=a.P.PlayerCombatState?.Hand.Cards;
        if(!a.IsInputTurn || cards==null || cards.Count==0 || NPlayerHand.Instance is not {} hand)
        {
            Hide(0);Hide(1);
            return;
        }
        var remaining=a.Remaining;
        Display(0,hand.GetCardHolder(cards[0]),6,new(-70,-270),82,dim:remaining.Cold==0);
        Display(1,hand.GetCardHolder(cards[^1]),7,new(70,-270),82,dim:remaining.Hot==0);
    }
}

// Holder layout may change *after* card resolution, e.g. from a potion or a
// delayed draw. Re-evaluate against hand order even if the card is highlighted.
[HarmonyPatch(typeof(NPlayerHand),"RefreshLayout")]
internal static class TeaHandEdges
{
    static void Postfix() => Hud.RefreshEdges();
}

internal sealed partial class NanoKit
{
    internal (int Front,int Rear) Bats=>(front,rear);
}

internal sealed partial class UruKit
{
    // Show the next automatic hit for each MKK, including rally and growth.
    internal (int Icon,string Text)[] Pets=>line.Select(p=>(
        3+(int)p.Kind,
        ((p.Kind switch { Red=>3, Blue=>1+blueBonus,_=>p.Strength })+rally+autoBonus)+"伤"+
        (p.Kind==Blue ? $" {3+shield}挡" : p.Kind==Green && Late ? " 1挡" : "")
    )).ToArray();
}

internal sealed partial class OtoKit
{
    internal int Scales=>scales;
}

internal sealed partial class ShioriKit
{
    internal IEnumerable<Creature> SleepingEnemies=>Enemies.Where(Asleep);
}

internal sealed partial class AineKit
{
    internal (int Cold,int Hot) Remaining=>(2-coldRewards,2-hotRewards);
}

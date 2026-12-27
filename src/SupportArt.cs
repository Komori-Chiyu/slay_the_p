using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace Tea;

// Combat-local companion sprites and their attached UI.
internal static class SupportArt
{
    static readonly AtlasTexture?[] frames=new AtlasTexture?[9];
    static readonly AtlasTexture?[] companions=new AtlasTexture?[9];
    // Bat slots and the actual Pet references stay distinct even if their art
    // and stats match. Reordering a queue moves the existing sprites.
    static readonly Dictionary<object,Unit> nodes=[];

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

    // Rows: guarding, attacking and hurt bats / idle, attack and cover
    // Rourou / attack, guard and charge MKK.
    static Texture2D? Companion(int i)
    {
        if(companions[i] is {} f && GodotObject.IsInstanceValid(f))return f;
        if(CardArt.Load("companions") is not {} sheet || sheet.GetSize()!=new Vector2(1254,1254))return null;
        // The painted rows have different heights. Cut through the gutters.
        ReadOnlySpan<int> cols=[0,416,827,1254],rows=[0,421,790,1210];
        int col=i%3,row=i/3;
        return companions[i]=new AtlasTexture {
            Atlas=sheet, FilterClip=true, Region=new Rect2(cols[col],rows[row],
                cols[col+1]-cols[col],rows[row+1]-rows[row]),
            ResourceName="TeaCompanion/"+i
        };
    }

    static bool Valid(Node? n)=>n!=null && GodotObject.IsInstanceValid(n) && !n.IsQueuedForDeletion();

    // Each tween is bound to its scene node. The root slides between slots,
    // and the child can bob and act independently without changing hitboxes.
    sealed class Unit
    {
        internal readonly Node2D Root;
        readonly Sprite2D art=new() { Name="Art",TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps };
        Vector2 anchor;
        Tween? movement,action;
        Texture2D? resting;
        BatHealthBar? health;
        int size;
        public Unit(Node parent,Vector2 at,float amplitude)
        {
            Root=new Node2D { Name="TeaCompanion"+art.GetInstanceId(), ZIndex=2, Position=anchor=at };
            Root.AddChild(art);
            parent.AddChild(Root);
            if(amplitude<=0)return;
            Root.Scale=Vector2.One*.65f;
            Root.CreateTween().SetEase(Tween.EaseType.Out).SetTrans(Tween.TransitionType.Back)
                .TweenProperty(Root,"scale",Vector2.One,.23);
            var bob=art.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            var half=.75+Math.Abs(at.X%85)*.003;
            art.Position=new(0,amplitude);
            bob.TweenProperty(art,"position:y",-amplitude,half);
            bob.TweenProperty(art,"position:y",amplitude,half);
        }
        void Paint(Texture2D texture)
        {
            art.Texture=texture;
            art.Scale=Vector2.One*size/Math.Max(texture.GetWidth(),texture.GetHeight());
        }
        public void Set(Texture2D texture,int width,Vector2 at,bool dim,bool swoop)
        {
            resting=texture;
            size=width;
            if(action==null)Paint(texture);
            art.Modulate=dim ? new Color(.72f,.72f,.78f,.38f) : Colors.White;
            if(at==anchor)return;
            movement?.Kill();
            anchor=at;
            movement=Root.CreateTween().SetTrans(Tween.TransitionType.Sine);
            if(swoop)
            {
                // One flies low and one high when crossing the character.
                float arc=at.Y < -220 ? (at.X>0?-348:-191) : (at.X>0?-188:-55);
                movement.TweenProperty(Root,"position",new Vector2(0,arc),.14)
                    .SetEase(Tween.EaseType.In);
            }
            movement.TweenProperty(Root,"position",at,swoop ? .14 : .18).SetEase(Tween.EaseType.Out);
        }
        public void Act(float dash,Texture2D? pose=null)
        {
            action?.Kill();
            if(pose!=null)Paint(pose);
            action=art.CreateTween().SetTrans(Tween.TransitionType.Sine);
            action.TweenProperty(art,"position:x",dash,.12).SetEase(Tween.EaseType.Out);
            if(pose!=null)action.TweenInterval(.34);
            action.TweenProperty(art,"position:x",0f,.19);
            action.TweenCallback(Callable.From(() => { action=null; Paint(resting!); }));
        }
        public void ShowBatHealth(Player owner,bool attached,bool front,int hp,int limit,int protection=0)
        {
            var offset=attached?HairArt.BarOffset:new Vector2(0,size*.5f+2);
            health??=new BatHealthBar(Root,offset,owner,hp,limit);
            health.Update(front,hp,limit,protection);
        }
        public void Depart()
        {
            movement?.Kill();
            health?.Depart();
            Root.Name="TeaDeparture"+Root.GetInstanceId();
            var fade=Root.CreateTween();
            fade.TweenProperty(Root,"modulate:a",0f,.2);
            fade.Parallel().TweenProperty(Root,"position",Root.Position+new Vector2(22,-36),.2);
            fade.TweenCallback(Callable.From(Root.QueueFree));
        }
    }

    static void Hide(object slot,bool animate=false)
    {
        if(!nodes.Remove(slot,out var old) || !Valid(old.Root))return;
        if(animate && old.Root.IsInsideTree()) { old.Depart(); return; }
        old.Root.Visible=false;
        old.Root.QueueFree();
    }
    internal static void Clear()
    {
        HairArt.Clear();
        MkkSlots.Clear();
        foreach(var slot in nodes.Keys.ToArray())Hide(slot);
    }
    static Unit? Display(object slot,Node? parent,Texture2D? texture,Vector2 at,int size,
        float bob=0,bool dim=false,bool swoop=false)
    {
        if(!Valid(parent) || !parent!.IsInsideTree() || texture==null)
        {
            Hide(slot);
            return null;
        }
        if(!nodes.TryGetValue(slot,out var unit) || !Valid(unit.Root) || unit.Root.GetParent()!=parent)
        {
            Hide(slot);
            unit=nodes[slot]=new Unit(parent,at,bob);
        }
        unit.Set(texture,size,at,dim,swoop);
        return unit;
    }

    internal static void Update(Kit k,object? acting=null)
    {
        if(NCombatRoom.Instance is not {} room)return;
        var player=room.GetCreatureNode(k.Me)?.Visuals;
        switch(k)
        {
            case NanoKit n:
                var (front,rear)=n.Bats;
                int lead=n.FrontSprite;
                bool attached=Valid(player) && player!.IsInsideTree() &&
                    PortraitArt.UsesBuiltInNano(k.Info) && Companion(0)!=null;
                if(attached)HairArt.Update(player!,n);
                else HairArt.Clear();
                var right=attached?HairArt.Right:new Vector2(175,-112);
                var left=attached?HairArt.Left:new Vector2(-170,-151);
                int width=attached?80:110;
                float bob=attached?2f:4f;
                bool promoted=attached && n.FrontOnLeft;
                if(front>0)Display(lead,player,Companion(front<=2 && !promoted?2:0)??Frame(0),
                    promoted?left:right,width,bob,swoop:true)?.ShowBatHealth(k.P,attached,true,front,n.BatLimit,n.BatProtection);
                else Hide(lead,true);
                if(rear>0)Display(1-lead,player,Companion(rear<=2?2:1)??Frame(1),left,width,bob,swoop:true)
                    ?.ShowBatHealth(k.P,attached,false,rear,n.BatLimit);
                else Hide(1-lead,true);
                break;
            case KomoriKit c:
                if(c.RourouReady || acting is bool)
                {
                    var helper=Display(0,player,Companion(3),new(147,-79),116,bob:5);
                    if(acting is bool attack)helper?.Act(attack?60:19,Companion(attack?4:5));
                }
                else Hide(0,true);
                break;
            case UruKit u:
                var pets=u.Pets;
                MkkSlots.Update(player,u);
                foreach(var old in nodes.Keys.Where(id=>!pets.Any(p=>ReferenceEquals(p.Id,id))).ToArray())
                    Hide(old,true);
                for(int i=0;i<pets.Length;i++)
                {
                    var (id,breed)=pets[i];
                    var texture=breed<3 ? Companion(6+breed)??Frame(3+breed) : MkkArt.Get(breed);
                    var pet=Display(id,player,texture,MkkSlots.Position(u,i),92,bob:5);
                    if(ReferenceEquals(id,acting))pet?.Act(24);
                }
                break;
            case OtoKit o:
                if(o.Scales>0)Display(0,player,Frame(8),new(155,-105),100); else Hide(0);
                break;
            case ShioriKit s:
                int seen=0;
                foreach(var e in s.SleepingEnemies)
                    Display(seen++,room.GetCreatureNode(e)?.Visuals,Frame(2),new(-104,-88),108);
                foreach(int slot in nodes.Keys.OfType<int>().Where(i=>i>=seen).ToArray())Hide(slot);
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
        // Keep the two indicators on the actual end holders, even when the
        // card is untagged or both ends belong to the same card.
        bool cold=cards[0] is TeaCard left && left.D.Hero==a.Info && AineKit.Keywords(left.D.Id).cold;
        bool hot=cards[^1] is TeaCard right && right.D.Hero==a.Info && AineKit.Keywords(right.D.Id).hot;
        Display(0,hand.GetCardHolder(cards[0]),Frame(6),new(-70,-270),82,dim:!cold);
        Display(1,hand.GetCardHolder(cards[^1]),Frame(7),new(70,-270),82,dim:!hot);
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
    internal int BatLimit=>limit;
    internal int BatProtection=>guardOnce;
    partial void BatsChanged()
    {
        if(!Hud.Owns(this))return;
        SupportArt.Update(this);
    }
}

internal sealed partial class KomoriKit
{
    partial void RourouActs(bool attack)
    {
        if(Hud.Owns(this))SupportArt.Update(this,attack);
    }
}

internal sealed partial class UruKit
{
    internal (object Id,int Breed)[] Pets=>line.Select(p=>((object)p,(int)p.Kind)).ToArray();
    partial void ShowPets(Pet? acting)
    {
        if(Hud.Owns(this))SupportArt.Update(this,acting);
    }
}

internal sealed partial class OtoKit
{
    internal int Scales=>scales;
}

internal sealed partial class ShioriKit
{
    internal IEnumerable<Creature> SleepingEnemies=>Enemies.Where(Asleep);
}

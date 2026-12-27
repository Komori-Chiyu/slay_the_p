using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Orbs;

namespace Tea;

// The rack follows the player. Only the pets move when the queue rotates.
// Native orbs supply empty rings, without registering any OrbModel in combat.
internal static class MkkSlots
{
    static Node2D? rack;
    static readonly List<Slot> slots=[];

    internal static Vector2 Position(UruKit uru,int index)
    {
        // Use the game's 125-degree arc, with our queue's first slot on the left.
        float radius=Mathf.Lerp(225f,300f,(uru.PetSlots-3)/7f);
        float angle=Mathf.DegToRad(-150f+125f*index/(uru.PetSlots-1));
        return new Vector2(0,BattleArt.PetRow(uru.Info)+225f)+Vector2.FromAngle(angle)*radius;
    }

    internal static void Update(Node2D? player,UruKit uru)
    {
        if(player==null || !GodotObject.IsInstanceValid(player) || !player.IsInsideTree())
        {
            Clear();
            return;
        }
        if(rack==null || !GodotObject.IsInstanceValid(rack) || rack.GetParent()!=player)
        {
            Clear();
            rack=new Node2D { Name="TeaMkkRack",ZIndex=1 };
            player.AddChild(rack);
        }
        while(slots.Count<uru.PetSlots)slots.Add(new Slot(rack,uru,slots.Count));
        for(int i=0;i<slots.Count;i++)slots[i].Update(Position(uru,i));
    }

    internal static void Clear()
    {
        if(rack!=null && GodotObject.IsInstanceValid(rack))
        {
            foreach(var slot in slots)slot.Leave();
            rack.Hide();
            rack.QueueFree();
        }
        slots.Clear();
        rack=null;
    }

    sealed class Slot
    {
        readonly Control hit;
        readonly UruKit kit;
        readonly int index;
        (string title,string body)? shown;

        internal Slot(Node2D parent,UruKit uru,int number)
        {
            kit=uru;
            index=number;
            hit=new Control {
                Name="TeaMkkSlot"+index, Size=new Vector2(90,90),
                MouseFilter=Control.MouseFilterEnum.Pass, FocusMode=Control.FocusModeEnum.None
            };
            parent.AddChild(hit);
            var ring=NOrb.Create(true);
            ring.Name="Ring";
            hit.AddChild(ring);
            ring.Position=hit.Size*.5f;
            // Ignore the stock empty-orb tooltip and leave hand/target input alone.
            foreach(var node in ring.FindChildren("*","Control",true,false).OfType<Control>().Prepend(ring))
            {
                node.MouseFilter=Control.MouseFilterEnum.Ignore;
                node.FocusMode=Control.FocusModeEnum.None;
            }
            hit.MouseEntered+=Enter;
            hit.MouseExited+=Leave;
        }

        internal void Update(Vector2 at)
        {
            hit.Position=at-hit.Size*.5f;
            if(shown!=null)Enter();
        }

        void Enter()
        {
            var title=kit.SlotTitle(index);
            var body=kit.SlotTip(index);
            if(shown==(title,body))return;
            const string key="TEA_PARTY.MKK_SLOT";
            var table=LocManager.Instance.GetTable("cards");
            if(!table.HasEntry(key))table.MergeWith(new() {[key]="{TeaSlot}"});
            var heading=table.GetLocString(key);
            heading.Add("TeaSlot",title);
            var set=NHoverTipSet.CreateAndShow(hit,new HoverTip(heading,body),HoverTip.GetHoverTipAlignment(hit,.75f));
            if(set==null)return;
            set.SetFollowOwner();
            shown=(title,body);
        }

        internal void Leave()
        {
            if(shown==null)return;
            shown=null;
            NHoverTipSet.Remove(hit);
        }
    }
}

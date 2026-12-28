using System.Runtime.CompilerServices;
using Godot;
using MegaCrit.Sts2.Core.Entities.Powers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;

namespace Tea;

// These powers are projections of Kit state. Give their icons a real NPower
// slot, tooltip and amount animation, but never insert them into Creature.Powers.
// A display update must not trigger Artifact, a cleanse, or a power-play hook.
public abstract class TeaCounter(string title, string rule, bool counted = true) : CustomPowerModel
{
    int value;
    string details = "";

    public override PowerType Type => this is TeaAsleep or TeaFocus ? PowerType.Debuff : PowerType.Buff;
    public override PowerStackType StackType => counted ? PowerStackType.Counter : PowerStackType.Single;
    public override bool ShouldPlayVfx => false;
    public override bool ShouldReceiveCombatHooks => false;
    public override int DisplayAmount => value;
    public override List<(string,string)> Localization =>
        [("title", title), ("description", rule + "{TeaDetails}")];

    // Instance-specific details must not leak into the shared localization table.
    public override LocString Description
    {
        get
        {
            var text = base.Description;
            text.Add("TeaValue", value);
            text.Add("TeaDetails", details);
            return text;
        }
    }

    public override string CustomPackedIconPath => TeaIcons.Power(this);
    public override string CustomBigIconPath => CustomPackedIconPath;

    internal void Update(int amount, string note)
    {
        details = note.Length == 0 ? "" : "\n" + note;
        if (value == amount) return;
        value = amount;
        InvokeDisplayAmountChanged();
    }
}

internal sealed class TeaCounterBar
{
    // The game's public PowerCmd API also applies gameplay effects. Keep the
    // three UI bindings together and use the same layout as ordinary powers.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_Owner")]
    static extern void SetOwner(PowerModel model, Creature owner);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Add")]
    static extern void Add(NPowerContainer bar, PowerModel model);
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Remove")]
    static extern void Remove(NPowerContainer bar, PowerModel model);

    readonly Dictionary<(Creature,Type), (NPowerContainer Bar, TeaCounter Model)> active = [];
    readonly HashSet<(Creature,Type)> visible = [];

    static bool Valid(NPowerContainer bar) =>
        GodotObject.IsInstanceValid(bar) && !bar.IsQueuedForDeletion() && bar.IsInsideTree();

    internal void Show<T>(Creature owner, int amount = 1, string note = "") where T : TeaCounter
    {
        if (!owner.IsAlive) return;
        var key = (owner, typeof(T));
        if (active.TryGetValue(key, out var slot) && Valid(slot.Bar))
        {
            visible.Add(key);
            slot.Model.Update(amount, note);
            return;
        }

        if (NCombatRoom.Instance?.GetCreatureNode(owner)?.FindChild("PowerContainer", true, false)
            is not NPowerContainer bar || !Valid(bar)) return;
        var model = (T)ModelDb.Power<T>().ToMutable();
        SetOwner(model, owner);
        model.Update(amount, note);
        Add(bar, model);
        active[key] = (bar, model);
        visible.Add(key);
    }

    internal void Refresh(Kit kit)
    {
        visible.Clear();
        kit.ShowCounters(this);
        Prune();
    }

    // Boss indicators must also be visible to vanilla guests with no Tea kit.
    internal void Refresh(Paryi boss)
    {
        visible.Clear();
        boss.ShowCounters(this);
        Prune();
    }

    void Prune()
    {
        foreach (var key in active.Keys.Where(key => !visible.Contains(key)).ToArray())
        {
            var slot = active[key];
            if (Valid(slot.Bar)) Remove(slot.Bar, slot.Model);
            active.Remove(key);
        }
    }

    internal void Clear()
    {
        foreach (var slot in active.Values)
            if (Valid(slot.Bar)) Remove(slot.Bar, slot.Model);
        active.Clear();
        visible.Clear();
    }
}

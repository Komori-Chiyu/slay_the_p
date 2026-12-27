using Godot;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.HoverTips;

namespace Tea;

// Use the same scene and refresh path as the player's and Osty's bars.
// The HP mirror never enters combat, takes turns, or becomes a valid target.
internal sealed class BatHealthBar
{
    const string Scene = "res://scenes/combat/health_bar.tscn";
    const float Width = 134;
    readonly NHealthBar bar;
    readonly Creature mirror;
    bool front, hovered;
    int saves;

    internal BatHealthBar(Node2D companion, Vector2 offset, Player owner, int hp, int limit)
    {
        mirror = new Creature(owner, hp, limit);
        bar = GD.Load<PackedScene>(Scene).Instantiate<NHealthBar>();
        companion.AddChild(bar);
        bar.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopLeft);
        bar.Size = Vector2.Zero;
        bar.Position = offset;
        bar.Scale = Vector2.One * .82f;
        bar.SetCreature(mirror);
        bar.UpdateWidthRelativeToReferenceValue(limit, Width);
        bar.HpBarContainer.Position = new Vector2(-Width / 2, 0);
        bar.RefreshValues();

        foreach (var control in bar.FindChildren("*", "Control", true, false).OfType<Control>().Prepend(bar))
        {
            control.MouseFilter = Control.MouseFilterEnum.Ignore;
            control.FocusMode = Control.FocusModeEnum.None;
        }
        bar.HpBarContainer.MouseFilter = Control.MouseFilterEnum.Pass;
        bar.HpBarContainer.MouseEntered += Enter;
        bar.HpBarContainer.MouseExited += Leave;
        bar.TreeExiting += Leave;
    }

    internal void Update(bool isFront, int hp, int limit, int protection)
    {
        string name = isFront ? "TeaFrontBatHealth" : "TeaRearBatHealth";
        if (bar.Name == name && hp == mirror.CurrentHp && limit == mirror.MaxHp && saves == protection) return;
        bar.Name = name;
        front = isFront;
        saves = protection;
        if (limit != mirror.MaxHp) mirror.SetMaxHpInternal(limit);
        if (hp != mirror.CurrentHp) mirror.SetCurrentHpInternal(hp);
        bar.RefreshValues();
        if (hovered) Enter();
    }

    void Enter()
    {
        const string key = "TEA_PARTY.BAT_ROLE";
        var table = LocManager.Instance.GetTable("cards");
        if (!table.HasEntry(key)) table.MergeWith(new() { [key] = "{TeaRole}" });
        var title = table.GetLocString(key);
        title.Add("TeaRole", (front ? "前蝠" : "后蝠") + $"  {mirror.CurrentHp}/{mirror.MaxHp}");
        string body = front
            ? "格挡耗尽后，替菜羽承受攻击。溢出伤害由菜羽承受。"
            : "每回合首次交替时，按生命值出击。前蝠离场后自动补位。";
        if (saves > 0) body += $"\n本回合还可抵挡 {saves} 次致命伤，保留 1 点生命。";
        var hit = bar.HpBarContainer;
        var tips = NHoverTipSet.CreateAndShow(hit, new HoverTip(title, body), HoverTip.GetHoverTipAlignment(hit, .75f));
        tips?.SetFollowOwner();
        hovered = tips != null;
    }

    void Leave()
    {
        if (!hovered) return;
        hovered = false;
        NHoverTipSet.Remove(bar.HpBarContainer);
    }

    internal void Depart()
    {
        Leave();
        bar.Name = "DepartingBatHealth";
        bar.Hide();
    }
}

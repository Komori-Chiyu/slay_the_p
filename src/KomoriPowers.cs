using MegaCrit.Sts2.Core.Entities.Powers;

namespace Tea;

// One visible stance at a time. Dexterity, Slippery and Gigantification live
// entirely on the engine; only the persistent stance multiplier is new.
public abstract class TeaStance(string title, string text) : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool ShouldPlayVfx => false;
    public override List<(string,string)> Localization =>
        [("title",title), ("description",text), ("smartDescription",text)];

    public override string CustomPackedIconPath => TeaIcons.Power(this);
    public override string CustomBigIconPath => CustomPackedIconPath;

    public override decimal ModifyDamageMultiplicative(Creature? target, decimal amount, ValueProp props,
        Creature? dealer, CardModel? cardSource, CardPlay? cardPlay)
    {
        if (dealer != Owner || !props.IsPoweredAttack() || cardSource?.Type != CardType.Attack ||
            cardSource.Owner.Creature != Owner || this is TeaPenguinStance) return 1m;
        // A card that changes posture before hitting previews its destination.
        if (cardSource is TeaCard { PreviewSegment: > 0 } card && Kit.Active(card.Owner) is KomoriKit k)
            return k.PreviewMori(card) ? 1.5m : 1m;
        return this is TeaMoriStance ? 1.5m : 1m;
    }
}

public sealed class TeaHomeStance() : TeaStance("古守", "切回古守时获得 3 临时敏捷。开战和维持形态不会触发。");

public sealed class TeaMoriStance() : TeaStance("小森", "攻击牌造成的伤害提高 50%。变身后失效。");

public sealed class TeaPenguinStance() : TeaStance("企鹅", "进入时获得 3 层滑溜、1 层超巨化和肉肉掩护。首张肉肉牌抽 1 张。下回合开始回到古守。");

internal sealed partial class KomoriKit
{
    private async Task ShowForm()
    {
        // A borrowed card must not leave a permanent stance on another hero.
        if (Kit.Active(P) != this) return;
        foreach (var old in Me.Powers.OfType<TeaStance>().ToArray()) await PowerCmd.Remove(old);
        Task Give<T>() where T:TeaStance => PowerCmd.Apply<T>(Ctx, Me, 1, Me, Playing?.Card);
        await (form switch
        {
            Form.Mori => Give<TeaMoriStance>(),
            Form.Penguin => Give<TeaPenguinStance>(),
            _ => Give<TeaHomeStance>()
        });
    }
}

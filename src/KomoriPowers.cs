using MegaCrit.Sts2.Core.Entities.Powers;

namespace Tea;

// One visible stance at a time. Dexterity, Slippery and Gigantification live
// entirely on the engine; only the persistent stance multiplier is new.
public abstract class TeaStance(string title, string text, string motif) : CustomPowerModel
{
    public override PowerType Type => PowerType.Buff;
    public override PowerStackType StackType => PowerStackType.Single;
    public override bool ShouldPlayVfx => false;
    public override List<(string,string)> Localization =>
        [("title",title), ("description",text), ("smartDescription",text)];

    public override string CustomPackedIconPath
    {
        get
        {
            var path = $"res://TeaParty/{GetType().Name}.tres";
            TeaCanvas.Icon(path, 128, motif);
            return path;
        }
    }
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

public sealed class TeaHomeStance() : TeaStance("古守", "切回古守时获得 3 临时敏捷。开战和维持形态不会触发。",
    "<path d='M128 8L237 50 218 166 128 247 38 166 19 50Z' fill='#414068' stroke='#e3efff' stroke-width='14'/><path d='M151 48A76 76 0 1 0 198 159A76 76 0 0 1 151 48' fill='#dceeff'/>");

public sealed class TeaMoriStance() : TeaStance("小森", "攻击牌造成的伤害提高 50%。切换形态后失效。",
    "<circle cx='128' cy='128' r='116' fill='#143438' stroke='#7ef5d6' stroke-width='12'/><path d='M197 21L63 135H113L56 235 206 103H144Z' fill='#95ffe3' stroke='#fff' stroke-width='9'/>");

public sealed class TeaPenguinStance() : TeaStance("企鹅", "进入时获得 3 层滑溜、1 层超巨化和肉肉掩护。首张肉肉牌抽 1 张。下回合开始回到古守。",
    "<ellipse cx='128' cy='128' rx='102' ry='120' fill='#162532' stroke='#b8d6ff' stroke-width='12'/><ellipse cx='128' cy='167' rx='78' ry='68' fill='#edfbff'/><circle cx='90' cy='79' r='13' fill='white'/><circle cx='166' cy='79' r='13' fill='white'/><path d='M87 109L128 90 169 109 128 143Z' fill='#ffb836'/>");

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

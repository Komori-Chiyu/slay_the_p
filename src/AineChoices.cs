using Godot;

namespace Tea;

internal sealed partial class AineKit
{
    Task<int> PickEdge(CardModel card)
    {
        var (cold,hot)=Keywords(Key(card));
        return TeaChoice.Present(this,
            ModelDb.Card<AineLeftChoice>(),$"将《{card.Title}》移至手牌最左端。"+(cold?"\n从此处打出可触发冷冻。":""),
            ModelDb.Card<AineRightChoice>(),$"将《{card.Title}》移至手牌最右端。"+(hot?"\n从此处打出可触发炙热。":""));
    }

    Task<int> PickFlip()
    {
        var cards=Hand;
        return TeaChoice.Present(this,
            ModelDb.Card<AineKeepChoice>(),$"保持当前顺序。\n最左《{cards[0].Title}》\n最右《{cards[^1].Title}》",
            ModelDb.Card<AineFlipChoice>(),$"反转全部手牌。\n最左《{cards[^1].Title}》\n最右《{cards[0].Title}》");
    }
}

public abstract class AineHandChoice(string title,string art) : TeaChoice(title)
{
    public override CardPoolModel Pool => ModelDb.CardPool<AineCards>();
    public override Texture2D CustomPortrait => TeaArt.Portrait("Aine",art,HeroCatalog.Aine.Color);
}

public sealed class AineLeftChoice() : AineHandChoice("移到最左","C01");
public sealed class AineRightChoice() : AineHandChoice("移到最右","C02");
public sealed class AineKeepChoice() : AineHandChoice("保持顺序","T01");
public sealed class AineFlipChoice() : AineHandChoice("反转手牌","C14");

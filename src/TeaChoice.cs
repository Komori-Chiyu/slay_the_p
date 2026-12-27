using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Localization;

namespace Tea;

// A transient option borrows its hero's frame without entering any pool,
// library, pile or play history. Details belong only to the mutable instance.
public abstract class TeaChoice(string title) : CustomCardModel(
    0,CardType.Skill,CardRarity.Token,TargetType.Self,showInCardLibrary:false,autoAdd:false)
{
    string details="";
    public override bool CanBeGeneratedInCombat => false;
    public override bool CanBeGeneratedByModifiers => false;
    public override IEnumerable<string> AllPortraitPaths => [];
    public override List<(string,string)> Localization => new CardLoc(title,"{TeaChoiceDetails}");
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("TeaChoiceDetails",details);
    }

    internal static async Task<int> Present(Kit kit,TeaChoice first,string firstText,
        TeaChoice second,string? secondText,bool optional=false)
    {
        if(kit.Me.CombatState is not {} state || kit.Me.IsDead || CombatManager.Instance.IsOverOrEnding)
            return optional ? -1 : 0;
        TeaChoice Option(TeaChoice model,string text)
        {
            var card=(TeaChoice)state.CreateCard(model,kit.P);
            card.details=text;
            return card;
        }
        var choices=new List<CardModel>{Option(first,firstText)};
        if(secondText!=null)choices.Add(Option(second,secondText));
        var selected=await CardSelectCmd.FromChooseACardScreen(kit.Ctx,choices,kit.P,canSkip:optional);
        return selected==null ? (optional ? -1 : 0) : selected.Id==second.Id ? 1 : 0;
    }
}

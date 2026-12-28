using System.Collections;
using HarmonyLib;
using GCreature=MegaCrit.Sts2.Core.Entities.Creatures.Creature;
using GCard=MegaCrit.Sts2.Core.Models.CardModel;
using System.Reflection;

namespace TeaForecast;

// Only state that the player can see or count is copied. A branch simulates
// card and starter effects, not every relic, potion, or enemy reaction.
internal sealed partial class NanoKit
{
    void RewardFreeSwap(){}
    Task<int> PickBat(string prompt,string frontText,string? rearText,bool optional=false) =>
        Choose(prompt,[frontText,..(rearText==null ? Array.Empty<string>() : new[]{rearText}),..(optional ? new[]{"保留"} : Array.Empty<string>())]);
    internal override void ReadLists(object kit)
    {
        if(Field(kit,"previous") is object x && Enum.TryParse<CardType>(x.ToString(),out var type)) previous=type;
    }
    internal override double Resources=>1.2*front+1.45*rear+nextDraw*2.7+nextEnergy*7+nextBlock*.93+echo*3;
    internal int Prevent(int hits)=>Math.Min(front,hits);
}
internal sealed partial class KomoriKit
{
    Task ShowForm()=>Task.CompletedTask;
    internal bool MoriAttack=>form==Form.Mori;
    Task IssueBadgeCards()=>Task.CompletedTask;
    internal override void ReadLists(object kit)=>form=Enum.Parse<Form>(Field(kit,"form")!.ToString()!);
    internal override double Resources=>points*(Game.Route=="企鹅"?3.6:3.0)+(form==Form.Mori?-.1:0);
}
internal sealed partial class RinKit
{
    Task RewardKey()=>Task.CompletedTask;
    Task WithdrawWineStrength(int amount)=>Buff("str",-amount);
    internal override void ReadLists(object kit)=>delayed=[..(List<(int,int)>)Field(kit,"delayed")!];
    internal override void SplitFields(Kit from)=>delayed=[..((RinKit)from).delayed];
    internal override double Resources=>reserve*1.65+delayed.Sum(t=>t.Amount)*1.35+extraDraw*2.5;
}
internal sealed partial class AineKit
{
    Task<int> PickEdge(CardModel card)=>Choose("移到哪一端？","移到最左","移到最右");
    internal override void ReadLists(object kit)
    {
        var f=(IEnumerable<GCard>)Field(kit,"frozen")!;
        var k=(IEnumerable<GCard>)Field(kit,"kept")!;
        frozen=hand.Where(c=>f.Contains(c.Live)).ToList(); kept=hand.Where(c=>k.Contains(c.Live)).ToArray();
    }
    internal override void SplitFields(Kit from)=>frozen=[..((AineKit)from).frozen];
    internal override double Resources=>nextEnergy*7+nextBlock*.95+nextAttack*.75+frozen.Count*1.5;
}
internal sealed partial class OtoKit
{
    internal override void ReadLists(object kit)=>palaces=[..(List<(int,int)>)Field(kit,"palaces")!];
    internal override void SplitFields(Kit from)=>palaces=[..((OtoKit)from).palaces];
    internal override double Resources=>nextEnergy*7+nextDraw*2.7+clawBonus*(Game.Route=="物理"?2.25:1.4);
}
internal sealed partial class UruKit
{
    Task RewardFirstEvoke()=>Task.CompletedTask;
    static Pet ClonePet(Pet p)=>new(p.Kind,p.Strength);
    static Pet? Import(object? pet)=>pet==null?null:new Pet((Breed)Convert.ToInt32(Field(pet,"<Kind>k__BackingField")),(int)Field(pet,"<Strength>k__BackingField")!);
    internal override void ReadLists(object kit)
    {
        foreach(var pet in (IEnumerable)Field(kit,"line")!)line.Add(Import(pet)!);
        focus=Foes.FirstOrDefault(e=>e.Source==Field(kit,"focus") as GCreature);
        last=Import(Field(kit,"last")); returning=Import(Field(kit,"returning"));
    }
    internal override void SplitFields(Kit from)
    {
        line=line.ConvertAll(ClonePet);
        if(last!=null)last=ClonePet(last);
        if(returning!=null)returning=ClonePet(returning);
        if(focus!=null)focus=Foes[Array.IndexOf(from.Foes,focus)];
    }
    internal override double Resources=>line.Sum(p=>p.Kind==Green?6+1.5*p.Strength:p.Kind==Blue?8.5:5.5)+slots*4;
}
internal sealed partial class ShioriKit
{
    Task RestoreHeadphones()=>Task.CompletedTask;
    internal override void ReadLists(object kit)
    {
        var sleeps=(Dictionary<GCreature,int>)Field(kit,"sleepTurns")!;
        foreach(var foe in Foes)
            if(sleeps.TryGetValue(foe.Source,out int turn))
            {
                foe.Asleep=turn==TurnNo;
                foe.CanSleep=TurnNo-turn>(Game.Hard?2:0);
            }
    }
    internal override double Resources=>nextEnergy*7+sleepy*(Game.Route=="持续"?1.6:1.25)+warm;
}

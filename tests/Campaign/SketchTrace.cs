// Included by scripts/paper.py in the isolated probe only.
using System.Diagnostics;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using Tea;

internal sealed partial class Campaign
{
    readonly List<object> sketchDamage=[];
    readonly List<object> sketchChoices=[];
    readonly Dictionary<Creature,Action<int,int>> observers=[];
    object? sketchState;

    // The stored card order is used in the offline equality check only.
    // Target selection never reads this log or any unseen cards.
    object WhenSketchFirstAppears(int turn)
    {
        var ps=p.PlayerCombatState!;
        string[] Cards(IEnumerable<CardModel> pile)=>pile.Select(c=>Key(c)+(c.IsUpgraded?"+":"")).ToArray();
        return new{
            turn,hp,max=self.MaxHp,block=self.Block,gold=p.Gold,energy=ps.Energy,
            deck=Deck(),hand=Cards(ps.Hand.Cards),draw=Cards(ps.DrawPile.Cards),
            discard=Cards(ps.DiscardPile.Cards),exhaust=Cards(ps.ExhaustPile.Cards),
            powers=self.Powers.Select(b=>new{type=b.Id.Entry,n=b.Amount}).ToArray(),
            relics=p.Relics.Select(i=>i.Id.Entry).ToArray(),potions=p.Potions.Select(i=>i.Id.Entry).ToArray()
        };
    }

    // Only attribute hits for which the actual damage callback still contains
    // a Tea method. An unrecognised or elided async frame stays unclassified.
    static string SketchSource()
    {
        string origin="other";
        foreach(var frame in new StackTrace(false).GetFrames())
        {
            var method=frame.GetMethod();
            var type=method?.DeclaringType;
            if(type?.Namespace!="Tea")continue;
            string who=type.DeclaringType?.Name??type.Name;
            string name=type.DeclaringType==null ? method!.Name : type.Name;
            if(who=="UruKit")
            {
                if(name.StartsWith("<Act>") || name=="Act")return "mkk";
                if(name.StartsWith("<Evoke>") || name=="Evoke")return "evoke";
            }
            if(who!="Kit")continue;
            if(name.StartsWith("<Area>") || name=="Area")origin="area";
            if(name.StartsWith("<Splash>") || name=="Splash")origin="splash";
            if(name.StartsWith("<Hit>") || name=="Hit")origin="hit";
            if(name.StartsWith("<Fixed>") || name=="Fixed")origin="fixed";
        }
        return origin;
    }

    void WatchSketch(Creature? paper,int turn)
    {
        if(paper==null || observers.ContainsKey(paper))return;
        sketchState??=WhenSketchFirstAppears(turn);
        void Changed(int before,int after)
        {
            if(before>after)sketchDamage.Add(new{turn,before,after,source=SketchSource(),
                afterEnd=finale.Count>0 && finale[^1].paperAtEnd.HasValue});
        }
        observers.Add(paper,Changed);
        paper.CurrentHpChanged+=Changed;
    }

    void RecordSketchTarget(int turn,int paper,CardModel? play,Creature? target)
    {
        if(paper<=0 || play?.Type!=CardType.Attack || play.TargetType!=TargetType.AnyEnemy)return;
        if(target?.Monster is not (Sketch or Paryi))throw new InvalidOperationException("Missing sketch target");
        sketchChoices.Add(new{turn,paper,id=Key(play),sketch=target.Monster is Sketch});
    }

    void StopWatchingSketches()
    {
        foreach(var (paper,observer) in observers)paper.CurrentHpChanged-=observer;
        observers.Clear();
    }
}

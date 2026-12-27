using GCard=MegaCrit.Sts2.Core.Models.CardModel;
using GCreature=MegaCrit.Sts2.Core.Entities.Creatures.Creature;
namespace TeaForecast;

internal record Move(GCard? Card,GCreature? Target,int Button,int[] Choices);
internal abstract partial class Kit
{
    int steps;
    bool Done=>Foes.Length>0 && Foes.All(f=>f.IsDead);
    Move? first;
    double value;
    int PriceOf(CardModel c)
    {
        if(freeCards.Contains(c) || this is NanoKit n && n.Cheaper(c))return 0;
        return c.EnergyCost.CostsX ? Energy:Math.Max(0,c.EnergyCost.Value);
    }
    void Advance(int pos,int target,int button,bool alternative)
    {
        alternate=alternative; hasAlternative=false; steps++;
        CardModel? card=null;
        if(button>=0) Action(button).GetAwaiter().GetResult();
        else
        {
            card=hand[pos]; int cost=PriceOf(card);
            Index=pos; HandSize=hand.Count;
            hand.RemoveAt(pos); freeCards.Remove(card);
            Me.Energy-=cost;
            Current=card;
            if(card.EnergyCost.CostsX)card.X=cost;
            Target=target>=0?Foes[target]:null;
            Playing=new CardPlay(false,true);
            Play(Id,Up).GetAwaiter().GetResult();
            After().GetAwaiter().GetResult();
            if(Current.Live?.Id.Entry=="FRANTIC_ESCAPE")
            {
                foreach(var foe in Foes.Where(x=>x.Sand>0))foe.Sand++;
            }
            else if(Id=="")
            {
                // Generic estimate for non-Tea rewards and selected event cards.
                if(Attack)Hit(5+cost*4).GetAwaiter().GetResult();
                if(Skill)Guard(cost*5+1).GetAwaiter().GetResult();
            }
            if(Power)build+=(card.Merit*.43+cost*3.4+2);
            else if(!card.Exhaust)discard.Add(card);
            Target=null; Playing=null;
        }
        first??=new(card?.Live,target>=0?Foes[target].Source:null,button,answers.ToArray());
    }
    IEnumerable<Kit> Next()
    {
        if(Done || HP<=0)yield break;
        if(this is KomoriKit or NanoKit or AineKit)
        {
            var buttons=Buttons;
            for(int b=0;b<buttons.Length;b++)
            {
                if(buttons[b] is not ("换位" or "变企鹅" or "切到小森" or "回到古守" or "左移到右" or "右移到左"))continue;
                var k=Split(); k.Advance(-1,-1,b,false); yield return k;
            }
        }
        for(int i=0;i<hand.Count;i++)
        {
            var c=hand[i];
            if(steps==0 && !c.Playable || c.Live?.Id.Entry=="FRANTIC_ESCAPE" && Foes.All(x=>x.Sand==0) || c.Type==CardType.Other || PriceOf(c)>Energy ||
               c.EnergyCost.CostsX && Energy==0 || !Can(c.Id,c.Up))continue;
            if(this is not AineKit && c.Id!="" && i>0 && hand.FindIndex(x=>x.Id==c.Id && x.Up==c.Up &&
                x.EnergyCost.Value==c.EnergyCost.Value && x.Playable==c.Playable && freeCards.Contains(x)==freeCards.Contains(c))<i)continue;
            for(int j=c.Select?0:-1;j<(c.Select?Foes.Length:0);j++)
            {
                if(j>=0 && Foes[j].IsDead)continue;
                var k=Split();
                k.Advance(i,j,-1,false);
                yield return k;
                if(k.hasAlternative)
                {
                    var other=Split();other.Advance(i,j,-1,true);yield return other;
                }
            }
        }
    }
    double Score(Kit start)
    {
        // End-of-turn autos, including MKK and persistent damage, should be
        // taken into account without committing to ending the real turn.
        var k=this;
        if(!Done)
        {
            k=Split(); k.End().GetAwaiter().GetResult();
        }
        double cash=(k.Gold-start.Gold)*(Game.Route=="存钱"?.33:Game.Hard?.03:.16);
        if(k.HP<=0)return -200000;
        if(k.Done)return 100000+3*k.HP+cash-.08*steps;
        int incoming=0;
        double damage=0,permanent=0,kill=0,hindrance=0;
        for(int i=0;i<k.Foes.Length;i++)
        {
            var e=k.Foes[i]; var orig=start.Foes[i];
            double worth=e.Name.Contains("SKETCH")?.48:1;
            damage+=worth*(orig.CurrentHp-e.CurrentHp)+.36*(orig.Block-e.Block);
            if(orig.Shield&&!e.Shield)damage+=6;
            damage+=5.1*(orig.Slippery-e.Slippery);
            if(e.Sand>0)
            {
                if(e.Sand<=1)incoming+=999;
                else if(e.Sand<=4)hindrance+=Math.Min(1,e.Sand-orig.Sand)*(e.Sand==4?9:17);
            }
            if(e.IsDead)
            {
                kill+=e.Name.Contains("SKETCH")?9:10;
                continue;
            }
            if(e.Asleep || e.Stun>0)
                hindrance+=e.Intent==0?4:1;
            else
            {
                int n=e.Intent;
                if(e.Weak>0 && orig.Weak==0)n=(int)(.75*n);
                incoming+=k.Income(n);
            }
            if(e.Vul>orig.Vul)hindrance+=3.5*Math.Min(2,e.Vul-orig.Vul);
            if(e.Weak>orig.Weak)hindrance+=2.5*Math.Min(2,e.Weak-orig.Weak);
            hindrance+=2.4*(e.Poison-orig.Poison);
            if(e.Name.Contains("SKETCH") && k.Foes.Any(x=>x.IsAlive && x.Name.Contains("PARYI")))incoming+=7;
        }
        var risk=Math.Max(0,incoming-k.Block);
        if(k is NanoKit bats)risk-=bats.Prevent(risk);
        double factor=Game.Hard?1.95:2.35;
        if(start.HP<start.MaxHP*.34)factor+=.55;
        if(k.HP<=risk)factor+=7;
        double horizon=Math.Clamp(k.Foes.Sum(e=>e.CurrentHp)/65.0,0.22,1.22);
        permanent+=((k.Resources-start.Resources)+k.buffs+k.build)*horizon;
        double tempo=k.Me.Draws*Math.Min(5,1.4+1.75*k.Energy)+k.retained.Count*1.7+
            k.hand.Count(c=>c.Title!="?" && (c.EnergyCost.Value==0||k.freeCards.Contains(c)))*1.3;
        return damage+kill+hindrance+cash+permanent+tempo+(k.HP-risk-start.HP)*factor
            +Math.Min(incoming,k.Block)*.018-steps*.065-(risk>=k.HP?2000:0);
    }
    public Move? DecideMove(int width)
    {
        List<Kit> frontier=[this];
        Kit best=this; best.value=Score(this);
        for(int depth=0;depth<9 && frontier.Count>0;depth++)
        {
            List<Kit> next=[];
            foreach(var candidate in frontier)
            foreach(var child in candidate.Next())
            {
                child.value=child.Score(this);
                if(child.value>best.value)best=child;
                if(!child.Done && child.HP>0)next.Add(child);
            }
            if(best.value>90000 && depth>1)break;
            frontier=next.OrderByDescending(k=>k.value+2.75*k.Energy).Take(width).ToList();
        }
        return best.first;
    }
}

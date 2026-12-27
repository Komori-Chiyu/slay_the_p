namespace Tea;

// Positions are contiguous. Only the living front bat intercepts the current hit.
internal sealed partial class NanoKit : Kit
{
    int front=3, rear, limit=12, swaps, left, departed, guardOnce, pending;
    int chain, duets, nextBlock, nextDraw, nextEnergy, choir, discount;
    int encore, pedal, melody, echo, rescue, resonance, practice, hair, improv;
    int nextSinger, recall, tune, piano, endHit, wings, anniversary, score, chorus;
    bool free=true, attacked, sync, switched, newSong, doubleBat;
    CardType? previous;
    bool Pair=>rear>0;
    bool Gone=>left>0;
    bool Manual=>Playing is {IsAutoPlay:false, IsFirstInSeries:true};
    public override string Status=>$"前蝠 {front} · 后蝠 {rear} / {limit}　离场 {left}（共 {departed}）　交替 {chain}"+(echo>0?$" · 蝠击 +{echo}":"")+(doubleBat?" · 下次双击":"");
    public override string[] Buttons=>Pair&&free ? ["换位"] : [];
    public override Task Start() { front=rear=3; return Task.CompletedTask; }
    public override async Task Action(int i)
    {
        if(i!=0 || !Pair || !free) return;
        free=false;
        if(EnhancedStarter) doubleBat=true;
        await Switch();
        RewardFreeSwap();
    }
    async Task Switch()
    {
        if(!Pair) return;
        (front,rear)=(rear,front);
        if(++swaps<=2 && wings>0 && Lowest!=null) await Bat(wings,aim:Lowest);
    }
    async Task OptionalSwap()
    {
        if(Pair && await Choose("两只蝠交换位置？","保持","换位")==1) await Switch();
    }
    public decimal Preview(decimal n,DamagePreviewTiming timing)
    {
        if(timing==DamagePreviewTiming.None) pending=(int)Math.Min(Math.Max(n,0),front);
        return Math.Max(0,n-front);
    }
    public async Task Absorb()
    {
        int loss=pending; pending=0;
        if(loss<=0 || front==0)return;
        if(loss<front) front-=loss;
        else if(guardOnce>0) { guardOnce--; front=1; }
        else await Leave(0);
    }
    void Stitch(int slot,int n,bool revive=true)
    {
        if(slot==1 && front==0) slot=0;
        ref int hp=ref (slot==0?ref front:ref rear);
        if(hp==0 && !revive)return;
        hp=Math.Min(limit,hp+n+(hp==0?recall:0));
    }
    void Both(int n,bool revive=true) { Stitch(0,n,revive); Stitch(1,n,revive); }
    void Fill(int n) { if(front==0) Stitch(0,n); if(!Pair) Stitch(1,n); }
    async Task<int> Thread(int n)
    {
        int at=front==0 ? 0 : await Choose($"牵丝 {n}",$"前蝠 {front} → {Math.Min(limit,front+n)}",
            Pair?$"后蝠 {rear} → {Math.Min(limit,rear+n)}":$"召回后蝠 · {Math.Min(limit,n+recall)}");
        Stitch(at,n); return at;
    }
    async Task<int> SelectBat(bool optional)
    {
        if(front==0) return -1;
        var a=new List<string> { $"前蝠 · {front}" };
        if(Pair)a.Add($"后蝠 · {rear}");
        if(optional)a.Add("保留");
        int i=await Choose("选择一只牵丝蝠",a.ToArray());
        return optional&&i==a.Count-1?-1:i;
    }
    async Task<int> Leave(int slot)
    {
        if(slot<0 || front==0 || (slot==1 && rear==0))return 0;
        var hp=slot==0?front:rear;
        if(slot==0)front=rear;
        rear=0;
        departed++;
        if(Late)echo+=3;
        if(++left==1)
        {
            if(rescue>0) Stitch(front==0?0:1,rescue);
            if(resonance>0)await Guard(resonance*(hp>=6?2:1));
            if(encore>0)await Splash(encore);
            nextDraw+=nextSinger; nextEnergy+=nextSinger;
        }
        return hp;
    }
    async Task Bat(int n,int times=1,bool all=false,Creature? aim=null)
    {
        if(front==0)return;
        var victim=aim??Target;
        if(doubleBat && (all ? Enemies.Length>0 : victim?.IsHittable==true))
        {
            times++; // Only the next individual hit repeats, even in a multi-hit card.
            doubleBat=false;
        }
        for(int i=0;i<times;i++)
        {
            if(all) await Splash(n+echo);
            else if(victim?.IsHittable==true) await Fixed(n+echo,victim);
        }
    }
    public override async Task Turn()
    {
        swaps=guardOnce=chain=duets=choir=discount=0;
        previous=null; free=true; attacked=doubleBat=false;
        if(!Pair) Stitch(front==0?0:1,Late?4:2);
        if(nextBlock>0)await Guard(nextBlock);
        if(nextEnergy>0)await Mana(nextEnergy);
        if(nextDraw>0)await Draw(nextDraw);
        nextBlock=nextEnergy=nextDraw=0;
        if(anniversary>0) {await Buff("str",anniversary);await Buff("dex",anniversary);}
    }
    public override async Task Drawn()
    {
        for(int i=0;i<improv;i++)
        {
            await Draw(1);
            if(await Pick("即兴伴奏 · 弃 1 张",Hand) is {} c)await Toss(c);
        }
    }
    public override async Task End()
    {
        if(rear>=6 && hair>0)await Guard(hair);
        if(Gone&&Pair&&endHit>0)await Splash(endHit);
        left=0;
    }
    public override bool Can(string id,bool up)=>id switch
    {
        "C14" or "U16" or "R04" or "R11" or "M02"=>front>0, "R03"=>Pair, "M05" or "R15"=>Gone||up,
        "R17"=>chain>=(up?1:2), _=>true
    };
    public override int Price(string id,int amount)=>Math.Max(0,amount-(id=="U06"?chain:id=="R07"&&Gone?1:0));
    internal bool Cheaper(CardModel card)=>discount>0 && card.Type==CardType.Skill && !card.EnergyCost.CostsX && card.EnergyCost.GetWithModifiers(CostModifiers.Local)>0;
    public override async Task Play(string id,bool up)
    {
        sync=Manual&&((previous==CardType.Skill&&Attack)||(previous==CardType.Attack&&Skill));
        switched=Manual;
        newSong=id=="U23";
        if(Cheaper(Current)) discount--;
        var enemy=Target;
        int hp=enemy?.CurrentHp??0;
        switch(id)
        {
            case "B01":await Hit(V(6,9));break;
            case "B02":await Guard(V(5,8));break;
            case "B03":await Guard(3);await Thread(V(3,5));break;
            case "B04":await Hit(V(5,8));await Bat(Pair?5:3);break;
            case "C01":await Hit(V(5,8)+rear);break;
            case "C02":await Hit(V(8,11));if(Gone){if(front>0)await Bat(8);else await Hit(8);}break;
            case "C03":await Hit(V(3,5));if(previous==CardType.Skill)await Bat(3);break;
            case "C04":await Hit(8);if(enemy!=null&&enemy.CurrentHp<hp)await Thread(V(2,4));break;
            case "C05":await Hit(V(7,10));if(Pair){await OptionalSwap();await Bat(4);}break;
            case "C06":await Hit(V(13,18)+await Leave(await SelectBat(true)));break;
            case "C07":await Hit(V(8,11));if(!Pair) Stitch(front==0?0:1,4);break;
            case "C08":await Area(V(7,10));if(Pair)await Bat(6,all:true);break;
            case "C09":await Hit(V(4,5),2);if(previous==CardType.Skill){await Draw(1);await Bat(4);}break;
            case "C10":await Area(V(12,16));break;
            case "C11":await Hit(7);await Buff("vulnerable",V(1,2),enemy);break;
            case "C12":await Hit(V(13,18));await Buff("weak",2,enemy);break;
            case "C13":if(await Thread(V(5,7))==1) await Guard(3);break;
            case "C14":await Leave(await SelectBat(false));await Draw(V(1,2));break;
            case "C15":await Guard(V(6,9));if(previous==CardType.Attack)await Draw(1);break;
            case "C16":await Guard(V(7,10));if(!Pair){Stitch(front==0?0:1,3);if(Pair)await Draw(1);}break;
            case "C17":await Guard(6);if(Pair)Both(V(2,3));break;
            case "C18":await Guard(V(7,10));if(Gone)await Thread(4);break;
            case "C19":await Draw(V(3,4));if(await Pick("翻乐谱 · 弃 1 张",Hand) is {} c)await Toss(c);break;
            case "C20":await Guard(V(7,10)+(swaps==0?3:0));break;
            case "U01":await Hit(V(10,15));if(Pair)await Bat(Math.Min(front,rear),2);break;
            case "U02":await Hit(4);if(front>0&&!Pair)await Hit(V(5,8));break;
            case "U03":await Hit(8);if(front>=V(6,4))await Guard(8);break;
            case "U04":await Leave(await SelectBat(true));await Area(V(5,8)+4*Math.Min(3,left));break;
            case "U05":await Hit(4);await Bat(V(3,4),(Pair?2:1)+(previous==CardType.Skill?1:0));break;
            case "U06":await Hit(V(16,21));break;
            case "U07":await Hit(V(8,11));if(Gone)await Buff("vulnerable",2,enemy);if(Pair)await Buff("weak",1,enemy);break;
            case "U08":await Bat(V(10,14));if(enemy is { IsDead:true, IsPrimaryEnemy:true })await Thread(8);break;
            case "U09":await Hit(9);discount++;break;
            case "U10":await Hit(V(15,20));await OptionalSwap();Stitch(0,(hp-(enemy?.CurrentHp??0))/2,false);break;
            case "U11":await Hit(5);if(sync && await Pick("取回抽牌堆顶",Discard.Where(x=>x.Type==CardType.Skill)) is {} s)await PutOnTop(s);break;
            case "U12":if(enemy!=null)await CreatureCmd.LoseBlock(Ctx,enemy,enemy.Block,Me);await Hit(V(8,12));break;
            case "U13":await Guard(V(7,10));await OptionalSwap();break;
            case "U14":await Thread(V(2,4));if(Pair){int sum=front+rear;front=(sum+1)/2;rear=sum/2;}break;
            case "U15":await Guard(V(6,10));guardOnce++;break;
            case "U16":
                int slot=await SelectBat(false);int current=slot==0?front:rear;
                if(current<=4)await Leave(slot);else if(slot==0)front-=4;else rear-=4;
                await Guard(V(1,2)*Math.Min(4,current));if(current<=4)await Draw(1);break;
            case "U17":if(Gone)await Thread(3);await Draw(V(1,2));break;
            case "U18":await Guard(V(9,13));if(Pair){int sum=await Leave(await SelectBat(true));Stitch(0,sum,false);}break;
            case "U19":Both(V(6,8));break;
            case "U20":await Mana(Gone?2:1);if(Gone)await Draw(2);break;
            case "U21":
                var top=Deck.Take(4).ToList();
                if(await Pick("可拿一张攻击",top.Where(x=>x.Type==CardType.Attack),true) is {} take) {top.Remove(take);await ToHand(take);}
                for(int i=0;top.Count>1;i++)
                {
                    if(await Pick($"选择从上往下第 {i+1} 张",top) is not {} next)break;
                    top.Remove(next);ReorderDeck(next,i);
                }
                break;
            case "U22":
                var choices=Hand.ToList();
                for(int i=0;i<V(1,2);i++) if(await Pick("保留手牌",choices,true) is {} keep){await Keep(keep);choices.Remove(keep);}else break;
                if(previous==CardType.Attack)await Guard(5);break;
            case "U23":choir+=V(2,3);break;
            case "U24":foreach(var e in Enemies) await Buff("weak",V(1,2),e);if(!attacked)await Guard(6);break;
            case "U25":await Draw(V(2,3));if(await Pick("可消耗 1 张手牌",Hand,true) is {} burn)await Remove(burn);break;
            case "U26":await Guard(V(12,16));nextBlock+=8;break;
            case "U27":encore+=V(8,11);break;
            case "U28":pedal+=V(3,4);break;
            case "U29":melody+=V(2,3);break;
            case "U30":echo+=V(2,3);break;
            case "U31":rescue+=V(1,3);break;
            case "U32":resonance+=V(4,6);break;
            case "U33":practice+=V(1,2);break;
            case "U34":hair+=V(8,11);break;
            case "U35":improv++;break;
            case "R01":await Hit(V(12,16));await Bat(Math.Max(front,rear),2);break;
            case "R02":await Area(V(11,15));if(Pair)await Bat(6,all:true);break;
            case "R03":await Bat(rear+V(0,3));await Switch();await Bat(rear+V(0,3));break;
            case "R04":await Area(V(8,13)+2*await Leave(await SelectBat(false)));break;
            case "R05":await Hit(12+Math.Min(departed,10)*V(4,5));break;
            case "R06":await Hit(V(5,6),Math.Min(5,1+chain+(sync?1:0)));break;
            case "R07":await Area(V(22,29));if(Pair)foreach(var e in Enemies)await Buff("vulnerable",2,e);break;
            case "R08":await Hit(9);if(enemy?.IsAlive==true)await Buff("str",-V(2,3),enemy);break;
            case "R09":int open=front==0?2:Pair?0:1;Fill(V(4,6));await Draw(open);break;
            case "R10":await Thread(limit);break;
            case "R11":int val=await Leave(await SelectBat(false));await Mana(val>=6?2:1);if(up)await Draw(1);break;
            case "R12":
                int x=Current.ResolveEnergyXValue()+V(0,1);
                for(int i=0;i<x;i++){Both(2);await Bat(5);}break;
            case "R13":
                foreach(var t in new[]{CardType.Attack,CardType.Skill})
                    if(await Pick(t==CardType.Attack?"可找一张攻击":"可找一张技能",Deck.Where(c=>c.Type==t),true) is {} find)await ToHand(find);
                break;
            case "R14":await Guard(V(8,14)+front+rear);break;
            case "R15":
                if(await Pick("安可",Discard.Where(c=>!c.EnergyCost.CostsX && (c.Type is CardType.Skill or CardType.Attack))) is {} encoreCard)
                {await ToHand(encoreCard);await Free(encoreCard);}break;
            case "R16":foreach(var old in Hand)await Toss(old);await Draw(V(4,5));break;
            case "R17":await Draw(2);await Mana(2);break;
            case "R18":limit=17;Both(3);break;
            case "R19":tune++;if(up)echo++;break;
            case "R20":nextSinger++;break;
            case "R21":recall+=V(4,6);break;
            case "R22":piano++;if(up)await Draw(2);break;
            case "R23":endHit+=V(10,15);break;
            case "R24":wings+=V(4,6);break;
            case "R25":anniversary++;break;
            case "A01":Both(3);await Hit(8);await Bat(rear);break;
            case "A02":score++;break;
            case "M01":await Draw(1);await Draw(1,Ally);if(Pair){await Guard(V(5,8));await Guard(V(5,8),Ally);}break;
            case "M02":await Guard(V(6,12)+2*await Leave(await SelectBat(false)),Ally);break;
            case "M03":chorus+=V(3,5);break;
            case "M04":await Hit(V(16,22));if(Pair)foreach(var f in Friends)QueueAllyAttack(f,rear);break;
            case "M05":Fill(4);foreach(var p in Friends.Append(Me)){await Draw(1,p);await Mana(1,p);}break;
        }
    }
    public override async Task After()
    {
        int block=choir-(newSong?V(2,3):0);
        if(block>0)await Guard(block);
        if(Attack)attacked=true;
        if(switched)previous=Current.Type;
        if(!sync)return;
        chain++;
        if(chain==1)
        {
            Both(Late?3:1,false);
            if(Pair)await Bat(rear,aim:Lowest);
            if(score>0){bool summoned=!Pair;Both(3*score);if(summoned)await Draw(1);}
            if(chorus>0)foreach(var ally in Friends)await Guard(chorus,ally);
        }
        if(chain<=2&&melody>0)Stitch(Pair&&front>rear?1:0,melody,false);
        if(chain==2&&practice>0)await Draw(practice);
        if(!Pair)return;
        duets++;
        if(duets==1)echo+=tune;
        if(duets<=2)
        {
            if(pedal>0)await Splash(pedal);
            if(piano>0)await Mana(piano);
        }
    }
}

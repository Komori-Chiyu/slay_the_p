// A small lookahead for deciding which legal move to play. This never writes
// to game state. All scoring, combat rewards, and recorded results come from
// the live game, which runs the chosen moves via its action queue.
using System.Reflection;
using System.Collections;
using HarmonyLib;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Entities.Players;
using Tea;
using GCard=MegaCrit.Sts2.Core.Models.CardModel;
using GCreature=MegaCrit.Sts2.Core.Entities.Creatures.Creature;
using GType=MegaCrit.Sts2.Core.Entities.Cards.CardType;
using GTarget=MegaCrit.Sts2.Core.Entities.Cards.TargetType;
using GKey=MegaCrit.Sts2.Core.Entities.Cards.CardKeyword;

namespace TeaForecast;

enum CardType { Attack, Skill, Power, Other }
enum CostModifiers { Local }
enum DamagePreviewTiming { None }
readonly record struct CardPlay(bool IsAutoPlay=false,bool IsFirstInSeries=true);
readonly record struct Cost(int Value)
{
    public bool CostsX => Value==-1;
    public int GetResolved()=>Value;
    public int GetWithModifiers(CostModifiers _)=>Value;
}
sealed class CardModel
{
    public string Id="",Title="";
    public CardType Type;
    public Cost EnergyCost;
    public bool Select,Exhaust,Up,Playable;
    public double Merit;
    public GCard? Live;
    public int X;
    public int ResolveEnergyXValue()=>X;
    public CardModel() {}
    public CardModel(GCard c,bool inHand,Campaign game)
    {
        Id=c is TeaCard tea && tea.D.Hero==game.Info ? tea.D.Id : "";
        Live=c; Title=c.Title; Up=c.IsUpgraded;
        Type=c.Type switch {GType.Attack=>CardType.Attack,GType.Skill=>CardType.Skill,GType.Power=>CardType.Power,_=>CardType.Other};
        if(c.Id.Entry=="FRANTIC_ESCAPE")Type=CardType.Skill;
        EnergyCost=new(c.EnergyCost.CostsX?-1:c.EnergyCost.GetResolved());
        Select=c.TargetType==GTarget.AnyEnemy;
        Exhaust=c.Keywords.Contains(GKey.Exhaust);
        Playable=!inHand||c.CanPlay();
        Merit=game.Quality(c);
    }
}
sealed class Creature
{
    public int CurrentHp,Block,Str,Dex,Weak,Vul,Artifact,Thorns,Poison,Plated,Frail,Stun,Intangible;
    public bool IsAlive=>CurrentHp>0;
    public bool IsDead=>!IsAlive;
    public bool IsHittable=>IsAlive;
    public bool IsPrimaryEnemy,Shield,Asleep,CanSleep=true;
    public int Intent,Energy,Draws,Triple,Slippery,Sand,Plow;
    public string Name;
    public GCreature Source;
    public Creature(GCreature c)
    {
        Source=c; Name=c.Monster?.Id.Entry??"PLAYER";
        CurrentHp=c.CurrentHp; Block=c.Block; IsPrimaryEnemy=c.IsMonster&&c.IsPrimaryEnemy;
        Str=c.GetPowerAmount<StrengthPower>(); Dex=c.GetPowerAmount<DexterityPower>();
        Weak=c.GetPowerAmount<WeakPower>(); Vul=c.GetPowerAmount<VulnerablePower>();
        Thorns=c.GetPowerAmount<ThornsPower>(); Artifact=c.GetPowerAmount<ArtifactPower>();
        Poison=c.GetPowerAmount<PoisonPower>(); Plated=c.GetPowerAmount<PlatingPower>();
        Frail=c.GetPowerAmount<FrailPower>(); Intangible=c.GetPowerAmount<IntangiblePower>();
        Slippery=c.GetPowerAmount<SlipperyPower>(); Triple=c.GetPowerAmount<GigantificationPower>();
        Plow=c.GetPowerAmount<PlowPower>();
        Sand=c.GetPowerAmount<SandpitPower>();
        if(c.Monster is Paryi boss)Shield=Traverse.Create(boss).Field("projection").GetValue<bool>();
    }
    public Creature Split()=>(Creature)MemberwiseClone();
    public void Damage(int n)
    {
        if(Shield){Shield=false; return;}
        if(Intangible>0)n=Math.Min(n,1);
        int unblocked=Math.Max(0,n-Block);
        if(Slippery>0 && unblocked>0){Slippery--;unblocked=1;}
        CurrentHp=Math.Max(0,CurrentHp-unblocked);
        if(Plow>0 && CurrentHp<=Plow){Stun=1;Plow=0;}
        Block=Math.Max(0,Block-n);
    }
}
static class CreatureCmd
{
    public static Task LoseBlock(object ctx,Creature e,int n,Creature from)
    {
        e.Block=Math.Max(0,e.Block-n);
        return Task.CompletedTask;
    }
}

internal abstract partial class Kit
{
    internal Campaign Game=null!;
    internal Creature Me=null!;
    internal Creature[] Foes=[];
    protected Creature[] Enemies=>Foes.Where(x=>x.IsAlive).ToArray();
    protected Creature[] Friends=>[];
    protected Creature Ally=>Me;
    protected Creature? Target;
    protected Creature? Lowest=>Foes.Where(e=>e.IsAlive).MinBy(e=>e.CurrentHp);
    protected Creature? Highest=>Foes.Where(e=>e.IsAlive).MaxBy(e=>e.CurrentHp);
    protected Creature Aim=>Target is {IsAlive:true}?Target:Lowest!;
    protected object Ctx=>this;
    protected CardPlay? Playing;
    protected CardModel Current=null!;
    public List<CardModel> hand=[],deck=[],discard=[];
    HashSet<CardModel> freeCards=[],retained=[];
    protected CardModel[] Hand=>hand.ToArray();
    protected CardModel[] Deck=>deck.ToArray();
    protected CardModel[] Discard=>discard.ToArray();
    protected bool Up=>Current.Up;
    protected string Id=>Current.Id;
    protected bool Attack=>Current.Type==CardType.Attack;
    protected bool Skill=>Current.Type==CardType.Skill;
    protected bool Power=>Current.Type==CardType.Power;
    protected int V(int a,int b)=>Up?b:a;
    protected string Key(CardModel c)=>c.Id;
    protected int Index,HandSize;
    public bool EnhancedStarter;
    public int TurnNo,Gold,MaxHP;
    protected int nextDraw,nextBlock,nextEnergy;
    public int Energy=>Me.Energy;
    public int HP=>Me.CurrentHp;
    public int Block=>Me.Block;
    public virtual string Status=>"";
    public virtual Task Start()=>Task.CompletedTask;
    public virtual Task Turn()=>Task.CompletedTask;
    public virtual Task Drawn()=>Task.CompletedTask;
    public virtual Task End()=>Task.CompletedTask;
    public virtual Task Win()=>Task.CompletedTask;
    public virtual bool Can(string id,bool up)=>true;
    public abstract Task Play(string id,bool up);
    public virtual Task After()=>Task.CompletedTask;
    public virtual string[] Buttons=>[];
    public virtual Task Action(int i)=>Task.CompletedTask;
    public virtual int Income(int amount)=>amount;
    public virtual int Price(string id,int amount)=>amount;
    internal virtual double Resources=>0;
    internal virtual void SplitFields(Kit from) {}
    internal virtual void ReadLists(object kit) {}
    static readonly Dictionary<Type,List<(FieldInfo dest,FieldInfo src)>> fields=[];
    internal static object? Field(object kit,string name)=>AccessTools.Field(kit.GetType(),name)!.GetValue(kit);
    internal static Kit Snapshot(Campaign game,Player p,object live)
    {
        var ps=p.PlayerCombatState!;
        Kit k=game.Info.Key switch {"Nano"=>new NanoKit(),"Komori"=>new KomoriKit(),"Rin"=>new RinKit(),
            "Aine"=>new AineKit(),"Oto"=>new OtoKit(),"Uru"=>new UruKit(),"Shiori"=>new ShioriKit(),_=>throw new Exception()};
        k.Game=game; k.Gold=p.Gold; k.MaxHP=p.Creature.MaxHp;
        k.Me=new(p.Creature){Energy=ps.Energy};
        k.nextDraw=p.Creature.GetPowerAmount<DrawCardsNextTurnPower>();
        k.nextBlock=p.Creature.GetPowerAmount<BlockNextTurnPower>();
        k.nextEnergy=p.Creature.GetPowerAmount<EnergyNextTurnPower>();
        k.TurnNo=(int)Field(live,"<TurnNo>k__BackingField")!;
        k.EnhancedStarter=(bool)Field(live,"<EnhancedStarter>k__BackingField")!;
        if(!fields.TryGetValue(k.GetType(),out var pairs))
        {
            pairs=[];
            foreach(var f in k.GetType().GetFields(BindingFlags.NonPublic|BindingFlags.Instance|BindingFlags.DeclaredOnly))
            {
                var g=AccessTools.Field(live.GetType(),f.Name);
                if(g!=null && f.FieldType.IsPrimitive && g.FieldType==f.FieldType)pairs.Add((f,g));
            }
            fields.Add(k.GetType(),pairs);
        }
        foreach(var (dest,src) in pairs)dest.SetValue(k,src.GetValue(live));
        k.Foes=p.Creature.CombatState!.HittableEnemies.Select(e=>new Creature(e){
            Intent=e.Monster!.NextMove.Intents.OfType<AttackIntent>().Sum(a=>a.GetTotalDamage([p.Creature],e))
        }).ToArray();
        foreach(var c in ps.Hand.Cards)k.hand.Add(new(c,true,game));
        // Only the multiset of remaining cards is known. Do not use the order
        // of the draw pile to predict the next card.
        foreach(var c in ps.DrawPile.Cards.OrderBy(c=>c.Id.Entry,StringComparer.Ordinal))k.deck.Add(new(c,false,game));
        foreach(var c in ps.DiscardPile.Cards)k.discard.Add(new(c,false,game));
        k.ReadLists(live);
        if(k.Income(10)>10) foreach(var e in k.Foes)e.Intent=(int)Math.Round(e.Intent/1.5);
        return k;
    }
    internal Kit Split()
    {
        var k=(Kit)MemberwiseClone();
        k.Me=Me.Split(); k.Foes=Array.ConvertAll(Foes,e=>e.Split());
        k.hand=[..hand]; k.deck=[..deck]; k.discard=[..discard];
        k.freeCards=[..freeCards]; k.retained=[..retained];
        k.answers=[]; k.SplitFields(this);
        return k;
    }
    internal List<int> answers=[];
    internal bool alternate,hasAlternative;
    int Option(string prompt,string[] choices,int best)
    {
        int pick=Math.Clamp(best,0,choices.Length-1);
        if(choices.Length>1 && !hasAlternative)
        {
            if(alternate)pick=pick==0?1:0;
            hasAlternative=true;
        }
        answers.Add(pick);
        return pick;
    }
    protected Task<int> Choose(string prompt,params string[] options)=>
        Task.FromResult(Option(prompt,options,Game.Decide(prompt,options,this)));
    protected async Task<CardModel?> PickGenerated(string prompt,params string[] ids)
    {
        if(ids.Length==0)return null;
        int pick=await Choose(prompt,[..ids,"跳过"]);
        return pick<ids.Length?Game.Generated(ids[pick],false):null;
    }
    protected Task AddGenerated(CardModel card){Give(card);return Task.CompletedTask;}
    protected Task<CardModel?> Pick(string prompt,IEnumerable<CardModel> cards,bool optional=false,bool revealOrder=false)
    {
        var a=cards.ToArray();
        if(a.Length==0)return Task.FromResult<CardModel?>(null);
        // The engine auto-selects a single mandatory candidate without asking the selector.
        if(a.Length==1&&!optional)return Task.FromResult<CardModel?>(a[0]);
        bool trash=prompt.Contains("弃")||prompt.Contains("变成肉肉")||prompt.Contains("消耗");
        var options=a.Select(c=>c.Title).ToList();
        if(optional)options.Add("跳过");
        int best=Enumerable.Range(0,a.Length).MaxBy(i=>(trash?-1:1)*(a[i].Merit+(a[i].Up?2:0)));
        if(trash&&optional && a[best].Merit>10 && !prompt.Contains("肉肉")) best=a.Length;
        int slot=Option(prompt,[..options],best);
        return Task.FromResult(a.ElementAtOrDefault(slot));
    }
    protected Task Hit(int n,int times=1,Creature? target=null)
    {
        var foe=target??Target??Lowest;
        if(foe is {IsAlive:true})
        {
            int dmg=Math.Max(0,(int)((n+Me.Str)*(Me.Triple>0?3:1)*(this is KomoriKit {MoriAttack:true}?1.5:1)*(Me.Weak>0?.75:1)*(foe.Vul>0?1.5:1)));
            for(int i=0;i<times&&foe.IsAlive;i++)
            {
                foe.Damage(dmg);
                if(foe.Thorns>0)Me.Damage(foe.Thorns);
            }
        }
        return Task.CompletedTask;
    }
    protected Task Fixed(int n,Creature? target=null)
    {
        if((target??Aim) is {IsAlive:true} e && n>0)e.Damage(n);
        return Task.CompletedTask;
    }
    protected async Task Area(int n,int times=1){foreach(var e in Enemies)await Hit(n,times,e);}
    protected async Task Splash(int n){foreach(var e in Enemies)await Fixed(n,e);}
    protected Task FixedBlock(int n) { Me.Block+=n; return Task.CompletedTask; }
    protected Task Guard(int n,Creature? who=null)
    {
        Me.Block+=Math.Max(0,Playing==null?n:(int)((n+Me.Dex)*(Me.Frail>0?.75:1)));
        return Task.CompletedTask;
    }
    protected Task Mana(int n,Creature? who=null){Me.Energy+=n;return Task.CompletedTask;}
    protected Task Heal(int n,Creature? who=null)
    {
        Me.CurrentHp=Math.Min(MaxHP,HP+n);
        return this is RinKit r?r.OnHeal(n):Task.CompletedTask;
    }
    protected Task Lose(int n)
    {
        Me.CurrentHp=Math.Max(1,HP-n);
        return this is RinKit r?r.OnHeal(-n):Task.CompletedTask;
    }
    protected Task Spend(int n){Gold-=n;return Task.CompletedTask;}
    protected Task Earn(int n){Gold+=n;return Task.CompletedTask;}
    internal double buffs,build;
    protected Task Buff(string name,int n,Creature? who=null)
    {
        var e=who??Me;
        if(e!=Me&&e.Artifact>0){e.Artifact--;return Task.CompletedTask;}
        switch(name)
        {
            case "str":e.Str+=n;buffs+=n*(e==Me?7:-5);break;
            case "tempStr":e.Str+=n;break;
            case "dex":e.Dex+=n;buffs+=n*7;break;
            case "triple":e.Triple+=n;break;
            case "slippery":e.Slippery+=n;break;
            case "tempDex":e.Dex+=n;break;
            case "nextDraw":nextDraw+=n;break;
            case "nextBlock":nextBlock+=n;break;
            case "nextEnergy":nextEnergy+=n;break;
            // These recurring powers first activate outside this turn's search.
            case "demonForm":case "machineLearning":break;
            case "weak":e.Weak+=n;break;
            case "vulnerable":e.Vul+=n;break;
            case "artifact":e.Artifact+=n;buffs+=n*2;break;
            case "thorns":e.Thorns+=n;buffs+=n*4;break;
            case "plated":e.Plated+=n;buffs+=n*4;break;
            case "poison":e.Poison+=n;break;
            case "stun":e.Stun++;break;
            case "regen":buffs+=n*4;break;
        }
        return Task.CompletedTask;
    }
    protected bool Asleep(Creature? e)=>e?.Asleep==true;
    protected bool CanSleep(Creature? e)=>e is {IsAlive:true,Artifact:0,Asleep:false,CanSleep:true};
    protected Task Sleep(Creature e){if(CanSleep(e))e.Asleep=true;return Task.CompletedTask;}
    protected void QueueAllyAttack(Creature c,int n){}
    protected Task Draw(int n,Creature? who=null)
    {
        // Draw identities are unknown until the engine has executed the play.
        for(int i=0;i<n&&hand.Count<10;i++)
        {
            hand.Add(new CardModel{Type=CardType.Other,Merit=5,Title="?"});
            Me.Draws++;
        }
        return Task.CompletedTask;
    }
    void Give(CardModel c)=>(hand.Count<10?hand:discard).Add(c);
    protected Task Add(string id,int count=1,bool upgraded=false)
    {
        for(int i=0;i<count;i++)Give(Game.Generated(id,upgraded));
        return Task.CompletedTask;
    }
    protected Task Remove(CardModel c){hand.Remove(c);return Task.CompletedTask;}
    protected Task Move(CardModel c,int i){hand.Remove(c);hand.Insert(Math.Clamp(i,0,hand.Count),c);return Task.CompletedTask;}
    protected Task Keep(CardModel c){retained.Add(c);return Task.CompletedTask;}
    protected Task Toss(CardModel c){hand.Remove(c);discard.Add(c);return Task.CompletedTask;}
    protected Task Free(CardModel c){freeCards.Add(c);return Task.CompletedTask;}
    protected Task ToHand(CardModel c){discard.Remove(c);deck.Remove(c);Give(c);return Task.CompletedTask;}
    protected Task PutOnTop(CardModel c){discard.Remove(c);deck.Insert(0,c);return Task.CompletedTask;}
    protected void ReorderDeck(CardModel c,int i){}
}

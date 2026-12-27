using BaseLib.Utils.NodeFactories;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Localization;

namespace Tea;

public sealed class TeaFinale : CustomEncounterModel,ILocalizationProvider
{
    public TeaFinale():base(RoomType.Boss) {}
    public override bool HasScene=>false;
    public override bool IsValidForAct(ActModel act)=>false;
    public List<(string,string)> Localization=>[("title","太阳神帕里"),("loss","帕里收起画笔，天空重新亮了起来。")];
    public override IEnumerable<MonsterModel> AllPossibleMonsters=>[ModelDb.Monster<Paryi>(),ModelDb.Monster<Sketch>()];
    protected override IReadOnlyList<(MonsterModel,string?)> GenerateMonsters()=>[(ModelDb.Monster<Paryi>().ToMutable(),null)];
    public override string BossNodePath=>TeaCanvas.Map;
    public override string CustomRunHistoryIconPath=>BossNodePath+".png";
    public override string CustomRunHistoryIconOutlinePath=>BossNodePath+"_outline.png";
}

internal static class TeaCanvas
{
    static readonly Dictionary<string,Texture2D> art=[];
    // Keep map icons small and preserve each monster's original target bounds.
    // The four combat sprites share one RGBA texture in the mod assembly.
    static readonly AtlasTexture?[] figures=new AtlasTexture?[4];
    internal static Texture2D Frame(int index,Texture2D fallback)
    {
        if(figures[index] is {} frame && GodotObject.IsInstanceValid(frame))return frame;
        if(CardArt.Load("tea-finale") is not {} sheet || sheet.GetSize()!=new Vector2(1254,1254))return fallback;
        return figures[index]=new AtlasTexture {
            Atlas=sheet,Region=new Rect2(index%2*627,index/2*627,627,627),FilterClip=true
        };
    }
    internal static NCreatureVisuals Figure(int index,Texture2D fallback)
    {
        var body=NodeFactory<NCreatureVisuals>.CreateFromResource(fallback);
        var sprite=body.GetNode<Sprite2D>("%Visuals");
        sprite.Texture=Frame(index,fallback);
        sprite.Scale=Vector2.One*((float)fallback.GetWidth()/sprite.Texture.GetWidth());
        return body;
    }
    internal static string Map
    {
        get
        {
            const string path="res://TeaParty/invitation";
            Draw(path+".png",156,false);
            Draw(path+"_outline.png",162,false);
            return path;
        }
    }
    internal static Texture2D Draw(string name,int size,bool paper,bool solar=false)
    {
        if(art.TryGetValue(name,out var icon))return icon;
        // The sun disk unfurls into a sixteen-ray seal in phase two. No copied game image data.
        string motif=paper?"""
         <path fill="#d0ac86" d="M41 63L183 30L222 196L68 226Z"/>
         <path fill="#fff5d9" d="M66 26H180L208 54V210H66Z"/>
         <path fill="#d2bd9d" d="M180 26V54H208"/>
         <path stroke="#95667c" fill="none" stroke-width="7" d="M93 161C148 95 70 32 121 101Q140 80 150 59C176 26 164 102 159 119Q185 175 96 173M87 188L163 182"/>
         """ : """
         <path fill="#392442" d="M76 196L84 141L150 75L185 106L116 177ZM84 207L132 188L167 134L145 110L102 160Z"/>
         <path fill="#fff6d8" stroke="#301c34" stroke-width="5" d="M80 196L90 149L119 130L144 156L124 180Z"/>
         <path fill="none" stroke="#48243a" stroke-width="5" d="M80 196L112 164"/>
         <circle fill="#48243a" cx="112" cy="164" r="7"/>
         <path fill="#4d2451" d="M131 98Q154 8 172 39Q178 52 160 81Q214 41 214 74Q216 91 158 113Z"/>
         <path fill="#fff8ce" d="M60 78L66 99L80 105L66 110L60 131L54 110L37 105L54 99ZM188 130L192 146L204 150L192 155L188 170L182 155L171 150L182 146Z"/>
         """;
        if (!paper)
        {
            string rays=string.Concat(Enumerable.Range(0,16).Select(n=>
                $"<path transform='rotate({n*225/10}.{n%2*5} 128 128)' d='M116 61L128 10L140 61L128 52Z' fill='#ffe397' stroke='#992936' stroke-width='2'/>"));
            string sun=solar || size<200
                ? $"<circle cx='128' cy='128' r='124' fill='#501931'/><circle cx='128' cy='128' r='107' fill='#cf482e'/>{rays}<circle cx='128' cy='128' r='78' fill='#ffae32' stroke='#fff5a1' stroke-width='4'/><circle cx='128' cy='128' r='62' fill='#fff2ac'/>"
                : "<circle cx='128' cy='128' r='116' fill='#241735' stroke='#efbe82' stroke-width='4'/><circle cx='128' cy='128' r='99' fill='#693664' stroke='#d68092' stroke-width='2'/><circle cx='128' cy='128' r='74' fill='#edbe84'/>";
            motif=sun+motif;
        }
        return Icon(name,size,motif);
    }
    internal static Texture2D Icon(string name,int size,string motif)
    {
        if(art.TryGetValue(name,out var icon))return icon;
        using var img=new Image();
        var svg=$"<svg xmlns='http://www.w3.org/2000/svg' width='{size}' height='{size}' viewBox='0 0 256 256'>{motif}</svg>";
        if(img.LoadSvgFromString(svg)!=Error.Ok)throw new InvalidOperationException("Tea canvas");
        var tex=ImageTexture.CreateFromImage(img);
        tex.TakeOverPath(name);
        return art[name]=tex;
    }
}

public abstract class CanvasMonster : CustomMonsterModel, ILocalizationProvider
{
    public abstract List<(string,string)> Localization {get;}
    public override bool HasDeathSfx=>false;
    public override IEnumerable<string> AssetPaths=>base.AssetPaths.Where(path=>path!=VisualsPath);
    public override NCreatureVisuals CreateCustomVisuals() => this is Sketch
        ?NodeFactory<NCreatureVisuals>.CreateFromResource(TeaCanvas.Draw("res://TeaParty/paper.tres",184,true))
        :TeaCanvas.Figure(0,TeaCanvas.Draw("res://TeaParty/pen.tres",356,false));
    protected Task Strength(int n)=>PowerCmd.Apply<StrengthPower>(new BlockingPlayerChoiceContext(),Creature,n,Creature,null);
    protected Task Strike(int n,int times=1)=>DamageCmd.Attack(n).FromMonster(this).WithHitCount(times).WithNoAttackerAnim().WithHitFx("vfx/vfx_attack_slash").Execute(null);
}

public sealed class Sketch : CanvasMonster
{
    public override int MinInitialHp=>22;
    public override int MaxInitialHp=>22;
    public override List<(string,string)> Localization=>[("name","未完成的画稿"),("moves.WAIT_MOVE.title","等待完稿")];
    public override async Task AfterAddedToRoom()
    {
        await PowerCmd.Apply<MinionPower>(new BlockingPlayerChoiceContext(),Creature,1,Creature,null);
    }
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var hold=new MoveState("WAIT_MOVE",_=>Task.CompletedTask,new SleepIntent());
        hold.FollowUpState=hold;
        return new MonsterMoveStateMachine([hold],hold);
    }
}

public sealed class Paryi : CanvasMonster
{
    public override int MinInitialHp=>700;
    public override int MaxInitialHp=>700;
    public override List<(string,string)> Localization=>[("name","帕里"),("solar","太阳神帕里"),("moves.LINE_MOVE.title","画线"),("moves.COLOR_MOVE.title","上色"),
        ("moves.REVISE_MOVE.title","改稿"),("moves.DRAFT_MOVE.title","起稿"),("moves.FINISH_MOVE.title","完稿")];
    bool projection=true, solar, fewer, tax;
    Sprite2D? badge;
    public override LocString Title => solar ? L10NMonsterLookup(Id.Entry+".solar") : base.Title;
    public override NCreatureVisuals CreateCustomVisuals()
    {
        var visuals=base.CreateCustomVisuals();
        badge=visuals.GetNodeOrNull<Sprite2D>("%Visuals");
        return visuals;
    }
    internal string? WakeMove => solar ? "DRAFT_MOVE" : null;
    Creature? paper;
    string Character=>CombatState.Players.FirstOrDefault()?.Character is TeaHero h?h.Info.Key:"";
    bool HasPaper=>paper is {IsAlive:true} && CombatState.Enemies.Contains(paper);
    internal void ShowCounters(TeaCounterBar bar)
    {
        if(projection)bar.Show<TeaProjection>(Creature);
        if(!solar)return;
        bar.Show<TeaSolar>(Creature);
        if(!HasPaper)return;
        var penalty=Character switch {
            "Nano"=>"追加 4×2 伤害","Komori"=>"追加 6 伤害并获得 12 格挡","Rin"=>"回复 20 生命",
            "Aine"=>"使下回合手牌两端费用 +1","Oto"=>"获得 24 格挡","Uru"=>"追加 3×3 伤害",
            "Shiori"=>"使你下回合少抽 2 张",_=>"追加 6 伤害"
        };
        bar.Show<TeaDraft>(paper!,note:$"画稿仍在场时，帕里完稿将{penalty}。");
    }

    public override decimal ModifyDamageCap(Creature? target,ValueProp props,Creature? dealer,CardModel? cardSource,CardPlay? play)
        =>projection && target==Creature && CombatState.CurrentSide==CombatSide.Player ? 0 : decimal.MaxValue;
    public override Task AfterModifyingDamageAmount(CardModel? source)
    {
        projection=false;
        Hud.RefreshCounters();
        return Task.CompletedTask;
    }
    public override Task AfterSideTurnStart(CombatSide side,IReadOnlyList<Creature> participants,ICombatState state)
    {
        // Rolling a move happens during side setup. Force the new pattern only
        // after that roll, including after a stun during the phase transition.
        if(side==CombatSide.Player && solar && !Creature.IsStunned &&
           NextMove.Id is not ("DRAFT_MOVE" or "FINISH_MOVE") &&
           MoveStateMachine?.States["DRAFT_MOVE"] is MoveState draw)
            SetMoveImmediate(draw,true);
        return Task.CompletedTask;
    }
    public override decimal ModifyHandDraw(Player p,decimal n)=>fewer?Math.Max(0,n-2):n;
    public override Task AfterPlayerTurnStart(PlayerChoiceContext context,Player p)
    {
        if(tax && p.PlayerCombatState?.Hand.Cards is {Count:>0} hand)
        {
            foreach(var c in new[]{hand[0],hand[^1]}.Distinct())
                if(!c.EnergyCost.CostsX&&c.EnergyCost.GetResolved()>=0)c.EnergyCost.SetThisTurn(c.EnergyCost.GetResolved()+1);
        }
        fewer=tax=false;return Task.CompletedTask;
    }
    public override Task BeforeSideTurnStart(PlayerChoiceContext context,CombatSide side,IReadOnlyList<Creature> participants,ICombatState combat)
    {
        if(side==CombatSide.Player)
        {
            if(!solar && Creature.CurrentHp * 2 <= Creature.MaxHp)
            {
                solar=true;
                if(GodotObject.IsInstanceValid(badge))
                    badge!.Texture=TeaCanvas.Frame(1,TeaCanvas.Draw("res://TeaParty/sun.tres",356,false,true));
            }
            projection=!solar;
        }
        return Task.CompletedTask;
    }
    // Resolve an interrupted draft while the player still owns the turn.
    // BeforeSideTurnStart is too late: the enemy roster is already captured
    // and the detached sketch would still be asked to clear its block.
    public override Task BeforeSideTurnEnd(PlayerChoiceContext context,CombatSide side,IEnumerable<Creature> participants) =>
        side==CombatSide.Player && Creature.IsStunned && HasPaper ? ClearPaper() : Task.CompletedTask;
    async Task ClearPaper()
    {
        if(HasPaper)await CreatureCmd.Escape(paper!);
        paper=null;
    }
    async Task Revise(IReadOnlyList<Creature> _)
    {
        await CreatureCmd.GainBlock(Creature,22,ValueProp.Move,null);
        await Strike(18);await Strength(4);
    }
    async Task Draft(IReadOnlyList<Creature> _)
    {
        await Strike(22);
        if(Creature.IsDead || !CombatState.PlayerCreatures.Any(p=>p.IsAlive))return;
        await ClearPaper();
        paper=await CreatureCmd.Add(ModelDb.Monster<Sketch>().ToMutable(),CombatState);
    }
    async Task Finish(IReadOnlyList<Creature> _)
    {
        await Strike(38);
        if(Creature.IsDead || !CombatState.PlayerCreatures.Any(p=>p.IsAlive))return;
        if(HasPaper)
        {
            switch(Character)
            {
                case "Nano":await Strike(4,2);break;
                case "Komori":await Strike(6);await CreatureCmd.GainBlock(Creature,12,ValueProp.Move,null);break;
                case "Rin":await CreatureCmd.Heal(Creature,20);break;
                case "Aine":tax=true;break;
                case "Oto":await CreatureCmd.GainBlock(Creature,24,ValueProp.Move,null);break;
                case "Uru":await Strike(3,3);break;
                case "Shiori":fewer=true;break;
                default:await Strike(6);break;
            }
        }
        await ClearPaper();
        if(Creature.IsAlive)await Strength(4);
    }
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var line=new MoveState("LINE_MOVE",_=>Strike(22),new SingleAttackIntent(22));
        var color=new MoveState("COLOR_MOVE",_=>Strike(9,3),new MultiAttackIntent(9,3));
        var revise=new MoveState("REVISE_MOVE",Revise,new DefendIntent(),new SingleAttackIntent(18),new BuffIntent());
        var draft=new MoveState("DRAFT_MOVE",Draft,new SingleAttackIntent(22),new SummonIntent());
        var finish=new MoveState("FINISH_MOVE",Finish,new SingleAttackIntent(38),new BuffIntent());
        line.FollowUpState=color; color.FollowUpState=revise; revise.FollowUpState=line;
        draft.FollowUpState=finish;finish.FollowUpState=draft;
        return new MonsterMoveStateMachine([line,color,revise,draft,finish],line);
    }
}

global using BaseLib.Abstracts;
global using BaseLib.Utils;
global using MegaCrit.Sts2.Core.Commands;
global using MegaCrit.Sts2.Core.Entities.Cards;
global using MegaCrit.Sts2.Core.Entities.Creatures;
global using MegaCrit.Sts2.Core.Entities.Players;
global using MegaCrit.Sts2.Core.GameActions.Multiplayer;
global using MegaCrit.Sts2.Core.Models;
global using MegaCrit.Sts2.Core.ValueProps;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Entities.Characters;
using MegaCrit.Sts2.Core.Entities.Relics;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Tea;

[ModInitializer(nameof(Load))]
public static class TeaMain
{
    public static void Load()
    {
        new Harmony("local.slayspire.teaparty").PatchAll(typeof(TeaMain).Assembly);
        GD.Print($"[TeaParty] P塔高手 {typeof(TeaMain).Assembly.GetName().Version?.ToString(3)} · 全家福");
    }
}

public sealed class HeroData
{
    public string Key, Name, Color, Relic, Description;
    public int HP;
    internal Func<Kit> Factory;
    internal string Introduction => Key switch
    {
        "Nano" => "前蝠承伤，后蝠出击。两只牵丝蝠同时在场即可合奏，交替打出攻击与技能让它们回复生命。",
        "Komori" => "回到古守时获得临时敏捷。每次变身获得 1 点cup值，满 5 点获得《企鹅登场》。",
        "Rin" => "好胜的天使用生命酿酒。半血时进入莽宫莽形态。红酒能留到胜利回血，也能当场干杯。",
        "Aine" => "最左触发冷冻，最右触发炙热。用锅铲调整手牌顺序，让两种词条在同一回合触发，制造温差。",
        "Oto" => "想攒五千兆的龙女。存钱养鳞，花钱加购，也可以靠越打越强的零费龙爪解决对手。",
        "Uru" => "熊熊星的访客带着 MKK 来了。让宠物轮流出击，或把蓄满力的那只送出队列。",
        _ => "守夢人开战有 6 层困意，从第 2 回合起每回合加 2 层。3 层可释梦重击，9 层可让敌人入眠。"
    };
    internal HeroData(string key,string name,int hp,string color,string relic,string desc,Func<Kit> factory)
    {
        Key=key; Name=name; HP=hp; Color=color; Relic=relic; Description=desc; Factory=factory;
    }
    internal TeaCard Get(string id) => ModelDb.GetById<TeaCard>(ModelDb.GetId(typeof(TeaCard).Assembly.GetType($"Tea.{Key}{id}",true)!));
}

public abstract class TeaHero : PlaceholderCharacterModel
{
    public abstract HeroData Info { get; }
    public override MegaCrit.Sts2.Core.Nodes.Combat.NCreatureVisuals CreateCustomVisuals() =>
        BattleArt.Create(Info);
    // Compendium filters and dialogue bubbles read the two textures directly.
    public override string CustomIconTexturePath => TeaIcons.Compendium(Info,false);
    public override string CustomIconOutlineTexturePath => TeaIcons.Compendium(Info,true);
    public override Control CustomIcon {
        get {
            var icon=new TextureRect {
                Name="TeaGuestIcon",Texture=PortraitArt.Face(Info),
                TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter=Control.MouseFilterEnum.Ignore,Size=new Vector2(52,52)
            };
            icon.TreeEntered+=()=>icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center,
                Control.LayoutPresetMode.KeepSize);
            return icon;
        }
    }
    public override Color NameColor => new(Info.Color);
    public override CharacterGender Gender => CharacterGender.Feminine;
    public override int StartingHp => Info.HP;
    public override IEnumerable<CardModel> StartingDeck =>
        Enumerable.Repeat(Info.Get("B01"),4).Concat(Enumerable.Repeat(Info.Get("B02"),4)).Append(Info.Get("B03")).Append(Info.Get("B04"));
    public override List<(string,string)> Localization => new CharacterLoc(
        Info.Name, Info.Name, Info.Introduction, "她","她","她的","她的","红茶",
        "轮到你了。","先替我喝杯茶吧。","再来一局！","茶点钱够了。",Info.Name+"的牌",
        "加入"+Info.Name+"的牌。",("shortTitle",Info.Name),("bestiaryQuote","谁来挑战太阳神？"),("unlockText","加入茶会。"));
    public override bool AllowInVanillaRandomCharacterSelect => false;
}

public abstract class TeaPool : CustomCardPoolModel
{
    public abstract HeroData Info { get; }
    public override string Title => Info.Name;
    public override Color DeckEntryCardColor => new(Info.Color);
    public override Color ShaderColor => new(Info.Color);
    public override bool IsColorless => false;
    public override string EnergyColorName => "ironclad";
    public override bool SeenByDefault => true;
}
public abstract class TeaRelicPool : CustomRelicPoolModel { public override string EnergyColorName => "ironclad"; }
public abstract class TeaPotionPool : CustomPotionPoolModel { public override string EnergyColorName => "ironclad"; }

public sealed record Definition(HeroData Hero,string Id,string Name,int Cost,CardType Type,CardRarity Rarity,
    TargetType Target,string Text,string Upgrade,string Final,int Delta,CardKeyword[] Keywords);

public abstract class TeaCard : CustomCardModel
{
    public Definition D { get; }
    private readonly TeaPreview preview;
    // Non-zero only for the duration of an engine preview, never for resolution.
    internal int PreviewSegment { get; set; }
    protected TeaCard(Definition d) : base(Math.Max(0,d.Cost),d.Type,d.Rarity,d.Target,d.Rarity!=CardRarity.Token)
    {
        D=d;
        preview=new(d);
    }
    protected override IEnumerable<MegaCrit.Sts2.Core.Localization.DynamicVars.DynamicVar> CanonicalVars =>
        preview.Variables();
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        if(D.Hero.Key!="Rin" || D.Id is not ("U38" or "R26" or "R27")) return;
        int value=0;
        if(IsMutable && CombatState!=null && Owner?.PlayerCombatState!=null &&
           Kit.For(Owner,D.Hero) is RinKit rin)
            value=D.Id switch {
                "U38"=>rin.StrengthPerCopy,
                "R26"=>rin.VintageHeal(IsUpgraded),
                _=>rin.VolleyHits
            };
        description.Add("TeaRinValue",value);
    }
    protected override bool HasEnergyCostX => D.Cost<0;
    public override CardMultiplayerConstraint MultiplayerConstraint => D.Id[0]=='M' ? CardMultiplayerConstraint.MultiplayerOnly : CardMultiplayerConstraint.None;
    public override IEnumerable<CardKeyword> CanonicalKeywords => D.Keywords;
    protected override IEnumerable<string> ExtraRunAssetPaths => D.Hero.Key=="Komori" && D.Id=="R25"
        ? MegaCrit.Sts2.Core.Nodes.Vfx.Forms.NDemonFormVfx.AssetPaths : base.ExtraRunAssetPaths;
    protected override HashSet<CardTag> CanonicalTags => D.Id switch { "B01"=>[CardTag.Strike], "B02"=>[CardTag.Defend], "T01" or "T02" when D.Hero.Key=="Komori"=>[CardTag.Minion], _=>[] };
    public override bool GainsBlock => D.Text.Contains("格挡");
    public override bool CanBeGeneratedInCombat => D.Id[0] is 'C' or 'U' or 'R' or 'M';
    public override bool CanBeGeneratedByModifiers => CanBeGeneratedInCombat;
    public override Texture2D? CustomPortrait => TeaArt.Portrait(D.Hero.Key,D.Id,D.Hero.Color);
    public override IEnumerable<string> AllPortraitPaths => [];
    private (string Title,string Text)[] Hints =>
        HeroCatalog.Hints.GetValueOrDefault((D.Hero.Key,D.Id))??[];
    public override List<(string,string)> Localization
    {
        get
        {
            List<(string,string)> result=new CardLoc(D.Name,preview.Description);
            var tips=Hints;
            for(int i=0;i<tips.Length;i++)
            {
                result.Add(($"help{i}.title",tips[i].Title));
                result.Add(($"help{i}.description",tips[i].Text));
            }
            return result;
        }
    }
    protected override IEnumerable<IHoverTip> ExtraHoverTips
    {
        get
        {
            if(D.Hero.Key == "Komori" && D.Id == "T04")
            {
                yield return HoverTipFactory.FromPower<SlipperyPower>(3);
                yield return HoverTipFactory.FromPower<GigantificationPower>(1);
            }
            for(int i=0;i<Hints.Length;i++)
            {
                string loc=$"{Id.Entry}.help{i}.";
                yield return new HoverTip(new LocString("cards",loc+"title"),new LocString("cards",loc+"description"));
            }
        }
    }
    protected override void OnUpgrade()
    {
        preview.Upgrade(DynamicVars);
        if(D.Delta!=0) EnergyCost.UpgradeBy(D.Delta);
        if(D.Upgrade.Contains("移除消耗")) RemoveKeyword(CardKeyword.Exhaust);
        if(D.Upgrade.Contains("获得保留")) AddKeyword(CardKeyword.Retain);
    }
    // Use the game's normal hand highlights. Energy, play phase and selection
    // overlays remain the responsibility of NHandCardHolder.
    private CardCue CurrentCue
    {
        get
        {
            if(!IsMutable || CombatState==null || Owner?.PlayerCombatState==null) return CardCue.Normal;
            var kit=Kit.For(Owner,D.Hero);
            if(!kit.Can(D.Id,IsUpgraded)) return CardCue.Red;
            if(D.Target==TargetType.AnyAlly && !CombatState.Players.Any(p=>p!=Owner && p.Creature.IsAlive))
                return CardCue.Red;
            return kit.Cue(this);
        }
    }
    protected override bool ShouldGlowGoldInternal => CurrentCue==CardCue.Gold;
    protected override bool ShouldGlowRedInternal => CurrentCue==CardCue.Red;
    protected override bool IsPlayable => !IsMutable || CombatState==null || Kit.For(Owner,D.Hero).Can(D.Id,IsUpgraded);
    protected override Task OnPlay(PlayerChoiceContext ctx,CardPlay play) => Kit.For(play.Player,D.Hero).Resolve(ctx,play,D.Id);
}

// Capture hand position before the engine moves the played card into its Play pile.
[HarmonyPatch(typeof(CardPileCmd),nameof(CardPileCmd.AddDuringManualCardPlay))]
internal static class CapturePosition
{
    static void Prefix(CardModel __0) => Kit.Active(__0.Owner)?.SaveIndex(__0);
}

public abstract partial class TeaRelic : CustomRelicModel
{
    public abstract HeroData Info { get; }
    public override RelicRarity Rarity => RelicRarity.Starter;
    public override List<(string,string)> Localization => new RelicLoc(Info.Relic, Info.Description,
        "P塔高手 · "+Info.Name, ("glass",Info.Name+"的海玻璃"));
    public override string PackedIconPath => TeaIcons.Path(Info);
    protected override string PackedIconOutlinePath => TeaIcons.Path(Info);
    protected override string BigIconPath => TeaIcons.Path(Info);
    private Kit? Live => !IsMutable || !activeStarter ? null : Kit.Active(Owner);
    public override async Task BeforeCombatStart()
    {
        if (!ClaimStarter()) return;
        var k=Kit.Reset(Owner,Info);
        k.EnhancedStarter = this is RefinedTeaRelic;
        if (k is RinKit rin) rin.BindRing(this);
        await k.Start();
        Hud.Show(k);
    }
    public override async Task BeforeHandDraw(Player player,PlayerChoiceContext choiceContext,ICombatState state)
    {
        if (player!=Owner || Live is not { } k) return;
        k.Begin(choiceContext); await k.Turn(); Hud.Refresh(k);
    }
    public override async Task AfterPlayerTurnStart(PlayerChoiceContext choiceContext,Player player)
    {
        if(player!=Owner || Live is not { } k) return;
        k.Ctx=choiceContext; await k.Drawn(); k.IsInputTurn=true; Hud.Refresh(k);
    }
    public override async Task BeforeSideTurnEnd(PlayerChoiceContext choiceContext,CombatSide side,IEnumerable<Creature> participants)
    {
        if (side!=CombatSide.Player || Live is not { } k || !participants.Contains(Owner.Creature)) return;
        k.IsInputTurn=false; k.allyHits.Clear(); k.Ctx=choiceContext; await k.End(); Hud.Refresh(k);
    }
    public override Task BeforeCardPlayed(CardPlay cardPlay)
    {
        if(cardPlay.Player==Owner && Live is NanoKit nano)
            nano.BeginCard(cardPlay,cardPlay.Card.Type);
        return Task.CompletedTask;
    }
    public override async Task AfterCardPlayed(PlayerChoiceContext choiceContext,CardPlay cardPlay)
    {
        if(cardPlay.Player!=Owner || Live is not { } k) return;
        if(cardPlay.Card is not TeaCard tea || tea.D.Hero!=Info)
            await k.Resolve(choiceContext,cardPlay,"");
        Hud.Refresh(k);
    }
    public override async Task AfterCurrentHpChanged(Creature creature,decimal delta)
    {
        if (delta==0 || creature!=Owner.Creature || !CombatManager.Instance.IsInProgress || Live is not RinKit k) return;
        await k.OnHeal((int)delta);
        Hud.Refresh(k);
    }
    public override async Task AfterCombatVictory(CombatRoom room)
    {
        if (Live is not { } k) return;
        await k.Win();
        Hud.Close(k);
        activeStarter = false;
        Kit.Finish(Owner);
    }
    public override Task AfterCombatEnd(CombatRoom room) { Hud.Close(Live); return Task.CompletedTask; }
    public override bool TryModifyEnergyCostInCombat(CardModel card,decimal originalCost,out decimal modifiedCost)
    {
        modifiedCost=originalCost;
        if (!card.IsMutable || card.Owner!=Owner || Live is not {} k || originalCost<0) return false;
        if(k is NanoKit nano && originalCost>0 && nano.Cheaper(card)){modifiedCost=originalCost-1;return true;}
        if (card is not TeaCard c || c.D.Hero!=Info) return false;
        modifiedCost=k.Price(c.D.Id,(int)originalCost); return modifiedCost!=originalCost;
    }
    public override decimal ModifyDamageAdditive(Creature? target,decimal amount,ValueProp props,Creature? dealer,CardModel? cardSource,CardPlay? cardPlay)
    {
        if (dealer == null || cardSource?.Type != CardType.Attack || Live is not { } k) return 0;
        return k.allyHits.GetValueOrDefault(dealer);
    }
    public override Task AfterDamageGiven(PlayerChoiceContext ctx,Creature? dealer,DamageResult result,ValueProp props,Creature target,CardModel? source)
    {
        if (dealer != null && source?.Type == CardType.Attack && Live is { } k) k.allyHits.Remove(dealer);
        return Task.CompletedTask;
    }
    public override decimal ModifyHpLostBeforeOsty(Creature target,decimal amount,ValueProp props,Creature? dealer,CardModel? cardSource,DamagePreviewTiming timing)
    {
        if (target!=Owner.Creature || dealer?.IsMonster!=true || !props.HasFlag(ValueProp.Move) || Live is not NanoKit k) return amount;
        return k.Preview(amount,timing);
    }
    public override async Task AfterModifyingHpLostBeforeOsty()
    {
        if (Live is NanoKit k) { await k.Absorb(); Hud.Refresh(k); }
    }
}

// Use original in-memory textures instead of packing replacement game resources.
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect.NCharacterSelectButton),"Init")]
internal static class SelectionBadge
{
    [HarmonyPostfix]
    static void Apply(CharacterModel __0, TextureRect ____icon, TextureRect ____iconAdd)
    {
        if (__0 is not TeaHero h) return;
        var image=PortraitArt.Face(h.Info);
        ____icon.TextureFilter=____iconAdd.TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        ____icon.Texture=image;
        ____iconAdd.Texture=image;
    }
}

// The game normally looks up a distinct relic title for each character.
// Modded character IDs don't exist in its localization tables.
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Models.Relics.SeaGlass),"Title",MethodType.Getter)]
internal static class TeaGlassTitle
{
    static void Postfix(MegaCrit.Sts2.Core.Models.Relics.SeaGlass __instance,
        ref MegaCrit.Sts2.Core.Localization.LocString __result)
    {
        if(__instance.CharacterId is {} id && ModelDb.GetById<CharacterModel>(id) is TeaHero hero)
            __result=new("relics",hero.StartingRelics[0].Id.Entry+".glass");
    }
}

// Foreign random rewards may offer self-contained effects. A player without
// the source relic has no turn hooks for a foreign counter, position or power.
[HarmonyPatch(typeof(CardModel),nameof(CardModel.IsAllowedInRun))]
internal static class CrossColorRewards
{
    [HarmonyPostfix]
    static void Filter(CardModel __instance,IRunState __0,ref bool __result)
    {
        if(!__result || __instance is not TeaCard c || __0.Players.Count!=1) return;
        var d=c.D;
        if(__0.Players[0].Character is TeaHero own && own.Info==d.Hero) return;
        // Sea Glass asks for FIVE distinct cards from EACH rarity of one
        // foreign character. Keep several valid choices in reserve. Every
        // entry below has a useful effect without its owner's starter hooks.
        __result=(d.Hero.Key,d.Id) switch {
            ("Nano","C02" or "C08" or "C09" or "U01" or "U03" or "U11" or "U15" or "U22"
                or "R02" or "R05" or "R07" or "R13" or "R14")=>true,
            ("Komori","C03" or "C10" or "U03" or "U08" or "U09" or "U11" or "U25"
                or "R02" or "R03" or "R04" or "R05" or "R07" or "R11" or "R13")=>true,
            ("Rin","C01" or "C02" or "C04" or "C12" or "U01" or "U10" or "U11"
                or "R01" or "R04" or "R07" or "R09" or "R12" or "R15")=>true,
            ("Aine","C02" or "C06" or "C07" or "C12" or "C17" or "C19" or "U07" or "U14"
                or "R04" or "R05" or "R06" or "R11" or "R12" or "R13" or "R14")=>true,
            ("Oto","C01" or "C02" or "C03" or "C05" or "C10" or "C14" or "U01" or "U02" or "U03" or "U10"
                or "R02" or "R03" or "R04" or "R08" or "R09" or "R11" or "R14" or "R15" or "R16")=>true,
            ("Uru","C03" or "C05" or "C06" or "C11" or "C12" or "C17" or "C20"
                or "U02" or "U03" or "U06" or "U07" or "U10" or "U11" or "U20"
                or "R01" or "R02" or "R04" or "R05" or "R07" or "R08")=>true,
            ("Shiori","C01" or "C05" or "C08" or "C09" or "C14" or "C17" or "C19" or "C20"
                or "U02" or "U05" or "U06" or "U08" or "U11" or "U12"
                or "R02" or "R05" or "R07" or "R08" or "R13" or "R15")=>true,
            ("Nano","C20" or "U09" or "U23" or "U24" or "U26") or ("Aine","C18")=>false,
            _=>d.Type!=CardType.Power && HeroCatalog.Tags[(d.Hero.Key,d.Id)]=="通用"
        };
    }
}

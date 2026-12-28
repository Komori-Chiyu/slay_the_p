using BaseLib.Utils.NodeFactories;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.MonsterMoves.Intents;
using MegaCrit.Sts2.Core.MonsterMoves.MonsterMoveStateMachine;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Tea;

// Append only after the Architect's invitation. Keep the initial room sets
// intact, including the two original bosses in act 3 on ascension 10.
internal static class TeaRoute
{
    public static bool Available(Player p) =>
        p.RunState is RunState s && s.GameMode==GameMode.Standard &&
        s.Players.Any(player=>player.Character is TeaHero) &&
        s.CurrentActIndex<3 && s.Acts.Count==3 && !Joined(p);
    public static bool Joined(Player p) =>
        p.RunState.Acts.Any() && (p.RunState.Acts[^1] is TeaAct ||
            (p.RunState.Acts[^1].SecondBossEncounter??p.RunState.Acts[^1].BossEncounter) is TeaFinale);
    public static void Join(Player p)
    {
        if(!Available(p)) return;
        var state=(RunState)p.RunState;
        var act=ModelDb.Act<TeaAct>().ToMutable();
        act.SetRooms(new RoomSet {
            Boss=ModelDb.Encounter<TeaFinale>(),
            eliteEncounters={ ModelDb.Encounter<TeaGate>() }
        });
        // The game can use an array here for new runs and a list after loading.
        AccessTools.PropertySetter(typeof(RunState),nameof(RunState.Acts))
            .Invoke(state,[state.Acts.Append(act).ToList()]);
    }
}

// No automatic registration in the random act pool. Other characters and
// players who decline the invitation retain the normal ending.
public sealed class TeaAct : CustomActModel, ILocalizationProvider
{
    public TeaAct():base(4,false) {}
    public List<(string,string)> Localization=>new ActLoc("云上茶会",
        ("end.title","结束旅程"),
        ("invite.title","参加茶会"),
        ("invite.description","进入第四幕，挑战太阳神帕里。"));
    public override IEnumerable<AncientEventModel> AllAncients=>[];
    public override IEnumerable<EventModel> AllEvents=>[];
    public override IEnumerable<EncounterModel> GenerateAllEncounters()=>
        [ModelDb.Encounter<TeaGate>(),ModelDb.Encounter<TeaFinale>()];
    protected override int BaseNumberOfRooms=>2;
    protected override string CustomMapTopBgPath=>ModelDb.Act<Glory>().MapTopBgPath;
    protected override string CustomMapMidBgPath=>ModelDb.Act<Glory>().MapMidBgPath;
    protected override string CustomMapBotBgPath=>ModelDb.Act<Glory>().MapBotBgPath;
    protected override string CustomRestSiteBackgroundPath=>ModelDb.Act<Glory>().RestSiteBackgroundPath;
    public override Color MapBgColor=>new("dba875");
    public override Color MapTraveledColor=>new("552340");
    public override Color MapUntraveledColor=>new("93634a");
    protected override ActMap CustomCreateMap(RunState runState,bool replaceTreasureWithElites)=>new TeaMap();
}

internal sealed class TeaMap : ActMap
{
    static MapPoint Point(int row,MapPointType type)=>new(3,row){PointType=type,CanBeModified=false};
    protected override MapPoint?[,] Grid {get;}=new MapPoint?[7,3];
    public override MapPoint StartingMapPoint {get;}=Point(0,MapPointType.RestSite);
    public override MapPoint BossMapPoint {get;}=Point(3,MapPointType.Boss);
    internal TeaMap()
    {
        var shop=Grid[3,1]=Point(1,MapPointType.Shop);
        var gate=Grid[3,2]=Point(2,MapPointType.Elite);
        startMapPoints.Add(shop);
        StartingMapPoint.AddChildPoint(shop);
        shop.AddChildPoint(gate);
        gate.AddChildPoint(BossMapPoint);
    }
}

// Lay out the short epilogue before the first dotted path is drawn. The
// four native nodes keep their focus links, hit boxes and save coordinates.
// Check the act rather than the map type since a reload uses SavedActMap.
[HarmonyPatch(typeof(NMapScreen),"DrawPaths")]
internal static class TeaMapLayout
{
    static void Prefix(RunState ____runState, Dictionary<MapCoord,NMapPoint> ____mapPointDictionary,
        Control ____points)
    {
        if(____runState.Act is not TeaAct)return;
        var center=____points.Size/2;
        foreach(var (coord,node) in ____mapPointDictionary)
        {
            var offset=coord.row switch {
                0=>new Vector2(-82,875),
                1=>new Vector2(76,688),
                2=>new Vector2(-116,484),
                _=>new Vector2(8,287)
            };
            if(node is NBossMapPoint)node.Scale=Vector2.One*.55f;
            node.Position=center+offset-node.PivotOffset;
        }
    }
}

[HarmonyPatch(typeof(NMapScreen),"GetRowScrollPos")]
internal static class TeaMapFocus
{
    static void Postfix(RunState ____runState,ref float __result)
    {
        if(____runState.Act is TeaAct)__result=-600f;
    }
}

// The native JSON writer omits empty collections, but RoomSet.FromSave
// enumerates them unconditionally. The short act deliberately contains no
// random events or normal encounters. Preserve those empty pools on reload.
[HarmonyPatch(typeof(RoomSet),nameof(RoomSet.FromSave))]
internal static class TeaSavedRooms
{
    static void Prefix(MegaCrit.Sts2.Core.Saves.Runs.SerializableRoomSet __0)
    {
        if(__0.BossId!=ModelDb.Encounter<TeaFinale>().Id)return;
        __0.EventIds??=[];
        __0.NormalEncounterIds??=[];
    }
}

public sealed class TeaGate : CustomEncounterModel, ILocalizationProvider
{
    public TeaGate():base(RoomType.Elite) {}
    public override bool HasScene=>false;
    public override bool IsValidForAct(ActModel act)=>false;
    public List<(string,string)> Localization=>[("title","裁纸刀与调色盘"),("loss","一张没画完的请柬飘出了窗外。")];
    public override IEnumerable<MonsterModel> AllPossibleMonsters=>[ModelDb.Monster<PaperKnife>(),ModelDb.Monster<Palette>()];
    protected override IReadOnlyList<(MonsterModel,string?)> GenerateMonsters()=>
        [(ModelDb.Monster<PaperKnife>().ToMutable(),null),(ModelDb.Monster<Palette>().ToMutable(),null)];
}

public sealed class PaperKnife : CanvasMonster
{
    public override int MinInitialHp=>185;
    public override int MaxInitialHp=>185;
    public override List<(string,string)> Localization=>[("name","裁纸刀"),("moves.SLICE_MOVE.title","裁边"),
        ("moves.FOLD_MOVE.title","折线"),("moves.PRESS_MOVE.title","压裁")];
    public override NCreatureVisuals CreateCustomVisuals()=>TeaCanvas.Figure(2,
        TeaCanvas.Icon("res://TeaParty/knife.tres",282,"""
        <circle cx="128" cy="128" r="112" fill="#301529" stroke="#ec9658" stroke-width="6"/>
        <path d="M67 58H167L206 97V208H67Z" fill="#ffedce" stroke="#cf774b" stroke-width="6"/>
        <path d="M167 58V97H206" fill="#e2b37a"/>
        <path d="M84 86V187M105 86V187M127 86V187" fill="none" stroke="#dc9276" stroke-dasharray="7 5" stroke-width="3"/>
        <path d="M34 218L173 66L194 85L80 212Z" fill="#71869e" stroke="#221129" stroke-width="6"/>
        <path d="M40 214L168 75L175 84L64 210Z" fill="#c5ebde"/>
        <path d="M138 99L197 28Q208 18 225 35Q237 47 223 63L165 125Z" fill="#9b2746" stroke="#341126" stroke-width="6"/>
        <circle cx="202" cy="52" r="7" fill="#ffd688"/>
        """));
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var slice=new MoveState("SLICE_MOVE",_=>Strike(11,2),new MultiAttackIntent(11,2));
        var fold=new MoveState("FOLD_MOVE",async _=>{
            await CreatureCmd.GainBlock(Creature,10,ValueProp.Move,null);
            await Strike(13);await Strength(2);
        },new DefendIntent(),new SingleAttackIntent(13),new BuffIntent());
        var press=new MoveState("PRESS_MOVE",_=>Strike(28),new SingleAttackIntent(28));
        slice.FollowUpState=fold; fold.FollowUpState=press; press.FollowUpState=slice;
        return new MonsterMoveStateMachine([slice,fold,press],slice);
    }
}

public sealed class Palette : CanvasMonster
{
    public override int MinInitialHp=>165;
    public override int MaxInitialHp=>165;
    public override List<(string,string)> Localization=>[("name","调色盘"),("moves.PRIME_MOVE.title","打底"),
        ("moves.PAINT_MOVE.title","泼彩"),("moves.GILD_MOVE.title","描金")];
    public override NCreatureVisuals CreateCustomVisuals()=>TeaCanvas.Figure(3,
        TeaCanvas.Icon("res://TeaParty/palette.tres",276,"""
        <circle cx="128" cy="128" r="112" fill="#182b46" stroke="#7ad1c8" stroke-width="6"/>
        <path d="M52 186C11 135 56 51 129 44C197 38 233 96 212 147C193 181 169 165 152 151C115 126 92 172 123 188C156 204 93 238 52 186Z" fill="#f4c77d" stroke="#854b42" stroke-width="6"/>
        <circle cx="73" cy="154" r="17" fill="#a94d91"/><circle cx="81" cy="108" r="18" fill="#3d86b1"/>
        <circle cx="120" cy="80" r="17" fill="#48a57c"/><circle cx="165" cy="82" r="16" fill="#fff494"/>
        <circle cx="185" cy="124" r="19" fill="#cf4656"/><circle cx="95" cy="187" r="9" fill="#291b2f"/>
        <path d="M29 96L36 75L56 69L36 63L29 42L23 63L3 69L23 75Z" fill="#fff3bc"/>
        """));
    protected override MonsterMoveStateMachine GenerateMoveStateMachine()
    {
        var prime=new MoveState("PRIME_MOVE",async _=>{
            foreach(var ally in CombatState.Enemies.Where(c=>c.IsAlive).ToArray())
                await CreatureCmd.GainBlock(ally,16,ValueProp.Move,null);
        },new DefendIntent());
        var paint=new MoveState("PAINT_MOVE",_=>Strike(9,3),new MultiAttackIntent(9,3));
        var gild=new MoveState("GILD_MOVE",async _=>{
            await Strike(8);
            foreach(var ally in CombatState.Enemies.Where(c=>c.IsAlive).ToArray())
                await PowerCmd.Apply<StrengthPower>(new BlockingPlayerChoiceContext(),ally,2,Creature,null);
        },new SingleAttackIntent(8),new BuffIntent());
        prime.FollowUpState=paint; paint.FollowUpState=gild; gild.FollowUpState=prime;
        return new MonsterMoveStateMachine([prime,paint,gild],prime);
    }
}

// v0.115's camp character selects an animation from the three vanilla
// backdrops. Reuse the matching campsite animation only for our own map,
// without ever changing the act index seen by saves or gameplay hooks.
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Nodes.RestSite.NRestSiteCharacter),"_Ready")]
internal static class TeaCamp
{
    static int BackgroundIndex(IRunState state)=>state.Act is TeaAct ? 2 : state.CurrentActIndex;
    [HarmonyTranspiler]
    static IEnumerable<CodeInstruction> UseCampBackground(IEnumerable<CodeInstruction> code)
    {
        var index=AccessTools.PropertyGetter(typeof(IRunState),nameof(IRunState.CurrentActIndex));
        var background=AccessTools.Method(typeof(TeaCamp),nameof(BackgroundIndex));
        foreach(var line in code)
        {
            if(line.Calls(index))
            {
                line.opcode=System.Reflection.Emit.OpCodes.Call;
                line.operand=background;
            }
            yield return line;
        }
    }
}

// Dynamic map art is an ImageTexture. The top bar and run history request
// CompressedTexture2D even though their TextureRects accept either format.
[HarmonyPatch]
internal static class TeaRoomIcon
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        yield return AccessTools.Method(typeof(MegaCrit.sts2.Core.Nodes.TopBar.NTopBarRoomIcon),"UpdateIcon");
        yield return AccessTools.Method(typeof(MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen.NMapPointHistoryEntry),"_Ready");
    }
    static Texture2D LoadIcon(MegaCrit.Sts2.Core.Assets.AssetCache cache,string path)
        =>path.StartsWith("res://TeaParty/",StringComparison.Ordinal)
            ?cache.GetTexture2D(path):cache.GetCompressedTexture2D(path);
    [HarmonyTranspiler]
    static IEnumerable<CodeInstruction> AllowDynamicIcon(IEnumerable<CodeInstruction> code)
    {
        var get=AccessTools.Method(typeof(MegaCrit.Sts2.Core.Assets.AssetCache),"GetCompressedTexture2D");
        var getIcon=AccessTools.Method(typeof(TeaRoomIcon),nameof(LoadIcon));
        foreach(var line in code)
        {
            if(line.Calls(get))
            {
                line.opcode=System.Reflection.Emit.OpCodes.Call;
                line.operand=getIcon;
            }
            yield return line;
        }
    }
}

// Ordinary acts heal through their Ancient instead of RunManager. This short
// route starts at a camp, so carry over the native inter-act recovery once,
// even if an event removed the starter. Loading a room doesn't fire this hook.
[HarmonyPatch(typeof(MegaCrit.Sts2.Core.Hooks.Hook),nameof(MegaCrit.Sts2.Core.Hooks.Hook.BeforeActEntered))]
internal static class TeaArrival
{
    [HarmonyPostfix]
    static void Arrive(IRunState __0,ref Task __result)
    {
        if(__0.Act is TeaAct)__result=Recover(__result,__0);
    }
    static async Task Recover(Task pending,IRunState run)
    {
        await pending;
        bool weary=RunManager.Instance.HasAscension(MegaCrit.Sts2.Core.Entities.Ascension.AscensionLevel.WearyTraveler);
        foreach(var player in run.Players)
        {
            var guest=player.Creature;
            if(guest.IsDead || guest.CurrentHp>=guest.MaxHp)continue;
            await CreatureCmd.Heal(guest,(guest.MaxHp-guest.CurrentHp)*(weary?.8m:1m),playAnim:false);
        }
    }
}

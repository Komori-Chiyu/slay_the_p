using MegaCrit.Sts2.Core.Events.Custom.CrystalSphereEvent;
using MegaCrit.Sts2.Core.Nodes.Events.Custom.CrystalSphere;
using HarmonyLib;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Monsters;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.TestSupport;
using System.Text.Json;
using System.Text.Encodings.Web;
using Tea;

internal sealed partial class Campaign
{
    readonly List<object> path=[],fights=[],decisions=[];
    readonly Dictionary<string,int> played=new(),commands=new();
    readonly List<int> finishes=[];
    int? formed,formedAct,firstCombo;
    readonly HashSet<string> fightRoutes=[];
    readonly List<int> combos=[],signals=[],linked=[];
    readonly HashSet<string> fightIds=[];
    int paryiStart,paryiHp,paryiTurns,paryiMax,gateStart,gateEnd;
    bool reachedSolar;
    // For the final battle only. A list holds each player's turn in order.
    // Record the opening snapshot before potion use and the actual actions,
    // never the hypothetical hands or discarded branches of the search.
    sealed record FinaleTurn(int turn,int hp,int block,int enemy,int enemyBlock,
        bool solar,string? intent,int paper,List<string> actions)
    {
        public int? paperAtEnd {get;set;}
        public bool interrupted {get;set;}
    }
    readonly List<FinaleTurn> finale=[];
    string[] Deck()=>p.Deck.Cards.Select(c=>Key(c)+(c.IsUpgraded?"+":"")).ToArray();
    bool Built()
    {
        var cards=p.Deck.Cards.Select(Key).Where(Tagged).ToList();
        return cards.Count>=4 && cards.Distinct().Count()>=3 && cards.Any(route.Setup.Contains) && cards.Any(route.Payoff.Contains);
    }
    void NoteFormation()
    {
        if(formed!=null||!Built())return;
        formed=floor;formedAct=act;
    }
    void NotePlay(CardModel? card,int button)
    {
        if(card!=null)
        {
            var k=Key(card);
            played[k]=played.GetValueOrDefault(k)+1;
            fightIds.Add(k);
            if(Tagged(k))fightRoutes.Add(k);
        }
        else if(button>=0)
        {
            string k="button"+button;
            commands[k]=commands.GetValueOrDefault(k)+1;
        }
    }
    void NoteChoice(string prompt,string option)
    {
        string name=prompt.StartsWith("加购")&&option!="不加购"?"purchase":
            option.StartsWith("清空")?(option.Contains("入眠")?"sleep":"spend"):
            prompt.StartsWith("指挥肉肉")? "command":
            prompt.StartsWith("冷藏")&&option!="跳过"?"retain":
            prompt.StartsWith("牵丝")?"thread":"";
        if(name!="")commands[name]=commands.GetValueOrDefault(name)+1;
    }
    static readonly JsonSerializerOptions Json=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};
    void Result(bool won)
    {
        string? last=run.CurrentRoom?.ModelId?.Entry;
        var info=new{hero=hero.Info.Key,plan,seed,won,act,floor,hp,max=self.MaxHp,gold=p.Gold,last,
            opening=run.Acts[0].Id.Entry,ascension=run.AscensionLevel,secondBoss=run.Acts[2].SecondBossEncounter?.Id.Entry,
            bosses=run.Acts.Take(3).Select(a=>a.BossEncounter.Id.Entry),finishes,formed,formedAct,firstCombo,combos,signals,linked,built=Built(),gateStart,gateEnd,
            paryiStart,paryiHp,paryiTurns,paryiMax,reachedSolar,finale,deck=Deck(),
            relics=p.Relics.Select(r=>r.Id.Entry),potionCount,played,commands,fights,path,offers,shops,decisions};
        string message=JsonSerializer.Serialize(info,Json);
        if(System.Environment.GetEnvironmentVariable("TEA_OUTPUT") is {} file)
            File.AppendAllText(file,message+"\n");
        Godot.GD.Print($"TEARESULT {hero.Info.Key} {plan} {seed} act={act} floor={floor} formed={formed} hp={hp} last={last} enemy={paryiHp} won={won}");
    }

    // v0.115.0's Soul Nexus death event unconditionally changes a Spine
    // animation through NCombatRoom. No combat node exists in the test scene.
    [HarmonyPatch(typeof(SoulNexus),"AfterDeath")]
    static class HeadlessAnimation
    {
        [HarmonyPrefix]
        static bool Ready()=>Current==null || !TestMode.IsOn || NCombatRoom.Instance!=null;
    }
}

// These methods use LocalContext.IsMe solely to guard screen operations.
// A model-only run has no event portrait. Keep choices, RNG, cards and rewards.
[HarmonyPatch]
internal static class HeadlessPortraits
{
    static IEnumerable<System.Reflection.MethodBase> TargetMethods()
    {
        var t=typeof(MegaCrit.Sts2.Core.Models.Events.Trial);
        yield return AccessTools.Method(t,"Accept");
        yield return AccessTools.Method(t,"AddVfxAnchoredToPortrait");
        yield return AccessTools.Method(typeof(MegaCrit.Sts2.Core.Models.Events.WaterfallOfObviousSecrets),"EnterWaterfall");
    }
    static bool ShowPortrait(MegaCrit.Sts2.Core.Entities.Players.Player? p)=>
        !TestMode.IsOn && MegaCrit.Sts2.Core.Context.LocalContext.IsMe(p);
    [HarmonyTranspiler]
    static IEnumerable<CodeInstruction> NoPortraitInModelTest(IEnumerable<CodeInstruction> body)
    {
        var local=AccessTools.Method(typeof(MegaCrit.Sts2.Core.Context.LocalContext),"IsMe",[typeof(MegaCrit.Sts2.Core.Entities.Players.Player)]);
        var visual=AccessTools.Method(typeof(HeadlessPortraits),nameof(ShowPortrait));
        foreach(var line in body)
        {
            if(line.Calls(local))line.operand=visual;
            yield return line;
        }
    }
}

// Provide the input the overlay would have provided. Do not inspect the
// invisible contents of cells. The engine still charges the price, controls
// the number of clicks, reveals the objects, and settles rewards.
[HarmonyPatch(typeof(NCrystalSphereScreen),nameof(NCrystalSphereScreen.ShowScreen))]
internal static class HeadlessCrystal
{
    [HarmonyPrefix]
    static bool Play(CrystalSphereMinigame __0)
    {
        if(!TestMode.IsOn)return true;
        foreach(var (x,y) in new[]{(5,5),(2,5),(8,5),(5,2),(5,8),(2,2)})
        {
            if(__0.IsFinished)break;
            __0.CellClicked(__0.cells[x,y]).GetAwaiter().GetResult();
        }
        if(!__0.IsFinished)throw new Exception("crystal board still active");
        return false;
    }
}

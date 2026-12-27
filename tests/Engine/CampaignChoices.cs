using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Rooms;
using Tea;
using System.Reflection;

internal sealed partial class Campaign
{
    internal string Route=>plan;
    internal HeroData Info=>hero.Info;
    internal bool Hard=>run.CurrentRoom?.RoomType is RoomType.Boss or RoomType.Elite;
    static Type KitType=>typeof(TeaHero).Assembly.GetType("Tea.Kit")!;
    static object LiveKit(Player p)=>AccessTools.Method(KitType,"Active").Invoke(null,[p])??throw new Exception("missing starter");
    Queue<int> intents=[];
    internal TeaForecast.CardModel Generated(string id,bool up)=>new() {
        Id=id,Up=up,Title=id,Type=id is "T02" or "B03"?TeaForecast.CardType.Skill:TeaForecast.CardType.Attack,
        Select=id is not ("T02" or "B03"),Exhaust=id[0]=='T',Playable=true,Merit=9,EnergyCost=new(0)};
    internal int Decide(string title,string[] options,TeaForecast.Kit? k)
    {
        if(title.StartsWith("牵丝"))return options.Length>1 && (options[1].Contains("召回") || plan=="养蝠")?1:0;
        if(title.StartsWith("只剩") || title.StartsWith("移到哪"))return plan=="冷藏"?0:1;
        if(title.StartsWith("加购"))return plan=="花钱"||p.Gold>180?1:0;
        if(title.Contains("层困意"))return plan=="持续"?0:1;
        if(title.Contains("MKK")||title.Contains("宠物罐头"))return plan=="蓄力"?2:0;
        if(title.Contains("肉肉")&&title.Contains("选择一张"))return options.Length>1?0:options.Length-1;
        if(title.Contains("换位"))return 0;
        if(title.Contains("零费")||title.Contains("龙爪"))
        {
            int i=Array.FindIndex(options,x=>x.Contains("龙爪"));
            if(i>=0)return i;
        }
        return 0;
    }
    // Only the isolated probe has this patch. It supplies choices for the same
    // prompts a player sees in the combat panel, which has no nodes in TestMode.
    [HarmonyPatch]
    internal static class Prompt
    {
        static MethodBase TargetMethod()=>AccessTools.Method(typeof(TeaHero).Assembly.GetType("Tea.Hud"),"Choose");
        [HarmonyPrefix]
        static bool Select(string __1,string[] __2,ref Task<int> __result)
        {
            if(Current==null)return true;
            var choice=Current.intents.TryDequeue(out int intent)?intent:Current.Decide(__1,__2,null);
            choice=Math.Clamp(choice,0,__2.Length-1);
            Log($"choose {__1} => {__2[choice]}");
            Current.NoteChoice(__1,__2[choice]);
            __result=Task.FromResult(choice);
            return false;
        }
    }
}

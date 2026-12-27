using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Localization;

namespace Tea;

[HarmonyPatch(typeof(AncientDialogueSet),nameof(AncientDialogueSet.PopulateLocKeys))]
internal static class AncientTalk
{
    static LocManager? registered;

    // BaseLib discovers character dialogue in its own prefix on this method.
    // Supply the text first and leave visit selection and the event to the game.
    [HarmonyPrefix,HarmonyPriority(Priority.First)]
    static void Register(string ancientEntry)
    {
        var loc=LocManager.Instance;
        if(registered==loc || !AncientLines.All.Any(row=>
            row.Ancient.Equals(ancientEntry,StringComparison.OrdinalIgnoreCase))) return;

        var heroes=ModelDb.AllCharacters.OfType<TeaHero>().ToDictionary(h=>h.Info.Key,h=>h.Id.Entry);
        var text=new Dictionary<string,string>();
        foreach(var pair in AncientLines.All.GroupBy(row=>(row.Ancient,row.Hero)))
        {
            if(!heroes.TryGetValue(pair.Key.Hero,out var heroEntry)) continue;
            var prefix=AncientDialogueUtil.BaseLocKey(pair.Key.Ancient.ToUpperInvariant(),heroEntry);
            int index=0;
            foreach(var (_,_,lines) in pair)
            {
                // BaseLib assigns visits 0 and 1 to the first two exchanges.
                // The r suffix on every line also enables the game's repeat pool.
                for(int i=0;i<lines.Length;i++)
                {
                    var key=$"{prefix}{index}-{i}r.";
                    bool ancient=i%2==0;
                    text[key+(ancient?"ancient":"char")]=lines[i];
                    if(i+1<lines.Length) text[key+"next"]=ancient?"回应":"继续";
                }
                index++;
            }
        }

        // The dialogue sets are cached, but switching languages replaces the table.
        void Merge()=>loc.GetTable("ancients").MergeWith(text);
        Merge();
        loc.SubscribeToLocaleChange(Merge);
        registered=loc;
    }
}

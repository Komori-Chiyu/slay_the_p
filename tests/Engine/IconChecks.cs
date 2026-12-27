using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Assets;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Relics;
using Tea;

public static partial class Probe
{
    static async Task CheckIcons(List<TeaHero> heroes)
    {
        var assembly=typeof(TeaHero).Assembly;
        var powers=assembly.GetTypes().Where(t=>!t.IsAbstract &&
            (t.IsSubclassOf(typeof(TeaCounter)) || t.IsSubclassOf(typeof(TeaStance))))
            .Select(t=>ModelDb.GetById<PowerModel>(ModelDb.GetId(t))).ToArray();
        Check(powers.Length==35,"missing status models");
        var cache=new AssetCache();
        var filters=AccessTools.TypeByName("BaseLib.Patches.UI.CustomPoolFilters");
        var create=AccessTools.Method(filters,"GenerateFilter");
        var orobas=ModelDb.Relic<TouchOfOrobas>();
        foreach(var h in heroes)
        {
            var original=h.StartingRelics.Single();
            var upgrade=orobas.GetUpgradedStarterRelic(original);
            Check(upgrade is RefinedTeaRelic refined && refined.Info==h.Info,"Orobas "+h.Info.Key);
            GD.Print($"TEATEST upgrade {orobas.Title.GetFormattedText()} {h.Info.Key} {upgrade.Title.GetFormattedText()}");
        }
        for(int pass=1;pass<=2;pass++)
        {
            HashSet<Texture2D> used=[];
            void VerifyTexture(Texture2D tex,int size,string key)
            {
                Check(tex is AtlasTexture atlas && GodotObject.IsInstanceValid(atlas) &&
                    GodotObject.IsInstanceValid(atlas.Atlas) && atlas.GetSize()==new Vector2(size,size) &&
                    atlas.Atlas.GetSize()==atlas.GetSize() && atlas.ResourcePath.StartsWith("res://TeaParty/"),
                    $"invalid texture {key} on pass {pass} {tex?.ResourcePath}");
                Check(used.Add(tex!),"reused icon "+key);
                Check(cache.GetTexture2D(tex!.ResourcePath)==tex,"cache "+key);
            }
            foreach(var power in powers)
            {
                VerifyTexture(power.Icon,128,power.GetType().Name);
                Check(power.BigIcon==power.Icon,"wrong enlarged icon "+power.GetType().Name);
            }
            foreach(var h in heroes)
            {
                VerifyTexture(h.IconTexture,85,h.Info.Key);
                VerifyTexture(h.IconOutlineTexture,85,h.Info.Key+" outline");
                using var filter=(Control)create.Invoke(null,[h])!;
                foreach(var part in new[]{"Image","Shadow"})
                    Check(filter.FindChild(part,true,false) is TextureRect rect && rect.Texture==h.IconTexture,
                        $"compendium {part} {h.Info.Key}");
            }
            Check(cache.MissedCacheAssetCount==0,"transient icon registrations "+cache.MissedCacheAssetCount);
            cache.UnloadMissedCacheAssets();
            await Delay(.2);
            GD.Print($"TEATEST persistent icons {used.Count} pass {pass}");
        }
        // The headless renderer cannot read textures back from a GPU. Inspect
        // the exact CPU images fed to ImageTexture, including distinct glyphs.
        var render=AccessTools.Method(assembly.GetType("Tea.TeaArt"),"PowerImage");
        var face=AccessTools.Method(assembly.GetType("Tea.CompendiumArt"),"Draw");
        var icons=new HashSet<string>();
        foreach(var power in powers)
        {
            using var image=(Image)render.Invoke(null,[power])!;
            Check(image.GetUsedRect().Size.X>=110,"thin power art "+power.GetType().Name);
            Check(icons.Add(Convert.ToBase64String(image.GetData())),"duplicate power art");
            if(Flag("EXPORT_ICONS")) image.SavePng($"user://{power.GetType().Name}.png");
        }
        foreach(var hero in heroes)
        {
            using var head=(Image)face.Invoke(null,[hero.Info,false])!;
            Check(head.GetUsedRect().Size.X>=65 && head.DetectAlpha()!=Image.AlphaMode.None &&
                icons.Add(Convert.ToBase64String(head.GetData())),"empty or duplicate avatar "+hero.Info.Key);
            if(Flag("EXPORT_ICONS")) head.SavePng($"user://Avatar_{hero.Info.Key}.png");
        }
        GD.Print("TEATEST 35 power icons, 7 compendium portraits, 7 upgrades");
    }
}

using Godot;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using Tea;

public static partial class Probe
{
    // Use native card nodes and fonts, including the game's own auto-sizing.
    static async Task RenderFaces(IEnumerable<CardModel> catalog)
    {
        var layer=new CanvasLayer { Layer=80 };
        Tree.Root.AddChild(layer);
        var size=Tree.Root.GetVisibleRect().Size;
        layer.AddChild(new ColorRect { Color=new Color("19212d"), Size=size });
        var description=HarmonyLib.AccessTools.Field(typeof(NCard),"_descriptionLabel");
        int measured=0;
        List<string> clipped=[];
        async Task Row(string? name, params CardModel[] cards)
        {
            List<NCard> nodes=[];
            for(int i=0;i<cards.Length;i++)
            {
                var card=NCard.Create(cards[i])!;
                layer.AddChild(card);
                card.UpdateVisuals(PileType.None,CardPreviewMode.Normal);
                card.Position=new Vector2((i+.5f)*size.X/cards.Length,size.Y/2);
                card.Scale=Vector2.One*(size.X/1920f)*1.4f;
                nodes.Add(card);
            }
            if(name!=null)await Capture(name);
            else await Tree.ToSignal(Tree,SceneTree.SignalName.ProcessFrame);
            foreach(var card in nodes)
            {
                var label=(RichTextLabel)description.GetValue(card)!;
                var height=label.GetContentHeight();
                if(height<=0 || height>label.Size.Y+1)
                    clipped.Add($"{card.Model?.Title} {height}/{label.Size.Y}");
                if(name==null)measured++;
                card.QueueFree();
            }
        }
        IEnumerable<CardModel> Variants(CardModel source)
        {
            yield return source.ToMutable();
            var upgraded=source.ToMutable();
            upgraded.UpgradeInternal(true);
            upgraded.FinalizeUpgradeInternal();
            yield return upgraded;
        }
        foreach(var batch in catalog.SelectMany(Variants).Chunk(16))
            await Row(null,batch);
        GD.Print($"TEATEST measured {measured} faces; overflow {clipped.Count} "+string.Join(", ",clipped));
        Check(measured==1310 && clipped.Count==0,"card layout");
        await Row("faces-early",ModelDb.Card<AineB03>(),ModelDb.Card<AineB04>(),ModelDb.Card<AineC06>(),ModelDb.Card<AineC09>());
        await Row("faces-strength",ModelDb.Card<RinU38>(),ModelDb.Card<RinU10>(),ModelDb.Card<RinU36>(),ModelDb.Card<RinU37>());
        await Row("faces-wine",ModelDb.Card<RinU36>(),ModelDb.Card<RinU37>(),ModelDb.Card<RinR26>(),ModelDb.Card<RinR27>());
        await Row("faces-skills",ModelDb.Card<NanoC09>(),ModelDb.Card<KomoriU05>(),ModelDb.Card<AineB04>(),ModelDb.Card<OtoC03>());
        await Row("faces-effects",ModelDb.Card<RinR06>(),ModelDb.Card<ShioriB04>(),ModelDb.Card<UruC05>(),ModelDb.Card<RinU10>());
        await Row("faces-long",ModelDb.Card<RinA02>(),ModelDb.Card<NanoR15>(),ModelDb.Card<AineA02>(),ModelDb.Card<RinR17>());
        await Row("faces-energy",ModelDb.Card<AineR15>(),ModelDb.Card<RinR10>(),ModelDb.Card<OtoU13>(),ModelDb.Card<ShioriC16>());
        await Row("faces-terms",ModelDb.Card<KomoriC05>(),ModelDb.Card<KomoriC15>(),ModelDb.Card<RinU11>(),ModelDb.Card<RinR06>());
        await Row("faces-dream",ModelDb.Card<ShioriB03>(),ModelDb.Card<ShioriB04>(),ModelDb.Card<ShioriU22>(),ModelDb.Card<ShioriR09>());
        await Row("faces-pets",ModelDb.Card<UruC07>(),ModelDb.Card<UruB03>(),ModelDb.Card<UruB04>(),ModelDb.Card<UruC05>());
        await Row("faces-summons",ModelDb.Card<UruC01>(),ModelDb.Card<UruC09>(),ModelDb.Card<UruC14>(),ModelDb.Card<UruC19>());
        layer.QueueFree();
        GD.Print("TEATEST PASS faces");
    }
}

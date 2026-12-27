using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Ancients;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
using MegaCrit.Sts2.Core.Nodes.Events;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

public static partial class Probe
{
    static async Task CheckRooms(Player p)
    {
        var rm=RunManager.Instance;
        await rm.EnterRoomDebug(RoomType.RestSite,showTransition:false);
        await Delay(.8);
        var site=Tree.Root.FindChildren("*","",true,false).OfType<NRestSiteCharacter>().Single();
        var hit=site.Hitbox;
        var seat=hit.GetParent().GetNode<Sprite2D>("TeaTravel");
        Check(site.Player==p && hit.IsVisibleInTree() && seat.IsVisibleInTree() &&
              !site.GetNode<CanvasItem>("SpineSprite").Visible,"camp visibility");
        Check(seat.Texture is AtlasTexture atlas && atlas.ResourceName=="TeaCamp/"+Hero &&
              atlas.Atlas.GetSize()==new Vector2(1774,887) &&
              (atlas.Region.Size.Y>800)==(Hero is "Komori" or "Rin"),"camp pose");
        var top=seat.Position.Y-seat.Scale.Y*seat.Texture!.GetHeight();
        Check(top>=hit.Position.Y && top<hit.Position.Y+hit.Size.Y*.25f &&
              seat.Position.Y<=hit.Position.Y+hit.Size.Y,"camp alignment");
        await Capture("camp");
        var before=seat.GlobalTransform.X.X;
        site.FlipX();
        Check(Mathf.IsEqualApprox(seat.GlobalTransform.X.X,-before),"camp mirror");
        site.FlipX();
        site.HideFlameGlow();
        await Delay(.55);
        Check(!seat.HasMeta("tea_light") && seat.SelfModulate.IsEqualApprox(new Color("c6c4d7")),"camp light");
        GD.Print("TEATEST camp "+seat.Texture.ResourceName+" "+seat.Texture.GetSize());

        await rm.EnterRoomDebug(RoomType.Shop,showTransition:false);
        await Delay(.8);
        var shopper=NMerchantRoom.Instance!.PlayerVisuals.Single();
        var standing=shopper.GetNode<Sprite2D>("TeaTravel");
        Check(standing.IsVisibleInTree() && !shopper.GetChild<CanvasItem>(0).Visible &&
              standing.Texture?.ResourceName=="TeaPortrait/"+Hero && standing.Position==Vector2.Zero &&
              standing.Texture.GetHeight()*standing.Scale.Y is >300 and <410,"shop pose");
        GD.Print("TEATEST shop "+standing.Texture!.ResourceName);
        await Capture("shop");

        await rm.EnterRoomDebug(RoomType.Event,MapPointType.Unknown,
            ModelDb.AllSharedEvents.OfType<Tea.TeaMissingPet>().Single(),showTransition:false);
        await Delay(1);
        await Capture("lost-mkk");

        var ancients=ModelDb.AllAncients.ToDictionary(a=>a.Id.Entry);
        var iron=ModelDb.Character<Ironclad>().Id;
        var replies=new HashSet<string>();
        foreach(var key in new[]{"NEOW","DARV","NONUPEIPE","OROBAS","PAEL","TANX","TEZCATARA","VAKUU"})
        {
            var set=ancients[key].DialogueSet;
            if(set.FirstVisitEverDialogue is {} intro)
                Check(set.GetValidDialogues(p.Character.Id,0,0,false).Single()==intro,key+" intro");
            int count=key=="NEOW"?2:1;
            for(int visit=0;visit<count;visit++)
            {
                var valid=set.GetValidDialogues(p.Character.Id,visit,visit+1,false).ToArray();
                Check(valid.Length==1,$"{key} visit {visit} got {valid.Length}");
                var dialogue=valid.Single();
                Check(dialogue.Lines.Count==3 && !set.GetValidDialogues(iron,visit,visit+1,false).Contains(dialogue),
                    key+" character binding");
                for(int i=0;i<3;i++)
                {
                    var line=dialogue.Lines[i];
                    Check(line.Speaker==(i==1?AncientDialogueSpeaker.Character:AncientDialogueSpeaker.Ancient) &&
                          line.LineText!.GetFormattedText().Any(char.IsLetter),key+" speaker");
                    if(i<2)Check(!string.IsNullOrWhiteSpace(line.NextButtonText!.GetFormattedText()),key+" next");
                }
                Check(replies.Add(dialogue.Lines[1].LineText!.GetFormattedText()),key+" duplicate");
            }
            Check(set.GetValidDialogues(p.Character.Id,10,12,false).Any(),key+" repeat");
        }
        // Simulate an existing save in the disposable profile, so the first-ever
        // tutorial cannot mask the character's conversation with Neow.
        var neow=ancients["NEOW"];
        var stats=SaveManager.Instance.Progress.GetOrCreateAncientStats(neow.Id);
        if(stats.TotalVisits==0)stats.IncrementWin(iron);
        await rm.EnterRoomDebug(RoomType.Event,MapPointType.Ancient,neow,showTransition:false);
        await Delay(1);
        var layout=Tree.Root.FindChildren("*","",true,false).OfType<NAncientEventLayout>().Single();
        var bubbles=layout.FindChildren("*","",true,false).OfType<NAncientDialogueLine>().ToArray();
        Check(bubbles.Length==3,"Neow bubbles "+bubbles.Length);
        var reply=bubbles[1];
        Check(reply.FindChildren("*","",true,false).OfType<TextureRect>().Any(t=>t.Texture==p.Character.IconTexture),
            "dialogue portrait");
        void Next()=>AccessTools.Method(typeof(NAncientEventLayout),"OnDialogueHitboxClicked").Invoke(layout,[null]);
        Next();
        await Delay(.8);
        Check(reply.IsVisibleInTree() && reply.Modulate.A>0 && reply.FindChildren("*","",true,false)
            .OfType<RichTextLabel>().Any(label=>replies.Contains(label.Text)),"dialogue reply");
        await Capture("ancient");
        Next();
        await Delay(.8);
        Check(bubbles[2].IsVisibleInTree() && bubbles[2].Modulate.A>0,"Neow final line");
        GD.Print($"TEATEST PASS rooms {Hero} camp shop dialogues={replies.Count} Neow");
        Tree.Quit();
    }
}

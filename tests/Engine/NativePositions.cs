using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using Tea;

public static partial class Probe
{
    static void CheckBatBars(Creature self,int? front,int? rear,int max=12)
    {
        var root=NCombatRoom.Instance!.GetCreatureNode(self)!.Visuals;
        var bars=root.FindChildren("Tea*BatHealth","",true,false)
            .OfType<NHealthBar>().Where(b=>b.IsVisibleInTree() && !b.IsQueuedForDeletion()).ToArray();
        Check(!Counters(self).Any(c=>c is TeaFrontBat or TeaRearBat),"bat HP on power bar");
        Check(bars.Length==(front.HasValue?1:0)+(rear.HasValue?1:0),"unexpected bat health bar count");
        foreach(var (name,hp) in new[]{("TeaFrontBatHealth",front),("TeaRearBatHealth",rear)})
        {
            var bar=bars.SingleOrDefault(b=>b.Name==name);
            Check((bar==null)==(hp==null),$"{name} visibility expected {hp}");
            if(bar==null)continue;
            var label=bar.GetNode<Label>("%HpLabel");
            var meter=bar.HpBarContainer;
            var companion=bar.GetParent<Node2D>();
            var fill=bar.GetNode<Control>("%HpForeground");
            var foreground=bar.GetNode<Control>("%HpForegroundContainer");
            float ratio=fill.Size.X/foreground.Size.X;
            Check(bar.SceneFilePath=="res://scenes/combat/health_bar.tscn" &&
                label.IsVisibleInTree() && label.Text==$"{hp}/{max}" && Mathf.Abs(ratio-hp!.Value/(float)max)<.025f &&
                meter.Size.X>80 && meter.Size.Y>5 && companion.HasNode("Art") &&
                meter.GetGlobalRect().Position.Y>companion.GlobalPosition.Y,
                $"incorrect native meter {name} {label.Text} {meter.Size} {ratio} at {meter.GetGlobalRect()}");
        }
        if(bars.Length==2)Check(!bars[0].HpBarContainer.GetGlobalRect().Intersects(
            bars[1].HpBarContainer.GetGlobalRect()),"overlapping bats");
        GD.Print($"TEATEST bat bars front={front??0} rear={rear??0} max={max}");
    }

    static async Task CheckBatTip(Creature self,bool front,bool protectedBat=false)
    {
        var root=NCombatRoom.Instance!.GetCreatureNode(self)!.Visuals;
        var bar=(NHealthBar)root.FindChild(front?"TeaFrontBatHealth":"TeaRearBatHealth",true,false)!;
        var meter=bar.HpBarContainer;
        meter.EmitSignal(Control.SignalName.MouseEntered);
        await Delay(.4);
        string title=front?"前蝠":"后蝠";
        var tip=Tree.Root.FindChildren("*","",true,false).OfType<NHoverTipSet>()
            .LastOrDefault(t=>t.IsVisibleInTree() && !t.IsQueuedForDeletion() &&
                t.FindChildren("*","",true,false).OfType<Label>().Any(l=>l.Text.Contains(title)));
        Check(tip!=null,"missing role tip "+title);
        string body=string.Join(" ",tip!.FindChildren("*","",true,false).OfType<RichTextLabel>()
            .Where(l=>l.IsVisibleInTree()).Select(l=>l.Text));
        Check(body.Contains(front?"承受攻击":"自动补位") &&
            body.Contains("致命伤")==protectedBat,"bat role "+body);
        GD.Print($"TEATEST native bar {title} {body.Replace('\n',' ')}");
        if(protectedBat)await Capture("bat-protection");
        meter.EmitSignal(Control.SignalName.MouseExited);
        await Delay(.2);
        Check(!GodotObject.IsInstanceValid(tip) || !tip.IsVisibleInTree(),"bat tooltip stuck");
    }

    static NChooseACardSelectionScreen? ChoiceScreen() =>
        Tree.Root.FindChild("NChooseACardSelectionScreen",true,false) as NChooseACardSelectionScreen;

    static async Task SelectOption(NChooseACardSelectionScreen screen,string title)
    {
        await Delay(.85);
        Check(!Hud.FindChildren("*","GridContainer",true,false).Any(),"extra custom prompt");
        var holders=screen.FindChildren("*","",true,false).OfType<NGridCardHolder>()
            .Where(h=>h.CardModel is TeaChoice).OrderBy(h=>h.GlobalPosition.X).ToArray();
        var expected=Hero=="Nano"?new[]{"前蝠","后蝠"}:new[]{"移到最左","移到最右"};
        Check(holders.Select(h=>h.CardModel!.Title).SequenceEqual(expected),"options out of order");
        foreach(var holder in holders)
        {
            var card=holder.CardModel!;
            string text=card.GetDescriptionForPile(PileType.None);
            Check(text.Length>4 && !text.Contains("{Tea") && card.Portrait!=null,"empty option "+card.Title);
            GD.Print($"TEATEST option {card.Title} "+text.Replace("\n"," "));
        }
        await Capture("options-"+title);
        var chosen=holders.Single(h=>h.CardModel!.Title==title);
        AccessTools.Method(typeof(NChooseACardSelectionScreen),"SelectHolder").Invoke(screen,[chosen]);
    }

    static async Task CheckEdges(Player player)
    {
        var hand=NPlayerHand.Instance!;
        var state=player.PlayerCombatState!;
        var cards=state.Hand.Cards;
        var self=player.Creature;
        var enemy=self.CombatState!.HittableEnemies.First();
        enemy.SetMaxHpInternal(500);
        enemy.SetCurrentHpInternal(500);
        await PlayerCmd.GainEnergy(8,player);
        foreach(var card in cards.ToArray())await CardPileCmd.Add(card,PileType.Draw);
        var start=await Give(player,ModelDb.Card<AineB01>());
        var moving=await Give(player,ModelDb.Card<AineB04>());
        var end=await Give(player,ModelDb.Card<AineB02>());
        var duplicate=await Give(player,ModelDb.Card<AineB04>());
        async Task WaitFor(Func<bool> ready,string message)
        {
            for(int i=0;i<120 && !ready();i++)await Delay(.1);
            Check(ready(),message);
        }
        async Task Move(bool left)
        {
            var spatula=await Give(player,ModelDb.Card<AineB03>());
            Check(spatula.TryManualPlay(null),"play spatula");
            await WaitFor(()=>hand.CurrentMode==NPlayerHand.Mode.SimpleSelect,"no hand picker");
            await Delay(.5);
            AccessTools.Method(typeof(NPlayerHand),"OnHolderPressed").Invoke(hand,[hand.GetCardHolder(moving)]);
            await Delay(.5);
            if(hand.CurrentMode==NPlayerHand.Mode.SimpleSelect)
                AccessTools.Method(typeof(NPlayerHand),"OnSelectModeConfirmButtonPressed").Invoke(hand,[null]);
            await WaitFor(()=>ChoiceScreen()!=null,"no edge picker");
            await SelectOption(ChoiceScreen()!,left?"移到最左":"移到最右");
            await WaitFor(()=>hand.CurrentMode==NPlayerHand.Mode.Play &&
                !CombatManager.Instance.IsExecutingCardOrPotionEffect(player),"spatula not finished");
            await Delay(1);
            CardModel[] expected=left?[moving,start,end,duplicate]:[start,end,duplicate,moving];
            var onScreen=hand.ActiveHolders.OrderBy(h=>h.GlobalPosition.X).ToArray();
            GD.Print("TEATEST order "+string.Join(" ",onScreen.Select(h=>$"{h.CardModel?.Title}#{Array.IndexOf(expected,h.CardModel)}@{h.GlobalPosition.X:F0}")));
            Check(cards.SequenceEqual(expected),"wrong logical order");
            Check(onScreen.Select(h=>h.CardModel).SequenceEqual(expected),"wrong rendered order");
            Check(hand.ActiveHolders.Select(h=>h.CardModel).SequenceEqual(expected),"wrong controller order");
            Check(moving.ShouldGlowGold && duplicate.ShouldGlowGold==left,"wrong highlight after moving");
            CheckSupport(player,false);
            await Capture(left?"moved-left":"moved-right");
        }
        int beforeBlock=self.Block;
        await Move(true);
        await Move(false);
        Check(self.Block==beforeBlock+8,"two spatulas should give 8 block");
        CheckCounter<TeaCold>(self,0);
        CheckCounter<TeaHot>(self,0);
        int hp=enemy.CurrentHp;
        var block=self.Block;
        await Play(player,start,enemy);
        Check(hp-enemy.CurrentHp==6 && self.Block==block,"plain left strike gained a bonus");
        await Play(player,moving,enemy);
        Check(hp-enemy.CurrentHp==19 && self.Block==block,"right hot damage");
        await Play(player,end,null);
        Check(self.Block==block+5 && cards.Count==1 && cards[0]==duplicate,"plain defend");
        await Play(player,duplicate,enemy);
        Check(hp-enemy.CurrentHp==32 && self.Block==block+9,"singleton both effects");
        CheckCounter<TeaCold>(self,1);
        CheckCounter<TeaHot>(self,2);
        Check(Counters(self).Any(p=>p is TeaContrast),"missing contrast");
        GD.Print("TEATEST PASS edges Aine left right singleton");
        Tree.Quit();
    }
}

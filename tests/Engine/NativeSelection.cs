using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards.Holders;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Screens.CardSelection;
using Tea;

public static partial class Probe
{
    // Run without any test selector: wait for and operate the native controls.
    static async Task NativeHand(Player p)
    {
        var hand = NPlayerHand.Instance!;
        var state = p.PlayerCombatState!;
        var original = state.Hand.Cards.OfType<KomoriB01>().ToArray();
        Check(original.Length>=2,"need two identical strikes");
        async Task WaitUntil(Func<bool> ready,string message)
        {
            for(int i=0;i<160 && !ready();i++)await Delay(.1);
            Check(ready(),message);
        }
        async Task BeginPick()
        {
            var command = await Give(p, ModelDb.Card<KomoriC15>());
            Check(command.TryManualPlay(null),"start command");
            await WaitUntil(()=>hand.CurrentMode==NPlayerHand.Mode.SimpleSelect,"no native hand selector");
            await Delay(.5);
            Check(!Hud.FindChildren("*","GridContainer",true,false).Any(),"custom prompt still present");
        }
        void Confirm()=>AccessTools.Method(typeof(NPlayerHand),"OnSelectModeConfirmButtonPressed").Invoke(hand,[null]);
        await BeginPick();
        await Capture("hand");
        Confirm();
        await WaitUntil(()=>hand.CurrentMode==NPlayerHand.Mode.Play,"skip");
        await Delay(.8);
        Check(original.All(state.Hand.Cards.Contains),"cancel changed hand");
        await BeginPick();
        var card=hand.ActiveHolders.Single(c=>c.CardModel==original[1]);
        AccessTools.Method(typeof(NPlayerHand),"OnHolderPressed").Invoke(hand,[card]);
        await Delay(.6);
        await Capture("chosen");
        Confirm();
        NChooseACardSelectionScreen? Options()=>Tree.Root.FindChild("NChooseACardSelectionScreen",true,false) as NChooseACardSelectionScreen;
        await WaitUntil(()=>Options()!=null,"missing native choice screen");
        await Delay(.9);
        await Capture("orders");
        var screen=Options()!;
        var guard=screen.FindChildren("*","",true,false).OfType<NGridCardHolder>().Single(c=>c.CardModel is KomoriT02);
        AccessTools.Method(typeof(NChooseACardSelectionScreen),"SelectHolder").Invoke(screen,[guard]);
        await WaitUntil(()=>state.Hand.Cards.Any(c=>c is KomoriT02),"missing guard");
        Check(state.Hand.Cards.Contains(original[0]) && state.ExhaustPile.Cards.Contains(original[1]),"wrong copy exhausted");
        await Delay(2.5); // Let the exhaust and creation animations return their cards to the native pool.
        GD.Print("TEATEST PASS native hand skip, exact copy, exhaust, choose guard");
        Tree.Quit();
    }
}

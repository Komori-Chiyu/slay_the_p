using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Nodes.Cards;
using MegaCrit.Sts2.Core.Nodes.Combat;
using Tea;

public static partial class Probe
{
    static async Task CheckHandCues(Player player,Creature enemy)
    {
        var state=player.PlayerCombatState!;
        var hand=state.Hand.Cards;
        Engine.TimeScale=2;
        enemy.SetMaxHpInternal(600);
        enemy.SetCurrentHpInternal(600);
        await PlayerCmd.GainEnergy(9,player);
        foreach(var card in hand.ToArray())
            await CardPileCmd.Add(card,PileType.Draw);
        Task<CardModel> Add<T>() where T:CardModel => Give(player,ModelDb.Card<T>());
        int checks=0;
        // Inspect what the native holder actually displays, without forcing
        // a refresh. This catches stale borders after mutations to a kit.
        async Task Expect(CardModel card,string expected)
        {
            await Delay(.18);
            var holder=NPlayerHand.Instance!.GetCardHolder(card);
            var color=holder!.CardNode!.CardHighlight.Modulate;
            var visual=color.IsEqualApprox(NCardHighlight.gold)?"gold":
                color.IsEqualApprox(NCardHighlight.red)?"red":
                color.IsEqualApprox(NCardHighlight.playableColor)?"normal":color.ToString();
            GD.Print($"TEATEST cue {card.Title} {expected} actual={visual} gold={card.ShouldGlowGold} red={card.ShouldGlowRed}");
            Check(card.ShouldGlowGold==(expected=="gold") && card.ShouldGlowRed==(expected=="red") && visual==expected,
                $"cue mismatch {card.Title} expected {expected} actual {visual}");
            checks++;
        }
        async Task Sample<T>(string expected) where T:CardModel
        {
            var card=await Add<T>();
            await Expect(card,expected);
            await CardPileCmd.Add(card,PileType.Draw);
        }
        switch(Hero)
        {
            case "Nano":
            {
                var swap=await Add<NanoT01>();
                var choir=await Add<NanoC08>();
                var bite=await Add<NanoU08>();
                var recall=await Add<NanoR09>();
                await Expect(swap,"normal");
                await Expect(choir,"gold");
                await Expect(recall,"red");
                await Sample<NanoB04>("gold");
                await Sample<NanoC05>("gold");
                await Sample<NanoC17>("gold");
                await Sample<NanoU01>("gold");
                await Sample<NanoU07>("gold");
                await Sample<NanoU18>("gold");
                await Sample<NanoU28>("gold");
                await Sample<NanoR02>("gold");
                await Sample<NanoR07>("gold");
                await Sample<NanoR19>("gold");
                await Sample<NanoR22>("gold");
                await Sample<NanoR06>("normal");
                // Build unequal HP and break the sequence with a power.
                // The first alternation must use 3+1, not 8+1.
                await Play(player,await Add<NanoC13>(),null,"后蝠");
                await Play(player,await Add<NanoU27>(),null);
                CheckBatBars(player.Creature,3,8);
                await Play(player,await Add<NanoB01>(),enemy);
                await Expect(swap,"gold");
                await Sample<NanoB02>("gold");
                int hp=enemy.CurrentHp;
                await Play(player,swap,null);
                Check(hp-enemy.CurrentHp==4,"first alternation rear hit");
                CheckBatBars(player.Creature,9,4);
                await Play(player,await Add<NanoB01>(),enemy);
                await Sample<NanoR06>("gold");
                await Sample<NanoT01>("normal");
                await Play(player,await Add<NanoC14>(),null,"后蝠");
                await Expect(choir,"normal");
                await Expect(recall,"gold");
                await Expect(await Add<NanoT01>(),"red");
                await Play(player,await Add<NanoC14>(),null);
                await Expect(bite,"red");
                await Expect(choir,"normal");
                await Expect(await Add<NanoC14>(),"red");
                await Play(player,recall,null);
                await Expect(choir,"gold");
                await Expect(bite,"normal");
                foreach(var leftover in hand.ToArray())await CardPileCmd.Add(leftover,PileType.Draw);
                await Play(player,await Add<NanoC13>(),null,"前蝠");
                CheckBatBars(player.Creature,9,4);
                await Play(player,await Add<NanoU13>(),null,"后蝠");
                CheckBatBars(player.Creature,4,9);
                var growth=await Add<NanoR18>();
                await Play(player,growth,null);
                // Power cards leave the hand before their animation finishes.
                bool Settled()=>CombatManager.Instance.History.CardPlaysFinished.Any(e=>e.CardPlay.Card==growth);
                for(int t=0;t<60 && !Settled();t++)await Delay(.1);
                Check(Settled(),"bat limit power not settled");
                CheckBatBars(player.Creature,7,12,17);
                Check(!hand.Concat(state.DrawPile.Cards).Concat(state.DiscardPile.Cards).Any(c=>c is TeaChoice),
                    "option leaked into deck");
                break;
            }
            case "Uru":
            {
                var hit=await Add<UruC02>();
                var draw=await Add<UruC10>();
                var feed=await Add<UruU21>();
                var evoke=await Add<UruU14>();
                await Expect(hit,"gold");
                await Expect(feed,"red");
                await Expect(evoke,"gold");
                await Sample<UruB04>("gold");
                var walk=await Add<UruU23>();
                await Expect(walk,"gold");
                await Play(player,await Add<UruC13>(),null);
                await Expect(hit,"red");
                await Expect(draw,"normal");
                await Expect(walk,"normal");
                await Expect(evoke,"red");
                await Expect(await Add<UruC13>(),"red");
                await Expect(await Add<UruR09>(),"red");
                await Expect(await Add<UruC05>(),"gold");
                await Play(player,await Add<UruB03>(),null);
                await Sample<UruB04>("normal");
                await Sample<UruU24>("gold");
                await Play(player,await Add<UruU19>(),null);
                await Sample<UruC03>("gold");
                await Sample<UruR25>("normal");
                await Play(player,await Add<UruC07>(),enemy);
                await Expect(hit,"gold");
                await Expect(feed,"gold");
                await Sample<UruR25>("normal");
                await Play(player,await Add<UruU22>(),null);
                await Sample<UruR25>("gold");
                break;
            }
            case "Komori":
            {
                var command=await Add<KomoriC15>();
                await Expect(command,"red");
                var attack=await Add<KomoriB03>();
                var guard=await Add<KomoriB04>();
                await Expect(command,"gold");
                await Expect(attack,"gold");
                await Expect(guard,"normal");
                await Play(player,attack,enemy);
                await Expect(guard,"gold");
                await Expect(await Add<KomoriB03>(),"normal");
                break;
            }
            case "Rin":
            {
                void CheckRush(bool active)
                {
                    CheckCounter<TeaLowHealth>(player.Creature,active?1:null);
                    var node=MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom.Instance!.GetCreatureNode(player.Creature)!;
                    string pose=node.Visuals.GetNode<Sprite2D>("%Visuals").Texture.ResourceName;
                    Check(pose==(active?"TeaPortrait/Rin.rush":"TeaPortrait/Rin"),"wrong pose "+pose);
                    GD.Print($"TEATEST Rin HP={player.Creature.CurrentHp} pose={pose}");
                }
                CheckRush(false);
                var bandage=await Add<RinR15>();
                await Expect(bandage,"red");
                player.Creature.SetCurrentHpInternal(43);
                await Expect(await Add<RinR05>(),"gold");
                await Expect(bandage,"normal");
                await Sample<RinU10>("gold");
                await Sample<RinU17>("gold");
                await Sample<RinR09>("gold");
                var follow=await Add<RinC03>();
                await Expect(follow,"normal");
                await Sample<RinC18>("normal");
                await Sample<RinU21>("normal");
                await Play(player,await Add<RinU03>(),enemy);
                Check(player.Creature.CurrentHp==41,"brewing must not heal");
                CheckCounter<TeaHalo>(player.Creature,8);
                CheckRush(false);
                await Expect(follow,"normal");
                await Sample<RinC18>("gold");
                await Sample<RinU21>("gold");
                await Play(player,await Add<RinC13>(),null);
                CheckRush(true);
                if(Flag("RENDER")) await Capture("rush");
                await Play(player,await Add<RinC01>(),enemy);
                CheckCounter<TeaHalo>(player.Creature,11);
                await Expect(follow,"gold");
                if(Flag("RENDER"))
                {
                    var glass=MegaCrit.Sts2.Core.Nodes.Rooms.NCombatRoom.Instance!.GetCreatureNode(player.Creature)!
                        .FindChildren("*","",true,false).OfType<NPower>().Single(n=>n.Model is TeaHalo && n.IsVisibleInTree());
                    HarmonyLib.AccessTools.Method(typeof(NPower),"OnHovered").Invoke(glass,null);
                    await Capture("wine");
                    HarmonyLib.AccessTools.Method(typeof(NPower),"OnUnhovered").Invoke(glass,null);
                }
                var key=await Add<RinR17>();
                await Expect(key,"gold");
                await Play(player,key,null);
                CheckCounter<TeaHalo>(player.Creature,15);
                await Sample<RinR17>("normal");
                Check(player.Relics.OfType<RinRelic>().Single().WineBonus==1,"missing permanent wine bonus");
                Check(Player.FromSerializable(player.ToSerializable()).Relics.OfType<RinRelic>().Single().WineBonus==1,
                    "wine bonus lost on save");
                await Play(player,await Add<RinU10>(),null);
                CheckCounter<TeaHalo>(player.Creature,13);
                await Play(player,await Add<RinU17>(),null);
                CheckCounter<TeaHalo>(player.Creature,11);
                CheckRush(true);
                CheckCounter<TeaHealing>(player.Creature,1);
                await Play(player,await Add<RinR09>(),null);
                CheckRush(false);
                CheckCounter<TeaHealing>(player.Creature,2);
                if(Flag("RENDER")) await Capture("recovered");
                CheckCounter<TeaHalo>(player.Creature,8);
                int hp=player.Creature.CurrentHp;
                await CreatureCmd.Kill(new[]{enemy},true);
                await CombatManager.Instance.CheckWinCondition();
                for(int i=0;i<90 && player.Creature.CurrentHp==hp;i++)await Delay(.1);
                Check(player.Creature.CurrentHp==hp+8,$"win should restore remaining wine {hp} -> {player.Creature.CurrentHp}");
                GD.Print($"TEATEST wine victory {hp} -> {player.Creature.CurrentHp}");
                break;
            }
            case "Aine":
            {
                var cold=await Add<AineC01>();
                var hot=await Add<AineC02>();
                await Expect(cold,"gold");
                await Expect(hot,"gold");
                await Add<AineB01>();
                await Expect(hot,"normal");

                foreach(var card in hand.ToArray()) await CardPileCmd.Add(card,PileType.Draw);
                await Play(player,await Add<AineR10>(),null);
                CheckCounter<TeaHotAttack>(player.Creature,12);
                var both=await Add<AineB04>();
                await Expect(both,"gold");
                both.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,both.DynamicVars);
                Check(both.DynamicVars["Damage"].PreviewValue==19 && both.DynamicVars["Damage2"].PreviewValue==16,
                    "添火应同时预览两面煎的首击和炙热追击");
                int hp=enemy.CurrentHp;
                await Play(player,both,enemy);
                Check(enemy.CurrentHp==hp-35,"两面煎的实际伤害应与添火预览一致");
                CheckCounter<TeaHotAttack>(player.Creature,null);

                await Play(player,await Add<AineR10>(),null);
                var multi=await Add<AineU03>();
                multi.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,multi.DynamicVars);
                Check(multi.DynamicVars["Damage"].PreviewValue==19,"添火应使炭烤双串每段预览 19 伤害");
                hp=enemy.CurrentHp;
                await Play(player,multi,enemy);
                Check(enemy.CurrentHp==hp-57,"炭烤双串三段均应享受添火");
                CheckCounter<TeaHotAttack>(player.Creature,null);
                break;
            }
            case "Oto":
            {
                var grab=await Add<OtoU15>();
                await Expect(grab,"red");
                await Expect(await Add<OtoU30>(),"red");
                await Expect(await Add<OtoC08>(),"gold");
                await Play(player,await Add<OtoC03>(),enemy);
                await Expect(grab,"gold");
                await Expect(await Add<TeaJointShop>(),"gold");
                break;
            }
            case "Shiori":
            {
                var sleep=await Add<ShioriU13>();
                var guard=await Add<ShioriC14>();
                var strike=await Add<ShioriB04>();
                var shield=await Add<ShioriU22>();
                var edit=await Add<ShioriR17>();
                CheckCounter<TeaSleepiness>(player.Creature,6);
                await Expect(sleep,"normal");
                await Expect(shield,"gold");
                await Expect(edit,"gold");
                await Expect(guard,"gold");
                await Expect(strike,"gold");
                await Play(player,await Add<ShioriB03>(),enemy);
                CheckCounter<TeaSleepiness>(player.Creature,9);
                Check(!enemy.IsStunned,"sleep rechecked after fallback");
                await Expect(sleep,"gold");
                await Play(player,guard,null);
                CheckCounter<TeaSleepiness>(player.Creature,9);
                await Play(player,sleep,enemy);
                CheckCounter<TeaSleepiness>(player.Creature,0);
                await Expect(strike,"normal");
                await Play(player,await Add<ShioriC13>(),null);
                CheckCounter<TeaSleepiness>(player.Creature,3);
                await Expect(shield,"normal");
                await Expect(edit,"red");
                await Expect(strike,"gold");
                strike.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,strike.DynamicVars);
                Check(strike.DynamicVars["Damage"].PreviewValue==14,"sleep damage preview at three");
                await Play(player,strike,enemy);
                CheckCounter<TeaSleepiness>(player.Creature,0);
                break;
            }
        }
        Check(checks>0,"no hand cues checked");
        GD.Print($"TEATEST PASS cues {Hero} checks={checks}");
        Tree.Quit();
    }
}

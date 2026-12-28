using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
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
        async Task PlayPower(CardModel power)
        {
            await Play(player,power,null);
            // Power cards leave the hand before their animation finishes.
            bool Settled()=>CombatManager.Instance.History.CardPlaysFinished.Any(e=>e.CardPlay.Card==power);
            for(int t=0;t<60 && !Settled();t++)await Delay(.1);
            Check(Settled(),power.Title+" not settled");
        }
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
                var presto=await Add<NanoU06>();
                var auto=new BlockingPlayerChoiceContext();
                int hp=enemy.CurrentHp;
                await CardCmd.AutoPlay(auto,swap,null);
                await Delay(.25);
                Check(hp-enemy.CurrentHp==4,"first alternation rear hit");
                CheckBatBars(player.Creature,9,4);
                CheckCounter<TeaAlternation>(player.Creature,1);
                Check(presto.EnergyCost.GetResolved()==1,"manual to automatic discount");
                var black=await Add<NanoC03>();
                await Expect(black,"gold");
                hp=enemy.CurrentHp;
                await CardCmd.AutoPlay(auto,black,enemy);
                await Delay(.25);
                Check(hp-enemy.CurrentHp==6,"automatic to automatic Black Key");
                CheckCounter<TeaAlternation>(player.Creature,2);
                Check(presto.EnergyCost.GetResolved()==0,"automatic to automatic discount");
                hp=enemy.CurrentHp;
                await CardCmd.AutoPlay(auto,await Add<NanoC03>(),enemy);
                Check(hp-enemy.CurrentHp==3,"same-type auto must not repeat bonus");
                CheckCounter<TeaAlternation>(player.Creature,2);
                await CardPileCmd.Add(presto,PileType.Draw);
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
                await PlayPower(growth);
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
                var relay=await Add<UruB04>();
                await Expect(relay,"gold");
                var walk=await Add<UruU23>();
                await Expect(walk,"gold");
                await Play(player,await Add<UruC13>(),null);
                await Expect(hit,"red");
                await Expect(draw,"normal");
                await Expect(walk,"normal");
                await Expect(evoke,"red");
                await Expect(relay,"normal");
                int hp=enemy.CurrentHp;
                await Play(player,relay,enemy);
                Check(enemy.CurrentHp==hp-6,"empty relay should still deal 6");
                await Expect(hit,"red");
                await Expect(await Add<UruC13>(),"red");
                await Expect(await Add<UruR09>(),"red");
                await Expect(await Add<UruC05>(),"gold");
                await Play(player,await Add<UruB03>(),null);
                await Sample<UruB04>("gold");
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
                await Expect(bandage,"normal"); // Full HP still permits a healing trigger.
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
                int Strength()=>player.Creature.GetPowerAmount<StrengthPower>();
                var brew=await Add<RinU03>();
                brew.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,brew.DynamicVars);
                Check(Strength()==0 && brew.DynamicVars.Damage.PreviewValue==4,"初始遗物不提供力量");
                var courage=await Add<RinU38>();
                Check(courage.GetDescriptionForPile(PileType.Hand).Contains("当前可获得2点力量"),"越喝越勇的手牌预览");
                await PlayPower(courage);
                Check(Strength()==2,"6 点红酒应立即提供 2 力量");
                int beforeBrew=enemy.CurrentHp;
                await Play(player,brew,enemy);
                Check(Strength()==2 && beforeBrew-enemy.CurrentHp==18,"8 红酒应维持 2 力量");
                Check(player.Creature.CurrentHp==41,"brewing must not heal");
                CheckCounter<TeaHalo>(player.Creature,8);
                CheckRush(false);
                await Expect(follow,"normal");
                await Sample<RinC18>("gold");
                await Sample<RinU21>("gold");
                await Play(player,await Add<RinC13>(),null);
                Check(Strength()==2,"待酿不提供力量");
                CheckRush(true);
                if(Flag("RENDER")) await Capture("rush");
                await Play(player,await Add<RinC01>(),enemy);
                CheckCounter<TeaHalo>(player.Creature,11);
                Check(Strength()==3,"11 点红酒应提供 3 力量");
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
                Check(Strength()==5,"冠军的钥匙应立即增加红酒力量");
                await Sample<RinR17>("normal");
                Check(player.Relics.OfType<RinRelic>().Single().WineBonus==1,"missing permanent wine bonus");
                Check(Player.FromSerializable(player.ToSerializable()).Relics.OfType<RinRelic>().Single().WineBonus==1,
                    "wine bonus lost on save");
                await Play(player,await Add<RinU22>(),null);
                var rescue=await Add<RinU10>();
                rescue.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,rescue.DynamicVars);
                Check(rescue.DynamicVars.Damage.PreviewValue==10,"火线救援的预览应先扣 2 红酒");
                int beforeRescue=enemy.CurrentHp;
                await Play(player,rescue,null);
                Check(Strength()==4 && beforeRescue-enemy.CurrentHp==30,"火线救援应以 13 红酒攻击 3 次");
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
                Check(Strength()==4,"8 红酒提供 2 力量，干杯额外提供 2 临时力量");
                foreach(var card in hand.ToArray())await CardPileCmd.Add(card,PileType.Draw);
                var barrel=await Add<RinU37>();
                var vintage=await Add<RinR26>();
                var volley=await Add<RinR27>();
                var bottle=await Add<RinU36>();
                void CheckWinePreview(int wine,int shots)
                {
                    int damage=wine+wine/3+2; // 干杯 also gave 2 temporary Strength.
                    barrel.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,barrel.DynamicVars);
                    Check(barrel.DynamicVars["Damage"].PreviewValue==damage,"酒桶爆破预览未计入红酒和力量");
                    void Face(CardModel card,string expected)
                    {
                        string text=System.Text.RegularExpressions.Regex.Replace(
                            card.GetDescriptionForPile(PileType.Hand),@"\[.*?\]|\s+","");
                        Check(text.Contains(expected),card.Title+" 预览 "+text);
                    }
                    Face(barrel,$"本次造成{damage}点伤害");
                    Face(vintage,$"本次回复{wine/2}点生命");
                    Face(volley,$"本次攻击{shots}次");
                }
                await Expect(bottle,"gold");
                await Expect(barrel,"gold");
                await Expect(vintage,"gold");
                await Expect(volley,"gold");
                CheckWinePreview(8,3);
                await Play(player,bottle,null);
                Check(Strength()==3 && player.Creature.GetPowerAmount<ArtifactPower>()==1,
                    "红酒减少只撤回对应的力量，不消耗人工制品");
                GD.Print("TEATEST wine strength 6/8/11/15/13 -> 2/2/3/5/4, artifact kept");
                Check(player.Creature.CurrentHp==50,"提前开瓶应回复 4 生命");
                CheckCounter<TeaHalo>(player.Creature,4);
                CheckCounter<TeaHealing>(player.Creature,3);
                await Expect(barrel,"normal");
                await Expect(vintage,"normal");
                CheckWinePreview(4,4);
                await Play(player,vintage,null);
                Check(player.Creature.CurrentHp==52,"天使佳酿应回复 2 生命");
                CheckCounter<TeaHalo>(player.Creature,4);
                CheckCounter<TeaHealing>(player.Creature,4);
                int targetHp=enemy.CurrentHp;
                await Play(player,barrel,enemy);
                Check(targetHp-enemy.CurrentHp==7,"酒桶爆破实际伤害应与预览一致");
                CheckCounter<TeaHalo>(player.Creature,4);
                targetHp=enemy.CurrentHp;
                await Play(player,volley,enemy);
                Check(targetHp-enemy.CurrentHp==5*7,"醉酒扫射应打 5 段，每段均受力量影响");
                GD.Print("TEATEST wine burst 8 -> 4, heals 4, damage 7 + 5x7");
                int hp=player.Creature.CurrentHp;
                await CreatureCmd.Kill(new[]{enemy},true);
                await CombatManager.Instance.CheckWinCondition();
                for(int i=0;i<90 && player.Creature.CurrentHp==hp;i++)await Delay(.1);
                Check(player.Creature.CurrentHp==hp+4,$"win should restore remaining wine {hp} -> {player.Creature.CurrentHp}");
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
                var splash=await Add<AineC06>();
                splash.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,splash.DynamicVars);
                Check(splash.DynamicVars.Damage.PreviewValue==7,"滋啦一声基础预览");
                await CardPileCmd.Add(splash,PileType.Draw);
                var both=await Add<AineB04>();
                await Expect(both,"gold");
                both.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,both.DynamicVars);
                Check(both.DynamicVars["Damage"].PreviewValue==21 && both.DynamicVars["Damage2"].PreviewValue==16,
                    "添火应同时预览两面煎的首击和炙热追击");
                int hp=enemy.CurrentHp;
                await Play(player,both,enemy);
                Check(enemy.CurrentHp==hp-37,"两面煎的实际伤害应与添火预览一致");
                splash=await Add<AineC06>();
                splash.UpdateDynamicVarPreview(CardPreviewMode.Normal,enemy,splash.DynamicVars);
                Check(splash.DynamicVars.Damage.PreviewValue==9,"温差时群攻预览应为 9");
                hp=enemy.CurrentHp;
                await Play(player,splash,null);
                Check(enemy.CurrentHp==hp-9,"温差时滋啦一声的总伤害不变");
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

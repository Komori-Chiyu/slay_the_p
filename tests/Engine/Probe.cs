using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.HoverTips;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using FurCoat = MegaCrit.Sts2.Core.Models.Relics.FurCoat;
using MegaCrit.Sts2.Core.Models.Encounters;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Unlocks;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Context;
using MegaCrit.Sts2.Core.Factories;
using Tea;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.ValueProps;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Saves;

[ModInitializer(nameof(Install))]
[HarmonyPatch(typeof(NMainMenu),"_Ready")]
public static class Probe
{
    static string? Hero=>System.Environment.GetEnvironmentVariable("TEA_TEST_HERO");
    public static void Install()
    {
        if(Hero!=null && OS.GetCmdlineArgs().Contains("--force-steam=off"))
            new Harmony("local.tea.probe").PatchAll(typeof(Probe).Assembly);
    }
    static SceneTree Tree=>(SceneTree)Engine.GetMainLoop();
    static async Task Delay(double amount)=>await Tree.ToSignal(Tree.CreateTimer(amount),SceneTreeTimer.SignalName.Timeout);
    static bool started;
    [HarmonyPostfix]
    static void Init(NMainMenu __instance)
    {
        if(started)return;
        started=true;
        _=Verify(__instance);
    }
    static void Check(bool ok,string code) {if(!ok)throw new Exception(code);}
    static bool Flag(string key)=>System.Environment.GetEnvironmentVariable("TEA_"+key)=="1";
    static CanvasLayer Hud=>NCombatRoom.Instance!.GetNode<CanvasLayer>("TeaCombat");
    static string Readout()=>string.Join(" ",Hud.FindChildren("*","Label",true,false).Cast<Label>().Select(l=>l.Text));
    static Rect2 Frame(Creature c)
    {
        var sprite=NCombatRoom.Instance!.GetCreatureNode(c)!.Visuals.GetNode<Sprite2D>("%Visuals");
        var atlas=sprite.Texture as AtlasTexture;
        Check(atlas!=null && atlas.Atlas.GetSize()==new Vector2(1254,1254),"missing battle sprite "+c);
        return atlas!.Region;
    }
    static (ulong,Color) PlayerFrame(Creature c)
    {
        var node=NCombatRoom.Instance!.GetCreatureNode(c)!;
        var sprite=node.Visuals.GetNode<Sprite2D>("%Visuals");
        if(sprite.Texture is AtlasTexture)
        {
            Check(!Flag("REQUIRE_PORTRAITS"),"missing custom battle portrait "+Hero);
            Check(Frame(c).HasArea(),"empty battle frame");
        }
        else
        {
            var tex=sprite.Texture!;
            var size=tex.GetSize()*sprite.Scale;
            var area=node.Visuals.Bounds.GetRect();
            Check(tex.ResourceName.Split('.')[0]=="TeaPortrait/"+Hero,"wrong portrait "+tex.ResourceName);
            Check(size.X>0 && size.Y>0 && size.X<=area.Size.X && size.Y<=area.Size.Y &&
                  Mathf.Abs(sprite.Position.Y+size.Y/2)<.01f && sprite.Position.X==0,"portrait placement");
            Check(node.Hitbox.Size.Y>0 && node.Hitbox.Size.Y<480 && area.Size.X==240 &&
                node.Visuals.HasNode("TeaShadow"),"portrait hitbox");
            GD.Print($"TEATEST portrait battle {tex.ResourceName} source={tex.GetSize()} size={size} tint={sprite.SelfModulate}");
        }
        return (sprite.Texture!.GetInstanceId(),sprite.SelfModulate);
    }
    static void CheckSupport(Player p, bool first, bool asleep=false)
    {
        var room=NCombatRoom.Instance!;
        var icons=room.FindChildren("TeaCompanion*","Node2D",true,false)
            .OfType<Node2D>().Where(n=>n.Visible&&!n.IsQueuedForDeletion()).ToArray();
        var count=Hero switch {
            "Nano"=>2, "Uru"=>Flag("UPGRADE")?2:1,
            "Aine"=>2, "Oto"=>1, "Shiori" when asleep=>1, _=>0
        };
        Check(icons.Length==count,$"{Hero} indicators {icons.Length} expected {count}");
        foreach(var icon in icons)
            Check(icon.GetNode<Sprite2D>("Art").Texture is AtlasTexture t && t.Atlas.GetSize()==new Vector2(1254,1254),
                "missing indicator sprite "+icon.Name);
        if(Hero=="Aine")
        {
            var cards=p.PlayerCombatState!.Hand.Cards;
            var hand=NPlayerHand.Instance!;
            Check(icons.Single(x=>x.Position.X<0).GetParent()==hand.GetCardHolder(cards[0]),"cold edge");
            Check(icons.Single(x=>x.Position.X>0).GetParent()==hand.GetCardHolder(cards[^1]),"hot edge");
        }
        if(Hero=="Uru")
        {
            var body=room.GetCreatureNode(p.Creature)!.Visuals.GetNode<Sprite2D>("%Visuals");
            var head=body.Position.Y-body.Texture.GetHeight()*body.Scale.Y/2;
            Check(icons.All(icon=>icon.Position.Y+64<head),"MKK overlaps head");
        }
        GD.Print($"TEATEST indicators {Hero} {count} first={first} sleep={asleep}");
    }
    static void CheckForeignPools(List<TeaHero> heroes)
    {
        // Exercise the actual reward factory for Sea Glass. Its rolls are
        // independent by rarity, without replacement inside each group.
        LocalContext.NetId=1;
        int count=0;
        foreach(var player in heroes.Cast<CharacterModel>()
                    .Append(ModelDb.Character<MegaCrit.Sts2.Core.Models.Characters.Ironclad>()))
        {
            var p=Player.CreateForNewRun(player,UnlockState.all,1);
            var state=RunState.CreateForNewRun([p],
                [ModelDb.Act<Overgrowth>().ToMutable(),ModelDb.Act<Hive>().ToMutable(),ModelDb.Act<Glory>().ToMutable()],
                [],GameMode.Standard,false,0,"TEAGLASS");
            foreach(var hero in heroes.Where(h=>h!=player))
            foreach(var rarity in new[]{CardRarity.Common,CardRarity.Uncommon,CardRarity.Rare})
            {
                var candidates=hero.CardPool.AllCards.Where(c=>c.Rarity==rarity && c.IsAllowedInRun(state)).ToList();
                string label=player.Id+" / "+hero.Id+" / "+rarity;
                Check(candidates.Count>=5,label+" candidates "+candidates.Count);
                var options=CardCreationOptions.ForNonCombatWithUniformOdds([hero.CardPool],c=>c.Rarity==rarity)
                    .WithFlags(CardCreationFlags.NoRarityModification|CardCreationFlags.NoCardPoolModifications);
                var picks=CardFactory.CreateForReward(p,5,options).Select(r=>r.Card).ToArray();
                Check(picks.Select(c=>c.Id).Distinct().Count()==5 &&
                    picks.All(c=>c is TeaCard t && t.D.Hero==hero.Info && c.Rarity==rarity &&
                        c.MultiplayerConstraint!=CardMultiplayerConstraint.MultiplayerOnly),label+" reward");
                count+=picks.Length;
            }
        }
        Check(count==735,"foreign coverage "+count);
        GD.Print("TEATEST PASS glass 49 pools 735 cards");
    }
    static async Task CheckForms(Player p)
    {
        async Task Press(string title)
        {
            var button=Hud.FindChildren("*","Button",true,false).OfType<Button>()
                .Single(b=>b.Text==title);
            Check(!button.Disabled,title+" disabled");
            button.EmitSignal(Button.SignalName.Pressed);
            await Delay(.4);
        }
        var self=p.Creature;
        var normal=PlayerFrame(self);
        var combat=self.CombatState!;
        await Capture("komori");
        await Press("切到小森");
        var mori=PlayerFrame(self);
        Check(mori!=normal && Readout().Contains("小森"),"mori");
        await Capture("mori");
        await Play(p,await Give(p,ModelDb.Card<KomoriR09>()),null);
        await Press("变企鹅");
        var penguin=PlayerFrame(self);
        Check(penguin!=normal && penguin!=mori && Readout().Contains("企鹅"),"penguin");
        await Capture("penguin");
        int turn=combat.RoundNumber;
        PlayerCmd.EndTurn(p,false);
        for(int i=0;i<250;i++)
        {
            await Delay(.1);
            if(combat.RoundNumber>turn && combat.CurrentSide==CombatSide.Player &&
                p.PlayerCombatState!.Phase==PlayerTurnPhase.Play)break;
        }
        await Delay(.5);
        Check(combat.RoundNumber>turn && PlayerFrame(self)==normal && Readout().Contains("古守"),"restore komori");
        GD.Print("TEATEST PASS forms Komori");
        Tree.Quit();
    }
    static async Task CheckMask(Player p)
    {
        bool mask=Flag("MASK");
        var original=PlayerFrame(p.Creature);
        var combat=p.Creature.CombatState!;
        var sprite=NCombatRoom.Instance!.GetCreatureNode(p.Creature)!.Visuals.GetNode<Sprite2D>("%Visuals");
        string outfit=sprite.Texture.ResourceName;
        Check(mask?outfit=="TeaPortrait/Oto.mask":outfit is "TeaPortrait/Oto" or "TeaPortrait/Oto.battle","threshold art");
        Check(Readout().Contains(mask?"亮鳞 6":"亮鳞 5"),"threshold scales");
        if(Flag("RENDER"))
        {
            // The animated top bar can still show the previous amount on a slow frame.
            var wallet=Tree.Root.FindChildren("*","",true,false).FirstOrDefault(n=>n.GetType().Name=="NTopBarGold");
            var labels=wallet?.FindChildren("*","",true,false).OfType<Label>().ToList()??[];
            for(int i=0;i<60 && !labels.Any(t=>t.Text==p.Gold.ToString());i++)await Delay(.1);
            GD.Print("TEATEST initial gold "+p.Gold+" visible="+string.Join(",",labels.Select(t=>t.Text)));
        }
        await Capture(mask?"mask":"unmasked");
        if(!mask)await PlayerCmd.SetGold(240,p);
        await Play(p,await Give(p,ModelDb.Card<OtoC14>()),null);
        Check(PlayerFrame(p.Creature)==original && p.Gold==(mask?236:240),"mask after balance change");
        int turn=combat.RoundNumber;
        PlayerCmd.EndTurn(p,false);
        for(int i=0;i<250;i++)
        {
            await Delay(.1);
            if(combat.RoundNumber>turn && combat.CurrentSide==CombatSide.Player &&
                p.PlayerCombatState!.Phase==PlayerTurnPhase.Play)break;
        }
        await Delay(.5);
        Check(combat.RoundNumber>turn && PlayerFrame(p.Creature)==original,"keep outfit across turns");
        GD.Print(mask?"TEATEST PASS mask Oto 240 -> 236":"TEATEST PASS unmasked Oto 239 -> 240");
        Tree.Quit();
    }
    static async Task Capture(string name)
    {
        if(!Flag("RENDER")) return;
        await Delay(.65);
        var root=Tree.Root;
        foreach(var item in new[]{"TeaGuestIcon","TeaTerrace"})
            if(root.FindChild(item,true,false) is Control layer)
                GD.Print($"TEATEST rendering {item} at {layer.GlobalPosition} size {layer.Size} parent {layer.GetParent<Control>().Size}");
        using var image=root.GetTexture().GetImage();
        image.SavePng("user://"+name+".png");
    }
    static async Task<CardModel> Give(Player p,CardModel source)
    {
        var c=p.Creature.CombatState!.CreateCard(source,p);
        await CardPileCmd.AddGeneratedCardToCombat(c,PileType.Hand,p);
        await Delay(.3);
        return c;
    }
    static async Task Play(Player p,CardModel c,Creature? target)
    {
        var state=p.PlayerCombatState!;
        Check(c.TryManualPlay(target),"play refused "+c.Title);
        for(int i=0;i<90;i++)
        {
            await Delay(.12);
            var grid=Hud.FindChildren("*","GridContainer",true,false).OfType<GridContainer>()
                .LastOrDefault(g=>g.IsVisibleInTree()&&!g.IsQueuedForDeletion());
            if(grid!=null && grid.GetChildCount()>0)
            {
                var opts=grid.GetChildren().OfType<Button>().ToArray();
                var button=opts.FirstOrDefault(o=>o.Text.StartsWith("清空")||o.Text.Contains("龙爪")||
                    Flag("SPEND")&&o.Text.Contains("余 198 金")||Flag("MASK")&&o.Text.Contains("余 236 金"))??opts[0];
                GD.Print("TEATEST picked "+button.Text);
                button.EmitSignal(Button.SignalName.Pressed);
            }
            if(!state.Hand.Cards.Contains(c)&&!CombatManager.Instance.IsExecutingCardOrPotionEffect(p))
            {
                await Delay(.35);
                return;
            }
        }
        throw new Exception("stuck "+c.Title);
    }
    static async Task CheckClaw(Player p,Creature target)
    {
        var pcs=p.PlayerCombatState!;
        Engine.TimeScale=2;
        await PlayerCmd.SetGold(202,p);
        var starter=pcs.Hand.Cards.OfType<OtoB04>().FirstOrDefault()??await Give(p,ModelDb.Card<OtoB04>());
        await Play(p,starter,null);
        Check(pcs.Hand.Cards.OfType<OtoC03>().Count()==1 && pcs.Energy==2,"missing generated claw");
        async Task Attack(CardModel c,int dmg)
        {
            int hp=target.CurrentHp;
            await Play(p,c,target);
            GD.Print($"TEATEST {c.Title} dealt {hp-target.CurrentHp}, energy={pcs.Energy}");
            Check(hp-target.CurrentHp==dmg && pcs.Energy==2,"attack delta "+c.Title);
        }
        await Attack(pcs.Hand.Cards.OfType<OtoC03>().Single(),3);
        await Attack(await Give(p,ModelDb.Card<OtoC07>()),6);
        await Play(p,await Give(p,ModelDb.Card<OtoU15>()),null);
        Check(pcs.Hand.Cards.OfType<OtoC07>().Count()==1,"missing recovered eye");
        await Attack(pcs.Hand.Cards.OfType<OtoC03>().Single(),5);
        Check(Readout().Contains("12"),"interest display "+Readout());
        await Attack(pcs.Hand.Cards.OfType<OtoC07>().Single(),6);
        // The game checks victory after a player action. Leave one HP, then use
        // the standard input path so the after-victory hooks run normally.
        await CreatureCmd.Damage(new BlockingPlayerChoiceContext(),target,target.CurrentHp-1,ValueProp.Unpowered,p.Creature,null,null);
        var finisher=pcs.Hand.Cards.OfType<OtoB01>().FirstOrDefault()??await Give(p,ModelDb.Card<OtoB01>());
        Check(finisher.TryManualPlay(target),"finisher refused");
        for(int i=0;i<80&&p.Gold==202;i++)await Delay(.15);
        Check(target.IsDead && !CombatManager.Instance.IsInProgress,"combat not complete");
        Check(p.Gold==214,"expected 202+12 gold, got "+p.Gold);
        GD.Print("TEATEST PASS combo Oto 3+6+5+6 gold="+p.Gold);
        Tree.Quit();
    }
    static async Task CheckSpending(Player p,Creature target)
    {
        var pcs=p.PlayerCombatState!;
        Engine.TimeScale=2;
        var bottle=p.Potions.OfType<BottledPalace>().Single();
        bottle.EnqueueManualUse(p.Creature);
        for(int i=0;i<100 && (pcs.Hand.Cards.OfType<OtoC03>().Count()<2 ||
             CombatManager.Instance.IsExecutingCardOrPotionEffect(p));i++)await Delay(.12);
        var claws=pcs.Hand.Cards.OfType<OtoC03>().OrderBy(c=>c.IsUpgraded).ToArray();
        Check(claws.Length==2 && !claws[0].IsUpgraded && claws[1].IsUpgraded,"bottle cards");
        int before=target.CurrentHp;
        await Play(p,claws[0],target);
        Check(before-target.CurrentHp==5,"shop bonus to claw");
        await Play(p,claws[1],target);
        Check(before-target.CurrentHp==14,"shop bonus plus growth");
        var purchase=pcs.Hand.Cards.OfType<OtoB03>().FirstOrDefault()??await Give(p,ModelDb.Card<OtoB03>());
        await Play(p,purchase,target);
        Check(p.Gold==198 && p.Creature.Block==4 && before-target.CurrentHp==25,"purchase");
        Check(Readout().Contains("亮鳞 5")&&Readout().Contains("预计利息 9"),"scales moved "+Readout());
        GD.Print($"TEATEST cash purchase hp={p.Creature.MaxHp}, gold={p.Gold}, HUD="+Readout());
        await CreatureCmd.Damage(new BlockingPlayerChoiceContext(),target,target.CurrentHp-1,ValueProp.Unpowered,p.Creature,null,null);
        var final=pcs.Hand.Cards.OfType<OtoB01>().FirstOrDefault()??await Give(p,ModelDb.Card<OtoB01>());
        Check(final.TryManualPlay(target),"finisher refused");
        for(int i=0;i<90 && p.Gold==198;i++)await Delay(.14);
        Check(p.Gold==207 && target.IsDead,"expected 198+9, got "+p.Gold);
        GD.Print("TEATEST PASS spend Oto 202-4+9=207 bottle=5+9");
        Tree.Quit();
    }

    static async Task CheckBoss(Player p)
    {
        var combat=p.Creature.CombatState!;
        var boss=combat.HittableEnemies.Single();
        Check(boss.Monster is Paryi,"incorrect boss");
        int max=boss.MaxHp;
        Check(max==700 && boss.CurrentHp==max,"unexpected initial Paryi HP "+boss.CurrentHp);
        if(Flag("GATE"))GD.Print("TEATEST Paryi hp 700");
        int weakened=max/2-5;
        Check(Frame(boss).Position==Vector2.Zero,"projection sprite");
        await Capture("paryi");
        var ctx=new BlockingPlayerChoiceContext();
        async Task Round()
        {
            int before=combat.RoundNumber;
            PlayerCmd.EndTurn(p,false);
            for(int j=0;j<220;j++)
            {
                await Delay(.12);
                if(combat.RoundNumber>before && combat.CurrentSide==CombatSide.Player && p.PlayerCombatState!.Phase==PlayerTurnPhase.Play)break;
            }
            await Delay(.7);
            GD.Print($"TEATEST boss hp={boss.CurrentHp}, player={p.Creature.CurrentHp} round={combat.RoundNumber} next={boss.Monster!.NextMove.Id} phase={p.PlayerCombatState!.Phase} HUD={Readout()}");
            Check(combat.RoundNumber>before,"stuck enemy turn");
        }
        Engine.TimeScale=2;
        await CreatureCmd.Damage(ctx,boss,4,ValueProp.Unpowered,p.Creature,null,null);
        Check(boss.CurrentHp==max,"projection "+boss.CurrentHp);
        await CreatureCmd.Damage(ctx,boss,max-weakened,ValueProp.Unpowered,p.Creature,null,null);
        Check(boss.CurrentHp==weakened,"break projection "+boss.CurrentHp);
        await Round();
        Check(boss.Monster!.NextMove.Id=="DRAFT_MOVE","phase switch");
        Check(boss.Monster.Title.GetFormattedText()=="太阳神帕里" && Readout().Contains("太阳神帕里"),"solar title "+Readout());
        Check(Frame(boss).Position==new Vector2(627,0),"solar sprite");
        if(Flag("SLEEP"))
        {
            await Play(p,await Give(p,ModelDb.Card<ShioriC16>()),boss);
            Check(boss.IsStunned,"not asleep");
            CheckSupport(p,false,true);
            await Round();
            Check(boss.Monster.NextMove.Id=="DRAFT_MOVE","did not return to solar phase");
            CheckSupport(p,false);
        }
        await Round();
        Check(combat.HittableEnemies.Any(e=>e.Monster is Sketch && e.CurrentHp==e.MaxHp),"missing sketch");
        await Capture("solar");
        await CreatureCmd.Heal(p.Creature,70);
        await Round();
        Check(!combat.HittableEnemies.Any(e=>e.Monster is Sketch),"sketch not cleared");
        if(Hero=="Shiori")Check(p.PlayerCombatState!.Hand.Cards.Count==3,"draw penalty");
        if(Flag("SLEEP"))
        {
            await CreatureCmd.Heal(p.Creature,70);
            await Round();
            var sketch=combat.HittableEnemies.Single(c=>c.Monster is Sketch);
            await Play(p,await Give(p,ModelDb.Card<ShioriR11>()),sketch);
            await Play(p,await Give(p,ModelDb.Card<ShioriU18>()),boss);
            Check(sketch.IsStunned && boss.IsStunned,"double sleep");
            await Round();
            Check(!combat.HittableEnemies.Any(e=>e.Monster is Sketch) && boss.Monster.NextMove.Id=="DRAFT_MOVE","did not interrupt finish");
            Check(p.PlayerCombatState!.Hand.Cards.Count==5,"penalty after interruption");
            GD.Print("TEATEST interrupted finish without penalty");
        }
        if(Hero=="Oto")Check(boss.Block==24,"missing 24 block");
        if(Hero=="Rin")Check(boss.CurrentHp==weakened+20,"missing 20 heal");
        if(Hero=="Aine")
        {
            var hand=p.PlayerCombatState!.Hand.Cards;
            Check(hand[0].EnergyCost.GetResolved()==2 && hand[^1].EnergyCost.GetResolved()==2,"edge penalty");
        }
        await CreatureCmd.Damage(ctx,boss,boss.Block+boss.CurrentHp-1,ValueProp.Unpowered,p.Creature,null,null);
        var attack=await Give(p,p.Character.StartingDeck.First(c=>c.Type==CardType.Attack));
        Check(attack.TryManualPlay(boss),"finisher refused");
        for(int i=0;i<100 && CombatManager.Instance.IsInProgress;i++)await Delay(.12);
        Check(boss.IsDead && !CombatManager.Instance.IsInProgress,"boss survives lethal");
        if(Flag("GATE"))
        {
            await Delay(.8);
            await RunManager.Instance.EnterNextAct();
            await Delay(.8);
            Check(p.RunState.CurrentRoom?.IsVictoryRoom==true,"no victory room");
            GD.Print("TEATEST reached ending");
        }
        GD.Print("TEATEST PASS boss "+Hero);
        Tree.Quit();
    }
    internal static void Accept(Player p)
    {
        var join=AccessTools.Method(typeof(TeaHero).Assembly.GetType("Tea.TeaRoute")!,"Join");
        join.Invoke(null,[p]);
    }
    static async Task CheckAct(Player p,bool full)
    {
        var rm=RunManager.Instance;
        var run=(RunState)p.RunState;
        var originals=run.Acts.Select(a=>(a.BossEncounter.Id,a.SecondBossEncounter?.Id)).ToArray();
        Check(originals.Length==3,"unexpected automatic act");
        if(Flag("A10"))Accept(p);
        await rm.EnterAct(2,false);
        FurCoat? coat=null;
        if(full)
        {
            coat=(FurCoat)await RelicCmd.Obtain<FurCoat>(p);
            Check(coat.FurCoatActIndex==2 && coat.GetMarkedCoords() is {Count:>0},"native marks missing");
            // Reproduce an overlap on both fourth-act coordinates without
            // relying on the seed of this separate UI test.
            AccessTools.PropertySetter(typeof(FurCoat),"FurCoatCoordCols").Invoke(coat,[new[]{3,3}]);
            AccessTools.PropertySetter(typeof(FurCoat),"FurCoatCoordRows").Invoke(coat,[new[]{2,3}]);
            Check(coat.GetMarkedCoords() is {Count:2},"third-act marks lost");
        }
        if(Flag("A10"))
        {
            Check(run.Act.HasSecondBoss && run.Map.SecondBossMapPoint!=null,"missing double boss");
            GD.Print("TEATEST double boss "+run.Act.BossEncounter.Id+" "+run.Act.SecondBossEncounter!.Id);
        }
        Accept(p); Accept(p);
        Check(run.Acts.Count==4 && run.Acts[^1] is TeaAct &&
            run.Acts.Take(3).Select(a=>(a.BossEncounter.Id,a.SecondBossEncounter?.Id)).SequenceEqual(originals),
            "extra act changed original bosses");
        if(full) p.Creature.SetCurrentHpInternal(p.Creature.MaxHp-12);
        await rm.EnterNextAct();
        if(full)Check(p.Creature.CurrentHp==p.Creature.MaxHp-(Flag("A10")?3:0),"inter-act healing "+p.Creature.CurrentHp);
        GD.Print("TEATEST arrival "+p.Creature.CurrentHp+"/"+p.Creature.MaxHp);
        Check(run.CurrentActIndex==3 && run.Act.BossEncounter is TeaFinale,"no fourth act");
        if(coat!=null)
        {
            Check(coat.GetMarkedCoords()==null,"third-act marks active at tea party");
            GD.Print("TEATEST fur coat scoped");
        }
        GD.Print("TEATEST last act "+run.Act.BossEncounter.Title.GetFormattedText());
        await Delay(.65);
        var save=rm.ToSave(null);
        var restored=RunState.FromSerializable(save);
        Check(restored.Act is TeaAct && restored.Act.BossEncounter is TeaFinale &&
            restored.Act.GetRoomsDebug().NextEliteEncounter is TeaGate,"fourth act save");
        var map=new SavedActMap(save.Acts[3].SavedMap!);
        var start=map.StartingMapPoint;
        var shop=start.Children.Single();
        var elite=shop.Children.Single();
        Check(start.PointType==MapPointType.RestSite && shop.PointType==MapPointType.Shop &&
            elite.PointType==MapPointType.Elite && elite.Children.Single()==map.BossMapPoint &&
            map.BossMapPoint.Children.Count==0 && map.SecondBossMapPoint==null,"fourth act connections");
        GD.Print("TEATEST fourth map restored");
        async Task Travel(MapPoint node)
        {
            var screen=NMapScreen.Instance!;
            if(!screen.IsOpen)rm.Proceed();
            await Delay(.45);
            var points=screen.FindChildren("*","",true,false).OfType<NMapPoint>().Where(q=>!q.IsQueuedForDeletion()).ToList();
            var live=points.Single(q=>q.Point.coord==node.coord);
            Check(live.State.ToString()=="Travelable","not reachable "+live.Point.PointType+" "+live.State);
            GD.Print("TEATEST travel "+node.PointType+" "+live.State);
            await screen.TravelToMapCoord(node.coord);
        }
        if(full)
        {
            await Delay(2.5);
            await Capture("act4");
            foreach(var node in new[]{start,shop,elite})
            {
                await Travel(node);
                await Delay(.8);
                var kind=run.CurrentRoom!.RoomType;
                Check(kind.ToString()==node.PointType.ToString(),"wrong room "+kind);
                GD.Print("TEATEST visited "+kind);
                await Capture("act4-"+kind);
            }
            var cm=CombatManager.Instance;
            for(int i=0;i<100 && p.PlayerCombatState?.Phase!=PlayerTurnPhase.Play;i++) await Delay(.1);
            var guards=p.Creature.CombatState!.HittableEnemies.ToArray();
            Check(guards.Length==2 && guards[0].Monster is PaperKnife && guards[1].Monster is Palette,"wrong gate");
            Check(guards[0].CurrentHp==185 && guards[1].CurrentHp==165,"gate initial HP");
            GD.Print("TEATEST gate hp 185 165");
            Check(Frame(guards[0]).Position==new Vector2(0,627) && Frame(guards[1]).Position==new Vector2(627,627),"gate sprites");
            await CreatureCmd.Kill(guards,true);
            await cm.CheckWinCondition();
            for(int i=0;i<100 && cm.IsInProgress;i++) await Delay(.1);
            Check(!cm.IsInProgress,"gate ending");
            await Delay(.6);
        }
        if(Flag("RESUME"))p.Creature.SetCurrentHpInternal(p.Creature.MaxHp-11);
        if(full)await Travel(map.BossMapPoint);
        else await rm.EnterMapCoord(map.BossMapPoint.coord);
    }
    // Use two OS processes. The second one can only recover the run through
    // the game's own on-disk save in this test's disposable Steam-free profile.
    static async Task ReloadFourthAct(NMainMenu menu)
    {
        var read=SaveManager.Instance.LoadRunSave();
        Check(read.Success && read.SaveData!=null,"cold save not found "+read.Status);
        var snapshot=RunState.FromSerializable(read.SaveData!);
        Check(snapshot.Acts.Count==4 && snapshot.Act is TeaAct && snapshot.Act.BossEncounter is TeaFinale,
            "missing tea act after cold load");
        var hero=snapshot.Players.Single();
        Check(hero.Character is TeaHero tea && tea.Info.Key==Hero && hero.Creature.CurrentHp==hero.Creature.MaxHp-11,
            "saved player changed");
        var resume=AccessTools.Method(typeof(NMainMenu),"OnContinueButtonPressedAsync");
        await (Task)resume.Invoke(menu,null)!;
        var rm=RunManager.Instance;
        var state=rm.DebugOnlyGetState()!;
        Check(state.CurrentActIndex==3 && state.CurrentRoom is CombatRoom {Encounter:TeaFinale},
            "resume opened wrong room");
        var p=state.Players.Single();
        for(int i=0;i<130 && p.PlayerCombatState?.Phase!=PlayerTurnPhase.Play;i++)await Delay(.1);
        Check(p.PlayerCombatState?.Phase==PlayerTurnPhase.Play && p.Creature.CurrentHp==hero.Creature.CurrentHp &&
            p.Gold==hero.Gold && p.Deck.Cards.Select(c=>c.Id).SequenceEqual(hero.Deck.Cards.Select(c=>c.Id)) &&
            p.Relics.Select(r=>r.Id).SequenceEqual(hero.Relics.Select(r=>r.Id)),"lost state or healed twice");
        Check(Readout().Contains("帕里"),"boss HUD not restored");
        GD.Print($"TEATEST cold resume {Hero} hp={p.Creature.CurrentHp} deck={p.Deck.Cards.Count} gold={p.Gold}");
        await CheckBoss(p);
    }
    static async Task Verify(NMainMenu menu)
    {
        try
        {
            GD.Print("TEATEST menu ready");
            await Delay(2);
            var heroes=ModelDb.AllCharacters.OfType<TeaHero>().ToList();
            Check(heroes.Count==7,"hero count "+heroes.Count);
            if(Flag("EXAMPLES"))
            {
                await Campaign.CheckExamples(heroes);
                Tree.Quit();return;
            }
            if(Flag("GLASS"))
            {
                CheckForeignPools(heroes);
                Tree.Quit();return;
            }
            if(Flag("CARDS"))
            {
                await Campaign.CardChecks(heroes.Single(c=>c.Info.Key==Hero));
                Tree.Quit();return;
            }
            if(Flag("COLD"))
            {
                SaveManager.Instance.SetFtuesEnabled(false);
                await ReloadFourthAct(menu);
                return;
            }
            if(System.Environment.GetEnvironmentVariable("TEA_CAMPAIGN") is string config)
            {
                await Campaign.Run(heroes,config);
                GD.Print("TEATEST PASS campaign");
                Tree.Quit();
                return;
            }
            int illustrated=0,withTips=0,tipsCount=0;
            foreach(var h in heroes)
            {
                var cards=h.CardPool.AllCards.OfType<TeaCard>().ToList();
                GD.Print($"TEATEST pool {h.Title.GetFormattedText()} {cards.Count} starters {h.StartingDeck.Count()}");
                Check(cards.Count==(h.Info.Key=="Komori"?93:91),"unexpected pool size");
                Check(UnlockState.none.Characters.Contains(h),"locked");
                Check(h.StartingDeck.Count()==10 && h.StartingRelics.Single() is TeaRelic,"inventory");
                foreach(var card in cards)
                {
                    Check(card.Title==card.D.Name,card.Title+" expected "+card.D.Name);
                    var copy=card.ToMutable();
                    if(card.Portrait is AtlasTexture) illustrated++;
                    Check(card.Portrait!=null,card.Title+" no portrait");
                    var expected=card.Localization.Where(e=>e.Item1.StartsWith("help")).Select(e=>e.Item2).ToArray();
                    if(expected.Length>0)
                    {
                        var tips=card.HoverTips.OfType<HoverTip>().Where(t=>t.Id.Contains(".help")).ToArray();
                        Check(expected.SequenceEqual(tips.SelectMany(t=>new[]{t.Title,t.Description})),"missing help "+card.Title);
                        withTips++; tipsCount+=tips.Length;
                    }
                    var initial=copy.GetDescriptionForPile(PileType.None);
                    Check(initial.Contains(card.D.Text),"wrong description "+card.Title+" "+initial);
                    copy.UpgradeInternal(true);
                    var upgraded=copy.GetDescriptionForPile(PileType.None);
                    Check(copy.IsUpgraded&&upgraded.Contains(card.D.Final),"upgrade "+card.Title+" "+upgraded);
                    if(card.D.Cost>=0)Check(copy.EnergyCost.GetResolved()==card.D.Cost+card.D.Delta,"cost "+card.Title);
                    if(card.D.Upgrade.Contains("移除消耗"))Check(!copy.Keywords.Contains(CardKeyword.Exhaust),"keyword");
                    if(card.D.Id=="B03")GD.Print("TEATEST upgraded "+card.Title+" "+upgraded.Replace("\n"," "));
                }
            }
            var neutral=ModelDb.CardPool<ColorlessCardPool>().AllCards
                .Concat(ModelDb.CardPool<EventCardPool>().AllCards).OfType<NeutralTeaCard>().ToList();
            Check(neutral.Count==7 && neutral.All(c=>c.Portrait!=null),"neutral portraits");
            illustrated+=neutral.Count(c=>c.Portrait is AtlasTexture);
            GD.Print($"TEATEST tips cards={withTips} tips={tipsCount}");
            Check(withTips>=350 && tipsCount>=400,"missing glossary");
            GD.Print($"TEATEST illustrated cards {illustrated}");
            Check(illustrated==64,"missing custom portraits "+illustrated);
            var visits=ModelDb.AllSharedEvents.OfType<TeaVisit>().ToArray();
            Check(visits.Length==7,"events: "+visits.Length);
            List<Texture2D> goods=[
                ModelDb.Potion<WakeUpTea>().Image,ModelDb.Potion<RainbowSoda>().Image,
                ModelDb.Relic<SeventhChair>().Icon,ModelDb.Relic<SparePlug>().Icon,ModelDb.Relic<ChocolateRadio>().Icon,
                ModelDb.Relic<TeaSleepy>().Icon,ModelDb.Relic<TeaReceipt>().Icon,ModelDb.Relic<TeaPackedCake>().Icon,
                ModelDb.Relic<TeaHotDish>().Icon,ModelDb.Relic<TeaPetErrand>().Icon
            ];
            foreach(var h in heroes)
            {
                goods.Add(h.PotionPool.AllPotions.OfType<TeaDrink>().Single().Image);
                goods.Add(h.RelicPool.AllRelics.OfType<TeaKeepsake>().Single().Icon);
            }
            Check(goods.Count==24 && goods.OfType<AtlasTexture>().Select(t=>(t.Atlas,t.Region)).Distinct().Count()==24,
                "duplicate inventory icons");
            GD.Print("TEATEST 24 item icons");
            Check(ModelDb.CardPool<ColorlessCardPool>().AllCards.OfType<NeutralTeaCard>().Count()==5,"neutral pool");
            Check(ModelDb.CardPool<EventCardPool>().AllCards.OfType<NeutralTeaCard>().Count()==2,"event pool");
            foreach(var h in heroes)
            {
                Check(h.PotionPool.AllPotions.OfType<TeaDrink>().Count()==1,"potion for "+h.Info.Key);
                Check(h.RelicPool.AllRelics.OfType<TeaKeepsake>().Count()==1,"relic for "+h.Info.Key);
                Check(h.StartingRelics[0].Icon!=null,"missing relic icon "+h.Info.Key);
            }
            GD.Print("TEATEST catalog valid");
            if(Flag("SELECT"))
            {
                MegaCrit.Sts2.Core.Saves.SaveManager.Instance.SetFtuesEnabled(false);
                var screen=menu.SubmenuStack.GetSubmenuType<NCharacterSelectScreen>();
                screen.InitializeSingleplayer();
                menu.SubmenuStack.Push(screen);
                await Delay(1);
                var heroButtons=screen.FindChildren("*","",true,false).OfType<NCharacterSelectButton>()
                    .Where(b=>b.Character is TeaHero && !b.IsRandom).ToList();
                Check(heroButtons.Count==7,"menu count "+heroButtons.Count);
                foreach(var choice in heroButtons)
                {
                    var hero=(TeaHero)choice.Character;
                    Check(!choice.IsLocked,"locked "+hero.Info.Key);
                    choice.Select();
                    await Delay(.5);
                    var panel=screen.GetNode<TextureRect>("AnimatedBg/TeaRoom");
                    var seal=panel.GetNode<TextureRect>("TeaSeal");
                    Check(seal.Texture!=null && panel.Texture!=null && choice.IsSelected,"cannot select "+hero.Info.Key);
                    if(Flag("REQUIRE_PORTRAITS") || seal.Texture!.ResourceName.StartsWith("TeaPortrait/"))
                    {
                        Check(seal.Texture!.ResourceName.Split('.')[0]=="TeaPortrait/"+hero.Info.Key,"wrong menu portrait");
                        Check(seal.HasNode("TeaFootlight"),"missing selection light");
                        if(Flag("REQUIRE_PORTRAITS") && !seal.Texture.ResourceName.Contains('.'))
                            Check(choice.FindChildren("*","TextureRect",true,false).OfType<TextureRect>()
                                .Any(icon=>icon.Texture?.ResourceName=="TeaFace/"+hero.Info.Key),"missing face "+hero.Info.Key);
                        var area=seal.GetGlobalTransformWithCanvas()*new Rect2(Vector2.Zero,seal.Size);
                        var viewport=seal.GetViewportRect().Size;
                        Check(seal.MouseFilter==Control.MouseFilterEnum.Ignore && area.Size.Y>viewport.Y*.61f &&
                            area.Position.Y>viewport.Y*.02f && area.End.Y<viewport.Y*.81f &&
                            area.Position.X>viewport.X*.475f && area.End.X<viewport.X*.914f,
                            $"portrait overlaps interface {area} in {viewport}");
                        GD.Print($"TEATEST portrait menu {seal.Texture.ResourceName} source={seal.Texture.GetSize()}");
                        await Capture("portrait-"+hero.Info.Key);
                    }
                    var relic=screen.GetNode<RichTextLabel>("InfoPanel/VBoxContainer/Relic/Description");
                    var details=relic.GetNode<Control>("TeaRelicDetails");
                    Check(relic.Text.Split('\n') is {Length:2} teaser && teaser.All(t=>t.Length<=26) && details.GetNode<Label>("Overlay/Panel/Text/Rules").Text.Replace("\n","")==hero.Info.Description,
                        "relic selection "+hero.Info.Key);
                    GD.Print($"TEATEST short relic {hero.Info.Key} {relic.Text.Length} {details.Size}");
                    if(hero.Info.Key=="Oto" && Flag("RENDER"))
                    {
                        await Capture("selection");
                        details.GetViewport().WarpMouse(details.GetGlobalRect().GetCenter());
                        await Delay(1.3);
                        GD.Print("TEATEST at relic "+details.GetViewport().GuiGetHoveredControl()?.Name);
                        Check(details.GetNode<PanelContainer>("Overlay/Panel").IsVisibleInTree(),"relic details hidden");
                        await Capture("details");
                    }
                    GD.Print($"TEATEST menu {hero.Info.Key} visible={choice.IsVisibleInTree()} x={choice.GlobalPosition.X} size={panel.Size} seal={seal.Size} art={panel.Texture?.GetSize()}");
                }
                var native=screen.FindChildren("*","",true,false).OfType<NCharacterSelectButton>()
                    .First(b=>!b.IsRandom&&!b.IsLocked&&b.Character is not TeaHero);
                native.Select();await Delay(.45);
                Check(screen.GetNodeOrNull<Control>("InfoPanel/VBoxContainer/Relic/Description/TeaRelicDetails")==null,
                    "hover on a base character");
                GD.Print("TEATEST native relic restored");
                GD.Print("TEATEST PASS select 7/7");
                Tree.Quit();
                return;
            }
            var pick=heroes.Single(h=>h.Info.Key==Hero);
            var p=Player.CreateForNewRun(pick,UnlockState.all,1);
            LocalContext.NetId=1;
            GD.Print("TEATEST run "+Hero);
            MegaCrit.Sts2.Core.Saves.SaveManager.Instance.SetFtuesEnabled(false);
            await NGame.Instance!.StartNewSingleplayerRun(p,false,[ModelDb.Act<Overgrowth>(),ModelDb.Act<Hive>(),ModelDb.Act<Glory>()],[],"TEAPARTY",GameMode.Standard,false,Flag("A10")?10:0);
            // Keep startup test-only, then let normal room entry save to
            // this case's private profile for the next process to resume.
            if(Flag("RESUME"))
                AccessTools.PropertySetter(typeof(RunManager),nameof(RunManager.ShouldSave))
                    .Invoke(RunManager.Instance,[true]);
            GD.Print("TEATEST entered act");
            await Delay(0.5);
            foreach(var original in visits)
            {
                var visit=original.ToMutable();
                await visit.BeginEvent(p,null,false);
                Check(visit.CurrentOptions.Count==3,original.Title.GetFormattedText());
                Check(visit.CurrentOptions.All(o=>o.Title.GetFormattedText().Length>0),"option text");
                Check(visit.CreateInitialPortrait() is AtlasTexture t && t.Region.Size==new Vector2(608,304),"event icon");
                await visit.CurrentOptions.Last().Chosen();
            }
            GD.Print("TEATEST visits 7/7");
            if(Flag("MASK")||Flag("UNMASKED"))await PlayerCmd.SetGold(Flag("MASK")?240:239,p);
            if(Flag("SPEND"))
            {
                int initial=p.Creature.MaxHp;
                var visit=visits.OfType<TeaDragonSale>().Single().ToMutable();
                await visit.BeginEvent(p,null,false);
                await visit.CurrentOptions[1].Chosen();
                Check(p.Creature.MaxHp==initial+5&&p.Gold==55,"dragon presale");
                await PlayerCmd.SetGold(202,p);
                await PotionCmd.TryToProcure<BottledPalace>(p);
                var curl=(HeartCurl)await RelicCmd.Obtain<HeartCurl>(p);
                curl.HasReceipt=true;
                var copy=Player.FromSerializable(p.ToSerializable());
                Check(copy.Relics.OfType<HeartCurl>().Single().HasReceipt,"receipt lost in save");
            }
            if(Flag("UPGRADE"))
            {
                var from=p.Relics.OfType<TeaRelic>().Single();
                var to=from.GetUpgradeReplacement()!;
                Check(to is RefinedTeaRelic,"upgrade missing");
                await RelicCmd.Replace(from,to.ToMutable());
                Check(p.Relics.OfType<TeaRelic>().Single() is RefinedTeaRelic,"upgrade duplicate");
                GD.Print("TEATEST starter upgraded "+to.Title.GetFormattedText());
            }
            bool boss=Flag("BOSS");
            if(boss) await CheckAct(p,Flag("GATE"));
            else await RunManager.Instance.EnterRoomDebug(RoomType.Monster,
                model:ModelDb.Encounter<ShrinkerBeetleWeak>().ToMutable(),showTransition:false);
            GD.Print("TEATEST entered room");
            var cm=CombatManager.Instance;
            for(int i=0;i<100 && (p.PlayerCombatState?.Hand.Cards.Count<5||p.PlayerCombatState?.Phase!=PlayerTurnPhase.Play||cm.PlayerActionsDisabled||p.PlayerCombatState==null);i++) await Delay(.12);
            await Delay(.7);
            var state=p.PlayerCombatState!;
            GD.Print("TEATEST initial hand "+string.Join(",",state.Hand.Cards.Select(c=>c.Title)));
            Check(state.Hand.Cards.Count>=5,"no cards drawn");
            PlayerFrame(p.Creature);
            if (Flag("RESUME"))
            {
                var save=SaveManager.Instance.LoadRunSave();
                Check(save.Success&&save.SaveData?.CurrentActIndex==3,"no auto save before Paryi");
                GD.Print("TEATEST checkpoint ready");
                Tree.Quit();
                return;
            }
            var target=p.Creature.CombatState!.HittableEnemies.First();
            if(boss) {await CheckBoss(p);return;}
            if(Flag("SPEND")) {await CheckSpending(p,target);return;}
            if(Flag("COMBO")) {await CheckClaw(p,target);return;}
            var route=Hud.FindChildren("*","Button",true,false).OfType<Button>().Single(b=>b.Text=="参加茶会");
            Check(!route.Disabled && p.RunState.Acts[^1].BossEncounter is not TeaFinale,"premature join");
            var third=p.RunState.Acts[2].BossEncounter.Id;
            route.EmitSignal(Button.SignalName.Pressed);
            await Delay(.25);
            var decision=Hud.FindChildren("*","GridContainer",true,false).OfType<GridContainer>().Single();
            var selected=decision.GetChild<Button>(Flag("UPGRADE")?0:1);
            selected.EmitSignal(Button.SignalName.Pressed);
            await Delay(.35);
            Check((p.RunState.Acts[^1].BossEncounter is TeaFinale)!=Flag("UPGRADE"),"route selection");
            Check(p.RunState.Acts[2].BossEncounter.Id==third && p.RunState.Acts.Count==(Flag("UPGRADE")?3:4),"third act overwritten");
            GD.Print("TEATEST route "+p.RunState.Acts[^1].BossEncounter.Title.GetFormattedText());
            var restored=RunState.FromSerializable(RunManager.Instance.ToSave(null));
            var rp=restored.Players.Single();
            Check(rp.Character.Id==p.Character.Id && rp.Deck.Cards.Select(c=>c.Id).SequenceEqual(p.Deck.Cards.Select(c=>c.Id)) &&
                rp.Relics.Select(r=>r.Id).SequenceEqual(p.Relics.Select(r=>r.Id)), "save roundtrip inventory");
            Check(restored.Acts[^1].BossEncounter.Id==p.RunState.Acts[^1].BossEncounter.Id,"save roundtrip route");
            GD.Print("TEATEST inventory + route restored");
            if(Flag("FORMS")) {await CheckForms(p);return;}
            if(Flag("MASK")||Flag("UNMASKED")) {await CheckMask(p);return;}
            CheckSupport(p,true);
            await Capture("battle");
            var card1=state.Hand.Cards.OfType<TeaCard>().First(c=>c.D.Id=="B01");
            var hp=target.CurrentHp;
            Check(card1.TryManualPlay(target),"play refused");
            await Delay(2);
            GD.Print($"TEATEST damage {hp-target.CurrentHp} mana {state.Energy} hp {p.Creature.CurrentHp}");
            Check(target.CurrentHp<hp && state.Energy==2,"no attack");
            CheckSupport(p,false);
            var room=NCombatRoom.Instance!;
            var hud=room.GetNodeOrNull<CanvasLayer>("TeaCombat");
            Check(hud!=null,"no HUD");
            string Status()=>string.Join(" ",hud!.FindChildren("*","Label",true,false).Cast<Label>().Select(l=>l.Text));
            GD.Print("TEATEST status "+Status());
            int actions=1;
            var combat=p.Creature.CombatState!;
            int choices=0,ends=0;
            Engine.TimeScale=2.5;
            for(int step=0;step<90 && cm.IsInProgress && !cm.IsEnding;step++)
            {
                if(cm.PlayerActionsDisabled || cm.IsEnemyTurnStarted || combat.CurrentSide!=CombatSide.Player || cm.IsPlayerReadyToEndTurn(p))
                { await Delay(.4);continue; }
                var enemies=combat.HittableEnemies;
                if(enemies.Count==0) break;
                if(cm.IsExecutingCardOrPotionEffect(p)) {await Delay(.15);continue;}
                if(Hero=="Komori")
                {
                    var swap=hud!.FindChildren("*","Button",true,false).OfType<Button>().FirstOrDefault(b=>b.Text=="切到小森"&&!b.Disabled);
                    if(swap!=null)swap.EmitSignal(Button.SignalName.Pressed);
                }
                var next=state.Hand.Cards.OfType<TeaCard>().Where(c=>c.CanPlay()).OrderByDescending(c=>c.D.Id is "B03" or "B04"? 2:c.Type==CardType.Attack?1:0).FirstOrDefault();
                if(next==null)
                {
                    GD.Print("TEATEST end "+Status());
                    PlayerCmd.EndTurn(p,false);
                    ends++;
                    await Delay(1);
                    continue;
                }
                var aim=next.TargetType==TargetType.AnyEnemy ? enemies[0] : null;
                Check(next.TryManualPlay(aim),"card failed "+next.Title);
                actions++;
                for(int j=0;j<65;j++)
                {
                    await Delay(.13);
                    if(!cm.IsInProgress || cm.IsEnding)break;
                    var grid=hud!.FindChildren("*","GridContainer",true,false).OfType<GridContainer>().LastOrDefault(g=>g.IsVisibleInTree());
                    if(grid?.GetChildCount()>0)
                    {
                        var button=grid.GetChild<Button>(0);
                        GD.Print("TEATEST choice "+button.Text); choices++;
                        button.EmitSignal(Button.SignalName.Pressed);
                    }
                    if(!cm.IsExecutingCardOrPotionEffect(p)&&!state.Hand.Cards.Contains(next))break;
                }
                await Delay(.35);
            }
            await Delay(3);
            Check(p.Creature.IsAlive && (target.IsDead || !cm.IsInProgress) && actions>2 && ends>=1,"did not complete combat");
            if(Hero=="Oto")Check(p.Gold==105,"expected 99+6 gold, got "+p.Gold);
            int samples=0;
            foreach(var roomType in new[] {RoomType.Monster,RoomType.Elite,RoomType.Boss})
            for(int trial=0;trial<6;trial++)
            {
                var choices3=CardFactory.CreateForReward(p,3,CardCreationOptions.ForRoom(p,roomType)).Select(result=>result.Card).ToArray();
                Check(choices3.Length==3 && choices3.Select(c=>c.Id).Distinct().Count()==3 && choices3.All(c=>
                    c is TeaCard tc && tc.D.Hero==pick.Info && tc.D.Id[0] is 'C' or 'U' or 'R'),"unexpected reward "+string.Join(',',choices3.Select(c=>c.Id)));
                samples+=3;
            }
            GD.Print("TEATEST reward cards "+samples);
            GD.Print($"TEATEST PASS {Hero} hp={p.Creature.CurrentHp} gold={p.Gold} actions={actions} turns={ends+1} choices={choices}");
        }
        catch(Exception e) {GD.Print("TEATEST FAIL "+e);}
        await Delay(.5);
        Tree.Quit();
    }
}

using Godot;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;
using MegaCrit.Sts2.Core.Nodes.HoverTips;
using MegaCrit.Sts2.Core.Nodes.Orbs;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using Tea;

public static partial class Probe
{
    static async Task CheckMkk(Player p,Creature enemy)
    {
        var visual=NCombatRoom.Instance!.GetCreatureNode(p.Creature)!.Visuals;
        var rack=visual.GetNode<Node2D>("TeaMkkRack");
        var state=p.PlayerCombatState!;
        var hand=state.Hand.Cards;
        enemy.SetMaxHpInternal(600);
        enemy.SetCurrentHpInternal(600);
        await PlayerCmd.GainEnergy(9,p);
        async Task Use<T>() where T:CardModel=>await Play(p,await Give(p,ModelDb.Card<T>()),null);
        Control Slot(int i)=>rack.GetNode<Control>("TeaMkkSlot"+i);
        void Layout(int count,int occupied)
        {
            Check(rack.GetChildCount()==count,"MKK slot count "+count);
            var pets=visual.FindChildren("TeaCompanion*","Node2D",true,false)
                .OfType<Node2D>().Where(x=>x.IsVisibleInTree() && !x.IsQueuedForDeletion())
                .OrderBy(x=>x.Position.X).ToArray();
            Check(pets.Length==occupied,"MKK pet count "+occupied);
            for(int i=0;i<count;i++)
            {
                var hit=Slot(i);
                var ring=hit.GetNode<NOrb>("Ring");
                Check(ring.IsVisibleInTree() && ring.GetNode<CanvasItem>("%Outline").IsVisibleInTree() &&
                      ring.Model==null && (i==0 || hit.Position.X>Slot(i-1).Position.X),"MKK ring "+i);
                if(i<occupied)Check(pets[i].Position.DistanceTo(hit.Position+hit.Size*.5f)<2,"MKK placement "+i);
            }
        }
        // Inspect the game's actual tooltip nodes. Emitting the input signals also
        // works with the headless driver, where no OS cursor is available.
        async Task Hover(int i,string title,string? screenshot,params string[] fragments)
        {
            var slot=Slot(i);
            slot.EmitSignal(Control.SignalName.MouseEntered);
            await Delay(.35);
            var tip=Tree.Root.FindChildren("*","",true,false).OfType<NHoverTipSet>()
                .LastOrDefault(t=>t.IsVisibleInTree() && !t.IsQueuedForDeletion() &&
                    t.FindChildren("*","",true,false).OfType<Label>().Any(l=>l.Text.Contains(title)));
            Check(tip!=null,"MKK tooltip title "+title);
            string text=string.Join(" ",tip!.FindChildren("*","",true,false).OfType<RichTextLabel>()
                .Where(l=>l.IsVisibleInTree()).Select(l=>l.Text));
            GD.Print($"TEATEST MKK {i} {title} "+text.Replace('\n',' '));
            foreach(string value in fragments)Check(text.Contains(value),"MKK tooltip "+title+" missing "+value);
            if(title=="护卫型")Check(!text.Contains("伤害"),"guard should have no attacks");
            if(screenshot!=null)await Capture(screenshot);
            slot.EmitSignal(Control.SignalName.MouseExited);
            await Delay(.15);
            Check(!GodotObject.IsInstanceValid(tip) || !tip.IsVisibleInTree(),"MKK tooltip stayed open");
        }

        Layout(3,1);
        await Hover(0,"攻击型","mkk-start","被动","造成 3 伤害","激发","造成 8 伤害");
        await Hover(1,"空位",null,"最左空位","激发队首");
        foreach(var card in hand.ToArray())await CardPileCmd.Add(card,PileType.Draw);
        int startingHp=enemy.CurrentHp;
        var energy=state.Energy;
        await Play(p,await Give(p,ModelDb.Card<UruB04>()),enemy);
        Check(state.Energy==energy-1 && enemy.CurrentHp==startingHp-14,
            "relay should hit for 6 and evoke the only attacker for 8");
        CheckCounter<TeaFocus>(enemy,null);
        Layout(3,0);
        await Hover(0,"空位",null,"本回合已激发 1 只");

        var cub=await Give(p,ModelDb.Card<UruC19>());
        await Play(p,cub,null);
        Check(state.Energy==energy-1 && state.ExhaustPile.Cards.Contains(cub),"free cub should exhaust");
        Layout(3,1);
        await Hover(0,"攻击型",null,"造成 3 伤害","造成 8 伤害");

        // The rightmost occupied slot is the guard, even with an empty slot after it.
        await Use<UruB03>();
        Layout(3,2);
        var upgraded=await Give(p,ModelDb.Card<UruB04>());
        CardCmd.Upgrade(upgraded);
        int guardBefore=p.Creature.Block;
        energy=state.Energy;
        await Play(p,upgraded,enemy);
        Check(state.Energy==energy-1 && enemy.CurrentHp==startingHp-14-9 &&
            p.Creature.Block==guardBefore+5,"upgraded relay should deal 9 and evoke the guard on the right");
        Layout(3,1);
        await Hover(0,"攻击型",null,"本回合已激发 2 只","造成 3 伤害");
        await PlayerCmd.GainEnergy(2,p);
        await Use<UruU15>();
        Layout(4,2);
        await Hover(1,"共鸣型","mkk-signal","提供 1 点母星信号","获得 3 点母星信号");
        await Hover(0,"攻击型",null,"造成 4 伤害","造成 9 伤害");
        await Use<UruC17>();
        await Hover(2,"补给型","mkk-supply","额外抽 1 张牌","立即抽 2 张牌");
        await Use<UruB03>();
        Layout(4,4);
        await Hover(3,"护卫型","frost","获得 3 格挡","获得 6 格挡");
        await Use<UruR13>();
        Layout(6,5);
        await Capture("mkk-six");
        await Hover(4,"蓄力型",null,"攻击力 1。","攻击力增加 3","造成 3 伤害");
        await Use<UruC18>();
        await Hover(4,"蓄力型","charge","攻击力 6。","造成 13 伤害");
        await Use<UruC13>();
        Layout(6,4);
        await Hover(0,"共鸣型",null,"本回合已激发 3 只");
        await Hover(4,"空位",null,"最左空位");
        await Use<UruC13>();
        await Hover(0,"补给型",null,"母星信号 3","本回合临时 3");
        await Hover(1,"护卫型",null,"获得 5 格挡","获得 8 格挡");
        int before=hand.Count;
        await Use<UruC13>();
        Check(hand.Count==before+2,"MKK supply evoke draw");
        Layout(6,2);
        await Use<UruU22>();
        await Hover(0,"蓄力型","fire","对全体造成 9 伤害","回到队尾","造成 15 伤害");
        await Use<UruU17>();
        await Hover(1,"蓄力型",null,"攻击力 6。","攻击力增加 3");
        Layout(6,2);
        await Use<UruU17>();
        await Hover(1,"蓄力型",null,"攻击力 9。","造成 21 伤害");
        await PowerCmd.Apply<DexterityPower>(new BlockingPlayerChoiceContext(),p.Creature,3,p.Creature,null);
        int block=p.Creature.Block, hp=enemy.CurrentHp;
        await Use<UruU24>();
        Check(p.Creature.Block==block+11+5 && enemy.CurrentHp==hp,"guard action ignores dexterity");
        await Use<UruC13>();
        Check(p.Creature.Block==block+11+5+9+8 && enemy.CurrentHp==hp,"guard evoke ignores dexterity");
        var cubPlus=await Give(p,ModelDb.Card<UruC19>());
        CardCmd.Upgrade(cubPlus);
        energy=state.Energy;
        block=p.Creature.Block;
        await Play(p,cubPlus,null);
        Check(state.Energy==energy && p.Creature.Block==block && state.DiscardPile.Cards.Contains(cubPlus),
            "upgraded cub should remain free and go to discard without adding block");
        Layout(6,2);
        await Hover(1,"攻击型",null,"造成 6 伤害","造成 11 伤害");
        GD.Print("TEATEST PASS mkk Uru 3 4 6 slots 5 breeds");
        Tree.Quit();
    }
}

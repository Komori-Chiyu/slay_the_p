using System;

namespace Tea;

internal sealed partial class KomoriKit : Kit
{
    private enum Form { Komori, Mori, Penguin }
    private Form form;
    private bool freeSwap = true, visitedHome, visitedMori;
    private int points, swaps, penguins, minions, totalMinions, glideDraws;
    private int firstDraw, secondDraw, rehearsal, gamepads, homeCards, homeBlock;
    private int moriPoints, minionPoints, moriStrength, coat, minionGuard;
    private int rallies, parade, debut, debutDraw, wishes, tour, payroll;
    private int coach, training, premiere;

    private bool Penguin => form == Form.Penguin;
    private int FirstBonus => form switch { Form.Mori => 4, Form.Penguin => 5, _ => 0 };
    private string FormName => form switch { Form.Mori => "小森", Form.Penguin => "企鹅", _ => "古守" };

    public override string Status =>
        $"{FormName} · 变身 {points}/5 · 本回合切换 {swaps} · 肉肉 {minions}（本场 {totalMinions}）";

    public override string[] Buttons => Penguin ? [] :
        [freeSwap ? (form == Form.Komori ? "切到小森" : "回到古守") : "已免费切换",
         points >= 5 ? "变企鹅" : $"变身 {points}/5"];

    public override int Income(int amount) => form == Form.Mori ? amount * 3 / 2 : amount;

    private void Gain(int n) => points = Math.Min(points + n, 5);

    public override async Task Action(int i)
    {
        if (Penguin) return;
        if (i == 0 && freeSwap)
        {
            freeSwap = false;
            await Toggle();
        }
        else if (i == 1 && points == 5)
        {
            form = Form.Penguin;
            points = 0;
            penguins++;
            if (Late) await Buff("str", 2);
            
            await Mana(1 + wishes);
            if (wishes > 0 || EnhancedStarter) await Draw(2 * wishes + (EnhancedStarter ? 2 : 0));
            if (coach > 0) await Guard(5 * coach);
            if (tour > 0)
            {
                await Add("T01", tour);
                await Add("T02", tour);
            }
        }
    }

    private Task Toggle() => Switch(form == Form.Komori ? Form.Mori : Form.Komori);

    private async Task Switch(Form next)
    {
        if (Penguin || form == next) return;
        form = next;
        swaps++;
        if (swaps == 1)
        {
            Gain(1 + 2 * premiere);
            if (coach > 0) await Guard(5 * coach);
            if (firstDraw > 0) await Draw(firstDraw);
            if (premiere > 0) await Add("T01", premiere);
        }
        if (swaps == 2)
        {
            if (Late) { await Mana(1); await Draw(1); }
            if (debut > 0) await Buff("str", debut);
            if (secondDraw + debutDraw > 0) await Draw(secondDraw + debutDraw);
        }
        if (swaps <= 2 && parade > 0) await Add("T01", parade);
        if (form == Form.Komori && !visitedHome)
        {
            visitedHome = true;
            if (homeCards > 0) await Add("T02", homeCards);
            if (homeBlock > 0) await Guard(homeBlock);
        }
        if (form == Form.Mori && !visitedMori)
        {
            visitedMori = true;
            await IssueBadgeCards();
            Gain(moriPoints);
            if (moriStrength > 0) await Buff("tempStr", moriStrength);
        }
    }

    public override async Task Turn()
    {
        if (Penguin)
        {
            form = Form.Komori;
            if (EnhancedStarter) await Add("T02");
        }
        swaps = minions = glideDraws = 0;
        freeSwap = true;
        visitedHome = visitedMori = false;
        Gain(rehearsal);
        if (training > 0) await Buff("str", training);
        if (gamepads > 0) await Add("T01", gamepads);
    }

    public override async Task End()
    {
        if (form != Form.Mori && coat > 0) await Guard(coat);
    }

    // Only apply the form bonus once to a card's first hit or printed block.
    private Task Strike(int n) => Hit(n + FirstBonus);
    private Task Sweep(int n) => Area(n + FirstBonus);
    private Task Protect(int n) => Guard(n + (form == Form.Komori ? 2 : 0));

    private async Task Mark(string effect, int n)
    {
        if (Target is { IsAlive: true }) await Buff(effect, n, Target);
    }

    private async Task MarkAll(string effect, int n)
    {
        foreach (var enemy in Enemies) await Buff(effect, n, enemy);
    }

    private async Task Command(int n)
    {
        for (int i = 0; i < n; i++)
        {
            var cards = Hand.Where(card =>
                (card.Type is CardType.Attack or CardType.Skill or CardType.Power)
                && Key(card) is not ("T01" or "T02")).ToArray();
            if (cards.Length == 0) break;
            var card = await Pick($"选择一张手牌变成肉肉（{i + 1}/{n}）", cards, true);
            if (card == null) break;
            var kind = await Choose("指挥肉肉", "进攻 · 打 4", "掩护 · 挡 4", "结束指挥");
            if (kind is not (0 or 1)) break;
            await Remove(card);
            await Add(kind == 0 ? "T01" : "T02");
        }
    }

    public override async Task After()
    {
        if (Penguin && Attack) await Guard(4);
        if (Id is not ("T01" or "T02")) return;
        minions++;
        totalMinions++;
        if (minions <= 3 && minionGuard > 0) await Guard(minionGuard);
        if (minions == 2)
        {
            Gain(minionPoints);
            if (payroll > 0)
            {
                await Draw(payroll);
                await Mana(payroll);
            }
        }
    }

    public override async Task Play(string id, bool up)
    {
        switch (id)
        {
            case "B01": await Strike(V(6, 9)); break;
            case "B02": await Protect(V(5, 8)); break;
            case "B03": await Strike(V(8, 11)); break;
            case "B04": await Switch(Form.Komori); await Protect(V(6, 9)); break;

            case "C01": await Switch(Form.Mori); await Strike(V(8, 11)); break;
            case "C02":
                await Strike(V(4, 6));
                if (Penguin && glideDraws < 2) { glideDraws++; await Draw(1); }
                break;
            case "C03": await Strike(V(7, 10)); await Add("T01"); break;
            case "C04": await Strike(V(8, 11)); await Switch(Form.Komori); break;
            case "C05": await Strike(V(8, 11)); if (swaps > 0) Gain(1); break;
            case "C06": await Sweep(V(7, 10) + (Penguin ? 5 : 0)); break;
            case "C07": await Strike(7); await Mark("vulnerable", V(1, 2)); break;
            case "C08": await Strike(V(13, 18)); await Protect(7); break;
            case "C09": await Strike(V(7, 10)); if (swaps > 0) await Draw(1); break;
            case "C10": await Strike(V(7, 10) + (minions > 0 ? 8 : 0)); break;
            case "C11": await Sweep(V(9, 13)); await Add("T02"); break;
            case "C12": await Strike(V(6, 9) + 2 * (Penguin ? 5 : points)); break;
            case "C13": await Switch(Form.Komori); await Draw(V(1, 2)); await Protect(4); break;
            case "C14": await Protect(V(5, 8)); Gain(2); break;
            case "C15": await Command(V(1, 2)); break;
            case "C16": await Switch(Form.Komori); await Protect(V(4, 7)); await Add("T01"); break;
            case "C17": Gain(V(1, 2)); await Add("T02"); await Draw(1); break;
            case "C18": await Draw(2); await Protect(V(3, 6)); break;
            case "C19": await Protect(V(9, 12)); break;
            case "C20": await Mark("weak", 2); await Protect(V(4, 7)); break;

            case "U01": await Strike(V(7, 10) + 3 * Math.Min(3, swaps)); break;
            case "U02": await Switch(Form.Mori); await Sweep(V(8, 12)); await Add("T01"); break;
            case "U03":
                await Strike(V(14, 19));
                if (Penguin && Target is { IsAlive: true }) await Hit(10);
                break;
            case "U04": await Strike(V(7, 10)); Gain(minions > 0 ? 2 : 1); break;
            case "U05": await Strike(6); await Command(V(1, 2)); break;
            case "U06": await Toggle(); await Strike(V(4, 8)); break;
            case "U07":
                await Strike(V(5, 6));
                if (Target is { IsAlive: true }) await Hit(V(5, 6));
                if (Penguin) Gain(1);
                break;
            case "U08": await Strike(V(9, 12)); if (form == Form.Komori) await Mark("weak", 2); break;
            case "U09": await Sweep(V(5, 8) + 3 * Math.Min(minions, 3)); break;
            case "U10": await Strike(V(15, 20)); await Draw(2); break;
            case "U11": await Strike(V(4, 7)); await Add("T02"); break;
            case "U12": await Strike(V(8, 11)); if (Penguin || points == 5) await Mark("vulnerable", 2); break;
            case "U13": await Protect(V(5, 8)); await Add("T02", 2); break;
            case "U14": await Toggle(); await Draw(V(1, 2)); break;
            case "U15":
                await Protect(V(7, 10));
                if (form == Form.Mori) { await Switch(Form.Komori); Gain(2); }
                break;
            case "U16": await Protect(V(5, 9)); if (Penguin) await Add("T01", 2); break;
            case "U17": await Draw(V(2, 3)); await Command(1); break;
            case "U18": await Switch(Form.Komori); await Protect(V(6, 9) + 3 * Math.Min(4, minions)); break;
            case "U19": Gain(V(2, 3)); await Draw(1); break;
            case "U20": await Switch(Form.Mori); await Command(2); break;
            case "U21": if (swaps > 0) await Mana(1); Gain(1); if (up) await Draw(1); break;
            case "U22": await Protect(V(17, 22)); await Draw(1); break;
            case "U23": await MarkAll("weak", V(1, 2)); await Protect(5); break;
            case "U24": await Protect(V(5, 9)); break;
            case "U25": await Add("T01"); await Add("T02"); if (up) await Draw(1); break;
            case "U26": Gain(2); await Command(V(1, 2)); break;
            case "U27": firstDraw++; if (up) secondDraw++; break;
            case "U28": rehearsal++; break;
            case "U29": gamepads++; break;
            case "U30": homeCards++; if (up) homeBlock += 3; break;
            case "U31": moriPoints += V(1, 2); break;
            case "U32": minionPoints += V(1, 2); break;
            case "U33": moriStrength += V(1, 2); break;
            case "U34": coat += V(4, 6); break;
            case "U35": minionGuard += V(2, 3); break;

            case "R01": await Strike(V(8, 11) + 5 * Math.Min(3, swaps)); break;
            case "R02": await Strike(13 + V(2, 3) * Math.Min(15, totalMinions)); break;
            case "R03":
                await Strike(15);
                if (penguins > 0 && Target is { IsAlive: true }) await Hit(V(6, 8), Math.Min(3, penguins));
                break;
            case "R04": await Sweep(V(13, 18)); if (Penguin || swaps >= 2) await MarkAll("vulnerable", 2); break;
            case "R05": await Strike(V(9, 13)); await Add("T01", Penguin ? 2 : 1); break;
            case "R06": await Switch(Form.Mori); await Strike(V(15, 21)); await Command(2); break;
            case "R07": await Strike(V(20, 26)); await Switch(Form.Komori); break;
            case "R08": await Strike(V(10, 14)); await Mark("str", -2); break;
            case "R09": Gain(5); await Draw(V(1, 2)); break;
            case "R10": await Toggle(); await Draw(V(2, 3)); await Mana(1); break;
            case "R11": await Add("T01", V(3, 4)); break;
            case "R12": await Switch(Form.Komori); await Protect(10); await Command(2); break;
            case "R13": await Protect(V(14, 20)); Gain(minions); break;
            case "R14": if (swaps > 0 || Penguin) await Mana(2); await Draw(2); break;
            case "R15": await Draw(3); await Command(V(1, 2)); break;
            case "R16": await Protect(V(24, 32)); await MarkAll("weak", 1); break;
            case "R17": Gain(V(2, 3)); if (Penguin) await Draw(2); break;
            case "R18": rallies += V(2, 3); break;
            case "R19": parade++; break;
            case "R20": debut++; if (up) debutDraw++; break;
            case "R21": wishes++; break;
            case "R22": tour++; break;
            case "R23": payroll++; break;
            case "R24": coach++; break;
            case "R25": training++; break;

            case "A01": await Switch(Form.Mori); await Strike(V(10, 15)); await Switch(Form.Komori); break;
            case "A02": premiere++; break;
            case "M01": await Toggle(); await Draw(V(1, 2)); await Draw(V(1, 2), Ally); break;
            case "M02": await Guard(V(8, 12), Ally); await Add("T02"); break;
            case "M03":
                Gain(2);
                await Protect(V(4, 7));
                foreach (var friend in Friends) await Guard(V(4, 7), friend);
                break;
            case "M04": await Mana(1, Ally); await Guard(V(8, 13), Ally); await Command(1); break;
            case "M05":
                await Switch(Form.Mori);
                Gain(2);
                await Draw(2);
                foreach (var friend in Friends) await Draw(2, friend);
                break;
            case "T01": await Strike(V(4, 6) + rallies); break;
            case "T02": await Protect(V(4, 6) + rallies); break;
        }
    }
}

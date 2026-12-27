using System;

namespace Tea;

internal sealed partial class KomoriKit : Kit
{
    private enum Form { Komori, Mori, Penguin }
    private Form form;
    private bool visitedHome, visitedMori, penguinHelper;
    private int points, swaps, penguins, minions, totalMinions, glideDraws;
    private int firstDraw, secondDraw, rehearsal, gamepads, homeCards, homeBlock;
    private int moriPoints, minionPoints, moriStrength, coat, minionGuard;
    private int rallies, parade, debut, debutDraw, wishes, tour, payroll;
    private int coach, premiere;

    private bool Penguin => form == Form.Penguin;
    internal bool RourouReady => minions > 0 || Hand.Any(c => Key(c) is "T01" or "T02");
    partial void RourouActs(bool attack);
    private string FormName => form switch { Form.Mori => "小森", Form.Penguin => "企鹅", _ => "古守" };

    public override string Status =>
        $"{FormName} · cup值 {points}/5 · 本回合变身 {swaps} · 肉肉 {minions}（本场 {totalMinions}）";

    public override bool Can(string id, bool up) => !Penguin || id is not ("T03" or "T04");

    // Charge belongs to the earned card once the fifth point is reached.
    // Entering the form is always a separate play, even if a potion filled the meter.
    private async Task Gain(int n)
    {
        points += n;
        while (points >= 5)
        {
            points -= 5;
            await Add("T04");
        }
    }

    private async Task EnterPenguin(bool upgraded)
    {
        if (Penguin) return;
        form = Form.Penguin;
        penguins++;
        penguinHelper = false;
        await ShowForm();
        await Buff("slippery", 3);
        await Buff("triple", 1);
        await Add("T02", upgraded ? 2 : 1);
        if (wishes > 0) { await Mana(wishes); await Draw(2 * wishes); }
        if (coach > 0) await Guard(5 * coach);
        if (tour > 0)
        {
            await Add("T01", tour);
            await Add("T02", tour);
        }
    }

    private Task Toggle() => Switch(form == Form.Komori ? Form.Mori : Form.Komori);

    private async Task Switch(Form next)
    {
        if (Penguin || form == next) return;
        form = next;
        await ShowForm();
        if (form == Form.Komori) await Buff("tempDex", 3);
        swaps++;
        await Gain(1);
        if (swaps == 1)
        {
            await Gain(2 * premiere);
            if (coach > 0) await Guard(5 * coach);
            if (firstDraw > 0) await Draw(firstDraw);
            if (premiere > 0) await Add("T01", premiere);
        }
        if (swaps == 2)
        {
            if (debut > 0) { await Buff("str", debut); await Mana(debut); }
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
            await Gain(moriPoints);
            if (moriStrength > 0) await Buff("tempStr", moriStrength);
        }
    }

    public override async Task Turn()
    {
        swaps = minions = glideDraws = 0;
        visitedHome = visitedMori = false;
        if (Penguin)
        {
            form = Form.Komori;
            await ShowForm();
            await Buff("tempDex", 3);
        }
        else if (TurnNo == 1) await ShowForm();
        await Gain(rehearsal);
        if (gamepads > 0) await Add("T01", gamepads);
    }

    public override async Task Drawn()
    {
        if (TurnNo == 1) await Add("T03", 1, EnhancedStarter);
    }

    public override async Task End()
    {
        if (form != Form.Mori && coat > 0) await Guard(coat);
    }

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
            var order = await PickGenerated("储肉", "T01", "T02");
            if (order == null) break;
            await Remove(card);
            await AddGenerated(order);
        }
    }

    public override async Task After()
    {
        if (Id is not ("T01" or "T02")) return;
        minions++;
        totalMinions++;
        if (Penguin && !penguinHelper)
        {
            penguinHelper = true;
            await Draw(1);
        }
        if (minions <= 3 && minionGuard > 0) await Guard(minionGuard);
        if (minions == 2)
        {
            await Gain(1 + minionPoints);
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
            case "B01": await Hit(V(6, 9)); break;
            case "B02": await Guard(V(5, 8)); break;
            case "B03": await Switch(Form.Mori); await Hit(V(6, 9)); break;
            case "B04": await Switch(Form.Komori); await Guard(V(6, 9)); break;

            case "C01": await Switch(Form.Mori); await Hit(V(8, 11)); break;
            case "C02":
                await Hit(V(4, 6));
                if (Penguin && glideDraws < 2) { glideDraws++; await Draw(1); }
                break;
            case "C03": await Hit(V(7, 10)); await Add("T01"); break;
            case "C04": await Hit(V(8, 11)); await Switch(Form.Komori); break;
            case "C05": await Hit(V(8, 11)); if (swaps > 0) await Gain(1); break;
            case "C06": await Area(V(7, 10) + (Penguin ? 5 : 0)); break;
            case "C07": await Switch(Form.Mori); await Hit(5); await Mark("vulnerable", V(1, 2)); break;
            case "C08": await Hit(V(13, 18)); await Guard(7); break;
            case "C09": await Hit(V(7, 10)); if (swaps > 0) await Add("T03", 1, true); break;
            case "C10": await Hit(V(7, 10) + (minions > 0 ? 8 : 0)); break;
            case "C11": await Area(V(9, 13)); await Add("T02"); break;
            case "C12": await Hit(V(6, 9) + 2 * (Penguin ? 5 : points)); break;
            case "C13": await Switch(Form.Komori); await Draw(V(1, 2)); await Guard(4); break;
            case "C14": await Guard(V(5, 8)); await Gain(2); break;
            case "C15": await Command(V(1, 2)); break;
            case "C16": await Switch(Form.Komori); await Guard(V(4, 7)); await Add("T01"); break;
            case "C17": await Gain(V(1, 2)); await Add("T02"); await Draw(1); break;
            case "C18": await Draw(2); await Guard(V(3, 6)); break;
            case "C19": await Guard(V(7, 10)); if (form == Form.Komori) await Gain(1); break;
            case "C20": await Mark("weak", 2); await Guard(V(4, 7)); break;

            case "U01": await Hit(V(7, 10) + 3 * Math.Min(3, swaps)); break;
            case "U02": await Switch(Form.Mori); await Area(V(8, 12)); await Add("T01"); break;
            case "U03":
                await Hit(V(11, 14), Penguin ? 2 : 1);
                break;
            case "U04": await Hit(V(7, 10)); await Gain(minions > 0 ? 2 : 1); break;
            case "U05": await Hit(6); await Command(V(1, 2)); break;
            case "U06": await Switch(Form.Mori); await Hit(V(4, 6)); break;
            case "U07":
                await Hit(V(5, 6), 2);
                if (Penguin) await Gain(1);
                break;
            case "U08": await Hit(V(9, 12)); if (form == Form.Komori) await Mark("weak", 2); break;
            case "U09": await Area(V(5, 8) + 3 * Math.Min(minions, 3)); break;
            case "U10": await Hit(V(15, 20)); await Draw(2); break;
            case "U11": await Hit(V(4, 7)); await Add("T02"); break;
            case "U12": await Hit(V(8, 11)); if (Penguin || Hand.Any(c => Key(c) == "T04")) await Mark("vulnerable", 2); break;
            case "U13": await Guard(V(5, 8)); await Add("T02", 2); break;
            case "U14": await Toggle(); await Draw(V(1, 2)); break;
            case "U15":
                if (form == Form.Mori) { await Switch(Form.Komori); await Gain(2); }
                await Guard(V(7, 10));
                break;
            case "U16": await Guard(V(5, 9)); if (Penguin) await Add("T01", 2); break;
            case "U17": await Draw(V(2, 3)); await Command(1); break;
            case "U18": await Switch(Form.Komori); await Guard(V(6, 9) + 3 * Math.Min(4, minions)); break;
            case "U19": await Gain(V(2, 3)); await Draw(1); break;
            case "U20": await Switch(Form.Mori); await Command(2); break;
            case "U21": if (swaps > 0) await Mana(1); await Gain(1); if (up) await Draw(1); break;
            case "U22": await Guard(V(17, 22)); await Draw(1); break;
            case "U23": await MarkAll("weak", V(1, 2)); await Guard(5); break;
            case "U24": await Guard(V(5, 8)); await Add("T03"); break;
            case "U25": await Add("T01"); await Add("T02"); if (up) await Draw(1); break;
            case "U26": await Gain(2); await Command(V(1, 2)); break;
            case "U27": firstDraw++; if (up) secondDraw++; break;
            case "U28": rehearsal++; break;
            case "U29": gamepads++; break;
            case "U30": homeCards++; if (up) homeBlock += 3; break;
            case "U31": moriPoints += V(1, 2); break;
            case "U32": minionPoints += V(1, 2); break;
            case "U33": moriStrength += V(1, 2); break;
            case "U34": coat += V(4, 6); break;
            case "U35": minionGuard += V(2, 3); break;

            case "R01": await Hit(V(8, 11) + 5 * Math.Min(3, swaps)); break;
            case "R02": await Hit(13 + V(2, 3) * Math.Min(15, totalMinions)); break;
            case "R03":
                await Hit(V(9, 12), 1 + Math.Min(2, penguins));
                break;
            case "R04": await Area(V(13, 18)); if (Penguin || swaps >= 2) await MarkAll("vulnerable", 2); break;
            case "R05": await Hit(V(9, 13)); await Add("T01", Penguin ? 2 : 1); break;
            case "R06": await Switch(Form.Mori); await Hit(V(15, 21)); await Command(2); break;
            case "R07": await Hit(V(20, 26)); await Switch(Form.Komori); break;
            case "R08": await Hit(V(10, 14)); await Mark("str", -2); break;
            case "R09": await Add("T04"); await Draw(V(1, 2)); break;
            case "R10": await Toggle(); await Draw(V(2, 3)); await Mana(1); break;
            case "R11": await Add("T01", V(3, 4)); break;
            case "R12": await Switch(Form.Komori); await Guard(10); await Command(2); break;
            case "R13": await Guard(V(14, 20)); await Gain(minions); break;
            case "R14": if (swaps > 0 || Penguin) await Mana(2); await Draw(2); break;
            case "R15": await Draw(3); await Command(V(1, 2)); break;
            case "R16": await Guard(V(24, 32)); await MarkAll("weak", 1); break;
            case "R17": await Gain(V(2, 3)); if (Penguin) { await Add("T02"); await Draw(2); } break;
            case "R18": rallies += V(2, 3); break;
            case "R19": parade++; break;
            case "R20": debut++; if (up) debutDraw++; break;
            case "R21": wishes++; break;
            case "R22": tour++; break;
            case "R23": payroll++; break;
            case "R24": coach++; break;
            case "R25": await Buff("demonForm", 1); break;

            case "A01": await Switch(Form.Mori); await Hit(V(10, 15)); await Switch(Form.Komori); break;
            case "A02": premiere++; break;
            case "M01": await Toggle(); await Draw(V(1, 2)); await Draw(V(1, 2), Ally); break;
            case "M02": await Guard(V(8, 12), Ally); await Add("T02"); break;
            case "M03":
                await Gain(2);
                await Guard(V(4, 7));
                foreach (var friend in Friends) await Guard(V(4, 7), friend);
                break;
            case "M04": await Mana(1, Ally); await Guard(V(8, 13), Ally); await Command(1); break;
            case "M05":
                await Switch(Form.Mori);
                await Gain(2);
                await Draw(2);
                foreach (var friend in Friends) await Draw(2, friend);
                break;
            case "T03": await Toggle(); break;
            case "T04": await EnterPenguin(up); break;
            case "T01": RourouActs(true); await Hit(V(4, 6) + rallies); break;
            case "T02": RourouActs(false); await Guard(V(4, 6) + rallies); break;
        }
    }
}

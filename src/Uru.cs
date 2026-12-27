using System;

namespace Tea;

internal sealed partial class UruKit : Kit
{
    enum Breed { Attack, Guard, Charge, Resonance, Supply }
    const Breed Red = Breed.Attack, Blue = Breed.Guard, Green = Breed.Charge;
    static readonly string[] Names = ["攻击型", "护卫型", "蓄力型", "共鸣型", "补给型"];

    // Position is represented solely by list order. Equal pets must still have distinct identities.
    sealed class Pet(Breed kind, int strength = 1)
    {
        public Breed Kind { get; } = kind;
        public int Strength { get; set; } = strength;
        public override string ToString() => Kind switch {
            Red => "攻", Blue => "守", Green => $"蓄{Strength}", Breed.Resonance => "鸣", _ => "补"
        };
    }

    readonly List<Pet> line = [];
    partial void ShowPets(Pet? acting);
    int slots = 3, called, evoked, totalEvoked;
    Creature? focus;
    Pet? last, returning;
    int rally, autoBonus, firstDraw, guardDiversity, evokeSplash, initialCharge, chargeGuard, refill;
    int bedtime, secondMana, growth, extraTurn, relay, shield, firstCall, firstDouble, letter, fullSplash;
    int reunion, allyGuard, guardTraining;
    int peekDraws, rehearsalDraws;
    int lastingSignal=0, temporarySignal;
    int HomeSignal => lastingSignal + temporarySignal + line.Count(p => p.Kind == Breed.Resonance);
    internal int PetSlots => slots;

    Pet? First => line.FirstOrDefault();
    Pet? Right => line.LastOrDefault();
    IEnumerable<Pet> Charged => line.Where(p => p.Kind == Green);
    Pet? Strong => Charged.MaxBy(p => p.Strength);
    int Diversity => line.Select(p => p.Kind).Distinct().Count();
    int Guards => line.Count(p => p.Kind == Blue);
    bool Full => line.Count >= slots;
    Creature? Victim(Creature? target) =>
        target != null && Enemies.Contains(target) ? target :
        focus != null && Enemies.Contains(focus) ? focus : Lowest;

    public override string Status =>
        $"MKK {line.Count}/{slots} {string.Join(" ", line)}｜激发 {evoked}（共 {totalEvoked}） · 母星信号 {HomeSignal}";

    bool Attacks(Pet p) => p.Kind == Red || (p.Kind == Green && p == First);
    int ChargeGain(Pet p) => growth + (p != First || line.Count == 1 ? 3 : 0);
    int AutoDamage(Pet p) => Attacks(p)
        ? (p.Kind == Red ? 3 : p.Strength) + rally + autoBonus + HomeSignal : 0;
    int AutoBlock => 2 + shield + guardTraining + HomeSignal;
    int EvokeDamage(Pet p) => p.Kind switch {
        Red => 8 + HomeSignal, Green => 2 * p.Strength + HomeSignal, _ => 0
    };
    int EvokeBlock(Pet p) => p.Kind switch {
        Blue => 5 + 2 * shield + HomeSignal, Green when chargeGuard>0 => chargeGuard + HomeSignal, _ => 0
    };
    internal string SlotTitle(int index) => index<line.Count
        ? $"{Names[(int)line[index].Kind]} MKK · {index+1}/{slots}" : $"空位 · {index+1}/{slots}";
    internal string SlotTip(int index)
    {
        string status=$"母星信号 {HomeSignal}（本回合临时 {temporarySignal}） · 本回合已激发 {evoked} 只。";
        if(index>=line.Count)return $"下一只 MKK 进入最左空位。没有空位时再召唤，先激发队首。\n{status}";
        var p=line[index];
        string passive, burst;
        if(p.Kind==Blue)
        {
            passive=$"回合结束时获得 {AutoBlock} 格挡。";
            burst=$"获得 {EvokeBlock(p)} 格挡。";
        }
        else if(p.Kind==Breed.Resonance)
        {
            passive="在场时提供 1 点母星信号。每点使 MKK 的伤害和格挡各加 1。额外行动时，本回合再加 1 点。";
            burst="失去在场加成，本回合改为获得 3 点母星信号。";
        }
        else if(p.Kind==Breed.Supply)
        {
            passive="下回合开始时若仍在场，额外抽 1 张牌。额外行动时立即抽 1 张。";
            burst="立即抽 2 张牌。";
        }
        else
        {
            static string Block(int n) => n>0 ? $"，获得 {n} 格挡" : "";
            if(p.Kind==Red)passive=$"回合结束时造成 {AutoDamage(p)} 伤害。";
            else if(p!=First)
                passive=$"攻击力 {p.Strength}。行动时攻击力增加 {ChargeGain(p)}。移到队首后，行动改为攻击全体并回到队尾。";
            else
            {
                passive=$"攻击力 {p.Strength}。行动时对全体造成 {AutoDamage(p)} 伤害。";
                if(line.Count>1)passive+="随后回到队尾。";
                if(ChargeGain(p)>0)passive+=$"攻击后攻击力增加 {ChargeGain(p)}。";
            }
            if(Attacks(p) && Full && fullSplash>0)passive+=$"额外对全体造成 {fullSplash} 伤害。";
            burst=$"造成 {EvokeDamage(p)} 伤害"+(evoked==0 && firstDouble>0?$" {1+firstDouble} 次":"")+Block(EvokeBlock(p))+"。";
        }
        if(evokeSplash>0)burst+=$"熊熊民应援对全体造成 {evokeSplash} 伤害。";
        return $"被动　{passive}\n激发　{burst}\n{status}";
    }

    public override async Task Start()
    {
        line.Add(new Pet(Red)); // The initial pet is not a summon.
        if (EnhancedStarter)
        {
            slots++;
            await Summon(Blue);
        }
    }

    public override async Task Turn()
    {
        called = evoked = rally = temporarySignal = 0;
        peekDraws = rehearsalDraws = 0;
        last = returning = null;
        focus = null;
        int supplies=line.Count(p=>p.Kind==Breed.Supply);
        if(supplies>0)await Draw(supplies);
        for (int i = 0; i < refill && !Full; i++) await Summon(Red);
        for (int i = 0; i < letter; i++)
            if (Strong != null) await Draw(1); else await Summon(Green);
    }

    public override async Task End()
    {
        if (returning is { } echo)
            for (int i = 0; i < reunion; i++) await Summon(echo.Kind, echo.Strength);
        if (guardDiversity > 0 && Diversity > 0) await Guard(guardDiversity * Diversity);
        if (Charged.FirstOrDefault() is { } pet) pet.Strength += bedtime;
        await Act(Right, extraTurn);
        // A charged pet can rotate to the back. Each original pet acts exactly once.
        foreach (var p in line.ToArray())
            if (p.Kind is Red or Blue or Green) await Act(p);
        temporarySignal=0;
        focus = null;
    }

    async Task<Pet?> SelectPet(string prompt, bool chargeOnly = false)
    {
        var candidates = line.Where(p => !chargeOnly || p.Kind == Green).ToArray();
        if (candidates.Length == 0) return null;
        var options = candidates.Select(p => $"{line.IndexOf(p)+1} 号 · {Names[(int)p.Kind]}" +
            (p.Kind == Green ? $" {p.Strength}" : "")).ToArray();
        int choice = await Choose(prompt, options);
        return candidates.ElementAtOrDefault(choice);
    }

    // Resolve position afresh for each action, even for consecutive actions by the same pet.
    async Task Act(Pet? pet, int count = 1)
    {
        if (pet == null) return;
        for (int i = 0; i < count; i++)
        {
            var target = Victim(null);
            if (target == null) return;
            ShowPets(pet);
            if (pet.Kind==Breed.Resonance) { temporarySignal++; continue; }
            if (pet.Kind==Breed.Supply) { await Draw(1); continue; }
            if (pet.Kind==Blue) { await FixedBlock(AutoBlock); continue; }
            if (pet.Kind==Green)
            {
                bool fire = Attacks(pet);
                int gain = ChargeGain(pet);
                if (fire)
                {
                    await Splash(AutoDamage(pet));
                    line.Remove(pet);
                    line.Add(pet);
                }
                // A lone pet is also the tail, so it can still build up a charge.
                pet.Strength += gain;
                ShowPets(null);
                if (!fire) continue;
            }
            else await Fixed(AutoDamage(pet), target);
            if (Full && fullSplash > 0) await Splash(fullSplash);
        }
    }

    async Task Evoke(Pet? pet, Creature? target = null)
    {
        if (pet == null || !line.Remove(pet)) return;
        ShowPets(null);
        last = pet;
        evoked++;
        totalEvoked++;
        if (evoked == 1 && reunion > 0) returning = pet;
        int amount = EvokeDamage(pet);
        int hits = 1 + (evoked == 1 ? firstDouble : 0);
        for (int i = 0; amount>0 && i < hits; i++)
            if (Victim(target) is { } enemy) await Fixed(amount, enemy);
        int block=EvokeBlock(pet);
        if(block>0)await FixedBlock(block);
        if(pet.Kind==Breed.Resonance)temporarySignal+=3;
        if(pet.Kind==Breed.Supply)await Draw(2);
        await RewardFirstEvoke();
        if (evokeSplash > 0) await Splash(evokeSplash);
        if (evoked == 1)
        {
            if (firstDraw > 0) await Draw(firstDraw);
            if (allyGuard > 0) foreach (var ally in Friends) await Guard(allyGuard, ally);
        }
        if (evoked == 2 && secondMana > 0) await Mana(secondMana);
        if (evoked <= 2 && relay > 0) await Mana(relay);
    }

    async Task<Pet> Summon(Breed kind, int? strength = null)
    {
        if (Full) await Evoke(First);
        var pet = new Pet(kind, strength ?? (kind == Green ? 1 + initialCharge : 1));
        line.Add(pet);
        ShowPets(null);
        if (++called == 1) await Act(pet, firstCall);
        return pet;
    }

    public override bool Can(string id, bool up) => id switch
    {
        "C13" or "M03" => line.Count > 0,
        "U18" or "R17" => evoked > 0,
        _ => true
    };

    public override async Task Play(string id, bool up)
    {
        switch (id)
        {
            case "B01": await Hit(V(6,9)); break;
            case "B02": await Guard(V(5,8)); break;
            case "B03": await Guard(V(4,7)); await Summon(Blue); break;
            case "B04": focus = Target; await Hit(V(6,9)); break;

            case "C01": await Hit(V(5,8)); await Summon(Red); break;
            case "C02": if (line.Count > 0) await Hit(V(3,4), line.Count); break;
            case "C03": await Area(V(5,8) + (Full ? 3 : 0)); break;
            case "C04":
                await Hit(V(3,5));
                if (Diversity >= 2 && peekDraws < 2) { peekDraws++; await Draw(1); }
                break;
            case "C05":
                await Hit(V(7,10));
                if (evoked > 0 && Target != null && Enemies.Contains(Target)) await Hit(6);
                break;
            case "C06": await Hit(V(6,9)); await Act(Right); break;
            case "C07": await Hit(V(7,10)); await Summon(Green); break;
            case "C08": await Hit(V(7,10) + (Strong?.Strength ?? 0)); break;
            case "C09": await Hit(V(11,15)); await Summon(Blue); await Summon(Red); break;
            case "C10": await Hit(V(6,9)); await Evoke(First);await Draw(1); break;
            case "C11": await Hit(V(6,9) + 3 * (slots - line.Count)); break;
            case "C12": await Guard(V(5,8) + 2 * line.Count); break;
            case "C13": await Evoke(First); await Guard(V(6,9)); break;
            case "C14": await Summon(Red); await Guard(V(4,7)); break;
            case "C15": await Summon(Green); await Guard(V(3,6)); break;
            case "C16": await Act(await SelectPet("给谁加餐？")); await Guard(V(5,8)); break;
            case "C17": await Summon(Breed.Supply); if (evoked > 0) await Guard(V(5,9)); break;
            case "C18":
                await Guard(V(6,9));
                if (Charged.FirstOrDefault() is { } sleepy) sleepy.Strength += 5;
                break;
            case "C19": await Summon(Blue); if (up) await Guard(4); break;
            case "C20":
                await Guard(V(7,10));
                if (First is { } front) { line.Remove(front); line.Add(front); }
                break;

            case "U01":
                var chosen = await SelectPet("激发哪只 MKK？");
                await Hit(V(7,10)); await Evoke(chosen, Target);
                break;
            case "U02":
                await Hit(10);
                if (Diversity > 0 && Target != null && Enemies.Contains(Target)) await Hit(V(4,6), Diversity);
                break;
            case "U03": await Area(V(5,8) + 3 * Math.Min(evoked, 4)); break;
            case "U04": focus = Target; await Hit(V(6,10)); await Act(First); break;
            case "U05": await Hit(V(6,9)); await Evoke(First); await Summon(Green); break;
            case "U06": await Hit(7); if (Guards > 0) await Guard(Guards * V(4,6)); break;
            case "U07":
                var right = Right;
                await Hit(V(12,17)); await Act(First); await Act(right);
                break;
            case "U08":
                await Hit(3);
                if (Charged.LastOrDefault() is { } tail) tail.Strength += V(2,4);
                break;
            case "U09": await Area(V(9,13)); await Act(await Summon(Red)); break;
            case "U10": await Hit(V(4,5), 1 + Math.Min(4, called)); break;
            case "U11": await Hit(V(8,12)); if (Strong?.Strength >= 5) await Draw(2); break;
            case "U12": await Hit(V(8,11)); if (Full) await Guard(7); else await Summon(Blue); break;
            case "U13":
                if (await SelectPet("将哪只移到最左？") is { } selected)
                { line.Remove(selected); line.Insert(0, selected); }
                await Draw(V(1,2));
                break;
            case "U14":
                int removed = Math.Min(2, line.Count);
                for (int i = 0; i < removed; i++) await Evoke(First);
                if (removed > 0) await Draw(removed);
                break;
            case "U15": slots = Math.Min(6, slots + 1); await Summon(Breed.Resonance); break;
            case "U16": await Guard(V(6,10)); if (Diversity > 0) await Draw(Diversity); break;
            case "U17": foreach (var p in Charged.ToArray()) await Act(p); await Guard(V(5,9)); break;
            case "U18": await Mana(1); await Draw(V(1,2)); break;
            case "U19": await Summon(Blue); await Summon(Blue); await Guard(V(9,14)); break;
            case "U20": await Guard(V(6,10) + Math.Min(18, Charged.Sum(p => p.Strength))); break;
            case "U21": await Act(Charged.MinBy(p => p.Strength), V(1,2)); break;
            case "U22":
                line.Reverse();
                if (rehearsalDraws < 2) { rehearsalDraws++; await Draw(1); }
                if (up) await Guard(3);
                break;
            case "U23":
                bool charged = Right?.Kind == Green;
                await Evoke(Right); await Guard(V(7,10)); if (charged) await Draw(2);
                break;
            case "U24":
                await Guard(V(8,12));
                foreach (var p in line.Where(p => p.Kind == Blue)) await Act(p);
                break;
            case "U25": await Act(Right); rally += V(1,2); break;
            case "U26": await Guard(V(6,10) + Math.Min(4, evoked) * 4); break;
            case "U27": autoBonus += V(1,2); break;
            case "U28": firstDraw++; break;
            case "U29": guardDiversity += V(1,2); break;
            case "U30": evokeSplash += V(2,3); break;
            case "U31": initialCharge += V(3,5); break;
            case "U32": chargeGuard += V(6,9); break;
            case "U33": refill++; break;
            case "U34": bedtime += V(2,3); break;
            case "U35": secondMana++; break;

            case "R01":
                await Hit(V(13,20));
                while (line.Count != 0) await Evoke(First);
                break;
            case "R02": await Area(V(10,16) + (Strong?.Strength ?? 0)); break;
            case "R03":
                var climber = await SelectPet("让哪只连续行动两次？");
                await Hit(V(7,12)); await Act(climber, 2);
                break;
            case "R04": await Hit(V(5,6), 2 + Diversity); break;
            case "R05":
                await Hit(V(9,15));
                if (evoked >= 2) { await Mana(1); await Draw(2); }
                break;
            case "R06": await Hit(6 + Math.Min(12, totalEvoked) * V(2,3)); break;
            case "R07": await Hit(V(17,23)); await Summon(Blue); guardTraining += 2; break;
            case "R08":
                await Hit(V(11,17));
                var rocket = Strong;
                await Act(rocket); await Evoke(rocket, Target);
                break;
            case "R09": foreach (var p in line.ToArray()) await Act(p, V(1,2)); break;
            case "R10":
                for (int i = 0; i < V(2,3); i++) await Summon(Red);
                await Summon(Blue);
                break;
            case "R11":
                if (await SelectPet("让哪只行动并移到最右？") is { } toBack)
                { await Act(toBack); line.Remove(toBack); line.Add(toBack); }
                await Draw(V(2,3));
                break;
            case "R12":
                if (await SelectPet("复制哪只 MKK？") is { } copy)
                    await Summon(copy.Kind, copy.Strength);
                break;
            case "R13": slots = Math.Min(6, slots + 2); await Summon(Green); break;
            case "R14":
                foreach (var p in line.Where(p => p.Kind == Red).ToArray())
                { await Evoke(p); await Summon(Blue); }
                await Guard(V(9,14));
                break;
            case "R15":
                if (await SelectPet("给哪只蓄力型加餐？", true) is { } fed)
                    fed.Strength += Math.Min(15, fed.Strength);
                break;
            case "R16":
                int breed = await Choose("选择 MKK 的种类", Names);
                if (breed >= 0 && breed < Names.Length)
                    for (int i = 0; i < V(2,3); i++) await Summon((Breed)breed);
                break;
            case "R17":
                if (last != null) await Act(await Summon(last.Kind));
                if (up) await Draw(2);
                break;
            case "R18": growth += V(1,2); break;
            case "R19": extraTurn++; break;
            case "R20": relay++; break;
            case "R21": shield += V(2,3); break;
            case "R22": firstCall++; break;
            case "R23": firstDouble++; break;
            case "R24": letter++; break;
            case "R25": fullSplash += V(2,3); break;
            case "A01": slots = 6; await Summon(Red); await Summon(Blue); break;
            case "A02": reunion++; break;

            case "M01":
                int amount = V(5,8) + line.Count;
                await Guard(amount); await Guard(amount, Ally);
                break;
            case "M02": await Summon(Blue); await Draw(V(2,3), Ally); break;
            case "M03":
                await Evoke(await SelectPet("激发哪只 MKK 给队友回能？"));
                await Mana(1, Ally); if (up) await Draw(2, Ally);
                break;
            case "M04":
                await Hit(V(14,21));
                if (Diversity > 0) foreach (var ally in Friends) await Draw(Diversity, ally);
                break;
            case "M05": allyGuard += V(5,9); break;
        }
    }
}

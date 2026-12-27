namespace Tea;

// Shared by the unit fixtures and the single-enemy simulator. The production
// kit still makes every transition and grants each power from the played cards.
internal sealed partial class KomoriKit
{
    private Form shown;
    internal int Switches { get; private set; }
    internal int Entries { get; private set; }
    internal int Slippery { get; private set; }
    internal int Triple { get; private set; }
    internal int TempDex { get; private set; }

    private Task ShowForm()
    {
        if (form != shown)
        {
            if (Penguin) Entries++;
            else if (shown != Form.Penguin) Switches++;
        }
        shown = form;
        return Task.CompletedTask;
    }

    internal void ExpireDex() => TempDex = 0;
    internal bool ApplyFormPower(string name, int n)
    {
        switch (name)
        {
            case "tempDex": TempDex += n; break;
            case "slippery": Slippery += n; break;
            case "triple": Triple += n; break;
            default: return false;
        }
        return true;
    }

    // One powered AttackCommand spans every hit and every target of an AoE.
    internal int AttackAmount(int damage)
    {
        if (Triple > 0) { Triple--; damage *= 3; }
        return shown == Form.Mori ? damage * 3 / 2 : damage;
    }

    internal int Unblocked(int damage)
    {
        if (damage < 1 || Slippery == 0) return damage;
        Slippery--;
        return 1;
    }
}

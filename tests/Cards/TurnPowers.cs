namespace Tea;

// Counter-style powers shared by the two offline test adapters. Temporary
// bonuses expire at the corresponding event, even if the hand was full.
abstract partial class Kit
{
    private int blockNextTurn, energyNextTurn, drawNextTurn, machineLearning, demonForm;

    private bool ApplyTurnPower(string name, int amount)
    {
        switch (name)
        {
            case "nextBlock": blockNextTurn += amount; break;
            case "nextEnergy": energyNextTurn += amount; break;
            case "nextDraw": drawNextTurn += amount; break;
            case "machineLearning": machineLearning += amount; break;
            case "demonForm": demonForm += amount; break;
            default: return false;
        }
        return true;
    }

    private async Task BeginTurnPowers()
    {
        if (demonForm > 0) await Buff("str", demonForm);
        // These are unpowered. No card is being played during turn reset.
        if (blockNextTurn > 0) await Guard(blockNextTurn);
        if (energyNextTurn > 0) await Mana(energyNextTurn);
        blockNextTurn = energyNextTurn = 0;
    }

    private int AdjustHandDraw(int normal)
    {
        int count = normal + drawNextTurn + machineLearning;
        drawNextTurn = 0;
        return count;
    }
}

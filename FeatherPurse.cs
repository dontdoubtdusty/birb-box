// The player's feathers: how many of each tier they hold (GameEngine.Feathers). A bird drops the feather of its species'
// tier (FeatherTiers.cs). They are only for spending, so nothing here is ever shown as an object in the room. A tier is
// listed once its first feather has been collected and stays listed at zero, so the HUD's collection fills in as
// rarer birds are met.
public class FeatherPurse
{
    // The ledger trades this many feathers of a tier for one of the next tier up (and one for this many of the tier below).
    public const int ExchangeRate = 3;

    private readonly int[] counts = new int[FeatherTiers.All.Length];
    private readonly bool[] collected = new bool[FeatherTiers.All.Length];

    // Goes up when a tier is collected for the first time or the purse is restored, so the store knows to reset its shelves.
    public int Version { get; private set; }

    // Every feather held, of any tier.
    public int Total => counts.Sum();

    // How many tiers have been collected.
    public int CollectedCount => collected.Count(has => has);

    public int CountOf(FeatherTier tier) => counts[tier.Index];

    // True once a feather of this tier has been collected (even if none are left).
    public bool Has(FeatherTier tier) => collected[tier.Index];

    // The tiers that have been collected at least once, lowest first.
    public List<FeatherTier> Collected() => FeatherTiers.All.Where(Has).ToList();

    public void Add(FeatherTier tier, int amount = 1)
    {
        if (!collected[tier.Index])
        {
            collected[tier.Index] = true;
            Version++;
        }
        counts[tier.Index] += amount;
    }

    // Pays with feathers of one tier. False (and nothing taken) if there aren't enough.
    public bool TrySpend(FeatherTier tier, int amount)
    {
        if (counts[tier.Index] < amount) return false;
        counts[tier.Index] -= amount;
        return true;
    }

    // What one feather of a tier counts for when a price takes any mix: a Common is 1, and each tier up is worth
    // ExchangeRate of the one below, the same as the ledger, so trading before you pay never changes what you can buy.
    public static int WorthOf(FeatherTier tier)
    {
        int worth = 1;
        for (int i = 0; i < tier.Index; i++) worth *= ExchangeRate;
        return worth;
    }

    // Everything held, counted that way.
    public int Worth => FeatherTiers.All.Sum(tier => counts[tier.Index] * WorthOf(tier));

    // Pays a price in worth with any mix of feathers, lowest tier first. When a feather is worth more than what is left to
    // pay, the difference comes back in the lowest tier. False (and nothing taken) if everything held is worth too little.
    // Only the store's lure seed uses this (see SeedStore), for a rare species that hasn't left a feather yet.
    public bool TrySpendWorth(int amount)
    {
        if (Worth < amount) return false;
        foreach (FeatherTier tier in FeatherTiers.All)
        {
            int worth = WorthOf(tier);
            int take = Math.Min(counts[tier.Index], (amount + worth - 1) / worth);
            counts[tier.Index] -= take;
            amount -= take * worth;
            if (amount <= 0) break;
        }
        if (amount < 0) Add(FeatherTiers.All[0], -amount);
        return true;
    }

    // What trading from one tier to another would give: the number of feathers taken and the number received.
    // Only neighbouring tiers trade. Up costs ExchangeRate for 1; down gives ExchangeRate for 1. Null if not allowed.
    public static (int Give, int Get)? TradeBetween(FeatherTier give, FeatherTier get)
    {
        if (get.Index == give.Index + 1) return (ExchangeRate, 1);
        if (get.Index == give.Index - 1) return (1, ExchangeRate);
        return null;
    }

    // The ledger's trade. The other tier must already be collected. False (and nothing changes) if the trade isn't
    // allowed or there aren't enough to give.
    public bool Exchange(FeatherTier give, FeatherTier get)
    {
        if (TradeBetween(give, get) is not (int takes, int receives)) return false;
        if (!Has(get) || counts[give.Index] < takes) return false;
        counts[give.Index] -= takes;
        counts[get.Index] += receives;
        return true;
    }

    // Cheat: this many of every tier's feather.
    public void AddToAll(int amount)
    {
        foreach (FeatherTier tier in FeatherTiers.All) Add(tier, amount);
    }

    // Saving (see SaveGame.cs): one number per tier in tier order, the count held, or -1 for a tier never collected.
    public List<int> ToSave() => FeatherTiers.All.Select(tier => collected[tier.Index] ? counts[tier.Index] : -1).ToList();

    // Restores a save. Old saves (before tiers) hold counts by species key, which are summed into each species' tier.
    public void Restore(List<int>? savedTiers, Dictionary<string, int>? legacyBySpecies)
    {
        Array.Clear(counts);
        Array.Clear(collected);
        Version++;

        if (savedTiers is { Count: > 0 })
        {
            for (int i = 0; i < savedTiers.Count && i < counts.Length; i++)
            {
                if (savedTiers[i] < 0) continue;
                counts[i] = savedTiers[i];
                collected[i] = true;
            }
            return;
        }

        if (legacyBySpecies == null) return;
        foreach ((string key, int count) in legacyBySpecies)
        {
            Species? species = Birds.Find(key);
            if (species == null) continue;
            int tier = FeatherTiers.Clamp(species.Tier);
            counts[tier] += Math.Max(0, count);
            collected[tier] = true;
        }
    }
}

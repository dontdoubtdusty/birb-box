using Raylib_cs;

// One kind of feather the player can hold. Every species belongs to a tier, and a bird drops its tier's feather,
// so the purse stays the same size however many species there are. The tiers are rows of data: nothing else in the
// game assumes how many there are, except that the last one is the "rare" tier (see FeatherTiers.LureTier).
public class FeatherTier
{
    public readonly int Index;         // position in FeatherTiers.All; saved with species files and the purse
    public readonly string Name;       // "Common": shown when picking a species' rarity
    public readonly string FeatherName;    // "Common Feather": shown in the HUD, the store and the ledger
    public readonly Color Color;       // the HUD dot, the ledger and the price tag
    public readonly float DropFactor;  // times the chance of a drop after a meal (SimTuning.FeatherDropChance)

    public FeatherTier(int index, string name, string featherName, Color color, float dropFactor)
    {
        Index = index;
        Name = name;
        FeatherName = featherName;
        Color = color;
        DropFactor = dropFactor;
    }
}

// The tier table, plus the rules that follow from it. To add a tier: add a row here (new rows go on the end, before
// nothing else needs to change except that the last row is always the rare one).
public static class FeatherTiers
{
    public static readonly FeatherTier[] All =
    {
        new(0, "Common", "Common Feather", new Color(205, 190, 160, 255), dropFactor: 1.0f),
        new(1, "Uncommon", "Uncommon Feather", new Color(120, 205, 140, 255), dropFactor: 0.7f),
        new(2, "Rare", "Rare Feather", new Color(120, 150, 245, 255), dropFactor: 0.45f),
    };

    // Species of this tier and above are not drawn by wild seed: they need their lure seed (Species.Lure).
    public static int LureTier => All.Length - 1;

    // Keeps a tier number from a hand-edited file or an old save on the table.
    public static int Clamp(int index) => Math.Clamp(index, 0, All.Length - 1);

    public static FeatherTier Get(int index) => All[Clamp(index)];

    // The tier that pays for a seed at the store: the tier of the species that likes it best (the lower tier if two tie),
    // so a seed costs the feathers of the birds it is for. Null if no species likes it enough to sell it.
    public static FeatherTier? ForSeed(SeedType seed, float minTaste)
    {
        Species? best = null;
        foreach (Species species in Birds.All)
        {
            float taste = species.TasteFor(seed);
            if (taste < minTaste) continue;
            if (best == null || taste > best.TasteFor(seed) || (taste == best.TasteFor(seed) && species.Tier < best.Tier)) best = species;
        }
        return best == null ? null : Get(best.Tier);
    }
}

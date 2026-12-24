using System.Numerics;
using Raylib_cs;

// The Gilded Granary: a little self-serve general store the Birb Cube can project in place of the birds
// (see BoxMode). The people who built it studied old shops closely and got most of it right,
// but it's still a ship's store underneath.
//
// This class is the store's state: how it's turned, what's on the shelves, which item the mouse is on,
// the shopkeeper, and buying. StoreRenderer draws it; PriceTag shows the selected item's price; Ledger swaps feathers.
//
// Store space: (0, 0, 0) is the middle of the box's floor, before the store is turned by Yaw.
// The shop was laid out small, so store space is scaled up by Scale to fill the box.
//
// The store is a small market square, open all the way round: four stalls around a lantern pole, the counter in the gap at
// the front (+Z), deliveries in the gap at the back, a feeder in each side gap. Angles around the square are measured from
// the front (+Z) toward +X, in radians (see At). MarketStall draws the square and knows what hides what from the mouse.
//
// STALLS: each seed whose feather tier you hold gets a stall (four to a page, the front two first)
// stocked with that seed, priced in the feathers of the tier it is for (FeatherTiers.ForSeed). A rare species' lure seed has no stall until you
// hold a feather of its tier, so it sits on the crate by the counter and takes any mix of feathers, counted by worth, until then.
public class SeedStore
{
    public const string Name = "The Gilded Granary";

    public const float Scale = 2.4f;     // scene units per store unit
    public float Yaw = 0f;               // how far the store is turned, in radians (the birds' turn less a half turn, so its front faces south; see GameEngine)

    // STALLS (store units): which way each one faces. The front two fill first, so a new store shows what it has.
    private const float Degree = MathF.PI / 180f;
    public static readonly float[] SlotAngles = { 315f * Degree, 45f * Degree, 225f * Degree, 135f * Degree };

    // The three steps of a stall, outside in: how far out the step's middle is, how high its top is, and how deep it is
    public static readonly (float Radius, float Top, float Deep)[] Steps = { (1.42f, 0.3f, 0.3f), (1.18f, 0.5f, 0.22f), (0.98f, 0.7f, 0.22f) };
    private const int JarsPerRow = 3, SacksPerRow = 2;         // jars on each of the inner two steps, sacks on the outer one
    private const float JarGap = 0.23f, SackGap = 0.5f;        // from the middle of one to the next; the sacks leave room for their price card
    private const float MinShelfTaste = 0.2f;                  // a seed is for sale if some species likes it at least this much (the same cut as a favorite seed)
    public static int StallsPerPage { get; set; } = SlotAngles.Length;    // only the check shots lower it, to see the signpost with few seeds

    // What's for sale: the jars and sacks on this page, the lure seed on the crate, and the two feeders.
    public List<ShelfItem> Stock { get; } = new();

    // Things you click that aren't for sale: the ledger on the counter and the signpost's two arrows.
    public List<ShelfItem> Controls { get; } = new();
    public ShelfItem LedgerBook { get; }

    // The seeds with a stall on this page, in the order of SlotAngles.
    public List<SeedType> PageSeeds { get; } = new();
    public int Page { get; private set; }
    public int PageCount { get; private set; } = 1;
    private List<SeedType> shelfSeeds = new();             // every seed with a stall, over all pages

    // The crate by the counter holds lure seed for rare species not yet collected; a barrel of corn stands on the other side.
    public const float CrateAngle = 335f * Degree;
    public const float CrateTop = 0.36f;
    public static readonly Vector3 CrateSpot = At(CrateAngle, 1.8f, 0f);
    public static readonly Vector3 BarrelSpot = At(25f * Degree, 1.8f, 0f);
    private const int MaxLureJars = 2;

    // COUNTER AND KEEPER: the counter fills the front gap; the keeper stands behind it on a stool
    public static readonly Vector3 CounterSpot = new Vector3(0f, 0f, 1.1f);
    public const float CounterTop = 0.76f;
    public static readonly Vector3 KeeperSpot = new Vector3(0f, 0f, 0.62f);
    public Shopkeeper Keeper { get; } = new Shopkeeper();

    // THE SIGNPOST between the counter and the barrel, only there when there are more seeds than stalls: a board to go on, one to go back
    public static readonly Vector3 SignpostSpot = new Vector3(0.55f, 0f, 1.45f);
    private const float NextBoardHeight = 1.0f, BackBoardHeight = 0.82f;

    // FEEDERS: the two feeders stand on the ground in the side gaps, drawn this many scene units per model unit
    // (the bird world draws them at Feeders.WorldScale, the shop's other things at Scale).
    public const float FeederShopScale = 2.2f;

    // SHOPPING
    public ShelfItem? HoveredItem { get; private set; }    // the jar, sack or control under the mouse
    public ShelfItem? SelectedItem;                        // the one whose price tag is showing
    public const float RestockTime = 60f;                  // seconds before a bought item is replaced

    // Restock timers of bought items that aren't on a visible shelf (another page, or the seed not shown yet), by item key.
    // They are not saved: a reloaded game finds everything back on the shelf.
    private readonly Dictionary<string, float> waiting = new();
    private int seenPurseVersion = -1, seenBirdsVersion = -1;

    // THE LAMP on the pole, and the strings of lights: the keeper switches them on as the bird world gets dark.
    // It follows the world's clock even while the box shows the birds, so it's already on when you walk in after dark.
    public float LampLevel { get; private set; }     // how bright it is right now: 0 off, 1 fully on
    private const float LampOnDarkness = 0.35f;      // switched on once the world is this dark (DayLight.Darkness)
    private const float LampOffDarkness = 0.2f;      // and off again once it's lighter than this, so it never flickers at the line
    private const float LampWarmUp = 0.8f;           // seconds for the filament to warm up to full
    private const float LampCoolDown = 0.4f;         // seconds to go dark
    private const float LampFlickerTime = 0.35f;     // an old bulb stutters this long as it comes on
    private bool lampOn;
    private float lampFlicker;                       // seconds of stutter left
    private float lampSteady;                        // the brightness without the stutter

    public bool VisitedBefore { get; set; } = false;    // the welcome line is only said on the first visit

    public SeedStore()
    {
        LedgerBook = new ShelfItem(SeedType.Wild, CounterSpot + new Vector3(0f, CounterTop, 0.08f), ItemKind.Ledger) { Key = "ledger" };
    }

    // showing: the box is showing the store, so a shift change gets a line in the log.
    public void Update(float dt, bool showing)
    {
        UpdateLamp(dt, WorldClock.Instance.Light.Darkness);

        // New stalls open when a feather tier is collected for the first time (or a species changes)
        FeatherPurse purse = GameEngine.Instance.Feathers;
        if (purse.Version != seenPurseVersion || Birds.Version != seenBirdsVersion) RebuildShelves();

        Vector3? lookAt = HoveredItem != null ? HoveredItem.Center - KeeperSpot : null;
        string outgoing = Keeper.Name;
        if (Keeper.Update(dt, lookAt) && showing)
        {
            EventLog.Add($"{outgoing} hands the counter over to {Keeper.Name}.");
        }

        foreach (ShelfItem item in Stock)
        {
            if (!item.OnShelf) item.RestockTimer -= dt;
        }
        foreach (string key in waiting.Keys.ToList())
        {
            waiting[key] -= dt;
            if (waiting[key] <= 0f) waiting.Remove(key);
        }
    }

    // Switches the lamp by how dark the world is and eases its brightness, with a short stutter when it comes on.
    private void UpdateLamp(float dt, float darkness)
    {
        if (!lampOn && darkness >= LampOnDarkness)
        {
            lampOn = true;
            lampFlicker = LampFlickerTime;
        }
        else if (lampOn && darkness <= LampOffDarkness)
        {
            lampOn = false;
        }

        float target = lampOn ? 1f : 0f;
        float rate = lampOn ? 1f / LampWarmUp : 1f / LampCoolDown;
        lampSteady += Math.Clamp(target - lampSteady, -rate * dt, rate * dt);
        LampLevel = lampSteady;

        if (lampFlicker > 0f)
        {
            lampFlicker -= dt;
            float stutter = MathF.Sin(lampFlicker * 90f) * MathF.Sin(lampFlicker * 37f);
            if (lampFlicker > 0f && stutter > 0.2f) LampLevel = lampSteady * 0.25f;
        }
    }

    // Called when the box finishes switching to the store, and back.
    public void OnEnter()
    {
        SelectedItem = null;
        if (!VisitedBefore)
        {
            EventLog.Add($"Welcome to {Name}, purveyors of fine seed since the year 1312. A seed's stall opens once you hold a feather of the tier that buys it. Click a jar or sack to see its price.");
            VisitedBefore = true;
        }
        EventLog.Add($"{Keeper.Name} is minding the counter today.");
    }

    public void OnLeave()
    {
        SelectedItem = null;
        HoveredItem = null;
    }

    // Finds the item under the mouse, only things still for sale, arrows that lead somewhere, and nothing behind an awning or a stall.
    // active: the store is showing and the mouse isn't over something else.
    public void UpdateHover(Ray sceneRay, bool active)
    {
        HoveredItem = null;
        if (!active) return;

        Matrix4x4 back = Matrix4x4.CreateRotationY(-Yaw);
        Vector3 from = Vector3.Transform(sceneRay.Position, back) / Scale, direction = Vector3.Transform(sceneRay.Direction, back);
        float bestDistance = float.MaxValue;
        foreach (ShelfItem item in Stock.Concat(Controls))
        {
            if (!item.OnShelf || !IsEnabled(item)) continue;
            RayCollision hit = Raylib.GetRayCollisionSphere(sceneRay, ToScene(item.Center), item.PickRadius * Scale);
            if (hit.Hit && hit.Distance < bestDistance && !MarketStall.Blocks(from, direction, hit.Distance / Scale))
            {
                HoveredItem = item;
                bestDistance = hit.Distance;
            }
        }
    }

    // A page arrow does nothing past the first or last page; everything else always works.
    public bool IsEnabled(ShelfItem item) => item.Kind switch
    {
        ItemKind.PageBack => Page > 0,
        ItemKind.PageNext => Page < PageCount - 1,
        _ => true,
    };

    // Turns the stalls one page (-1 back toward the first seed, +1 on to later ones).
    public void TurnPage(int direction)
    {
        int page = Math.Clamp(Page + direction, 0, PageCount - 1);
        if (page == Page) return;
        Page = page;
        SelectedItem = null;
        RebuildShelves();
    }

    // Pays for the item. Seed goes into that seed's bag on the bucket panel;
    // a feeder waits until the box shows the birds, then follows the mouse to be set down (FeederPlacer).
    // Returns false (and says why) if there aren't enough feathers. The item's tier pays; the lure seed on the crate takes any mix, by worth.
    public bool TryBuy(ShelfItem item)
    {
        GameEngine engine = GameEngine.Instance;
        if (item.IsControl) return false;

        bool paid = item.PaidWith != null
            ? engine.Feathers.TrySpend(item.PaidWith, item.Price)
            : engine.Feathers.TrySpendWorth(item.Price);
        if (!paid)
        {
            ClickNotes.Say($"Not enough feathers for {item.Title}. It costs {item.PriceText}.", engine.Tag.Bounds);
            return false;
        }

        if (SelectedItem == item) SelectedItem = null;
        Keeper.Celebrate();

        if (item.IsFeeder)
        {
            engine.Placer.AddBought(item.Feeder);
            item.RestockTimer = RestockTime;
            ClickNotes.Say($"Bought {item.Title}. Head back to the birbs to set it down.");
        }
        else
        {
            engine.Bucket.AddToBag(item.Seed, item.Amount);
            item.RestockTimer = RestockTime;
            ClickNotes.Say($"Bought {item.Title}: {item.Amount:0} seed into the bag.");
        }
        return true;
    }

    // Store space to scene space: scale up to fill the box, then turn by Yaw.
    public Vector3 ToScene(Vector3 storePos)
    {
        return Vector3.Transform(storePos * Scale, Matrix4x4.CreateRotationY(Yaw));
    }

    // The point at this angle around the square (0 = the front, +Z), this far from the middle, at height y, then moved side
    // to the right, as someone standing outside and looking in sees it.
    public static Vector3 At(float angle, float radius, float y, float side = 0f)
    {
        return new Vector3(MathF.Sin(angle) * radius + MathF.Cos(angle) * side, y, MathF.Cos(angle) * radius - MathF.Sin(angle) * side);
    }

    // ---------------- STOCKING THE STALLS ----------------

    // The feather tier that buys a seed, or null if no species likes it enough for it to be sold. Wild seed is never sold.
    public static FeatherTier? TierOf(SeedType seed) =>
        seed == SeedType.Wild ? null : FeatherTiers.ForSeed(seed, MinShelfTaste);

    // Works out which seeds have a stall and puts the right things in the stalls for the current page. Bought items
    // keep their restock timers across the change. Called when a tier is first collected, a species changes, or the page turns.
    private void RebuildShelves()
    {
        FeatherPurse purse = GameEngine.Instance.Feathers;
        seenPurseVersion = purse.Version;
        seenBirdsVersion = Birds.Version;

        // Remember which item was selected and how long bought ones have left
        string? selectedKey = SelectedItem?.Key;
        foreach (ShelfItem old in Stock)
        {
            if (old.RestockTimer > 0f) waiting[old.Key] = old.RestockTimer;
        }
        Stock.Clear();

        // Lowest tier first, then in the seed table's order
        shelfSeeds = Seeds.Bags
            .Select(seed => (Seed: seed, Tier: TierOf(seed)))
            .Where(pair => pair.Tier != null && purse.Has(pair.Tier))
            .OrderBy(pair => pair.Tier!.Index)
            .Select(pair => pair.Seed)
            .ToList();
        PageCount = Math.Max(1, (shelfSeeds.Count + StallsPerPage - 1) / StallsPerPage);
        Page = Math.Clamp(Page, 0, PageCount - 1);

        PageSeeds.Clear();
        PageSeeds.AddRange(shelfSeeds.Skip(Page * StallsPerPage).Take(StallsPerPage));
        for (int slot = 0; slot < PageSeeds.Count; slot++) StockStall(slot, PageSeeds[slot]);

        StockLureCrate(purse);
        StockFeeders();

        foreach (ShelfItem item in Stock)
        {
            if (waiting.Remove(item.Key, out float left)) item.RestockTimer = left;
        }
        SelectedItem = selectedKey == null ? null : Stock.Find(item => item.Key == selectedKey);

        Controls.Clear();
        Controls.Add(LedgerBook);
        if (PageCount > 1)
        {
            Controls.Add(new ShelfItem(SeedType.Wild, SignpostSpot + new Vector3(0f, BackBoardHeight, 0f), ItemKind.PageBack) { Key = "back" });
            Controls.Add(new ShelfItem(SeedType.Wild, SignpostSpot + new Vector3(0f, NextBoardHeight, 0f), ItemKind.PageNext) { Key = "next" });
        }
    }

    // One seed's stall: sacks on the outer step and jars on the two behind it, all of that seed.
    private void StockStall(int slot, SeedType seed)
    {
        FeatherTier tier = TierOf(seed)!;
        AddRow(slot, seed, tier, 0, SacksPerRow, SackGap, ItemKind.Sack);
        for (int row = 1; row < Steps.Length; row++) AddRow(slot, seed, tier, row, JarsPerRow, JarGap, ItemKind.Jar);
    }

    private void AddRow(int slot, SeedType seed, FeatherTier tier, int row, int count, float gap, ItemKind kind)
    {
        for (int i = 0; i < count; i++)
        {
            Vector3 position = At(SlotAngles[slot], Steps[row].Radius, Steps[row].Top, (i - (count - 1) / 2f) * gap);
            Stock.Add(new ShelfItem(seed, position, kind) { PaidWith = tier, Key = $"{seed}|{row}|{i}" });
        }
    }

    // A jar of each lure seed no stall sells yet, standing on the crate. Any feather pays for it, so a rare bird
    // can be called in before it has left a feather of its own tier.
    private void StockLureCrate(FeatherPurse purse)
    {
        HashSet<SeedType> onShelves = shelfSeeds.ToHashSet();
        List<SeedType> lures = Birds.All
            .Where(species => !species.Common && species.Lure != null && !purse.Has(species.FeatherTier))
            .Select(species => species.Lure!.Value)
            .Where(seed => seed != SeedType.Wild && !onShelves.Contains(seed))
            .Distinct()
            .Take(MaxLureJars)
            .ToList();

        for (int i = 0; i < lures.Count; i++)
        {
            float offset = lures.Count == 1 ? 0f : (i == 0 ? -0.085f : 0.085f);
            Vector3 position = CrateSpot + At(CrateAngle, 0f, CrateTop, offset);
            Stock.Add(new ShelfItem(lures[i], position, ItemKind.Jar) { Key = $"lure|{lures[i]}" });
        }
    }

    // The two feeders stand on the ground in the side gaps, each paid in its own feather tier (Feeders.cs).
    private void StockFeeders()
    {
        Stock.Add(MakeFeeder(FeederStyle.Tray, At(90f * Degree, 1.72f, 0f)));
        Stock.Add(MakeFeeder(FeederStyle.Tube, At(270f * Degree, 1.72f, 0f)));
    }

    private static ShelfItem MakeFeeder(FeederStyle style, Vector3 position)
    {
        FeederInfo info = Feeders.Get(style);
        return new ShelfItem(SeedType.Wild, position, ItemKind.Feeder, style) { PaidWith = FeatherTiers.Get(info.PaidIn), Key = $"feeder|{style}" };
    }
}

public enum ItemKind { Jar, Sack, Feeder, Ledger, PageBack, PageNext }

// One thing in the store you can click: a jar or sack of seed, a feeder, or a control (the ledger, a page arrow).
// A sack holds five jars' worth of seed for the price of four.
public class ShelfItem
{
    public const float JarAmount = 10f;
    public const float SackAmount = 50f;
    public const int SackPriceInJars = 4;
    public const int LureCratePrice = 90;    // a lure jar on the crate, in worth (FeatherPurse.WorthOf), paid with any mix: something to save up for (decisions 2026-12-24)

    public SeedType Seed;       // only used by jars and sacks
    public FeederStyle Feeder;  // only used by feeders
    public Vector3 Position;    // bottom middle of the item, in store space
    public ItemKind Kind;
    public float RestockTimer;  // counts down after it's bought; back on the shelf at 0
    public FeatherTier? PaidWith;   // the feather tier that pays for it; null means any mix, counted by worth
    public string Key = "";     // the same item gets the same key whenever the shelves are rebuilt

    public ShelfItem(SeedType seed, Vector3 position, ItemKind kind, FeederStyle feeder = FeederStyle.Tray)
    {
        Seed = seed;
        Position = position;
        Kind = kind;
        Feeder = feeder;
    }

    public bool IsSack => Kind == ItemKind.Sack;
    public bool IsFeeder => Kind == ItemKind.Feeder;
    public bool IsControl => Kind >= ItemKind.Ledger;
    public bool OnShelf => RestockTimer <= 0f;
    public float Amount => IsSack ? SackAmount : JarAmount;
    public string KindName => Kind.ToString();

    public int Price => Kind switch
    {
        ItemKind.Feeder => Feeders.Get(Feeder).Price,
        ItemKind.Jar when PaidWith == null => LureCratePrice,    // the crate's lure jar
        ItemKind.Jar or ItemKind.Sack => Seeds.Get(Seed).JarPrice * (IsSack ? SackPriceInJars : 1),
        _ => 0,
    };

    // "2 Common Feathers". The lure seed on the crate is priced in the lowest tier, though higher ones pay for it too (MixText).
    public string PriceText => $"{Price} {(PaidWith ?? FeatherTiers.All[0]).FeatherName}{(Price == 1 ? "" : "s")}";

    // For a price that takes any mix: "An Uncommon Feather counts as 3."
    public static string MixText => $"An {FeatherTiers.All[1].FeatherName} counts as {FeatherPurse.WorthOf(FeatherTiers.All[1])}.";

    // For the event log, e.g. "a jar of Millet" or "the Turret Feeder"
    public string Title => Kind switch
    {
        ItemKind.Feeder => $"the {Feeders.Get(Feeder).Name}",
        ItemKind.Ledger => "the ledger",
        ItemKind.PageBack or ItemKind.PageNext => "the page arrow",
        _ => $"a {KindName.ToLower()} of {Seeds.Get(Seed).Name}",
    };

    // For clicking: a sphere around the middle of the item, in store space
    public Vector3 Center => Position + new Vector3(0, CenterHeight, 0);
    private float CenterHeight => Kind switch
    {
        ItemKind.Sack => 0.17f,
        ItemKind.Feeder => (Feeder == FeederStyle.Tube ? 0.5f : 0.2f) * ModelToStore,
        ItemKind.Ledger => 0.03f,
        ItemKind.PageBack or ItemKind.PageNext => 0f,
        _ => 0.12f,
    };
    public float PickRadius => Kind switch
    {
        ItemKind.Sack => 0.18f,
        ItemKind.Feeder => (Feeder == FeederStyle.Tube ? 0.26f : 0.4f) * ModelToStore,
        ItemKind.Ledger => 0.16f,
        ItemKind.PageBack or ItemKind.PageNext => 0.11f,
        _ => 0.13f,
    };

    // A feeder's model is in world units; this turns its sizes into store units (see SeedStore.FeederShopScale).
    private static float ModelToStore => SeedStore.FeederShopScale / SeedStore.Scale;
}

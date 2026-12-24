using System.Text.RegularExpressions;
using Raylib_cs;
using BirbEngine;

// The words the game's tips can link to (Birb Engine NestedTips), and the tips themselves. Trait, scale, seed and species
// tips are built from their tables (Traits, Seeds, Birds), so they never disagree with the game; the rest is written
// here, in the same words as the wiki pages they match.
// Link from any tip text, and from a trait's line or a scale's meaning in Traits.cs, with [key|words] or [key].
// Keys: "trait.<Trait>", "scale.<TraitScale>", "seed.<SeedType>", "species.<Species.Key>", and the written ones:
// "food", "water", "rest", "feathers", "regular", "favorite-seed", "hawk", "frozen", "rain", "roost", "rocks", "home",
// "leaving", "arrivals", "company", "squabble", "spots", "spoiling", "visits", "age", "bird-count", "food-count",
// "daynight", "seasons", "weather"; and "feeder.<FeederStyle>", "tier.<FeatherTier.Index>".
public static class Glossary
{
    // Effect lines on a trait tip whose label explains itself through another tip (labels from Traits.EffectLines).
    private static readonly Dictionary<string, string> effectTerms = new()
    {
        ["Space kept from others"] = "company",
        ["How often it perches"] = "rocks",
        ["How long it perches"] = "rocks",
        ["Holds its ground at fresh seed"] = "squabble",
        ["Hunger speed"] = "food",
        ["Looks for food below"] = "food",
        ["Stops eating at"] = "food",
        ["Food per bite"] = "food",
        ["Time between bites"] = "food",
        ["Food search range"] = "food",
        ["Thirst speed"] = "water",
        ["Tiring speed"] = "rest",
        ["Roaming distance"] = "home",
        ["How soon it gets bored"] = "leaving",
        ["Chance to return as a regular"] = "regular",
        ["Chance to stay the night"] = "roost",
        ["Wakes and roosts"] = "roost",
        ["Water trips that are baths"] = "water",
        ["Bath length"] = "water",
        ["Feather drops"] = "feathers",
        ["Sleeps by day, awake at night"] = "roost",
        ["Not bothered by rain"] = "rain",
        ["Holds out for its favorite seed"] = "favorite-seed",
        ["Minds birds of other kinds"] = "company",
        ["Minds every other bird"] = "company",
    };

    // The written tips.
    private static readonly Dictionary<string, TipText> written = new()
    {
        ["food"] = new TipText("Food",
            "How fed a bird is: the Food bar on its card. It drains as the bird goes about its day. Once it runs low the " +
            "bird goes looking for seed it likes and the bar turns orange. It leans toward piles with its " +
            "[favorite-seed|favorite seed] and its [spots|feeding spots], and fresh seed can start a [squabble|squabble]."),
        ["water"] = new TipText("Water",
            "How long since a bird last drank: the Water bar on its card. Once it runs low the bird goes down to the " +
            "nearest water, the pond or a puddle, to sip or bathe, and the bar turns orange. Nobody bathes in the [rain|rain]; " +
            "a [trait.Dabbler] bathes long and often."),
        ["rest"] = new TipText("Rest",
            "How rested a bird is: the Rest bar on its card. Once it runs low the bird stops for a nap, anywhere, most often " +
            "in the afternoon, and the bar turns orange. A night's [roost|roost] fills it too."),
        ["feathers"] = new TipText("Feathers",
            "What you pay with at the store. A bird that finishes a full meal sometimes drops one of its own; click it to " +
            "pick it up. It fades after a while, but out of view it waits, shown as a small diamond on the map. Rarer " +
            "birds drop rarer feathers, and less often. [regular|Regulars] and birds you have named drop them a little " +
            "more often, and an [trait.OpenHanded] bird more often still."),
        ["regular"] = new TipText("Regulars",
            "A bird that leaves, for any reason but old age, may come back another day as a regular: the same name, look, " +
            "traits and [spots|feeding spots]. Its card counts its [visits|visits]. A [trait.Hearthbound] bird or an " +
            "[trait.OathKeeper] comes back most; a [trait.Wayfarer] may never return."),
        ["favorite-seed"] = new TipText("Favorite seed",
            "Every bird has one favorite among the seeds its kind eats, shown on its card as Fond of. It counts piles with " +
            "that seed as nearer when it looks for food, and its first bite of your seed brings up a pink heart if it is the " +
            "favorite. A [trait.Particular] bird holds out for it.",
            Seeds.Bags.Select(seed => new TipRow($"[{SeedKey(seed)}]", "")).ToList()),
        ["hawk"] = new TipText("The Hawk's Shadow",
            "A hawk's shadow crosses the garden in a straight line, never at night. It is the only danger in the game, and " +
            "nobody gets hurt. Each bird it comes near reacts once, by its [scale.Nerve|nerve]: a [trait.FaintHearted] bird " +
            "may scatter into the fog (two at most), others [frozen|freeze] for a moment, and a [trait.StoutHearted] one eating at a feeder " +
            "holds its place. A [trait.Watchman] sees it coming and calls the alarm."),
        ["frozen"] = new TipText("Frozen still",
            "A fright stops a bird where it stands for a while: the [hawk|Hawk's Shadow] passing, or close thunder in a " +
            "storm. It stands thin and tall, then shakes itself out when it is over. How far it jumps depends on its [scale.Nerve|nerve]; a [trait.RainProud] bird minds thunder less."),
        ["rain"] = new TipText("Rain",
            "In the rain birds hunch up, call less and leave sooner, fewer arrive, and nobody bathes. Rain also spoils " +
            "seed on the ground faster ([spoiling|spoiling]); seed in feeders stays fresh. A [trait.RainProud] bird does " +
            "not mind it, so many of the birds that arrive in the rain are Rain-proud."),
        ["roost"] = new TipText("Roosting",
            "At night most birds fly off to roost and come back in the morning. A few stay the night in the garden, on a " +
            "[rocks|rock] or the ground, with z's over them. A night's roost fills the [rest|Rest] bar. An " +
            "[trait.EarlyRiser] wakes and roosts early; a [trait.NightOwl] sleeps the day instead."),
        ["rocks"] = new TipText("Rocks",
            "Birds walk around the rocks and now and then hop up and sit for a while. Bold birds take the high rocks; a " +
            "[trait.Watchman] climbs up and keeps watch long after the others have left. A bird won't share a rock with " +
            "birds it [company|minds]. Some birds sleep on a rock. Seed that lands on a rock rolls off it."),
        ["home"] = new TipText("Home patch",
            "Each bird has a home patch, where it last finished a meal. It stays near home, eating, drinking, napping, " +
            "calling and sitting on rocks, and turns back before the edge of the world. A [trait.Hearthbound] bird keeps " +
            "close to it; a [trait.Wayfarer] ranges wide."),
        ["leaving"] = new TipText("Leaving",
            "Now and then a bird loses interest and flies off, much sooner when there is nothing it likes to eat. A need " +
            "left at nothing for too long sends it off too, though that is rare. Birds also grow old and leave for good " +
            "([age|age]). Any bird but an old one may come back later as a [regular|regular]."),
        ["arrivals"] = new TipText("Arriving",
            "Birds fly in through the fog to seed they like, and more seed draws more birds. Seed in a feeder draws them " +
            "better than seed on the ground. A big pour can call one in, often a [regular|regular] who is away. Fewer come " +
            "at night or in the [rain|rain]."),
        ["company"] = new TipText("Company",
            "Every bird keeps a little room around itself, more or less by its [scale.Nerve|nerve]. Most are easy around " +
            "anyone. A [trait.Wary] bird minds birds of other kinds, and a [trait.FaintHearted] one minds every other bird: " +
            "it won't share a [rocks|rock] with them, and food they are at counts as farther away."),
        ["squabble"] = new TipText("Squabbles",
            "Fresh seed on the ground can start a squabble: two birds face off, the bolder or bigger one wins and " +
            "keeps eating, and the loser flies off and avoids that pile for a while. Boldness comes with " +
            "[scale.Nerve|nerve]. Birds never squabble at a feeder."),
        ["spots"] = new TipText("Feeding spots",
            "A bird that finishes a meal of seed you poured remembers the spot, up to three of them; they fade if it stops " +
            "finding food there. Seed at one of its spots counts as closer, a hungry bird with nothing in reach may fly " +
            "over to check one, and a returning [regular|regular] flies straight to its best."),
        ["spoiling"] = new TipText("Spoiling",
            "Seed on the ground darkens and fades into the dirt after a while; rain spoils it faster. Seed in a feeder, and " +
            "on a sprout's seedheads, stays fresh. A heap that rots away sometimes comes up as a sprout."),
        ["visits"] = new TipText("Visits",
            "How many times this bird has come to the garden. It shows from the second visit on, when the bird has come " +
            "back as a [regular|regular]. One that has come many times shows a heart as it says hello."),
        ["age"] = new TipText("Age",
            "How long this bird has lived, of the life it has. When its time is up it [leaving|leaves] for good and never " +
            "comes back."),
        ["bird-count"] = new TipText("Birds",
            "How many birds are in the garden right now, in view or out of it. Seed draws them in ([arrivals|arriving]), " +
            "and the garden holds only so many at once. Birds come and go: see [leaving|leaving]."),
        ["food-count"] = new TipText("Food",
            "How many piles of seed are in the garden: yours, the wild seed that drops on its own, and the seed in " +
            "feeders. Piles on the ground [spoiling|spoil] after a while; more seed draws more birds."),
        ["daynight"] = new TipText("Day and night",
            "A full day and night takes about a quarter of an hour at normal speed. The dial shows the hour, with daylight " +
            "and the glow of dawn and dusk around its edge. Birds sing most at dawn and nap in the afternoon; at night most " +
            "fly off to [roost|roost] and come back in the morning, and a [trait.NightOwl] is up instead. Days are longer " +
            "in summer ([seasons|seasons])."),
        ["seasons"] = new TipText("Seasons",
            "The year has four seasons of five days each: Spring, Summer, Autumn and Winter. Days are longer in summer and " +
            "shorter in winter. Dry spells are shorter in spring and longer in summer, and thunderstorms come mostly in " +
            "summer ([weather|weather])."),
        ["weather"] = new TipText("Weather",
            "Dry spells and rain spells come and go; the word says what the weather is doing, and the drops beside it " +
            "light up with how hard it rains. Rain forms puddles and darkens the ground. How birds take it: [rain|rain].",
            new List<TipRow>
            {
                new("Fair skies", "clear"),
                new("Gathering", "rain on the way"),
                new("Mizzling", "a light drizzle"),
                new("Showers", "steady rain"),
                new("Downpour", "heavy rain"),
                new("Thunderstorm", "a storm"),
                new("Mending", "clearing up"),
            }),
    };

    public static string TraitKey(Trait trait) => $"trait.{trait}";
    public static string ScaleKey(TraitScale scale) => $"scale.{scale}";
    public static string SeedKey(SeedType seed) => $"seed.{seed}";
    public static string SpeciesKey(Species species) => $"species.{species.Key}";
    public static string FeederKey(FeederStyle feeder) => $"feeder.{feeder}";
    public static string TierKey(FeatherTier tier) => $"tier.{tier.Index}";

    // The tip for a key, or null when there is none.
    public static TipText? Lookup(string key)
    {
        if (written.TryGetValue(key, out TipText? text)) return text;
        if (key.StartsWith("trait.") && Enum.TryParse(key[6..], out Trait trait)) return TraitTip(trait);
        if (key.StartsWith("scale.") && Enum.TryParse(key[6..], out TraitScale scale)) return ScaleTip(scale);
        if (key.StartsWith("seed.") && Enum.TryParse(key[5..], out SeedType seed)) return SeedTip(seed);
        if (key.StartsWith("species.") && Birds.Find(key[8..]) is Species species) return SpeciesTip(species);
        if (key.StartsWith("feeder.") && Enum.TryParse(key[7..], out FeederStyle feeder)) return FeederTip(feeder);
        if (key.StartsWith("tier.") && int.TryParse(key[5..], out int tier) && tier >= 0 && tier < FeatherTiers.All.Length) return TierTip(FeatherTiers.All[tier]);
        return null;
    }

    // Every link in every tip whose key leads nowhere, as "from -> key" (a broken link shows as plain words, so only
    // this finds it; the smoke run checks it).
    public static List<string> BrokenLinks()
    {
        IEnumerable<string> keys = written.Keys
            .Concat(Traits.All.Select(TraitKey))
            .Concat(Traits.Scales.Select(ScaleKey))
            .Concat(Seeds.Bags.Select(SeedKey))
            .Concat(Birds.All.Select(SpeciesKey))
            .Concat(Feeders.All.Select(FeederKey))
            .Concat(FeatherTiers.All.Select(TierKey));
        List<string> broken = new();
        foreach (string from in keys)
        {
            if (Lookup(from) is not TipText tip) { broken.Add($"(none) -> {from}"); continue; }
            IEnumerable<string> markup = (tip.Rows ?? new List<TipRow>()).Select(row => row.Label).Append(tip.Body);
            foreach (Match link in markup.SelectMany(text => Regex.Matches(text, @"\[([^\]|]+)[^\]]*\]")))
            {
                if (Lookup(link.Groups[1].Value) == null) broken.Add($"{from} -> {link.Groups[1].Value}");
            }
        }
        return broken;
    }

    // Tip markup as plain words, for places that show the same text without links (the wiki's trait table).
    public static string Plain(string markup) =>
        Regex.Replace(markup, @"\[([^\]|]+)(?:\|([^\]]*))?\]", m => m.Groups[2].Success ? m.Groups[2].Value : Lookup(m.Groups[1].Value)?.Title ?? m.Groups[1].Value);

    // A trait: its line, the scale it sits on, then what it changes (labels linked where a tip explains them).
    private static TipText TraitTip(Trait trait)
    {
        TraitInfo info = Traits.Get(trait);
        List<TipRow> rows = Traits.EffectLines(trait)
            .Select(line => new TipRow(effectTerms.TryGetValue(line.Label, out string? term) ? $"[{term}|{line.Label}]" : line.Label, line.Value))
            .ToList();
        return new TipText(info.Name, $"{info.Flavor}\nOn the [{ScaleKey(info.Scale)}|{info.Scale}] scale.", rows);
    }

    // A scale: what it is about, what an average bird is like on it, then each trait it can hold there.
    private static TipText ScaleTip(TraitScale scale)
    {
        List<TipRow> rows = Traits.Stops(scale)
            .Where(stop => stop != null)
            .Select(stop => new TipRow($"[{TraitKey(stop!.Value)}]", ""))
            .ToList();
        return new TipText(scale.ToString(),
            $"{Traits.ScaleMeaning(scale)}\nAn average bird: {Traits.AverageNote(scale)}\nA bird holds at most one trait on each scale; most are average on most.", rows);
    }

    // A seed: its bag label, how long it keeps on the ground next to the other seeds, then the kinds that eat it.
    private static TipText SeedTip(SeedType seed)
    {
        SeedInfo info = Seeds.Get(seed);
        float?[] spoils = Seeds.Bags.Select(other => Seeds.Get(other).SpoilTime).ToArray();
        string keeps = info.SpoilTime is not float time ? "Never [spoiling|spoils]."
            : time >= spoils.Max() ? "Keeps longest on the ground before it [spoiling|spoils]."
            : time <= spoils.Min() ? "[spoiling|Spoils] quickest on the ground."
            : "Keeps a middling time on the ground before it [spoiling|spoils].";

        List<TipRow> rows = Birds.All
            .Where(species => species.CanAppear && species.Eats(seed))
            .OrderByDescending(species => species.TasteFor(seed))
            .Select(species => new TipRow($"[{SpeciesKey(species)}]", TasteWord(species.TasteFor(seed))))
            .ToList();
        return new TipText(info.Name, $"{info.Label}\n{keeps}", rows);
    }

    // A species: its rarity and feather, its lure if it has one, then the seeds it eats and the feeders it uses.
    private static TipText SpeciesTip(Species species)
    {
        string body = $"A {species.FeatherTier.Name.ToLower()} bird. It drops the {species.FeatherName} ([feathers|feathers]).";
        if (species.Lure is SeedType lure && !Birds.IsDiscovered(species))
            body += $"\nUntil the first one has been seen, only [{SeedKey(lure)}] draws one.";
        string feeders = string.Join(", ", species.Feeders.Where(pair => pair.Value > 0f).Select(pair => $"[{FeederKey(pair.Key)}]"));
        body += feeders.Length > 0 ? $"\nFeeders: {feeders}." : "\nUses no feeders.";

        List<TipRow> rows = species.Tastes
            .Where(pair => pair.Value > 0f)
            .OrderByDescending(pair => pair.Value)
            .Select(pair => new TipRow($"[{SeedKey(pair.Key)}]", TasteWord(pair.Value)))
            .ToList();
        return new TipText(species.Name, body, rows);
    }

    // A feeder: its price-tag line, what it does with seed, its price, then the kinds that use it.
    private static TipText FeederTip(FeederStyle style)
    {
        FeederInfo info = Feeders.Get(style);
        FeatherTier paidIn = FeatherTiers.All[Math.Clamp(info.PaidIn, 0, FeatherTiers.All.Length - 1)];
        string body = $"{info.Label}\nSeed in a feeder stays fresh ([spoiling|spoiling]) and draws new birds better than seed on the " +
            $"ground. Point at it and pour to fill it; seed past full spills onto the dirt. Birds never [squabble|squabble] at a feeder." +
            $"\nCosts {info.Price} [{TierKey(paidIn)}|{paidIn.FeatherName}s] at the store.";
        List<TipRow> rows = Birds.All
            .Where(species => species.CanAppear && species.AppealFor(style) > 0f)
            .OrderByDescending(species => species.AppealFor(style))
            .Select(species => new TipRow($"[{SpeciesKey(species)}]", AppealWord(species.AppealFor(style))))
            .ToList();
        return new TipText(info.Name, body, rows);
    }

    // A kind of feather: what drops it and what it buys, then the kinds of bird that drop it.
    private static TipText TierTip(FeatherTier tier)
    {
        string body = $"Dropped by {tier.Name.ToLower()} birds after a full meal ([feathers|feathers]); rarer kinds drop less often. " +
            "Spend them at the store (flip the rocker on the control deck to SHOP) on seed, feeders and the lure crate. The " +
            "ledger on its counter trades 3 of one kind for 1 of the next kind up, or back.";
        List<TipRow> rows = Birds.All
            .Where(species => species.CanAppear && species.Tier == tier.Index)
            .Select(species => new TipRow($"[{SpeciesKey(species)}]", ""))
            .ToList();
        return new TipText(tier.FeatherName, body, rows);
    }

    // How much a kind likes a feeder, in words.
    private static string AppealWord(float appeal) => appeal >= 0.8f ? "loves" : appeal >= 0.4f ? "likes" : "uses";

    // How much a kind likes a seed, in words.
    private static string TasteWord(float taste) => taste >= 0.8f ? "loves" : taste >= 0.4f ? "likes" : "picks at";

    // The game's tip stack, drawn in its panel look. accent gives the hologram color for panel edges; links and the
    // lock bar take it each frame from SetAccent.
    public static NestedTips MakeTips(Func<Color> accent, int width)
    {
        TipStyle style = new TipStyle
        {
            Measure = UiText.Measure,
            Text = UiText.Draw,
            Panel = (rect, locked) => UiDraw.Panel(rect, locked ? accent() : Raylib.Fade(accent(), 0.6f), Palette.TipFill),
            Width = width,
            Size = 14,
            LineHeight = 17,
            TitleColor = Palette.BrassLight,
            TextColor = Palette.Text,
            LabelColor = Palette.DimText,
            ValueColor = Palette.BrassLight,
            LinkHoverColor = Palette.Text,
        };
        return new NestedTips(style, Lookup);
    }

    // Links and the lock bar in the hologram's current color (it changes with the power and the room).
    public static void SetAccent(NestedTips tips, Color accent)
    {
        tips.Style.LinkColor = accent;
        tips.Style.BarColor = accent;
    }
}

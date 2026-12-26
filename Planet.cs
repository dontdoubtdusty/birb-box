using System.Numerics;

public enum PlanetKind { Gas, Rock, Ice, Haze }

// The colors one planet is painted in; the name is unique (the settings file remembers the last one by it). Gas: dark bands, light bands, brightest band, storm. Rock: ground, hollows,
// patches, crater rims. Ice: plains, other plains, crack edges, cracks. Haze: low, middle, high, swirls.
public record PlanetColors(string Name, Vector3 A, Vector3 B, Vector3 C, Vector3 D);

// What hangs outside the cabin window this time: which planet, where, how big, how lit, and its small moons.
// Rolled once per game start. Nothing here may look like a world Birb Cube could be on (claude/decisions.md, 2026-12-25):
// no oceans, no blue with green, no clouds over land, no city lights. All places are in the room's units, on the window.
public class PlanetLook
{
    private const float RingChance = 0.25f;      // share of the gas giants
    public const float RingReach = 2.27f;         // the ring's outer edge, in planet radii
    public const float RingFlat = 0.26f;         // how flat we see it (the planet's pole tips toward us by the same amount)

    // The stretch of window the floating title covers at the start: planets, rings and moons stay out of it
    private const float TitleSide = 9.2f, TitleLow = 4.9f, TitleHigh = 10f, TitleGap = 0.3f;

    public PlanetKind Kind { get; private init; }
    public PlanetColors Colors { get; private init; } = null!;
    public float Seed { get; private init; }
    public bool HasRing { get; private init; }
    public Vector2 Center { get; private set; }
    public float Radius { get; private set; }
    public float Tilt { get; private set; }
    public Vector3 Light { get; private set; }    // toward the sun: right, up, toward us
    public List<(Vector2 Center, float Radius, float Turned)> Moons { get; } = new();

    public static readonly PlanetColors[][] ColorSets =
    {
        new[]
        {
            Set("Amber", 0xC07A48, 0xF0BE82, 0xFBE3B8, 0xA8502F), Set("Rose", 0xB8606E, 0xEBA39B, 0xF9D8C8, 0x8E3F58),
            Set("Plum", 0x7A5A9A, 0xB794CC, 0xE9D2EC, 0x5A3C7C), Set("Butterscotch", 0xD39A3E, 0xF4CC72, 0xFCEBBE, 0xB56F2C),
        },
        new[]
        {
            Set("Ash", 0xB9B0A8, 0x857B78, 0x9F958F, 0xDDD5CA), Set("Rust", 0xC98260, 0x91523F, 0xB26A4C, 0xEBB08A),
            Set("Sand", 0xDDBE92, 0xA98560, 0xC8A477, 0xF5E0BC), Set("Dusk", 0xA28CA6, 0x8E7A96, 0x8A7592, 0xCDB9CC),
        },
        new[]
        {
            Set("Pearl", 0xEFE9E4, 0xD9CFD0, 0xC9B7BE, 0x9C8796), Set("Lilac", 0xE2D8EE, 0xC8B8DE, 0xB29FCC, 0x8570A8),
            Set("Shell", 0xF5E6DC, 0xE6CDC4, 0xD3B0A8, 0xA88080),
        },
        new[]
        {
            Set("Peach", 0xE79A78, 0xF5BF98, 0xFDE2C2, 0xFFF0DC), Set("Honey", 0xDDA050, 0xF1C67C, 0xFBE6B4, 0xFFF3D6),
            Set("Mauve", 0xB184AE, 0xD5AECB, 0xF1D8E4, 0xFBEAF0),
        },
    };

    private static PlanetColors Set(string name, int a, int b, int c, int d) => new(name, Rgb(a), Rgb(b), Rgb(c), Rgb(d));
    private static Vector3 Rgb(int hex) => new Vector3(hex >> 16 & 255, hex >> 8 & 255, hex & 255) / 255f;

    // The planet of tool runs, always the same, so their pictures can be compared
    public static PlanetLook ForTools() => Roll(new Random(4), PlanetKind.Gas, 1, true);

    // A new planet of another kind than the last one, which is named by its colors: two ice worlds in a row looked like the same one.
    public static PlanetLook RollNew(Random random, string? last)
    {
        PlanetLook look;
        do look = Roll(random); while (ColorSets[(int)look.Kind].Any(colors => colors.Name == last));
        return look;
    }

    // A planet by chance. Whatever is given here is not left to chance.
    public static PlanetLook Roll(Random random, PlanetKind? kind = null, int colors = -1, bool? ring = null)
    {
        PlanetKind picked = kind ?? (PlanetKind)random.Next(ColorSets.Length);
        PlanetColors[] sets = ColorSets[(int)picked];
        PlanetLook look = new()
        {
            Kind = picked,
            Colors = sets[colors >= 0 ? colors : random.Next(sets.Length)],
            Seed = Between(random, 0f, 50f),
            HasRing = picked == PlanetKind.Gas && (ring ?? random.NextSingle() < RingChance),
        };
        do look.Place(random); while (look.HitsTitle());

        // A planet cut off by the frame is lit from the side that shows
        float from = MathF.Abs(look.Center.X) > 11.9f ? -MathF.Sign(look.Center.X) : Side(random);
        look.Light = Vector3.Normalize(new Vector3(from * Between(random, 0.5f, 0.8f), Between(random, 0.2f, 0.6f), Between(random, 0.3f, 0.65f)));
        look.AddMoons(random);
        return look;
    }

    // A spot and a size: rising from below, cut off by the frame, small beside the title, or whole below it. Never in the middle.
    private void Place(Random random)
    {
        float side = Side(random);
        (float x, float y, Radius) = HasRing ? (Between(random, 6f, 9.5f), Between(random, 0.8f, 2.4f), Between(random, 1.8f, 2.4f))
            : random.Next(4) switch
            {
                0 => (Between(random, 7f, 11f), Between(random, -5f, -2f), Between(random, 6f, 9f)),
                1 => (Between(random, 14.5f, 17f), Between(random, 1f, 5f), Between(random, 4.5f, 7.5f)),
                2 => (Between(random, 10f, 11.8f), Between(random, 0.5f, 8f), Between(random, 1.5f, 2.4f)),
                _ => (Between(random, 6.5f, 10f), Between(random, 0.8f, 2.2f), Between(random, 2.2f, 3.2f)),
            };
        Center = new Vector2(side * x, y);
        Tilt = side * Between(random, 0.15f, 0.5f);
    }

    // None, one or two, clear of the title, the planet and each other
    private void AddMoons(Random random)
    {
        int wanted = random.Next(3);
        for (int tries = 0; Moons.Count < wanted && tries < 200; tries++)
        {
            Vector2 at = new(Between(random, -13f, 13f), Between(random, 1f, 9.5f));
            float radius = Between(random, 0.25f, 0.6f);
            float room = Radius * (HasRing ? RingReach : 1f) + radius + 0.5f;
            if (InTitle(at, radius) || Vector2.Distance(at, Center) < room) continue;
            if (Moons.Any(moon => Vector2.Distance(at, moon.Center) < moon.Radius + radius + 1f)) continue;
            Moons.Add((at, radius, Between(random, 0f, 1f)));
        }
    }

    // Whether the planet or its ring reaches into the title's stretch of window
    public bool HitsTitle()
    {
        if (InTitle(Center, Radius)) return true;
        const int Spots = 48;
        for (int i = 0; HasRing && i < Spots; i++)
        {
            (float sin, float cos) = MathF.SinCos(i * MathF.Tau / Spots);
            Vector2 onRing = new Vector2(cos, sin * RingFlat) * RingReach * Radius;
            if (InTitle(Center + Vector2.Transform(onRing, Matrix3x2.CreateRotation(-Tilt)), 0f)) return true;
        }
        return false;
    }

    private static bool InTitle(Vector2 center, float radius)
    {
        Vector2 nearest = new(Math.Clamp(center.X, -TitleSide, TitleSide), Math.Clamp(center.Y, TitleLow, TitleHigh));
        return Vector2.Distance(center, nearest) < radius + TitleGap;
    }

    private static float Side(Random random) => random.Next(2) * 2 - 1;
    private static float Between(Random random, float from, float to) => from + (to - from) * random.NextSingle();
}

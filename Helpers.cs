using System.Numerics;
using Raylib_cs;
using BirbEngine;

// Small shared pieces that several files used to define for themselves.

// Colors used in more than one file.
public static class Palette
{
    public static readonly Color Brass = new Color(122, 96, 64, 255);
    public static readonly Color BrassDark = new Color(58, 44, 30, 255);
    public static readonly Color BrassLight = new Color(196, 158, 92, 255);
    public static readonly Color BrassPlinth = new Color(74, 56, 38, 255);    // the base both pedestals stand on

    // Real materials in the room (lit by room.fs, which adds the grain, turning marks and tarnish)
    public static readonly Color MetalBrass = new Color(222, 180, 110, 255);  // every brass part in the room
    public static readonly Color Walnut = new Color(88, 55, 33, 255);         // the puck and the control deck

    public static readonly Color PanelFill = new Color(10, 14, 20, 200);
    public static readonly Color CardFill = new Color(10, 14, 20, 240);      // the bird card: nearly solid, so a sunny garden can't wash it out
    public static readonly Color TipFill = new Color(10, 14, 20, 255);       // tips: solid, so the card under them never shows through
    public static readonly Color PanelDark = new Color(30, 38, 46, 255);     // behind bars, bags and text boxes
    public static readonly Color Text = new Color(220, 232, 236, 255);
    public static readonly Color DimText = new Color(130, 150, 158, 255);
    public static readonly Color FaintText = new Color(118, 134, 141, 255);  // quieter than DimText, still 4.5:1 on the card

    // The hologram color is kept as 0..1 numbers (for the shader and ImGui); this turns it into a Raylib Color.
    public static Color ToColor(Vector3 rgb, int alpha = 255)
    {
        return new Color(
            (int)Math.Clamp(rgb.X * 255f, 0, 255),
            (int)Math.Clamp(rgb.Y * 255f, 0, 255),
            (int)Math.Clamp(rgb.Z * 255f, 0, 255),
            alpha);
    }

    // Blends from color a (t = 0) to color b (t = 1).
    public static Color Mix(Color a, Color b, float t)
    {
        return new Color(
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t),
            (int)(a.A + (b.A - a.A) * t));
    }

    // Moves a color toward white by 'amount' (0 to 1), keeping its see-through-ness.
    public static Color Lighten(Color c, float amount)
    {
        return Mix(c, new Color(255, 255, 255, (int)c.A), amount);
    }

    // Each channel times the other's, as if seen through tinted glass.
    public static Color Multiply(Color a, Color b)
    {
        return new Color(a.R * b.R / 255, a.G * b.G / 255, a.B * b.B / 255, a.A * b.A / 255);
    }

    // A glow's alpha scaled by a brightness (1 = normal), capped at fully opaque.
    public static int GlowAlpha(int alpha, float brightness) => (int)MathF.Min(255f, alpha * brightness);
}

// The game's random numbers. Range, Chance and Next draw from one seeded generator (Birb Engine's GameRandom) that is
// saved with the world, so a seed gives the same garden and the same birds every time (tool runs: --run smoke
// --seed 1). Gameplay and world code use these; only the game's update may call them.
// Sound, music, radio and other looks-only randomness that must not shift the game's sequence (or that runs off
// the main thread) uses Rng.Loose instead.
public static class Rng
{
    private static readonly GameRandom world = new GameRandom(GameRandom.FreshSeed());

    public static float Range(float min, float max) => world.Range(min, max);
    public static bool Chance(double probability) => world.Chance(probability);
    public static int Next(int maxExclusive) => world.Next(maxExclusive);

    // The seed this world started from.
    public static int Seed => world.Seed;

    // Starts the sequence over from a seed (a new world).
    public static void Start(int seed) => world.Start(seed);

    // The sequence as saved with the world, and back. A save from before 5.49 has none and gets a fresh seed.
    public static RandomSave ToSave() => new() { Seed = world.Seed, State = world.State };
    public static void Restore(RandomSave? save)
    {
        if (save == null) world.Start(GameRandom.FreshSeed());
        else world.Restore(save.Seed, save.State);
    }

    // Random numbers that are not part of the game's sequence: sounds, the radio, flicker. Unseeded and safe from
    // any thread.
    public static class Loose
    {
        public static float Range(float min, float max) => min + Random.Shared.NextSingle() * (max - min);
        public static int Next(int maxExclusive) => Random.Shared.Next(maxExclusive);
    }

    // A random-looking number from 0 to 1 that is always the same for the same inputs.
    // Used for looks that must not jump around between frames, like where each seed grain lies.
    // Pass whatever numbers identify the thing (an entity ID, an index) plus a different last number
    // for each value needed (one for an angle, one for a distance, and so on).
    public static float Fixed(int a, int b = 0, int c = 0, int d = 0)
    {
        uint h = (uint)a * 73856093u ^ (uint)b * 19349663u ^ (uint)c * 83492791u ^ (uint)d * 2654435761u;
        h ^= h >> 13;
        h *= 0x5bd1e995u;
        h ^= h >> 15;
        return (h & 0xFFFFFF) / (float)0x1000000;
    }
}

// Small math pieces used across the game.
public static class MathEx
{
    // Eases 0..1 so motion starts and stops gently (smoothstep). Not clamped: pass 0..1.
    public static float Smooth(float t) => t * t * (3f - 2f * t);

    // 0 below from, 1 above to, eased in between (like smoothstep in the shaders).
    public static float Smooth(float from, float to, float value)
    {
        float t = Math.Clamp((value - from) / (to - from), 0f, 1f);
        return t * t * (3f - 2f * t);
    }

    // Distance between two points along the ground, ignoring height.
    public static float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.X, a.Z), new Vector2(b.X, b.Z));

    // Length of a vector along the ground, ignoring height.
    public static float FlatLength(Vector3 v) => MathF.Sqrt(v.X * v.X + v.Z * v.Z);

    // A world position as a point on the ground (X, Z), dropping height.
    public static Vector2 Flat(Vector3 v) => new Vector2(v.X, v.Z);

    // Moves value toward target by at most step, never past it.
    public static float Approach(float value, float target, float step) =>
        value < target ? MathF.Min(target, value + step) : MathF.Max(target, value - step);
}

// Files in the resources folder, found next to the .exe so the game starts from any folder or shortcut.
public static class Assets
{
    public static string PathTo(string file) => Path.Combine(AppContext.BaseDirectory, "resources", file);

    // The project folder (the one holding BirdsApp.csproj), or null when there isn't one (a copy given to a friend).
    // The game runs either from bin\ inside the project or from the "Birb Cube" folder next to it, so every folder
    // above the game is checked, both itself and a BirdsApp folder inside it.
    public static string? ProjectFolder => sandbox ?? found;
    private static readonly string? found = FindProjectFolder();
    private static string? sandbox;

    // Tool runs driven by input (record, replay, chaos): everything the game reads from or writes beside the project
    // (save, settings, Designer birbs, species and recipes, radio and TV lists, screenshots) goes to this throwaway
    // folder instead, so a random click on Save or a settings change never touches the player's files. The folder is
    // emptied, then given copies of the species, recipes and birbs (the world needs them) and the radio and TV lists
    // (not the music). Call before the GameEngine is made.
    public static void UseSandbox(string folder)
    {
        string from = found ?? AppContext.BaseDirectory;
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        foreach (string kind in new[] { "birbs", "species", "recipes" })
        {
            string source = found != null ? Path.Combine(found, "resources", kind) : PathTo(kind);
            CopyFiles(source, Path.Combine(folder, "resources", kind), "*.json");
        }
        CopyFiles(Path.Combine(from, "Radio"), Path.Combine(folder, "Radio"), "*.json", "*.txt");
        CopyFiles(Path.Combine(from, "TV"), Path.Combine(folder, "TV"), "*.txt");
        Directory.CreateDirectory(folder);
        sandbox = folder;
    }

    // Writes a file by way of a temporary one that is then swapped in, so a crash halfway through leaves the old file whole.
    public static void WriteSafely(string path, string text)
    {
        string temp = path + ".tmp";
        File.WriteAllText(temp, text);
        File.Move(temp, path, overwrite: true);
    }

    // Copies the top-level files matching the patterns (no subfolders).
    private static void CopyFiles(string from, string to, params string[] patterns)
    {
        if (!Directory.Exists(from)) return;
        Directory.CreateDirectory(to);
        foreach (string pattern in patterns)
        {
            foreach (string file in Directory.GetFiles(from, pattern)) File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        }
    }

    private static string? FindProjectFolder()
    {
        DirectoryInfo? dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null)
        {
            foreach (string folder in new[] { dir.FullName, Path.Combine(dir.FullName, "BirdsApp") })
            {
                if (File.Exists(Path.Combine(folder, "BirdsApp.csproj"))) return folder;
            }
            dir = dir.Parent;
        }
        return null;
    }
}

// The game's random sequence as saved with the world (Rng.ToSave).
public class RandomSave
{
    public int Seed { get; set; }
    public ulong State { get; set; }
}

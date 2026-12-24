using System.Globalization;
using Raylib_cs;
public enum SeedType { Corn, Millet, Thistle, BlueBarley, Wild }
public enum FeederStyle { Tray, Tube }
public enum Trait { FaintHearted, Wary, StoutHearted, Dainty, BigEater, Hearthbound, Wayfarer, Hushed, TownCrier, EarlyRiser, NightOwl, RainProud, Dabbler, Watchman, Particular, OathKeeper, OpenHanded }
public static class Assets { public static string? ProjectFolder { get { for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent) if (Directory.Exists(Path.Combine(d.FullName, "resources", "recipes"))) return d.FullName; return null; } } public static string PathTo(string f) => Path.Combine(ProjectFolder ?? "", "resources", f); }
public static class Birds { public static bool SameKey(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }
public static class EventLog { public static void Add(string line) => Console.WriteLine(line); }
public static class DrawStats { public static void CountModel() { } }
// Mirror of Recipes.BuildShape's color rules (scratch only).
public static class MiniRecipes
{
    static Color P(string? t, Color f) { if (string.IsNullOrWhiteSpace(t)) return f; int v = int.Parse(t.Trim().TrimStart('#'), NumberStyles.HexNumber); return new Color((v>>16)&255,(v>>8)&255,v&255,255); }
    static Color Sh(Color c, float s) => new((int)(c.R*s),(int)(c.G*s),(int)(c.B*s),255);
    public static BirbShape Build(RecipeLooks l, string name)
    {
        var c = l.Colors; Color body = P(c.Body, new(180,180,180,255)), head = P(c.Head, body), wing = P(c.Wing, Sh(body,0.72f));
        var k = new KitColors { Body=body, Head=head, Wing=wing, Tail=P(c.Tail,wing), Crest=P(c.Crest, c.Accent!=null?P(c.Accent,head):head), Beak=P(c.Beak,new(227,154,80,255)), Legs=P(c.Legs,new(95,75,65,255)), Eye=P(c.Eye,new(25,22,24,255)) };
        Color dark = P(c.Dark,new(28,26,30,255)), pale = P(c.Pale,new(242,238,228,255)), acc = P(c.Accent, pale);
        var plan = new KitPlan { Body=l.Body, Head=l.Head, Neck=l.Neck, Beak=l.Beak, Crest=l.Crest, Wings=l.Wings, Tail=l.Tail, Legs=l.Legs, Colors=k, Motion=l.Motion };
        foreach (var m in l.Markings)
        {
            Color mc = m.Color != null ? P(m.Color, pale) : m.Kind switch {
                MarkingKind.Mask or MarkingKind.EyeStripe or MarkingKind.Speckles or MarkingKind.WingTips => dark,
                MarkingKind.EyeRing or MarkingKind.WingBars or MarkingKind.TailBand or MarkingKind.Collar => pale, _ => acc };
            plan.Markings.Add(new KitMarking(m.Kind, mc));
        }
        return PartKit.Build(plan, name);
    }
}

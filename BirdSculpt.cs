using System.Numerics;
using Raylib_cs;

// A storybook bird: which sculpted model it wears and its colors. Only data; BirdSculptDrawing draws it.
// The models come from tools/blender/make_storybook_birds.py. One model does for every bird of its build, since
// its markings are masks that take these colors (the Emberwing cock and hen share one).
// The colors are deeper and warmer than they look in the game: the hologram tint pulls everything toward teal.
public class BirdSculpt
{
    public string Model;       // the file names in resources/birds start with this ("cardinal", "dove", "finch", "jay", "greenjay")
    public Color Main;         // body, head and crest
    public Color Mark;         // face mask, cheek dash or black cap
    public Color Pale;         // breast and belly
    public Color Wing;         // wings and tail
    public Color WingDark;     // markings on wings and tail: dark tips and spots, or the Gildfinch's white bars
    public Color Beak;
    public Color Leg;

    // Extra zones, for the birds that have them; null leaves the zone in the color around it
    public Color? Cap;         // soft cap and nape, or the tip of the crest
    public Color? Vent;        // lower belly and under the tail
    public Color? WingTint;    // the wing's shoulder or lower edge
    public Color? WingEdge;    // pale edges on wing and tail feathers
    public Color? Lid;         // the shut eyelid; null takes the body's color

    public BirdSculpt(string model, Color main, Color mark, Color pale, Color wing, Color wingDark, Color beak, Color leg)
    {
        Model = model;
        Main = main;
        Mark = mark;
        Pale = pale;
        Wing = wing;
        WingDark = wingDark;
        Beak = beak;
        Leg = leg;
    }

    public static readonly BirdSculpt EmberwingCock = new("cardinal",
        main: Rgb(196, 30, 34), mark: Rgb(28, 23, 27), pale: Rgb(214, 66, 50),
        wing: Rgb(150, 34, 42), wingDark: Rgb(92, 26, 36), beak: Rgb(222, 78, 36), leg: Rgb(140, 88, 72))
        { WingEdge = Rgb(196, 62, 58) };

    public static readonly BirdSculpt EmberwingHen = new("cardinal",
        main: Rgb(150, 102, 66), mark: Rgb(112, 84, 68), pale: Rgb(206, 150, 98),
        wing: Rgb(160, 58, 40), wingDark: Rgb(92, 36, 32), beak: Rgb(222, 78, 36), leg: Rgb(140, 88, 72))
        { Cap = Rgb(178, 52, 38), WingEdge = Rgb(196, 112, 76) };

    // The first rare recolor: a rare species that wears a common one's model in colors of its own (the Emberwing's here).
    public static readonly BirdSculpt Frostcrest = new("cardinal",
        main: Rgb(48, 96, 206), mark: Rgb(20, 22, 44), pale: Rgb(150, 176, 216),
        wing: Rgb(38, 72, 172), wingDark: Rgb(26, 36, 96), beak: Rgb(176, 180, 190), leg: Rgb(110, 104, 122))
        { Cap = Rgb(186, 200, 222), WingEdge = Rgb(92, 128, 206) };

    public static readonly BirdSculpt DuskDove = new("dove",
        main: Rgb(150, 98, 72), mark: Rgb(40, 28, 30), pale: Rgb(194, 108, 106),
        wing: Rgb(132, 92, 72), wingDark: Rgb(48, 36, 40), beak: Rgb(52, 46, 52), leg: Rgb(200, 84, 92))
        { Cap = Rgb(116, 98, 104), Vent = Rgb(206, 158, 122), WingTint = Rgb(108, 104, 122), WingEdge = Rgb(206, 180, 168) };

    public static readonly BirdSculpt Gildfinch = new("finch",
        main: Rgb(206, 142, 8), mark: Rgb(26, 23, 27), pale: Rgb(216, 162, 22),
        wing: Rgb(34, 30, 34), wingDark: Rgb(200, 190, 180), beak: Rgb(232, 126, 62), leg: Rgb(176, 104, 74))
        { Vent = Rgb(232, 214, 190), WingTint = Rgb(206, 142, 8) };

    // From the owner's approved photos (../birb-references/blue-jay)
    public static readonly BirdSculpt BrambleJay = new("jay",
        main: Rgb(78, 88, 162), mark: Rgb(24, 22, 30), pale: Rgb(172, 134, 128),
        wing: Rgb(26, 78, 178), wingDark: Rgb(22, 22, 36), beak: Rgb(38, 34, 40), leg: Rgb(52, 44, 50))
        { Vent = Rgb(198, 176, 174), WingTint = Rgb(70, 82, 158), WingEdge = Rgb(200, 178, 176), Lid = Rgb(176, 158, 158) };

    // From the owner's approved photos (../birb-references/green-jay)
    public static readonly BirdSculpt Verdewing = new("greenjay",
        main: Rgb(96, 128, 34), mark: Rgb(24, 22, 28), pale: Rgb(200, 172, 40),
        wing: Rgb(72, 114, 32), wingDark: Rgb(36, 52, 34), beak: Rgb(40, 36, 42), leg: Rgb(86, 78, 84))
        { Cap = Rgb(54, 84, 196), Vent = Rgb(214, 156, 14), WingTint = Rgb(22, 104, 122), WingEdge = Rgb(214, 160, 16), Lid = Rgb(54, 84, 196) };

    // The storybook look for a species whose designs are files (resources/birbs), by its key; null leaves it a part bird.
    // The design's parts still set its size and reach.
    public static BirdSculpt? ForSpecies(string key) => Birds.SameKey(key, "BrambleJay") ? BrambleJay : Birds.SameKey(key, "Verdewing") ? Verdewing : null;

    private static Color Rgb(int r, int g, int b) => new Color(r, g, b, 255);
}

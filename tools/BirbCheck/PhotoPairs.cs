using System.Numerics;

// The owner's approved photos (../birb-references, outside git) and how to look at the model to see the same thing: read by
// SculptSheet's photo sheet. Every pair faces left, so the photos that face right are mirrored.
// photo: the file in birb-references. crop: the bird's box in the photo as shares of it (left, top, right, bottom), before mirroring.
// around: where the camera stands, in degrees around the bird (0 in front, 90 at its left side, 180 behind); above: degrees up.
// motion: the photo's pose, as far as it matters for comparing. head: only the head, close.
public record PhotoPair(string Photo, Vector4 Crop, float Around, float Above = 4f, BirbMotion Motion = default, bool Mirrored = false, bool Head = false);

public static class PhotoPairs
{
    public static readonly Dictionary<string, PhotoPair[]> ByLook = new()
    {
        ["EmberwingCock"] =
        [
            new("cardinal/C01-male-side.jpg", new(.13f, .03f, 1f, .88f), 90f),
            new("cardinal/C04-male-front-crest-up.jpg", new(.27f, .04f, .77f, .96f), 0f, Motion: Lean(30f)),
            new("cardinal/C03-male-three-quarter.jpg", new(.22f, .14f, .67f, .86f), 40f, Motion: Lean(18f)),
            new("cardinal/C08-male-long-tail.jpg", new(.25f, .19f, .85f, .84f), 60f, Motion: Lean(12f, -45f)),
        ],
        ["EmberwingHen"] =
        [
            new("cardinal/C10-female-side.jpg", new(.02f, .06f, .89f, .93f), 85f, Motion: Lean(12f), Mirrored: true),
            new("cardinal/C11-female-front.jpg", new(.28f, .06f, .75f, .92f), 0f, Motion: Lean(30f)),
            new("cardinal/C12-female-back-and-wing.jpg", new(.28f, .01f, .92f, 1f), 115f, Motion: Lean(30f), Mirrored: true),
            new("cardinal/C13-female-head-close-up.jpg", new(.22f, .04f, 1f, .90f), 70f, Head: true),
        ],
        ["DuskDove"] =
        [
            new("mourning-dove/D01-side.jpg", new(.05f, .17f, 1f, .97f), 90f, Motion: Lean(15f)),
            new("mourning-dove/D06-front.jpg", new(.32f, .15f, .67f, .97f), 0f, Motion: Lean(30f)),
            new("mourning-dove/D05-back-and-tail.jpg", new(.07f, .16f, .50f, .98f), 175f, Motion: Lean(35f, 80f), Mirrored: true),
            new("mourning-dove/D09-fluffed-up-asleep.jpg", new(.02f, .22f, .74f, .86f), 70f, Motion: new() { EyeClose = 1f, Fluff = .12f }, Mirrored: true),
        ],
        ["Gildfinch"] =
        [
            new("goldfinch/G01-male-side.jpg", new(.09f, .21f, .95f, .78f), 90f),
            new("goldfinch/G05-male-front.jpg", new(.22f, .21f, .68f, .89f), 25f, Motion: Lean(8f, 35f), Mirrored: true),
            new("goldfinch/G04-male-front-three-quarter.jpg", new(.50f, .25f, .84f, .85f), 45f, Motion: Lean(25f, 20f)),
            new("goldfinch/G07-male-back.jpg", new(.15f, .27f, .45f, .78f), 125f, Motion: Lean(30f), Mirrored: true),
        ],
        ["BrambleJay"] =
        [
            new("blue-jay/01-side-crest-down.jpg", new(.18f, .08f, .92f, .95f), 90f, Motion: Lean(18f)),
            new("blue-jay/03-front-fluffed.jpg", new(.18f, .13f, .72f, .97f), 0f, Motion: Lean(20f)),
            new("blue-jay/05-three-quarter.jpg", new(.01f, .05f, .90f, .93f), 50f, Mirrored: true),
            new("blue-jay/06-back.jpg", new(.27f, .10f, .80f, 1f), 180f, 8f, Lean(35f, 80f)),
        ],
        ["Verdewing"] =
        [
            new("green-jay/V02-side-tail-top.jpg", new(.26f, .19f, .94f, .84f), 95f, 8f, Lean(18f)),
            new("green-jay/V05-front.jpg", new(.26f, .04f, .95f, 1f), 25f, Motion: Lean(25f, 25f)),
            new("green-jay/V10-back-three-quarter.jpg", new(.23f, .14f, .92f, .86f), 105f, 15f, Lean(20f)),
            new("green-jay/V09-back.jpg", new(.23f, .16f, .54f, .81f), 180f, 8f, Lean(35f, 80f), Mirrored: true),
        ],
    };

    // Standing this many degrees steeper than the model does, with the head turned (+ to its left).
    // The head stays level, as a real bird's does.
    private static BirbMotion Lean(float steeper, float headYaw = 0f)
    {
        var (sin, cos) = MathF.SinCos(headYaw * MathF.PI / 180f);
        return new() { BodyPitch = -steeper, HeadPitch = steeper * cos, HeadTilt = steeper * sin, HeadYaw = headYaw };
    }
}

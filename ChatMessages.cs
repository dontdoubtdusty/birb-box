using System.Numerics;
using Raylib_cs;

// Chat-style labels that float inside the hologram:
//  - "<name> has entered the chat" above a bird that arrived; it follows the bird and drifts up.
//  - "<name> has left the chat" where a bird took off to leave for good; it stays put, sinks, and is dimmer.
//  - "<name> has rejoined the chat" instead, for a regular coming back.
//  - name tags: just the name, floating over a bird for as long as it's in view (which birds: NameLabels setting).
//  - sleeping z's: little z's drifting up from every roosting bird, in a pale hologram tint, so sleepers read in the dark.
//  - marks: a small sparkle (pale hologram tint) or a pink heart that pops up over a bird as it starts eating seed you poured
//    (the heart when it's its favorite seed), rises a little and fades (Bird.Mark, Bird.Reactions.cs).
//  - event labels ("A hawk's shadow passes over"): a Storyteller event happening in view, in plain text, where it centers.
// Quiet birds (those the hawk scattered) get no entered / left labels.
// Labels fade out, and dim near the hologram's edge like everything else in the fog.
// Each label's text is drawn once into its own small texture, then shown on a flat rectangle
// that always faces the camera. To stay readable over grass, dirt and birds, every label sits on a
// faint dark plate, its letters have a thin dark outline, the bird's color is lightened, and labels
// grow a little as the camera pulls back.
public enum NameLabelMode { Off, Named, All }

public class ChatMessages
{
    // NAME TAGS (setting in the Esc menu; not saved, like the other settings)
    public NameLabelMode NameLabels = NameLabelMode.Named;
    private const float NameLabelWidth = 1.8f;      // box units, same text scale as the chat labels
    private const float NameLift = 0.3f;            // above the top of the bird's head, in box units
    private const float NameAlpha = 0.85f;
    private const int TexScale = 2;                // label textures are drawn this many times bigger than the base layout, so close-ups stay sharp
    private const int NameTextureWidth = 256 * TexScale;

    private class NameTag
    {
        public string Name = "";
        public RenderTexture2D Texture;
    }
    private readonly Dictionary<int, NameTag> nameTags = new();     // by bird EntityID
    private readonly List<Bird> labeledBirds = new();                // shown this frame
    private readonly HashSet<int> taggableBirds = new();             // allowed a tag right now, in view or not

    private const float Lifetime = 5f;
    private const float FadeIn = 0.3f;
    private const float FadeOut = 1.5f;
    private const float StartHeight = 1.0f;       // above the bird's feet
    private const float RiseSpeed = 0.15f;        // units per second
    private const float LabelWidth = 3.6f;        // in world units
    private const int MaxMessages = 6;
    private const string JoinText = " has entered the chat";
    private const string RejoinText = " has rejoined the chat";
    private const string LeaveText = " has left the chat";

    private const int TextureWidth = 512 * TexScale, TextureHeight = 48 * TexScale;

    // READABILITY (all labels)
    private const float NameLighten = 0.45f;          // how far a bird's color is mixed toward white for its name
    private const int LabelSize = 36 * TexScale, NameSize = 34 * TexScale;    // text sizes before a long line is shrunk to fit...
    private const int SizeStep = 2 * TexScale;                   // ...in steps of this
    private const int SmallestWarmed = 28 * TexScale;            // the smallest size made ready while loading (WarmUpText)
    private const int OutlineWidth = 2 * TexScale;               // pixels in the label texture
    internal static readonly Color OutlineColor = new Color(6, 9, 14, 255);
    private static readonly Color PlateColor = new Color(6, 9, 14, 100);    // the faint plate behind the text
    private const int PlatePadding = 12 * TexScale;              // plate reaches this far past the text on each side
    private const int PlateMargin = 4 * TexScale;                // gap above and below the plate inside the texture
    private const float NearDistance = 14f;           // closer than this, labels keep their base size
    private const float DistanceGrowth = 0.5f;        // 0: fixed in the box, 1: same size on screen at any distance
    private const float MaxGrowth = 1.8f;

    // SLEEPING Z'S (every roosting bird, once it has settled; sizes in box units, before the distance growth)
    private const float SleepCycle = 3.6f;        // seconds from a z appearing to it being gone
    private const int SleepZs = 3;                // z's on their way up at once, evenly spaced through the cycle
    private const float SleepRise = 0.55f;        // how far a z climbs over its life
    private const float SleepDrift = 0.25f;       // how far it drifts sideways (to the screen's right)
    private const float SleepWobble = 0.04f;      // its gentle sway side to side
    private const float SleepStartSize = 0.06f;   // half a z's height as it appears...
    private const float SleepEndSize = 0.11f;     // ...and as it fades away
    private const float SleepGap = 0f;            // the first z starts this far above the head's standing height (or above its name tag);
                                                  // the roost pose sits lower, so 0 already leaves a small gap
    private const float SleepAlpha = 0.85f;
    private const float SleepLighten = 0.55f;     // how far the hologram color is mixed toward white
    private const float SleepFadeTime = 0.8f;     // seconds for a bird's z's to fade in as it settles, and out as it wakes
    private const int ZTextureSize = 64 * TexScale;

    // MARKS (a bird starting on your seed; sizes in box units, before the distance growth)
    private const float MarkRise = 0.3f;          // how far it climbs over its life
    private const float MarkSize = 0.1f;          // half its height once it has popped up
    private const float MarkPop = 0.18f;          // seconds to pop up from 60% to full size
    private const float MarkGap = 0.06f;          // it starts this far above the head (or above its name tag)
    private const float MarkAlpha = 0.95f;
    private const int MarkTextureSize = 64 * TexScale;
    private RenderTexture2D sparkTexture;                            // drawn once in white with a dark outline, tinted when shown
    // The heart is a solid (HeartMesh) lit by the hologram shader, turning as it rises, so it reads as part of the hologram
    private static readonly Color HeartColor = new Color(255, 110, 145, 255);
    private const float HeartSize = 0.26f;        // its width in box units, before the distance growth
    private const float HeartSpin = 3.2f;         // radians a second it turns about its upright
    private const float HeartPop = 0.25f;         // how far past full size it springs as it appears
    private Model heartModel;
    private bool heartLoaded;

    private RenderTexture2D zTexture;                                // one z, drawn once in white and tinted when shown
    private readonly Dictionary<int, float> sleepFade = new();      // by bird EntityID: 0 awake, 1 fully asleep
    private float sleepClock;                                        // seconds; stands still while the game is paused

    private class Message
    {
        public Bird? Bird;                // null for an event's label
        public string? Text;              // an event's label text ("A hawk's shadow passes over"); null for a bird's
        public bool Leaving;              // a "left the chat" label
        public Vector3 LastPosition;      // kept so the label can finish fading if the bird is gone
        public float Age;
        public float Lifetime = ChatMessages.Lifetime;
        public RenderTexture2D Texture;   // Id 0 until PrepareTextures draws it

        public Message(Bird bird, bool leaving)
        {
            Bird = bird;
            Leaving = leaving;
            LastPosition = bird.Position;
        }

        public Message(string text, Vector3 position)
        {
            Text = text;
            LastPosition = position;
            Lifetime = EventLifetime;
        }
    }

    // EVENT LABELS (the Storyteller's events, when they happen in view): stay where they started, rise a little, last longer
    private const float EventLifetime = 7f;
    private const float EventLift = 0.8f;         // they start this much higher than a bird's label, above the birds

    private readonly List<Message> messages = new();
    private readonly List<Message> finished = new();     // waiting for their textures to be freed
    private readonly HashSet<int> announcedBirds = new();
    private readonly HashSet<int> departedBirds = new();
    private bool firstUpdate = true;

    // ---------------- UPDATE (no drawing) ----------------

    // Announce birds that arrived after the game started, the first time they enter the view,
    // and birds that start leaving while in view.
    // sleepDt moves the sleeping z's on: the frame's time, or 0 while the game is paused.
    public void Update(ViewWindow view, float dt, float sleepDt)
    {
        IReadOnlyList<Bird> birds = World.Instance.GetAllEntities<Bird>();

        // Birds already here on the first frame are residents: mark them as seen without a message.
        if (firstUpdate)
        {
            foreach (Bird bird in birds)
            {
                announcedBirds.Add(bird.EntityID);
                if (bird.State == BirdState.Leaving) departedBirds.Add(bird.EntityID);
            }
            firstUpdate = false;
        }

        // Quiet birds (those scattered by the hawk) never get one
        foreach (Bird bird in birds)
        {
            if (announcedBirds.Contains(bird.EntityID)) continue;
            if (!view.Contains(bird.Position)) continue;

            announcedBirds.Add(bird.EntityID);
            if (!bird.Quiet) messages.Add(new Message(bird, leaving: false));
        }

        // Checked the moment a bird starts leaving, so one that is already on its way out never gets a label later
        foreach (Bird bird in birds)
        {
            if (bird.State != BirdState.Leaving || departedBirds.Contains(bird.EntityID)) continue;

            departedBirds.Add(bird.EntityID);
            if (view.Contains(bird.Position) && !bird.Quiet) messages.Add(new Message(bird, leaving: true));
        }

        foreach (Message msg in messages)
        {
            msg.Age += dt;
            if (!msg.Leaving && msg.Bird != null && World.Instance.Contains(msg.Bird)) msg.LastPosition = msg.Bird.Position;
        }

        while (messages.Count > MaxMessages) Finish(messages[0]);
        foreach (Message msg in messages.ToList())
        {
            if (msg.Age >= msg.Lifetime) Finish(msg);
        }

        UpdateNameLabels(view, birds);
        UpdateSleepers(birds, sleepDt);
    }

    // Each bird's z's ease in once it has settled into its roost (not while it's still flying there),
    // and ease out when it wakes or is gone.
    private void UpdateSleepers(IReadOnlyList<Bird> birds, float sleepDt)
    {
        sleepClock += sleepDt;
        float step = sleepDt / SleepFadeTime;

        foreach (Bird bird in birds)
        {
            bool asleep = bird.Asleep && bird.Pose == BirdPose.Roost;
            sleepFade.TryGetValue(bird.EntityID, out float fade);
            if (!asleep && fade <= 0f) continue;
            sleepFade[bird.EntityID] = Math.Clamp(fade + (asleep ? step : -step), 0f, 1f);
        }

        foreach (int id in sleepFade.Keys.ToList())
        {
            bool gone = !birds.Any(bird => bird.EntityID == id);
            if (gone || sleepFade[id] <= 0f) sleepFade.Remove(id);
        }
    }

    // Which birds get a name tag: the ones the setting allows, in view, not leaving,
    // and not showing an "entered the chat" label right now.
    private void UpdateNameLabels(ViewWindow view, IReadOnlyList<Bird> birds)
    {
        labeledBirds.Clear();
        taggableBirds.Clear();
        if (NameLabels == NameLabelMode.Off) return;

        foreach (Bird bird in birds)
        {
            if (NameLabels == NameLabelMode.Named && !bird.IsNamed) continue;
            if (bird.State == BirdState.Leaving) continue;
            taggableBirds.Add(bird.EntityID);

            if (!view.IsShown(bird.Position, 0.5f)) continue;
            if (messages.Any(msg => !msg.Leaving && msg.Bird == bird)) continue;
            labeledBirds.Add(bird);
        }
    }

    // An event's label at this world spot (the Storyteller only sends ones that happen in view).
    public void Announce(string text, Vector3 position)
    {
        messages.Add(new Message(text, position));
    }

    private void Finish(Message msg)
    {
        messages.Remove(msg);
        finished.Add(msg);
    }

    // ---------------- DRAW (no simulation changes) ----------------

    // How many label and name-tag textures the last PrepareTextures drew (for the slow-frame log).
    public int LabelsMade { get; private set; }

    // The font makes its letters the first time each size is drawn, which held up the frame of the first label. Every size
    // that labels usually come in (big for short lines, smaller for long names) is drawn once here, while the game loads.
    public static void WarmUpText()
    {
        RenderTexture2D scrap = Raylib.LoadRenderTexture(TextureWidth, TextureHeight);
        Raylib.BeginTextureMode(scrap);
            for (int size = LabelSize; size >= SmallestWarmed; size -= SizeStep) DrawOutlined("Birb", 0, 0, size, Color.White);
        Raylib.EndTextureMode();
        Raylib.UnloadRenderTexture(scrap);
    }

    // Draws any new labels into their textures and frees old ones.
    // Must be called outside any other BeginTextureMode, since Raylib can't nest them.
    public void PrepareTextures()
    {
        LabelsMade = 0;
        foreach (Message msg in finished)
        {
            if (msg.Texture.Id != 0) Raylib.UnloadRenderTexture(msg.Texture);
        }
        finished.Clear();

        foreach (Message msg in messages)
        {
            if (msg.Texture.Id != 0) continue;
            msg.Texture = Raylib.LoadRenderTexture(TextureWidth, TextureHeight);
            Raylib.SetTextureFilter(msg.Texture.Texture, TextureFilter.Trilinear);
            Raylib.SetTextureWrap(msg.Texture.Texture, TextureWrap.Clamp);    // else a p's tail shows again as a dash along the top
            if (msg.Bird != null) RenderLabel(msg.Texture, msg.Bird.Name, msg.Bird.Species.Color, msg.Leaving, msg.Bird.Visits > 1);
            else RenderEventLabel(msg.Texture, msg.Text ?? "");
            LabelsMade++;
        }

        PrepareNameTags();
        if (zTexture.Id == 0) RenderZ();
        if (sparkTexture.Id == 0) sparkTexture = RenderMark(SparkOutline());
    }

    // Builds the 3D heart with the hologram shader (HologramRenderer.Load), so it is lit and fogged like the birds.
    public void LoadModels(Shader holo)
    {
        heartModel = HeartMesh.Build(holo);
        heartLoaded = true;
    }

    // A mark's shape (points around its edge, as shares of the texture's size) filled in white over a dark outline.
    // The outline is the same shape drawn a little bigger behind it.
    private static RenderTexture2D RenderMark(Vector2[] shape)
    {
        RenderTexture2D texture = Raylib.LoadRenderTexture(MarkTextureSize, MarkTextureSize);
        Raylib.SetTextureFilter(texture.Texture, TextureFilter.Trilinear);
        float s = MarkTextureSize;
        float outline = 1f + OutlineWidth * 2f / (s * 0.4f);
        Raylib.BeginTextureMode(texture);
            Raylib.ClearBackground(Color.Blank);
            FillFan(shape, s, outline, OutlineColor);
            FillFan(shape, s, 1f, Color.White);
        Raylib.EndTextureMode();
        BuildMipmaps(texture);
        return texture;
    }

    // Fills a shape that can be seen whole from the texture's middle as a fan of triangles, scaled about the middle.
    // Each triangle is drawn both ways round so its winding never culls it.
    private static void FillFan(Vector2[] shape, float size, float scale, Color color)
    {
        Vector2 middle = new Vector2(0.5f, 0.5f);
        Vector2 Point(int i) => (middle + (shape[i % shape.Length] - middle) * scale) * size;
        for (int i = 0; i < shape.Length; i++)
        {
            Raylib.DrawTriangle(middle * size, Point(i), Point(i + 1), color);
            Raylib.DrawTriangle(middle * size, Point(i + 1), Point(i), color);
        }
    }

    // A four-pointed sparkle: long points up, down and to the sides, pinched in between.
    private static Vector2[] SparkOutline()
    {
        Vector2[] points = new Vector2[8];
        for (int i = 0; i < 8; i++)
        {
            float angle = i * MathF.PI / 4f;
            float reach = i % 2 == 0 ? 0.38f : 0.1f;
            points[i] = new Vector2(0.5f + MathF.Sin(angle) * reach, 0.5f - MathF.Cos(angle) * reach);
        }
        return points;
    }

    // Fills in the smaller copies of a finished label texture, so it stays clean when drawn small (needs the Trilinear filter).
    private static void BuildMipmaps(RenderTexture2D target)
    {
        Texture2D texture = target.Texture;
        Raylib.GenTextureMipmaps(ref texture);
    }

    // The sleeping z, drawn once in white with a dark outline: a top bar, a diagonal and a bottom bar, with rounded joints.
    // Drawn as lines rather than a letter so it sits exactly in the middle of its texture.
    private void RenderZ()
    {
        zTexture = Raylib.LoadRenderTexture(ZTextureSize, ZTextureSize);
        Raylib.SetTextureFilter(zTexture.Texture, TextureFilter.Trilinear);

        float s = ZTextureSize;
        Vector2[] corners = { new(s * 0.28f, s * 0.26f), new(s * 0.72f, s * 0.26f), new(s * 0.28f, s * 0.74f), new(s * 0.72f, s * 0.74f) };
        Raylib.BeginTextureMode(zTexture);
            Raylib.ClearBackground(Color.Blank);
            DrawZStrokes(corners, s * 0.11f + OutlineWidth * 2, OutlineColor);
            DrawZStrokes(corners, s * 0.11f, Color.White);
        Raylib.EndTextureMode();
        BuildMipmaps(zTexture);
    }

    // The three strokes of a z through its corners (top left, top right, bottom left, bottom right).
    private static void DrawZStrokes(Vector2[] c, float thickness, Color color)
    {
        Raylib.DrawLineEx(c[0], c[1], thickness, color);
        Raylib.DrawLineEx(c[1], c[2], thickness, color);
        Raylib.DrawLineEx(c[2], c[3], thickness, color);
        foreach (Vector2 corner in c) Raylib.DrawCircleV(corner, thickness / 2f, color);
    }

    // A tag's texture is made the first time its bird is labeled, redrawn after a rename,
    // and freed once the bird is gone or no longer allowed a tag.
    private void PrepareNameTags()
    {
        foreach (int id in nameTags.Keys.ToList())
        {
            if (taggableBirds.Contains(id)) continue;
            Raylib.UnloadRenderTexture(nameTags[id].Texture);
            nameTags.Remove(id);
        }

        foreach (Bird bird in labeledBirds)
        {
            if (nameTags.TryGetValue(bird.EntityID, out NameTag? tag) && tag.Name == bird.Name) continue;

            if (tag == null)
            {
                tag = new NameTag { Texture = Raylib.LoadRenderTexture(NameTextureWidth, TextureHeight) };
                Raylib.SetTextureFilter(tag.Texture.Texture, TextureFilter.Trilinear);
                Raylib.SetTextureWrap(tag.Texture.Texture, TextureWrap.Clamp);
                nameTags[bird.EntityID] = tag;
            }
            tag.Name = bird.Name;
            RenderName(tag.Texture, bird.Name, bird.Species.Color);
            LabelsMade++;
        }
    }

    // Just the name, in a lightened bird color, on its plate, centered and shrunk to fit.
    private static void RenderName(RenderTexture2D target, string name, Color color)
    {
        int size = NameSize;
        while (size > 10 * TexScale && UiText.Measure(name, size) > NameTextureWidth - PlatePadding * 2 - 4 * TexScale) size -= SizeStep;
        int width = UiText.Measure(name, size);
        int x = (NameTextureWidth - width) / 2;
        int y = (TextureHeight - size) / 2;

        Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Blank);
            DrawPlate(x, width);
            DrawOutlined(name, x, y, size, Lighten(color));
        Raylib.EndTextureMode();
        BuildMipmaps(target);
    }

    // The name in a lightened bird color, the rest in white, on one plate, centered and shrunk to fit.
    // Leaving labels use a darker name color and gray text.
    private static void RenderLabel(RenderTexture2D target, string name, Color nameColor, bool leaving, bool returning)
    {
        string text = leaving ? LeaveText : returning ? RejoinText : JoinText;
        nameColor = Lighten(nameColor);
        if (leaving) nameColor = Raylib.ColorBrightness(nameColor, -0.3f);
        Color textColor = leaving ? Palette.DimText : Palette.Text;

        int size = LabelSize;
        while (size > 10 * TexScale && UiText.Measure(name + text, size) > TextureWidth - PlatePadding * 2 - 4 * TexScale) size -= SizeStep;
        int nameWidth = UiText.Measure(name, size);
        int width = UiText.Measure(name + text, size);
        int x = (TextureWidth - width) / 2;
        int y = (TextureHeight - size) / 2;

        Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Blank);
            DrawPlate(x, width);
            DrawOutlined(name, x, y, size, nameColor);
            DrawOutlined(text, x + nameWidth, y, size, textColor);
        Raylib.EndTextureMode();
        BuildMipmaps(target);
    }

    // An event's line in plain light text on its plate, centered and shrunk to fit.
    private static void RenderEventLabel(RenderTexture2D target, string text)
    {
        int size = LabelSize;
        while (size > 10 * TexScale && UiText.Measure(text, size) > TextureWidth - PlatePadding * 2 - 4 * TexScale) size -= SizeStep;
        int width = UiText.Measure(text, size);
        int x = (TextureWidth - width) / 2;
        int y = (TextureHeight - size) / 2;

        Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Blank);
            DrawPlate(x, width);
            DrawOutlined(text, x, y, size, Palette.Text);
        Raylib.EndTextureMode();
        BuildMipmaps(target);
    }

    // A faint dark rounded plate behind a line of text, a little wider than the text.
    // Drawn with premultiplied blending so the texture keeps the plate's alpha as given
    // (normal blending onto a clear texture would square it and leave the plate fainter).
    private static void DrawPlate(int textX, int textWidth)
    {
        Rectangle plate = new Rectangle(textX - PlatePadding, PlateMargin, textWidth + PlatePadding * 2, TextureHeight - PlateMargin * 2);
        Raylib.BeginBlendMode(BlendMode.AlphaPremultiply);
            Raylib.DrawRectangleRounded(plate, 1f, 12, PlateColor);
        Raylib.EndBlendMode();
    }

    // Text with a thin dark outline around every letter: the text is stamped in the outline color
    // at eight small offsets, then once on top in its own color.
    private static void DrawOutlined(string text, int x, int y, int size, Color color)
    {
        for (int dx = -OutlineWidth; dx <= OutlineWidth; dx += OutlineWidth)
        {
            for (int dy = -OutlineWidth; dy <= OutlineWidth; dy += OutlineWidth)
            {
                if (dx != 0 || dy != 0) UiText.Draw(text, x + dx, y + dy, size, OutlineColor);
            }
        }
        UiText.Draw(text, x, y, size, color);
    }

    // The bird's color moved toward white, so the hue stays but it stands out from the hologram's tint.
    internal static Color Lighten(Color color) => Palette.Mix(color, Color.White, NameLighten);

    // The screen's right and up in the scene, which everything flat here is built along so it faces the camera.
    private static (Vector3 Right, Vector3 Up) Facing(Camera3D camera)
    {
        Vector3 forward = Vector3.Normalize(camera.Target - camera.Position);
        Vector3 right = Vector3.Normalize(Vector3.Cross(forward, Vector3.UnitY));
        return (right, Vector3.Cross(right, forward));
    }

    // The hearts, z's and sparkles, called inside the hologram's own 3D scene so they glow like the rest of it.
    // Positions are turned with the hologram by hand (BoxToScene), so they can be built facing the camera in scene space.
    // Depth writes are off, so the clear parts of a flat one don't hide things behind it.
    // holoColor: the hologram's color, which the sleeping z's take on (lightened).
    public void DrawMarksAndSleepers(Camera3D camera, ViewWindow view, Vector3 holoColor)
    {
        (Vector3 right, Vector3 up) = Facing(camera);
        DrawHearts(camera, view);    // solid, so they draw before depth writes go off
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();
        DrawSleepers(camera, view, right, up, holoColor);
        DrawMarks(camera, view, right, up, holoColor);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
    }

    // The text: name tags and chat labels. Called inside a 3D scene drawn straight to the screen, after the hologram has
    // been laid down, since its glow and scanlines (post.fs) blur letters. The hologram's depth isn't on the screen,
    // so text is never hidden behind a bird. namesOnly: just the name tags (the tofu test).
    public void DrawText(Camera3D camera, ViewWindow view, bool namesOnly = false)
    {
        (Vector3 right, Vector3 up) = Facing(camera);
        float halfWidth = LabelWidth / 2f;
        float halfHeight = halfWidth * TextureHeight / TextureWidth;

        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthTest();
        Rlgl.DisableDepthMask();
        DrawNameTags(camera, view, right, up);
        foreach (Message msg in messages)
        {
            if (namesOnly || msg.Texture.Id == 0) continue;

            float alpha = 1f;
            if (msg.Age < FadeIn) alpha = msg.Age / FadeIn;
            else if (msg.Age > msg.Lifetime - FadeOut) alpha = (msg.Lifetime - msg.Age) / FadeOut;

            float drift = msg.Leaving ? -msg.Age * RiseSpeed : msg.Age * RiseSpeed;    // leaving labels sink
            float lift = msg.Bird == null ? StartHeight + EventLift : StartHeight;
            Vector3 feet = view.ToLocal(msg.LastPosition);
            float grow = DistanceScale(camera, view.BoxToScene(feet + new Vector3(0, lift, 0)));
            // Zoomed in, a bird stands taller than the usual height: its label starts clear of its head, like a name tag
            if (msg.Bird != null)
            {
                float head = msg.Bird.Bounds.Max.Y * msg.Bird.Size * view.Zoom;
                lift = MathF.Max(lift, head + NameLift + halfHeight * grow);
            }
            Vector3 local = feet + new Vector3(0, lift + drift, 0);
            alpha *= view.FogFade(local);
            if (alpha <= 0.01f) continue;

            Vector3 center = view.BoxToScene(local);
            DrawFacingQuad(msg.Texture.Texture, center, right * halfWidth * grow, up * halfHeight * grow, alpha);
        }
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
        Rlgl.EnableDepthTest();
    }

    // Each tag floats a little above the top of its bird's head and follows it.
    // A grown tag rises by its extra height so its bottom edge stays the same gap above the head.
    private void DrawNameTags(Camera3D camera, ViewWindow view, Vector3 right, Vector3 up)
    {
        float halfWidth = NameLabelWidth / 2f;
        float halfHeight = halfWidth * TextureHeight / NameTextureWidth;

        foreach (Bird bird in labeledBirds)
        {
            if (!nameTags.TryGetValue(bird.EntityID, out NameTag? tag)) continue;

            Vector3 head = new Vector3(bird.Position.X, bird.Position.Y + bird.Bounds.Max.Y * bird.Size, bird.Position.Z);
            Vector3 headLocal = view.ToLocal(head);
            float grow = DistanceScale(camera, view.BoxToScene(headLocal));
            Vector3 local = headLocal + new Vector3(0, NameLift + halfHeight * grow, 0);
            float alpha = NameAlpha * view.FogFade(local);
            if (alpha <= 0.01f) continue;

            DrawFacingQuad(tag.Texture.Texture, view.BoxToScene(local), right * halfWidth * grow, up * halfHeight * grow, alpha);
        }
    }

    // Each sleeping bird's z's climb from just above its head (above its name tag, if it has one showing),
    // growing and drifting off to one side as they go, fading in at the start and out at the top.
    // Birds are out of step with each other, so a row of sleepers doesn't pulse together.
    private void DrawSleepers(Camera3D camera, ViewWindow view, Vector3 right, Vector3 up, Vector3 holoColor)
    {
        if (zTexture.Id == 0 || sleepFade.Count == 0) return;

        Color tint = Palette.Mix(Palette.ToColor(holoColor), Color.White, SleepLighten);
        float tagHeight = NameLabelWidth * TextureHeight / NameTextureWidth;    // a name tag's full height at its base size

        foreach (Bird bird in World.Instance.GetAllEntities<Bird>())
        {
            if (!sleepFade.TryGetValue(bird.EntityID, out float fade)) continue;

            Vector3 head = new Vector3(bird.Position.X, bird.Position.Y + bird.Bounds.Max.Y * bird.Size, bird.Position.Z);
            Vector3 headLocal = view.ToLocal(head);
            float grow = DistanceScale(camera, view.BoxToScene(headLocal));
            float above = labeledBirds.Contains(bird) ? NameLift + tagHeight * grow : 0f;
            Vector3 start = headLocal + new Vector3(0, above + SleepGap * grow, 0);
            float offset = bird.EntityID * 0.618034f % 1f;

            for (int i = 0; i < SleepZs; i++)
            {
                float life = (sleepClock / SleepCycle + offset + (float)i / SleepZs) % 1f;    // 0 as a z appears, 1 as it's gone
                Vector3 local = start + new Vector3(0, life * SleepRise * grow, 0);
                float alpha = SleepAlpha * fade * MathEx.Smooth(0f, 0.15f, life) * (1f - MathEx.Smooth(0.5f, 0.95f, life)) * view.FogFade(local);
                if (alpha <= 0.01f) continue;

                float sideways = (life * SleepDrift + MathF.Sin(life * MathF.Tau) * SleepWobble) * grow;
                float half = (SleepStartSize + (SleepEndSize - SleepStartSize) * life) * grow;
                Vector3 center = view.BoxToScene(local) + right * sideways;
                DrawFacingQuad(zTexture.Texture, center, right * half, up * half, alpha, tint);
            }
        }
    }

    // Where a bird's mark floats, in box units: just above its head (above its name tag, if one is showing),
    // rising quickly at first and then easing. half: the mark's half height. Also how much it grows with distance
    // and how far through its life it is (0 to 1).
    private (Vector3 Local, float Grow, float Life) MarkSpot(Bird bird, Camera3D camera, ViewWindow view, float half)
    {
        float life = Math.Clamp(bird.MarkAge / Bird.MarkLife, 0f, 1f);
        float tagHeight = NameLabelWidth * TextureHeight / NameTextureWidth;
        Vector3 head = new Vector3(bird.Position.X, bird.Position.Y + bird.Bounds.Max.Y * bird.Size, bird.Position.Z);
        Vector3 headLocal = view.ToLocal(head);
        float grow = DistanceScale(camera, view.BoxToScene(headLocal));
        float above = labeledBirds.Contains(bird) ? NameLift + tagHeight * grow : 0f;
        float rise = (1f - (1f - life) * (1f - life)) * MarkRise;
        return (headLocal + new Vector3(0, above + (MarkGap + rise + half) * grow, 0), grow, life);
    }

    // Fades a mark in quickly and out over the last part of its life, and in the fog.
    private static float MarkFade(float life, ViewWindow view, Vector3 local) =>
        MarkAlpha * MathEx.Smooth(0f, 0.06f, life) * (1f - MathEx.Smooth(0.6f, 1f, life)) * view.FogFade(local);

    // The sparkle marks: flat, always facing the camera, popping up from 60% size.
    private void DrawMarks(Camera3D camera, ViewWindow view, Vector3 right, Vector3 up, Vector3 holoColor)
    {
        if (sparkTexture.Id == 0) return;
        Color sparkTint = Palette.Mix(Palette.ToColor(holoColor), Color.White, SleepLighten);

        foreach (Bird bird in World.Instance.GetAllEntities<Bird>())
        {
            if (bird.Mark != BirdMark.Seed) continue;

            float pop = 0.6f + 0.4f * MathEx.Smooth(0f, MarkPop, bird.MarkAge);
            (Vector3 local, float grow, float life) = MarkSpot(bird, camera, view, MarkSize * pop);
            float alpha = MarkFade(life, view, local);
            if (alpha <= 0.01f) continue;

            float half = MarkSize * pop * grow;
            DrawFacingQuad(sparkTexture.Texture, view.BoxToScene(local), right * half, up * half, alpha, sparkTint);
        }
    }

    // The heart marks: a solid heart that springs up to size, a touch past it and back, turning steadily about its
    // upright as it rises, starting face-on to the camera.
    private void DrawHearts(Camera3D camera, ViewWindow view)
    {
        if (!heartLoaded) return;

        foreach (Bird bird in World.Instance.GetAllEntities<Bird>())
        {
            if (bird.Mark != BirdMark.Heart) continue;

            float t = bird.MarkAge;
            float pop = 1f - MathF.Exp(-t * 9f) * MathF.Cos(t * 14f) + HeartPop * MathF.Exp(-t * 6f) * MathF.Sin(t * 14f);
            float size = HeartSize * MathF.Max(0f, pop);
            (Vector3 local, float grow, float life) = MarkSpot(bird, camera, view, size * 0.45f);
            float alpha = MarkFade(life, view, local);
            if (alpha <= 0.01f || size <= 0.001f) continue;

            Vector3 at = view.BoxToScene(local);
            Vector3 toEye = camera.Position - at;
            float facing = MathF.Atan2(toEye.X, toEye.Z);
            heartModel.Transform = Raymath.MatrixRotateY(facing + t * HeartSpin);
            Raylib.DrawModel(heartModel, at, size * grow, new Color(HeartColor.R, HeartColor.G, HeartColor.B, (byte)(alpha * 255)));
            DrawStats.CountModel();
        }
    }

    // How much bigger a label is drawn at this distance from the camera: 1 up close, growing as the
    // camera pulls back so labels shrink on screen more slowly than the birds do.
    private static float DistanceScale(Camera3D camera, Vector3 center)
    {
        float distance = Vector3.Distance(camera.Position, center);
        return Math.Clamp(MathF.Pow(distance / NearDistance, DistanceGrowth), 1f, MaxGrowth);
    }

    // Render textures are stored upside down, so the top of the quad uses v = 1.
    // tint colors the texture (white leaves it as drawn).
    private static void DrawFacingQuad(Texture2D texture, Vector3 center, Vector3 right, Vector3 up, float alpha) =>
        DrawFacingQuad(texture, center, right, up, alpha, Color.White);

    private static void DrawFacingQuad(Texture2D texture, Vector3 center, Vector3 right, Vector3 up, float alpha, Color tint)
    {
        Vector3 topLeft = center - right + up, bottomLeft = center - right - up;
        Vector3 bottomRight = center + right - up, topRight = center + right + up;

        Rlgl.SetTexture(texture.Id);
        Rlgl.Begin(DrawMode.Quads);
            Rlgl.Color4ub(tint.R, tint.G, tint.B, (byte)(alpha * 255));
            Rlgl.TexCoord2f(0, 1); Rlgl.Vertex3f(topLeft.X, topLeft.Y, topLeft.Z);
            Rlgl.TexCoord2f(0, 0); Rlgl.Vertex3f(bottomLeft.X, bottomLeft.Y, bottomLeft.Z);
            Rlgl.TexCoord2f(1, 0); Rlgl.Vertex3f(bottomRight.X, bottomRight.Y, bottomRight.Z);
            Rlgl.TexCoord2f(1, 1); Rlgl.Vertex3f(topRight.X, topRight.Y, topRight.Z);
        Rlgl.End();
        Rlgl.SetTexture(0);
    }

    public void Unload()
    {
        foreach (Message msg in messages.Concat(finished))
        {
            if (msg.Texture.Id != 0) Raylib.UnloadRenderTexture(msg.Texture);
        }
        messages.Clear();
        finished.Clear();
        foreach (NameTag tag in nameTags.Values) Raylib.UnloadRenderTexture(tag.Texture);
        nameTags.Clear();
        if (zTexture.Id != 0) Raylib.UnloadRenderTexture(zTexture);
        zTexture = default;
        if (sparkTexture.Id != 0) Raylib.UnloadRenderTexture(sparkTexture);
        sparkTexture = default;
        if (heartLoaded) Raylib.UnloadModel(heartModel);
        heartLoaded = false;
        sleepFade.Clear();
    }
}

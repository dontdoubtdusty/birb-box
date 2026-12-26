using System.Globalization;
using System.Numerics;
using System.Text;
using Raylib_cs;
using static SheetTools;

// Picture sheets of one thing in the room, standing in its own place on the table and lit by the room's own shader and
// lights (Backdrop, HologramRenderer's numbers), so it looks as it does in the game before the screen effects:
//   prop-<name>.png          eight sides, then from the player's seat: the whole room, and close with the cube on and off
//   prop-<name>-photos.png   photos beside it from the same angle
//   prop-<name>.obj          its solid parts, one object each, for the flaw pictures (../claude/kit/models/flaw_sheet.py)
// To add a prop: a line in Props, with its parts and photos.
public static class PropSheet
{
    // around: degrees from its front toward its left hand side (+X); above: degrees up. crop as shares: left, top, right, bottom.
    private record Photo(string File, float Around, float Above, Vector4 Crop);

    // yaw: how it is turned on the table; middle: of the model, above its spot; distance: of the camera, for the sides
    private record Prop(Vector3 Spot, float Yaw, Vector3 Middle, float Distance, Action<bool> Draw, Func<(string Name, Model Part, Vector3 At)[]> Parts, Photo[] Photos);

    private static readonly Vector4 Whole = new(0f, 0f, 1f, 1f);
    private static readonly (string Name, float Around, float Above)[] sides =
    {
        ("front", 0f, 8f), ("front left", 45f, 20f), ("left", 90f, 8f), ("back", 180f, 20f),
        ("right", -90f, 8f), ("front right", -45f, 20f), ("above", 0f, 75f), ("from below", 25f, -35f),
    };

    private static readonly Backdrop room = new();
    private static readonly Radio radio = new();
    private static readonly Dictionary<string, Prop> props = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mug"] = new(TableProps.MugSpot, TableProps.MugYaw, new(0.18f, 0.62f, 0f), 4.4f, _ =>
        {
            room.SetMaterial(RoomMaterial.Glaze);
            room.Props.DrawMug();
        }, () => room.Props.MugPartsForPreview(), new Photo[]
        {
            new("mugs/M02-diner-side.jpg", 0f, 3f, new(0.18f, 0.18f, 0.9f, 0.85f)), new("mugs/M03-diner-three-quarter.jpg", -20f, 35f, Whole),
            new("mugs/M18-above-coffee.jpg", 30f, 80f, new(0.28f, 0f, 1f, 1f)), new("mugs/M04-diner-orange-coffee.jpg", 5f, 28f, new(0.15f, 0f, 0.9f, 1f)),
        }),
        ["radio"] = new(Radio.Spot, Radio.YawDegrees, new(0f, 1.75f, 0f), 10.5f, on =>
        {
            radio.Player.LightForPreview(on);
            radio.Draw(room);
            Raylib.BeginBlendMode(BlendMode.Additive);
            radio.DrawGlow();
            Raylib.EndBlendMode();
        }, () => radio.PartsForPreview(), new Photo[]
        {
            new("radios/R12-space-ball-front.jpg", 0f, 8f, new(0.1f, 0.1f, 0.9f, 1f)), new("radios/R13-space-ball-side.jpg", -32f, 10f, new(0.1f, 0.15f, 0.9f, 0.95f)),
            new("radios/R07-round-ekco.jpg", 0f, 0f, Whole), new("radios/R01-cathedral-arch.jpg", 28f, 12f, Whole),
        }),
    };

    public static IEnumerable<string> Names => props.Keys;

    public static bool Render(string outDir, string name)
    {
        if (!props.TryGetValue(name, out Prop? prop)) return false;
        name = name.ToLowerInvariant();
        room.Load();
        radio.LoadModels(room.RoomShader);
        Camera3D seat = new HoloCamera().Camera;

        const int Seats = 4;
        Image sheet = Blank(sides.Length + Seats);
        SetLights(cubeOn: true);
        for (int i = 0; i < sides.Length; i++)
        {
            Image picture = Side(prop, sides[i].Around, sides[i].Above, CellWidth, CellHeight);
            Rectangle box = Box(picture);
            if (box.X < 1 || box.Y < 1 || box.X + box.Width > CellWidth - 1 || box.Y + box.Height > CellHeight - 1) Console.WriteLine($"{name}: \"{sides[i].Name}\" runs out of its picture");
            Place(ref sheet, ref picture, i, i == 0 ? $"{name}, {sides[i].Name}" : sides[i].Name);
        }

        (string Label, bool Lit, float Enlarged)[] seats = { ("the room from the seat", true, 0f), ("from the seat, true size", true, 1f), ("from the seat, 4 times", true, 4f), ("the same, cube and radio off", false, 4f) };
        for (int i = 0; i < Seats; i++)
        {
            Image picture = FromSeat(prop, seat, seats[i].Lit, seats[i].Enlarged);
            Place(ref sheet, ref picture, sides.Length + i, seats[i].Label);
        }
        Save(sheet, outDir, $"prop-{name}.png");

        SetLights(cubeOn: true);
        Photos(outDir, name, prop);
        SaveParts(Path.Combine(outDir, $"prop-{name}.obj"), prop);
        room.Unload();
        return true;
    }

    // The prop alone, seen from an angle measured from its own front.
    private static Image Side(Prop prop, float around, float above, int width, int height)
    {
        float a = (around + prop.Yaw) * Raylib.DEG2RAD, up = above * Raylib.DEG2RAD;
        Vector3 from = new(MathF.Sin(a) * MathF.Cos(up), MathF.Sin(up), MathF.Cos(a) * MathF.Cos(up));
        Vector3 middle = prop.Spot + Vector3.Transform(prop.Middle, Matrix4x4.CreateRotationY(prop.Yaw * Raylib.DEG2RAD));
        return Picture(width, height, middle, from, prop.Distance, camera =>
        {
            Raylib.SetShaderValue(room.RoomShader, Raylib.GetShaderLocation(room.RoomShader, "viewPos"), camera.Position, ShaderUniformDataType.Vec3);
            prop.Draw(true);
            Rlgl.DrawRenderBatchActive();
        });
    }

    // The whole room as the game draws it on a 1920 x 1080 screen (without the cube, which is drawn over it), or cut out
    // round the prop, enlarged this many times without smoothing.
    private static Image FromSeat(Prop prop, Camera3D seat, bool lit, float enlarged)
    {
        const int Width = 1920, Height = 1080, Over = 2;
        SetLights(lit);
        radio.Player.LightForPreview(lit);
        RenderTexture2D canvas = Raylib.LoadRenderTexture(Width * Over, Height * Over);
        Raylib.BeginTextureMode(canvas);
        room.Draw(seat, Pedestal.HalfSize, radio);
        Raylib.EndTextureMode();
        Image picture = Raylib.LoadImageFromTexture(canvas.Texture);
        Raylib.UnloadRenderTexture(canvas);
        Raylib.ImageFlipVertical(ref picture);
        Raylib.ImageFormat(ref picture, PixelFormat.UncompressedR8G8B8);
        Raylib.ImageResize(ref picture, Width, Height);
        if (enlarged == 0f) return picture;

        Vector2 at = Raylib.GetWorldToScreenEx(prop.Spot + new Vector3(0f, prop.Middle.Y, 0f), seat, Width, Height);
        int wide = (int)(CellWidth / enlarged), high = (int)(CellHeight / enlarged);
        int left = Math.Clamp((int)at.X - wide / 2, 0, Width - wide), top = Math.Clamp((int)at.Y - high / 2, 0, Height - high);
        Raylib.ImageCrop(ref picture, new(left, top, wide, high));
        Raylib.ImageResizeNN(ref picture, CellWidth, CellHeight);
        return picture;
    }

    // The cube's light on the room as HologramRenderer sets it, with the cube fully up or off.
    private static void SetLights(bool cubeOn)
    {
        HoloCamera camera = new();
        Vector3 color = cubeOn ? HologramRenderer.StartHoloColor : Vector3.Zero;
        room.SetProjectorLights(new(0f, camera.HoloFloorY + HologramRenderer.HoloLightHeight * camera.HoloScale, 0f), color, Pedestal.LensSpot(), color, Pedestal.LightReach(new ViewWindow()));
    }

    // Each photo with the prop beside it from the same angle, cut to its own outline.
    private static void Photos(string outDir, string name, Prop prop)
    {
        string folder = Path.GetFullPath(Path.Combine(Assets.ProjectFolder!, "..", "birb-references"));
        Image sheet = Blank(prop.Photos.Length * 2);
        for (int i = 0; i < prop.Photos.Length; i++)
        {
            Photo pair = prop.Photos[i];
            string file = Path.Combine(folder, pair.File);
            if (!File.Exists(file)) { Console.WriteLine($"{name}: {file} is missing"); continue; }
            Image photo = CroppedPhoto(outDir, file, pair.Crop);
            Image model = Side(prop, pair.Around, pair.Above, 1400, 1400);
            Raylib.ImageCrop(ref model, Box(model));
            Place(ref sheet, ref photo, i * 2, Path.GetFileNameWithoutExtension(pair.File));
            Place(ref sheet, ref model, i * 2 + 1, i == 0 ? name : "");
        }
        Save(sheet, outDir, $"prop-{name}-photos.png");
    }

    // The parts with the normals the game shades them by, one object each, in the game's directions (+Y up, +Z its front).
    private static unsafe void SaveParts(string path, Prop prop)
    {
        StringBuilder text = new();
        int first = 1;
        foreach (var (name, part, at) in prop.Parts())
        {
            text.Append("o ").Append(name.Replace(' ', '_')).Append('\n');
            for (int m = 0; m < part.MeshCount; m++)
            {
                Mesh mesh = part.Meshes[m];
                for (int v = 0; v < mesh.VertexCount; v++)
                    text.Append(CultureInfo.InvariantCulture, $"v {mesh.Vertices[v * 3] + at.X} {mesh.Vertices[v * 3 + 1] + at.Y} {mesh.Vertices[v * 3 + 2] + at.Z}\nvn {mesh.Normals[v * 3]} {mesh.Normals[v * 3 + 1]} {mesh.Normals[v * 3 + 2]}\n");
                for (int t = 0; t < mesh.TriangleCount; t++)
                {
                    int Corner(int c) => first + (mesh.Indices != null ? mesh.Indices[t * 3 + c] : t * 3 + c);
                    text.Append($"f {Corner(0)}//{Corner(0)} {Corner(1)}//{Corner(1)} {Corner(2)}//{Corner(2)}\n");
                }
                first += mesh.VertexCount;
            }
        }
        File.WriteAllText(path, text.ToString());
        Console.WriteLine(Path.GetFullPath(path));
    }
}

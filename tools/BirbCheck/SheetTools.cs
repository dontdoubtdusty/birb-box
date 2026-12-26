using System.Diagnostics;
using System.Numerics;
using BirbEngine;
using Raylib_cs;

// What the close-up sheets share: one picture from one side, cells in a grid with labels, photos beside the model.
// (Birb Engine's ModelSheet can't do these: it has one row per model, one distance for all its views, and no room for photos.)
public static class SheetTools
{
    // No wider or taller than Claude can look at without the picture being shrunk (about 4,784 squares of 28 pixels)
    public const int CellWidth = 600, CellHeight = 700, Columns = 4;
    public const float FieldOfView = 28f;
    public static readonly Color Background = new(24, 40, 46, 255);

    // An empty sheet with room for this many cells.
    public static Image Blank(int cells) => Raylib.GenImageColor(CellWidth * Columns, CellHeight * ((cells + Columns - 1) / Columns), Background);

    // This Raylib reads no .jpg, so Python (Pillow) writes each photo as a .png once, into out/photos.
    public static string AsPng(string outDir, string photo)
    {
        string png = Path.GetFullPath(Path.Combine(outDir, "photos", Path.GetFileNameWithoutExtension(photo) + ".png"));
        if (File.Exists(png)) return png;
        Directory.CreateDirectory(Path.GetDirectoryName(png)!);
        Process.Start("py", ["-c", "import sys; from PIL import Image; Image.open(sys.argv[1]).convert('RGB').save(sys.argv[2], compress_level=1)", photo, png]).WaitForExit();
        return png;
    }

    // A photo cut to the part that matters (shares of its size: left, top, right, bottom), in whole pixels: a crop at the
    // photo's edge would otherwise read past its end.
    public static Image CroppedPhoto(string outDir, string file, Vector4 crop)
    {
        Image photo = Raylib.LoadImage(AsPng(outDir, file));
        Vector2 size = new(photo.Width, photo.Height);
        int left = (int)(crop.X * size.X), top = (int)(crop.Y * size.Y);
        Raylib.ImageCrop(ref photo, new(left, top, (int)(crop.Z * size.X) - left, (int)(crop.W * size.Y) - top));
        Raylib.ImageFormat(ref photo, PixelFormat.UncompressedR8G8B8);
        return photo;
    }

    // One picture from this direction, drawn twice as large and shrunk for smooth edges.
    public static Image Picture(int width, int height, Vector3 target, Vector3 from, float distance, Action<Camera3D> draw, Color? behind = null)
    {
        Camera3D camera = new(target + Vector3.Normalize(from) * distance, target, Vector3.UnitY, FieldOfView, CameraProjection.Perspective);
        RenderTexture2D canvas = Raylib.LoadRenderTexture(width * 2, height * 2);
        Raylib.BeginTextureMode(canvas);
        Raylib.ClearBackground(behind ?? Background);
        Raylib.BeginMode3D(camera);
        draw(camera);
        Raylib.EndMode3D();
        Raylib.EndTextureMode();
        Image picture = Raylib.LoadImageFromTexture(canvas.Texture);
        Raylib.UnloadRenderTexture(canvas);
        Raylib.ImageFlipVertical(ref picture);
        Raylib.ImageFormat(ref picture, PixelFormat.UncompressedR8G8B8);
        Raylib.ImageResize(ref picture, width, height);
        return picture;
    }

    // The smallest box around everything that isn't background, in pixels.
    public static unsafe Rectangle Box(Image picture)
    {
        int left = picture.Width, top = picture.Height, right = -1, bottom = -1;
        ReadOnlySpan<byte> pixels = new(picture.Data, picture.Width * picture.Height * 3);    // three bytes each, see Picture
        for (int i = 0; i < pixels.Length; i += 3)
        {
            if (Math.Abs(pixels[i] - Background.R) + Math.Abs(pixels[i + 1] - Background.G) + Math.Abs(pixels[i + 2] - Background.B) < 12) continue;
            int x = i / 3 % picture.Width, y = i / 3 / picture.Width;
            left = Math.Min(left, x); right = Math.Max(right, x); top = Math.Min(top, y); bottom = Math.Max(bottom, y);
        }
        return right < 0 ? new(0, 0, picture.Width, picture.Height) : new(left, top, right - left + 1, bottom - top + 1);
    }

    // Puts a picture into a cell of the sheet, as large as it fits, with a label; frees the picture.
    public static void Place(ref Image sheet, ref Image picture, int cell, string label)
    {
        const int LabelSize = 26;
        float scale = MathF.Min(CellWidth / (float)picture.Width, CellHeight / (float)picture.Height);
        int width = (int)(picture.Width * scale), height = (int)(picture.Height * scale);
        int x = cell % Columns * CellWidth, y = cell / Columns * CellHeight;
        Raylib.ImageDraw(ref sheet, picture, new(0, 0, picture.Width, picture.Height), new(x + (CellWidth - width) / 2, y + (CellHeight - height) / 2, width, height), Color.White);
        // A dark copy under it, or it can't be read on a pale photo
        foreach (int off in new[] { -1, 1, 2 }) Raylib.ImageDrawTextEx(ref sheet, EngineFont.At(LabelSize), label, new(x + 12 + off, y + 8 + off), LabelSize, 0f, Background);
        Raylib.ImageDrawTextEx(ref sheet, EngineFont.At(LabelSize), label, new(x + 12, y + 8), LabelSize, 0f, Color.RayWhite);
        Raylib.UnloadImage(picture);
    }

    // Writes a sheet, keeping the one from the run before beside it.
    public static void Save(Image sheet, string outDir, string file)
    {
        string path = Path.GetFullPath(Path.Combine(outDir, file));
        if (File.Exists(path)) File.Move(path, Path.ChangeExtension(path, null) + "-before.png", true);
        Raylib.ExportImage(sheet, path);
        Raylib.UnloadImage(sheet);
        Console.WriteLine(path);
    }
}

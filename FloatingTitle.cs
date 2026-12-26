using System.Numerics;
using BirbEngine;
using Raylib_cs;

// The game's name, floating in hologram light in front of the cabin window when the game starts, the cube still off. It stays until the player
// does something (a click, the wheel or a key; moving the mouse doesn't count), then drifts up and fades. It comes once
// per start: switching the cube off later doesn't bring it back. Not in tool runs, except the shots scene "title".
public class FloatingTitle
{
    private const string Name = "Birb Cube";
    private const float SizeShare = 0.15f;       // the letters' size, as a share of the window's shorter side
    private const int Texels = 200;              // and as drawn once for the graphics card
    private const int Margin = 40;               // room around the letters for the glow, in those texels
    private const int GlowBlur = 14;
    private const float WindowHeight = 7.5f;     // where on the cabin window it floats, in the room's units: nearer the top of what shows (owner)
    private const float BobShare = 0.006f;       // how far it bobs up and down, as a share of the shorter side
    private const float BobSeconds = 5f;
    private const float FadeInSeconds = 1.2f;    // while the loading screen fades off
    private const float FadeOutSeconds = 0.8f;
    private const float RiseShare = 0.03f;       // how far it drifts up as it leaves

    // Keys for the computer, not the game: they leave the title up (switching windows, taking a picture or a clip)
    private static readonly KeyboardKey[] Ignored =
        { KeyboardKey.LeftAlt, KeyboardKey.RightAlt, KeyboardKey.LeftSuper, KeyboardKey.RightSuper, KeyboardKey.PrintScreen, KeyboardKey.F9, KeyboardKey.F10, KeyboardKey.F };

    private Texture2D letters, glow;
    private float age;           // seconds since it appeared
    private float leaving;       // 0 until the player does something, then up to 1

    public bool IsUp { get; private set; }

    public void Show()
    {
        Unload();
        Image picture = UiText.MakePicture(Name, Texels, Margin);
        letters = Upload(picture);
        Raylib.ImageBlurGaussian(ref picture, GlowBlur);
        glow = Upload(picture);
        Raylib.UnloadImage(picture);
        (age, leaving, IsUp) = (0f, 0f, true);
    }

    // Every frame, whatever else is open. cubeOn: the cube was switched on some other way.
    public void Update(float dt, bool cubeOn)
    {
        if (!IsUp) return;
        age += dt;
        if (leaving > 0f || cubeOn || PlayerDidSomething()) leaving += dt / FadeOutSeconds;
        if (leaving >= 1f) Unload();
    }

    private static bool PlayerDidSomething() =>
        Input.Frame.ButtonsPressed != 0 || Input.GetMouseWheelMove() != 0f || Input.Frame.KeysPressed.Any(key => !Ignored.Contains((KeyboardKey)key));

    // In window pixels, under the panels.
    public void Draw(Camera3D camera, Color light)
    {
        if (!IsUp) return;
        float shorter = MathF.Min(Raylib.GetScreenWidth(), Raylib.GetScreenHeight());
        float solid = MathEx.Smooth(MathF.Min(1f, age / FadeInSeconds)) * (1f - MathEx.Smooth(leaving));
        float up = MathF.Sin(age / BobSeconds * MathF.Tau) * BobShare + leaving * RiseShare;
        Vector2 middle = Raylib.GetWorldToScreen(new Vector3(0f, WindowHeight, Backdrop.BackWallZ), camera) - new Vector2(0f, up * shorter);
        Vector2 size = new Vector2(letters.Width, letters.Height) * (SizeShare * shorter / Texels);
        Rectangle place = new(middle - size / 2f, size);

        Raylib.BeginBlendMode(BlendMode.Additive);
        Paint(glow, Raylib.Fade(light, solid));
        Raylib.EndBlendMode();
        Paint(letters, Raylib.Fade(Raylib.ColorLerp(light, Color.White, 0.55f), solid * 0.95f));

        // The pictures run bottom to top, so they are drawn upside down
        void Paint(Texture2D texture, Color tint) =>
            Raylib.DrawTexturePro(texture, new Rectangle(0f, 0f, texture.Width, -texture.Height), place, Vector2.Zero, 0f, tint);
    }

    public void Unload()
    {
        if (!IsUp) return;
        Raylib.UnloadTexture(letters);
        Raylib.UnloadTexture(glow);
        IsUp = false;
    }

    private static Texture2D Upload(Image image)
    {
        Texture2D texture = Raylib.LoadTextureFromImage(image);
        Raylib.GenTextureMipmaps(ref texture);
        Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
        return texture;
    }
}

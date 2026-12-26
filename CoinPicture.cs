using System.Numerics;
using System.Runtime.InteropServices;
using BirbEngine;
using Raylib_cs;

// The loading screen's picture (coin.fs): the coin, the background and the game's name, drawn over the whole window.
// Made on the game's thread, and drawn by LoadingThread or, before and after it, by the game. It uses only raylib calls
// that go straight to the graphics card, because raylib's own drawing keeps state that belongs to the game's thread.
public class CoinPicture
{
    private static readonly Color Back = new Color(30, 23, 35, 255);    // the splash picture's own background, so one runs into the other
    private const string Name = "Birb Cube";
    private const float NameShare = 0.055f;        // the name's size, as a share of the window's shorter side
    private const int NameTexels = 120;            // and as drawn once for the card: sharp up to a 4K screen
    private const float CrestShare = 0.86f;        // how much of its picture the crest fills
    private const int CrestBlur = 3;

    private readonly Shader shader;
    private readonly Texture2D crestSharp, crestSoft, nameText;
    private readonly int locScreen, locNameSize, locAngle, locCover;

    public CoinPicture()
    {
        shader = Raylib.LoadShader(Assets.PathTo("shaders/coin.vs"), Assets.PathTo("shaders/coin.fs"));
        Image crest = CrestShape.MakeImage(CrestShare);
        Raylib.ImageFlipVertical(ref crest);    // the shader counts rows from the bottom
        crestSharp = Upload(crest);
        Raylib.ImageBlurGaussian(ref crest, CrestBlur);
        crestSoft = Upload(crest);
        Raylib.UnloadImage(crest);
        Image name = UiText.MakePicture(Name, NameTexels, 4);
        nameText = Upload(name);
        Raylib.UnloadImage(name);

        locScreen = Raylib.GetShaderLocation(shader, "screen");
        locNameSize = Raylib.GetShaderLocation(shader, "nameSize");
        locAngle = Raylib.GetShaderLocation(shader, "angle");
        locCover = Raylib.GetShaderLocation(shader, "cover");
        Set("crestSharp", 0);
        Set("crestSoft", 1);
        Set("nameText", 2);
        Set("back", Raylib.ColorNormalize(Back).AsVector3());
        Set("textColor", Raylib.ColorNormalize(Palette.Text).AsVector3());
    }

    // Fills the window with the picture: the coin turned by angle, all of it as solid as cover (0 to 1).
    // corners: an empty vertex array made by the thread that draws (Rlgl.LoadVertexArray). coin.vs makes the corners
    // itself, but the card wants one bound, and these are the one thing two contexts can't share.
    public void Draw(uint corners, int width, int height, float angle, float cover)
    {
        float textHeight = MathF.Min(width, height) * NameShare * nameText.Height / NameTexels;
        Raylib.SetShaderValue(shader, locScreen, new Vector2(width, height), ShaderUniformDataType.Vec2);
        Raylib.SetShaderValue(shader, locNameSize, new Vector2(textHeight * nameText.Width / nameText.Height, textHeight), ShaderUniformDataType.Vec2);
        Raylib.SetShaderValue(shader, locAngle, angle, ShaderUniformDataType.Float);
        Raylib.SetShaderValue(shader, locCover, cover, ShaderUniformDataType.Float);

        Rlgl.EnableShader(shader.Id);
        Bind(crestSharp.Id, crestSoft.Id, nameText.Id);
        Rlgl.EnableVertexArray(corners);
        glDrawArrays(Triangles, 0, 3);
        Rlgl.DisableVertexArray();
        Bind(0, 0, 0);
        Rlgl.DisableShader();
    }

    public void Unload()
    {
        Raylib.UnloadTexture(crestSharp);
        Raylib.UnloadTexture(crestSoft);
        Raylib.UnloadTexture(nameText);
        Raylib.UnloadShader(shader);
    }

    // The three textures into the slots the shader reads, leaving slot 0 the active one, as raylib expects.
    private static void Bind(uint sharp, uint soft, uint name)
    {
        Rlgl.ActiveTextureSlot(2);
        Rlgl.EnableTexture(name);
        Rlgl.ActiveTextureSlot(1);
        Rlgl.EnableTexture(soft);
        Rlgl.ActiveTextureSlot(0);
        Rlgl.EnableTexture(sharp);
    }

    private static Texture2D Upload(Image image)
    {
        Texture2D texture = Raylib.LoadTextureFromImage(image);
        Raylib.GenTextureMipmaps(ref texture);
        Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
        return texture;
    }

    private void Set(string uniform, int slot) => Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, uniform), slot, ShaderUniformDataType.Int);
    private void Set(string uniform, Vector3 color) => Raylib.SetShaderValue(shader, Raylib.GetShaderLocation(shader, uniform), color, ShaderUniformDataType.Vec3);

    private const int Triangles = 4;
    [DllImport("opengl32.dll")] private static extern void glDrawArrays(int shape, int first, int count);
}

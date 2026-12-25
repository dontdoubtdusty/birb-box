using System.Numerics;
using Raylib_cs;

// The shape of the Hawk's Shadow: a simple hawk model (resources/hawk, tools/blender/make_hawk.py) drawn white on black from
// straight above into a small texture, banked the way the hawk is right now. hologram.fs reads it for everything the shadow
// falls on (hawkShape). Drawn only while a hawk is overhead. Where the hawk is belongs to HawkShadow.
// The texture sits in a slot of its own, past the twelve raylib gives a model's own textures, so it stays put while models are drawn.
public class HawkSilhouette
{
    public const int Slot = 13;
    public const float Covers = 1.2f;    // the texture is this many wingspans across; the same number is in hologram.fs
    private const int Size = 256;

    private RenderTexture2D shape;
    private Model model;

    public void Load()
    {
        shape = Raylib.LoadRenderTexture(Size, Size);
        Raylib.SetTextureFilter(shape.Texture, TextureFilter.Bilinear);
        Raylib.SetTextureWrap(shape.Texture, TextureWrap.Clamp);
        string file = Assets.PathTo("hawk/hawk.glb");
        if (!File.Exists(file)) EventLog.Add("The hawk model is missing from resources/hawk; its shadow is drawn as a box.");
        model = File.Exists(file) ? Raylib.LoadModel(file) : Raylib.LoadModelFromMesh(Raylib.GenMeshCube(1f, 0.05f, 0.2f));
    }

    public void Unload()
    {
        Raylib.UnloadModel(model);
        Raylib.UnloadRenderTexture(shape);
    }

    // Draws the hawk as it is now. Must run before the scene texture is begun. Does nothing without a hawk.
    public void Refresh()
    {
        if (HawkShadow.Active is not HawkShadow hawk) return;
        Camera3D above = new(new Vector3(0f, 2f, 0f), Vector3.Zero, Vector3.UnitZ, Covers, CameraProjection.Orthographic);
        Raylib.BeginTextureMode(shape);
            Raylib.ClearBackground(Color.Black);
            Raylib.BeginMode3D(above);
                Rlgl.DisableBackfaceCulling();
                Raylib.DrawModelEx(model, Vector3.Zero, Vector3.UnitZ, hawk.Bank, Vector3.One, Color.White);
                Rlgl.EnableBackfaceCulling();
            Raylib.EndMode3D();
        Raylib.EndTextureMode();

        Rlgl.ActiveTextureSlot(Slot);
        Rlgl.EnableTexture(shape.Texture.Id);
        Rlgl.ActiveTextureSlot(0);
    }
}

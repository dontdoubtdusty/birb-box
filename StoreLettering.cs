using System.Numerics;
using Raylib_cs;

// Lettering on things in the store: the shopkeeper's name plate, the store's name boards, the price cards, the signpost.
// Each text is drawn once into a small texture of its own, then laid just in front of the thing it's written on.
public class StoreLettering
{
    public const string KeeperName = "keeper";    // the counter's plate, lettered again when a new keeper takes over
    private static readonly Color Ink = new Color(34, 22, 12, 255);

    private readonly Dictionary<string, RenderTexture2D> textures = new();
    private string keeper = "";                   // the name the plate shows now

    public float Strength { get; set; } = 1f;     // how much of the lettering shows (it fades while the box switches scenes)

    // Letters a texture this many pixels big, unless it's there already. Each line is centered at its height (0 the top,
    // 1 the bottom) and shrunk until it fits. Must be called outside any other BeginTextureMode, since Raylib can't nest them.
    public void Prepare(string key, int width, int height, params (string Text, float Middle, int Size)[] lines)
    {
        if (textures.ContainsKey(key)) return;
        RenderTexture2D target = Raylib.LoadRenderTexture(width, height);
        Raylib.BeginTextureMode(target);
            Raylib.ClearBackground(Color.Blank);
            foreach ((string text, float middle, int wanted) in lines)
            {
                int size = wanted;
                while (size > 20 && UiText.Measure(text, size) > width * 0.92f) size -= 2;
                int x = (width - UiText.Measure(text, size)) / 2, y = (int)(height * middle - size * 0.54f);
                for (int bold = 0; bold < 9; bold++) UiText.Draw(text, x + (bold % 3 - 1) * 2, y + (bold / 3 - 1) * 2, size, Ink);    // thick strokes, to read from the chair
            }
        Raylib.EndTextureMode();
        Texture2D texture = target.Texture;
        Raylib.GenTextureMipmaps(ref texture);
        Raylib.SetTextureFilter(texture, TextureFilter.Trilinear);
        target.Texture = texture;
        textures[key] = target;
    }

    // Letters the counter's plate when a new shopkeeper has taken over: "Dame Maud" over "the Gildfinch".
    public void PrepareKeeper(string name)
    {
        if (name == keeper) return;
        keeper = name;
        if (textures.Remove(KeeperName, out RenderTexture2D old)) Raylib.UnloadRenderTexture(old);
        int split = name.IndexOf(" the ");
        Prepare(KeeperName, 780, 300, (split > 0 ? name[..split] : name, 0.32f, 120), (split > 0 ? name[(split + 1)..] : "", 0.72f, 90));
    }

    // Lays a text flat, facing this way round the square. Sizes are store units.
    public void Draw(SeedStore store, string key, Vector3 middle, float angle, float width, float height)
    {
        if (Strength <= 0.01f || !textures.TryGetValue(key, out RenderTexture2D target)) return;

        Vector3 across = SeedStore.At(angle, 0f, 0f, width / 2f), up = new Vector3(0f, height / 2f, 0f);
        Vector3 topLeft = store.ToScene(middle - across + up), bottomLeft = store.ToScene(middle - across - up);
        Vector3 bottomRight = store.ToScene(middle + across - up), topRight = store.ToScene(middle + across + up);
        Rlgl.DrawRenderBatchActive();
        Rlgl.DisableDepthMask();
        Rlgl.SetTexture(target.Texture.Id);
        Rlgl.Begin(DrawMode.Quads);    // a render texture is stored upside down, so the top is v = 1
            Rlgl.Color4ub(255, 255, 255, (byte)(255 * Strength));
            Rlgl.TexCoord2f(0, 1); Rlgl.Vertex3f(topLeft.X, topLeft.Y, topLeft.Z);
            Rlgl.TexCoord2f(0, 0); Rlgl.Vertex3f(bottomLeft.X, bottomLeft.Y, bottomLeft.Z);
            Rlgl.TexCoord2f(1, 0); Rlgl.Vertex3f(bottomRight.X, bottomRight.Y, bottomRight.Z);
            Rlgl.TexCoord2f(1, 1); Rlgl.Vertex3f(topRight.X, topRight.Y, topRight.Z);
        Rlgl.End();
        Rlgl.SetTexture(0);
        Rlgl.DrawRenderBatchActive();
        Rlgl.EnableDepthMask();
    }

    public void Unload()
    {
        foreach (RenderTexture2D target in textures.Values) Raylib.UnloadRenderTexture(target);
        textures.Clear();
        keeper = "";
    }
}

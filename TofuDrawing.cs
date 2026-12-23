using System.Numerics;
using Raylib_cs;
using BirbEngine;

// The garden as tofu (Birb Engine Tofu, F7): plain blocks with no hologram shader, glow, room, sky or hands, to check
// whether feeding and watching birds is still fun without the art. Kept: everything that tells the player something.
// Ground and water as blocky tiles at their true heights (so hills and the creek still matter), rocks as gray blocks,
// feeders as blocks with their seed level, seed heaps in their seed's color, feathers in their species' color, birds
// as blocks in their species' color with a nose for facing, the hawk's shadow in red, the selection ring and where
// the bucket's seed will land; name tags are laid over it (HologramRenderer.DrawTofu). The store and the Designer keep their normal look (they are menus).
public partial class WorldDrawer
{
    private const float TofuTile = 1f;           // ground tile size, world units
    private const float TofuTileDepth = 0.5f;    // how thick a tile is, so slopes show as steps

    // The whole garden, drawn in the hologram camera's scene space (the caller sets up the camera).
    public void DrawTofu(ViewWindow view, Bird? selected, Bird? hovered, float wallsShown)
    {
        DrawTofuGround(view);
        GameEngine engine = GameEngine.Instance;
        float z = view.Zoom;

        foreach (Rock rock in World.Instance.GetAllEntities<Rock>())
        {
            if (!view.IsShown(rock.Position, rock.Radius + 0.5f)) continue;
            Tofu.Block(Scene(view, rock.Position), new Vector3(rock.Radius * 2f, rock.Height * 2f, rock.Radius * 2f) * z, view.Yaw, Tofu.Wall);
        }

        foreach (Feeder feeder in World.Instance.GetAllEntities<Feeder>())
        {
            if (!view.IsShown(feeder.Position, feeder.Info.FootRadius + 0.5f)) continue;
            DrawTofuFeeder(view, feeder, feeder == HoveredFeeder ? 0.35f : 0f, 255);
            if (feeder == engine.SelectedFeeder)
                Tofu.Ring(Scene(view, feeder.Position) + new Vector3(0f, 0.03f, 0f), (feeder.Info.FootRadius + 0.25f) * z, Tofu.You);
        }
        if (engine.Placer.Carried is Feeder carried && engine.PlacingSpot is Vector3 spot)
            DrawTofuFeeder(view, carried, 0.5f, 130, view.BoxToScene(spot));

        foreach (Food food in World.Instance.GetAllEntities<Food>())
        {
            if (food.Layers.Count == 0 || !view.IsShown(food.Position, 0.5f + food.HeapRadius)) continue;
            if (food.Feeder != null) continue;    // the feeder block shows its own seed
            Color seed = Seeds.Get(food.MainSeed).Color;
            if (food.Plant != null)
                Tofu.Block(Scene(view, food.Position) + new Vector3(0f, 0.2f * z, 0f), new Vector3(0.12f, 0.4f, 0.12f) * z, view.Yaw, new Color(90, 170, 80, 255));
            else if (food.IsLanded)
            {
                float wide = MathF.Max(0.12f, food.HeapRadius * 2f);
                Tofu.Block(Scene(view, food.Position) + new Vector3(0f, 0.04f * z, 0f), new Vector3(wide, 0.08f, wide) * z, view.Yaw, seed);
            }
            else Tofu.Block(Scene(view, food.Position), new Vector3(0.12f) * z, view.Yaw, seed);
        }

        foreach (Feather feather in World.Instance.GetAllEntities<Feather>())
        {
            if (!view.IsShown(feather.Position, 0.5f)) continue;
            bool hover = feather == HoveredFeather;
            Color c = hover ? Tofu.Lighter(feather.Species.Color, 0.45f) : feather.Species.Color;
            c.A = (byte)(255 * feather.Alpha);
            Vector3 at = Scene(view, feather.Position) + new Vector3(0f, (hover ? HoverLift : 0.03f) * z, 0f);
            float grow = hover ? HoverGrow : 1f;
            Tofu.Block(at, new Vector3(Feather.Length, 0.05f, Feather.Width) * grow * z, feather.Heading + view.Yaw, c);
        }

        foreach (Bird bird in World.Instance.GetAllEntities<Bird>())
        {
            if (!view.IsShown(bird.Position, 0.5f)) continue;
            BoundingBox b = bird.Bounds;
            Vector3 size = (b.Max - b.Min) * bird.Size;
            Vector3 at = Scene(view, bird.Position) + new Vector3(0f, (b.Min.Y + b.Max.Y) * 0.5f * bird.Size * z, 0f);
            Color c = bird.Species.Color;
            if (bird == hovered) c = Tofu.Lighter(c, 0.35f);
            Tofu.Block(at, size * z, bird.Heading + view.Yaw, c, nose: true);
            if (bird == selected)
            {
                float feet = bird.Mover.IsPerched ? bird.Position.Y - bird.GroundY : Terrain.HeightAt(bird.Position);
                Vector3 ringAt = Scene(view, new Vector3(bird.Position.X, feet, bird.Position.Z)) + new Vector3(0f, 0.03f, 0f);
                Tofu.Ring(ringAt, bird.FootprintRadius * 1.2f * z, Tofu.You);
            }
        }

        if (HawkShadow.Active is HawkShadow hawk)
        {
            Vector3 ground = new Vector3(hawk.Position.X, Terrain.SurfaceAt(hawk.Position.X, hawk.Position.Y) + 0.05f, hawk.Position.Y);
            if (view.IsShown(ground, 2f))
                Tofu.Block(Scene(view, ground), new Vector3(2.4f, 0.04f, 2.4f) * z, view.Yaw + MathF.PI / 4f, Tofu.Danger);
        }

        DrawTofuPour(view);

        // The cube's edges, so the edge of what is shown reads as a wall
        if (wallsShown > 0.01f)
        {
            Rlgl.PushMatrix();
            Rlgl.Rotatef(view.YawDegrees, 0f, 1f, 0f);
            Raylib.DrawCubeWiresV(new Vector3(0f, view.Height / 2f, 0f), new Vector3(view.HalfWidth * 2f, view.Height, view.HalfWidth * 2f),
                                  new Color(Tofu.Wall.R, Tofu.Wall.G, Tofu.Wall.B, (byte)(255 * wallsShown)));
            Rlgl.PopMatrix();
        }
    }

    // A world position in the hologram's scene space.
    private static Vector3 Scene(ViewWindow view, Vector3 world) => view.BoxToScene(view.ToLocal(world));

    // Ground and water tiles over the part of the world in view, each at the height of its middle.
    private static void DrawTofuGround(ViewWindow view)
    {
        float half = World.Instance.HalfSize;
        float reach = view.WorldHalfWidth * view.ShownReach * 1.5f + TofuTile;
        Vector2 c = view.Center;
        int x0 = (int)MathF.Floor((MathF.Max(-half, c.X - reach) + half) / TofuTile), x1 = (int)MathF.Ceiling((MathF.Min(half, c.X + reach) + half) / TofuTile);
        int z0 = (int)MathF.Floor((MathF.Max(-half, c.Y - reach) + half) / TofuTile), z1 = (int)MathF.Ceiling((MathF.Min(half, c.Y + reach) + half) / TofuTile);
        Vector3 tile = new Vector3(TofuTile, TofuTileDepth, TofuTile) * view.Zoom;
        for (int ix = x0; ix < x1; ix++)
            for (int iz = z0; iz < z1; iz++)
            {
                float x = -half + (ix + 0.5f) * TofuTile, z = -half + (iz + 0.5f) * TofuTile;
                Vector3 mid = new Vector3(x, 0f, z);
                if (!view.IsShown(mid, TofuTile * 0.5f)) continue;
                float ground = Terrain.HeightAt(x, z), top = Terrain.SurfaceAt(x, z);
                bool water = top > ground + 0.02f;
                Color color = Raylib.ColorBrightness(water ? Tofu.Water : Tofu.Ground, (ix + iz) % 2 == 0 ? 0f : -0.06f);
                Tofu.Block(Scene(view, new Vector3(x, top - TofuTileDepth / 2f, z)), tile, view.Yaw, color, edges: false);
            }
    }

    // A feeder: a neutral block the height of its catch point, with its seed as a block inside rising with the fill.
    private void DrawTofuFeeder(ViewWindow view, Feeder feeder, float lighten, byte alpha, Vector3? sceneAt = null)
    {
        float z = view.Zoom;    // feeder sizes (Info) are already in world units
        float wide = feeder.Info.FootRadius * 1.4f, tall = MathF.Max(0.3f, feeder.Info.CatchHeight);
        Vector3 foot = sceneAt ?? Scene(view, feeder.Position);
        Color shell = Tofu.Lighter(Tofu.Neutral, lighten);
        shell.A = alpha;
        Tofu.Block(foot + new Vector3(0f, tall / 2f * z, 0f), new Vector3(wide, tall, wide) * z, view.Yaw, shell);

        float fill = Math.Clamp(feeder.ShownHeld / feeder.Info.Capacity, 0f, 1f);
        if (fill > 0.01f && feeder.Seed != null)
        {
            Color seed = Seeds.Get(feeder.Seed.MainSeed).Color;
            float h = tall * 0.9f * fill;
            Tofu.Block(foot + new Vector3(0f, (h / 2f + 0.02f) * z, 0f), new Vector3(wide * 1.06f, h, wide * 1.06f) * z, view.Yaw, seed, edges: false);
        }
    }

    // Where the bucket's seed will land: a ring on the ground or around the feeder, and a line down from above.
    private void DrawTofuPour(ViewWindow view)
    {
        Pouring pour = GameEngine.Instance.Pour;
        if (pour.Shown < 0.02f) return;
        Vector3 ground;
        float radius;
        if (pour.Target is Feeder feeder)
        {
            ground = view.BoxToScene(view.ToLocal(feeder.Position + new Vector3(0f, feeder.Info.CatchHeight, 0f)));
            radius = feeder.Info.CatchRadius * view.Zoom;
        }
        else
        {
            ground = view.BoxToScene(pour.Spot);
            radius = 0.3f * view.Zoom;
        }
        ground.Y += 0.04f;
        Color c = new Color(Tofu.You.R, Tofu.You.G, Tofu.You.B, (byte)(255 * pour.Shown));
        Tofu.Ring(ground, radius, c);
        Vector3 top = view.BoxToScene(new Vector3(pour.Spot.X, pour.Lip, pour.Spot.Z));
        Raylib.DrawLine3D(top, new Vector3(top.X, ground.Y, top.Z), c);
        Tofu.Block(top + new Vector3(0f, 0.2f, 0f), new Vector3(0.4f), view.Yaw, c);    // the bucket
    }
}

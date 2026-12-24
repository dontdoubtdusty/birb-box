using System.Numerics;
using Raylib_cs;
using BirbEngine;
using static ShotStage;

// The check pictures of what lives and stands in the garden, a partial class with CheckShots.cs: the storybook birds, labels,
// feathers, the hawk, the pour bucket, seeds, rocks, shadows and feeders. They run after the scenes there, in this order.
public static partial class CheckShots
{
    private static void GardenScenes(ToolRun run)
    {
        // The storybook birds (BirdSculpt.cs) held still on clear ground (last, so the scenes above keep
        // their pictures): standing, their busier poses, asleep at night and by day,
        // the two jays, and seen from inside the garden, pecking birds up close too. The last picture is the same three as the old part birds (the Tab panel's switch).
        shots.Scene("storybook", () =>
        {
            Vector2 spot = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the birds");
            (Species species, BirdLook look)[] first = { (Species.Emberwing, BuiltIn(Species.Emberwing)), (Species.Emberwing, BuiltIn(Species.Emberwing, 1)), (Species.DuskDove, BuiltIn(Species.DuskDove)) };
            (Species species, BirdLook look)[] second = { (Species.Emberwing, BuiltIn(Species.Emberwing)), (Species.Gildfinch, BuiltIn(Species.Gildfinch)), (Species.Frostcrest, BuiltIn(Species.Frostcrest)) };
            // The two jays are the owner's own species, whose files another PC may not have, so here an Emberwing wears their looks
            (Species species, BirdLook look)[] jays = { (Species.Emberwing, Wearing(BirdSculpt.BrambleJay)), (Species.Emberwing, Wearing(BirdSculpt.Verdewing)), (Species.Emberwing, Wearing(BirdSculpt.BrambleJay)) };
            var cast = first;
            float cover = engine.Weather.FairCover;
            FairCover(0f);
            engine.View.Zoom = BirdZoom * 0.75f;
            engine.View.JumpTo(spot);
            Close();
            Frames(5);
            engine.Paused = true;    // so nobody walks off
            try
            {
                Bare(() =>
                {
                    Pose("storybook", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-side", MathF.PI / 2f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-back", MathF.PI + 0.5f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-poses", 0.9f, BirdPose.Peck, BirdPose.Fly, BirdPose.Walk);
                    Pose("storybook-poses-2", 0.4f, BirdPose.Bathe, BirdPose.Squabble, BirdPose.LookAround);
                    Hour(engine.Clock.Sunset - 0.15f);
                    Pose("storybook-sunset", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Hour(0.5f);
                    Pose("storybook-night", 0.6f, BirdPose.Roost, BirdPose.Idle, BirdPose.Idle);
                    Hour(12f);
                    cast = second;
                    Pose("storybook-more", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-more-side", MathF.PI / 2f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-more-back", MathF.PI + 0.5f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-more-poses", 0.9f, BirdPose.Peck, BirdPose.Fly, BirdPose.Fly);
                    cast = jays;
                    Pose("storybook-jays", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Roost);
                    Pose("storybook-jays-side", MathF.PI / 2f, BirdPose.Idle, BirdPose.Idle, BirdPose.Roost);
                    Pose("storybook-jays-back", MathF.PI + 0.5f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    Pose("storybook-jays-poses", 0.9f, BirdPose.Peck, BirdPose.Fly, BirdPose.Fly);
                    cast = first;
                    Pose("storybook-asleep", 0.6f, BirdPose.Roost, BirdPose.Roost, BirdPose.Roost);
                    BirdSculptDrawing.Enabled = false;
                    Pose("storybook-off", 0.6f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    BirdSculptDrawing.Enabled = true;
                    engine.View.Zoom = 1f;
                    engine.View.JumpTo(spot);
                    engine.Camera.EnterHologramView();
                    FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                    Pose("storybook-inside", 0.5f, BirdPose.Idle, BirdPose.Peck, BirdPose.Idle);
                    cast = second;
                    Pose("storybook-more-inside", 0.5f, BirdPose.Idle, BirdPose.Idle, BirdPose.Idle);
                    cast = jays;
                    Pose("storybook-jays-inside", 0.5f, BirdPose.Idle, BirdPose.Idle, BirdPose.Roost);
                    // Bent necks up close, where their shading has gone wrong twice (lessons.md, 5.64.0 and 5.73.0)
                    engine.View.Zoom = 2.2f;
                    cast = first;
                    Pose("storybook-peck-close", 1.1f, BirdPose.Peck, BirdPose.Peck, BirdPose.Peck);
                    cast = jays;
                    Pose("storybook-jays-peck-close", 1.1f, BirdPose.Peck, BirdPose.Peck, BirdPose.Roost);
                    engine.View.Zoom = 1f;
                    engine.Camera.LeaveHologramView();
                    FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
                });
            }
            finally
            {
                BirdSculptDrawing.Enabled = true;
                engine.Paused = false;
                engine.View.Zoom = 1f;
                engine.View.JumpTo(home);
                Hour(12f);
                FairCover(cover);
                Far();
            }

            static BirdLook BuiltIn(Species species, int look = 0) => species.BuiltInLooks[look];

            // A storybook bird on the Emberwing's shape, which sets its size
            static BirdLook Wearing(BirdSculpt sculpt)
            {
                BirdLook emberwing = Species.Emberwing.BuiltInLooks[0];
                BirbShape shape = emberwing.Shape.Copy();
                shape.Sculpt = sculpt;
                return new BirdLook(shape, emberwing.Size);
            }

            // Sets the three down side by side, each in its pose and turned the same way, takes the picture, takes them away
            void Pose(string name, float heading, params BirdPose[] poses)
            {
                List<Bird> birds = new();
                for (int i = 0; i < cast.Length; i++)
                {
                    Vector2 at = spot + new Vector2((i - 1) * 1.05f, 0.2f);
                    Bird bird = new Bird(cast[i].species, "") { Quiet = true };
                    bird.UseLook(cast[i].look);
                    bird.Position = new Vector3(at.X, Terrain.HeightAt(new Vector3(at.X, 0f, at.Y)) + bird.GroundY, at.Y);
                    bird.Heading = heading;
                    bird.HopPhase = MathF.PI / 2f;    // the bottom of a peck, the middle of a step
                    bird.Pose = poses[i];
                    birds.Add(bird);
                    World.Instance.AddEntity(bird);
                }
                World.Instance.FlushChanges();
                shots.Picture(name);
                foreach (Bird bird in birds) World.Instance.RemoveEntity(bird);
                World.Instance.FlushChanges();
            }
        });

        // Chat labels: a bird that just entered the chat beside a named one, from the room, leaned right in, and standing
        // in the garden; the closest view again at the Low quality setting, where the hologram has the fewest pixels.
        shots.Scene("chat-labels", () =>
        {
            float quality = engine.Renderer.Quality, cover = engine.Weather.Cover;
            NameLabelMode tags = engine.Renderer.ChatMessages.NameLabels;
            Vector2 spot = ClearGround(4f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the birds");
            try
            {
                FairCover(0f);
                engine.Renderer.ChatMessages.NameLabels = NameLabelMode.All;
                engine.Paused = true;
                engine.View.JumpTo(spot);
                Bare(() =>
                {
                    Arrive("labels-room");
                    Close();
                    engine.View.Zoom = BirdZoom;
                    Arrive("labels-close");
                    engine.View.Zoom = 1f;
                    engine.Camera.EnterHologramView();
                    FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                    Arrive("labels-inside");
                    engine.View.Zoom = 1.4f;    // nearer than this the labels are above the picture
                    engine.Camera.HoloPitch = -0.12f;    // looking up a little, at the labels
                    Arrive("labels-inside-close");
                    engine.Renderer.Quality = 1f;
                    Arrive("labels-inside-close-low");
                    engine.Renderer.Quality = quality;
                    engine.View.Zoom = 1f;
                    engine.Camera.LeaveHologramView();
                    FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
                });
            }
            finally
            {
                engine.Renderer.Quality = quality;
                engine.Renderer.ChatMessages.NameLabels = tags;
                engine.Paused = false;
                engine.View.Zoom = 1f;
                engine.View.JumpTo(home);
                FairCover(cover);
                Far();
            }

            // Two birds appear, one quiet (it gets a name tag only); the other's label is up when the picture is taken
            void Arrive(string name)
            {
                List<Bird> birds = new();
                for (int i = 0; i < 2; i++)
                {
                    Vector3 at = new Vector3(spot.X + (i == 0 ? -0.6f : 0.9f), 0f, spot.Y + (i == 0 ? 0.3f : -0.5f));
                    Bird bird = new Bird(i == 0 ? Species.Emberwing : Species.DuskDove, i == 0 ? "Pip" : "Marigold") { Quiet = i == 1 };
                    bird.Position = new Vector3(at.X, Terrain.HeightAt(at) + bird.GroundY, at.Z);
                    bird.Heading = 0.6f;
                    birds.Add(bird);
                    World.Instance.AddEntity(bird);
                }
                World.Instance.FlushChanges();
                Frames(15);    // the label fades in
                shots.Picture(name);
                foreach (Bird bird in birds) World.Instance.RemoveEntity(bird);
                World.Instance.FlushChanges();
                Frames(180);    // the label has gone before the next one
            }
        });

        // Feathers lying on the dirt, one of each species: from the room and leaned in, at noon and at night, then one
        // under the mouse.
        shots.Scene("feathers", () =>
        {
            Vector2 spot = ClearGround(4f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the feathers");
            List<Feather> dropped = new();
            try
            {
                engine.View.JumpTo(spot);
                foreach ((Species species, int i) in Birds.All.Select((s, i) => (s, i)))
                {
                    Feather f = new Feather(new Vector3(spot.X + (i - (Birds.All.Count() - 1) / 2f) * 1.3f, 1f, spot.Y + (i % 2) * 0.9f), species);
                    World.Instance.AddEntity(f);
                    dropped.Add(f);
                }
                Frames(90);    // they drift down and land
                engine.Paused = true;
                Bare(() =>
                {
                    ParkMouse();
                    shots.Picture("feathers-room");
                    Close();
                    shots.Picture("feathers-close");
                    Hour(23f);
                    shots.Picture("feathers-night");
                    Hour(12f);
                    Vector2 at = Raylib.GetWorldToScreen(engine.View.BoxToScene(engine.View.ToLocal(dropped[1].Position)), engine.Camera.HologramCamera);
                    Input.SetMousePosition((int)at.X, (int)at.Y);
                    Frames(3);
                    if (engine.Renderer.HoveredFeather == null) throw new InvalidOperationException($"no feather under the mouse at {at}");
                    shots.Picture("feathers-hover");
                    ParkMouse();
                });
            }
            finally
            {
                engine.Paused = false;
                Hour(12f);
                foreach (Feather f in dropped) if (World.Instance.Contains(f)) World.Instance.RemoveEntity(f);
                World.Instance.FlushChanges();
                engine.View.JumpTo(home);
                Far();
            }
        });

        // The Hawk's Shadow straight over the birds at the feeders, the most crowded it gets: the picture as it crosses,
        // then what it did to them. Fails if it scatters more than it may.
        shots.Scene("hawk", () =>
        {
            engine.View.JumpTo(home);
            WaitForQuiet();
            Bare(() =>
            {
                Close();
                int before = World.Instance.GetAllEntities<Bird>().Count(b => !b.FlockMember && b.State != BirdState.Leaving);
                engine.Story.Fire("hawk", ViewMiddle());
                HawkShadow hawk = engine.Story.Running as HawkShadow ?? throw new InvalidOperationException("the hawk would not fire");
                AdvanceUntil(() => Vector2.Distance(hawk.Position, engine.View.Center) < 1.5f, 40f, "the shadow reaching the view");
                shots.Picture("hawk");
                AdvanceUntil(() => HawkShadow.Active == null, 40f, "the shadow passing");
                int fled = hawk.Fled;
                float start = engine.SimTime;
                AdvanceUntil(() => engine.Story.Running == null, 300f, "the scattered birds coming back");
                run.Report.Line("Hawk", $"{before} birds: {fled} fled, {hawk.Froze} froze; the last one was back {engine.SimTime - start:0} s after it had gone");
                if (fled > HawkShadow.MaxFled) throw new InvalidOperationException($"the hawk scattered {fled} of {before} birds");
            });
        });

        // The tofu test with name tags on every bird (the garden's birds have no names a player gave them). Two birds are
        // set down in the view for it: nothing keeps the garden's own birds there, and in some worlds none come back in time.
        shots.Scene("tofu-names", () =>
        {
            NameLabelMode tags = engine.Renderer.ChatMessages.NameLabels;
            List<Bird> placed = new();
            try
            {
                engine.Renderer.ChatMessages.NameLabels = NameLabelMode.All;
                Tofu.Set(true);
                engine.View.JumpTo(home);
                Close();
                ParkMouse();
                foreach ((Species kind, string name, Vector2 off) in new[] { (Species.Emberwing, "Pip", new Vector2(-0.6f, 1.8f)), (Species.DuskDove, "Marigold", new Vector2(0.9f, 1.4f)) })
                {
                    Bird bird = new Bird(kind, name) { Quiet = true, Heading = 0.6f };    // no "entered the chat" line, only the tag
                    Vector2 at = home + off;
                    bird.Position = new Vector3(at.X, bird.StandY(at.X, at.Y), at.Y);
                    placed.Add(bird);
                    World.Instance.AddEntity(bird);
                }
                World.Instance.FlushChanges();
                engine.Paused = true;    // so neither walks off or loses interest before the picture
                Frames(15);
                shots.Picture("tofu-names");
            }
            finally
            {
                engine.Paused = false;
                foreach (Bird bird in placed) World.Instance.RemoveEntity(bird);
                World.Instance.FlushChanges();
                Tofu.Set(false);
                engine.Renderer.ChatMessages.NameLabels = tags;
                Far();
            }
        });

        // The pour bucket (PourBucketDrawing.cs) with three layers of seed: just tipping, tipped all the way, nearly
        // empty, stirred, and from inside the garden.
        shots.Scene("bucket", () =>
        {
            SeedBucket bucket = engine.Bucket.Bucket;
            Vector2 clear = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground to pour on");
            Vector3 spot = Terrain.OnGround(new Vector3(clear.X, 0f, clear.Y));
            Close();
            engine.View.JumpTo(clear);
            Fill(30f);
            PourAt(spot, 12, "bucket-start");
            PourAt(spot, 90, "bucket-tipped");
            Fill(4f);
            PourAt(spot, 30, "bucket-low");
            Fill(30f);
            bucket.Stir();
            PourAt(spot, 30, "bucket-stirred");
            engine.Camera.EnterHologramView();
            FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
            engine.Camera.HoloPitch = 0.3f;
            Fill(30f);
            PourAt(spot, 45, "bucket-inside");
            engine.Camera.LeaveHologramView();
            FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            bucket.Empty();
            ParkMouse();
            engine.View.JumpTo(home);
            Far();

            // A layer of each of three seeds, this much of each
            void Fill(float each)
            {
                bucket.Empty();
                foreach (SeedType seed in new[] { SeedType.Corn, SeedType.Millet, SeedType.BlueBarley }) bucket.Pour(seed, each);
            }
        });

        // Every seed's own shapes (SeedMeshes.cs): a pile of each and a ripe sprout, from the room and from inside the garden.
        shots.Scene("seeds", () =>
        {
            Vector2 clear = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the seeds");
            engine.View.JumpTo(clear);
            engine.View.Zoom = BirdZoom;
            Close();
            Vector3 At(float x, float z) => Terrain.OnGround(new Vector3(clear.X + x, 0f, clear.Y + z));
            if (!Sprout.TryPlant(At(0.9f, 0.6f), SeedType.Corn, grown: true)) throw new InvalidOperationException("the sprout would not grow");
            Advance(Step);
            AdvanceUntil(() => World.Instance.GetAllEntities<Sprout>().Any(s => s.Seed == SeedType.Corn && s.Ripeness >= 1f), 120f, "the sprout ripening");
            foreach (Food old in World.Instance.GetAllEntities<Food>().Where(f => f.Feeder == null && f.Plant == null && engine.View.Contains(f.Position)).ToList())
                World.Instance.RemoveEntity(old);    // seed left about by the scenes before
            World.Instance.FlushChanges();
            SeedType[] kinds = Seeds.All;
            for (int i = 0; i < kinds.Length; i++)
                engine.FoodSpawner.ThrowFood(At(-0.9f + 0.9f * (i % 3), i < 3 ? -0.35f : 0.6f), At(0f, 0f).Y + 1f, new() { [kinds[i]] = 4f });
            Bare(() =>
            {
                ParkMouse();
                Advance(2.5f);    // the piles land and settle
                shots.Picture("seeds");
                engine.Camera.EnterHologramView();
                FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                engine.Camera.HoloPitch = 0.5f;
                Frames(5);
                shots.Picture("seeds-inside");
                engine.Camera.LeaveHologramView();
                FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            });
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            Far();
        });

        // Big heaps of four seeds, fresh and then nearly rotted away: the grains must still cover the dark core (AddHeap).
        shots.Scene("heaps", () =>
        {
            Vector2 clear = ClearGround(3f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the heaps");
            engine.View.JumpTo(clear);
            engine.View.Zoom = BirdZoom;
            Close();
            SeedType[] kinds = { SeedType.Corn, SeedType.Millet, SeedType.Thistle, SeedType.BlueBarley };
            Bare(() =>
            {
                ParkMouse();
                foreach ((string name, float rot) in new[] { ("heaps-fresh", 0f), ("heaps-turning", 1.2f), ("heaps-rotted", 1.9f) })
                {
                    ClearSeed();
                    for (int i = 0; i < kinds.Length; i++)
                    {
                        Vector3 at = Terrain.OnGround(new Vector3(clear.X - 0.6f + 1.2f * (i % 2), 0f, clear.Y - 0.5f + i / 2));
                        World.Instance.AddEntity(new Food(at, new() { [kinds[i]] = 12f }, age: Food.SettledAge + rot * Seeds.Get(kinds[i]).SpoilTime!.Value));
                    }
                    World.Instance.FlushChanges();
                    Advance(Step);
                    shots.Picture(name);
                }
                ClearSeed();
            });
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            Far();

            // Takes away the seed on the ground in view
            void ClearSeed()
            {
                foreach (Food old in World.Instance.GetAllEntities<Food>().Where(f => f.Feeder == null && f.Plant == null && engine.View.Contains(f.Position)).ToList())
                    World.Instance.RemoveEntity(old);
                World.Instance.FlushChanges();
            }
        });

        // Every rock shape (RockShape.cs): all of them at noon, turned, at sunset and at night, then a bird sent up each one
        // by the game's own flight, from the room and from inside the garden. Fails if a bird jumps on the way or doesn't
        // end up standing on the stone. Last, as it empties its patch of garden.
        shots.Scene("rocks", () =>
        {
            Vector2 spot = ClearGround(4.5f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground for the rocks");
            float cover = engine.Weather.FairCover;
            FairCover(0f);
            engine.View.JumpTo(spot);
            engine.View.Zoom = 1.45f;
            Close();
            Advance(40f);    // the last cloud drifts off
            foreach (Entity thing in World.Instance.Entities.Where(e => e is Bird or Rock || e is Food { Feeder: null }).ToList()) World.Instance.RemoveEntity(thing);

            (string Shape, float X, float Z, float Radius)[] places =
            {
                ("round_a", -2.6f, -1.3f, 0.95f), ("round_b", -0.35f, -1.5f, 1.05f), ("blocky_a", 2.1f, -1.4f, 0.95f), ("tall_b", -2.75f, 1.0f, 0.75f),
                ("tall_a", -1.0f, 0.9f, 0.85f), ("blocky_b", 1.0f, 0.8f, 1.05f), ("cluster_a", 2.75f, 0.7f, 0.55f), ("cluster_b", 2.5f, 2.1f, 0.55f),
            };
            List<Rock> rocks = new();
            foreach (var place in places)
            {
                int look = 11 * (rocks.Count + 1);
                while (RockShape.For(place.Radius, look).Name != place.Shape) look++;
                rocks.Add(new Rock(new Vector3(spot.X + place.X, 0f, spot.Y + place.Z), place.Radius, look));
                World.Instance.AddEntity(rocks[^1]);
            }
            World.Instance.FlushChanges();

            Bare(() =>
            {
                engine.Paused = true;
                Hour(12f); Frames(60); shots.Picture("rocks");
                engine.View.Yaw += MathF.PI * 0.75f; Frames(3); shots.Picture("rocks-turned"); engine.View.Yaw -= MathF.PI * 0.75f;
                Hour(engine.Clock.Sunset - 0.15f); Frames(3); shots.Picture("rocks-sunset");
                Hour(0.5f); Frames(3); shots.Picture("rocks-night");
                Hour(12f);
                engine.Paused = false;

                List<Bird> birds = new();
                foreach (Rock rock in rocks) World.Instance.RemoveEntity(rock);
                foreach (Rock rock in rocks)    // one rock at a time, as a bird takes the nearest one
                {
                    World.Instance.AddEntity(rock);
                    birds.Add(SendUp(rock, rocks.IndexOf(rock)));
                    World.Instance.RemoveEntity(rock);
                }
                foreach (Rock rock in rocks) World.Instance.AddEntity(rock);
                World.Instance.FlushChanges();
                engine.Paused = true;
                Frames(3); shots.Picture("rocks-birds");
                engine.View.Zoom = 1f;
                engine.Camera.EnterHologramView();
                FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                engine.Camera.HoloPitch = 0.12f;
                Frames(90); shots.Picture("rocks-inside");
                engine.Camera.LeaveHologramView();
                FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
                engine.Paused = false;
                foreach (Bird bird in birds) World.Instance.RemoveEntity(bird);
            });
            foreach (Rock rock in rocks) World.Instance.RemoveEntity(rock);
            World.Instance.FlushChanges();
            engine.View.Zoom = 1f;
            engine.View.JumpTo(home);
            FairCover(cover);
            Far();

            // A bird beside the rock flies up to sleep on it. Its own mover does the flying, stepped by hand so nothing else interferes.
            Bird SendUp(Rock rock, int i)
            {
                const float MostRise = 0.45f;    // the most a bird may climb or drop in one step
                Species species = new[] { Species.Emberwing, Species.DuskDove, Species.Gildfinch, Species.Frostcrest }[i % 4];
                Bird bird;
                do bird = new Bird(species, "") { Quiet = true }; while (bird.IsHungry());    // a hungry bird would go looking for seed
                bird.UseLook(species.BuiltInLooks[0]);
                Vector3 start = rock.Position + new Vector3(MathF.Cos(i * 0.8f), 0f, MathF.Sin(i * 0.8f)) * (rock.Radius + 0.5f);
                bird.Position = new Vector3(start.X, bird.StandY(start.X, start.Z), start.Z);
                World.Instance.AddEntity(bird);
                World.Instance.FlushChanges();
                bird.Mover.StartRoost();
                if (bird.Mover.PerchRock == null) throw new InvalidOperationException($"no rock would take the bird for {rock.Shape.Name}");
                float most = 0f;
                Vector2 last = new(float.MaxValue);
                for (int step = 0; step < 300 && MathEx.Flat(bird.Position) != last; step++)
                {
                    last = MathEx.Flat(bird.Position);
                    float before = bird.Position.Y;
                    bird.Mover.UpdateWalking(Step);
                    most = MathF.Max(most, MathF.Abs(bird.Position.Y - before));
                }
                if (bird.Mover.PerchRock != rock) throw new InvalidOperationException($"the bird did not stay on {rock.Shape.Name}");
                float gap = bird.Position.Y - bird.GroundY - rock.HeightAt(bird.Position);
                if (MathF.Abs(gap) > 0.02f) throw new InvalidOperationException($"a bird stands {gap:0.00} off {rock.Shape.Name}");
                if (most > MostRise) throw new InvalidOperationException($"a bird moved {most:0.00} up or down in one step on its way up {rock.Shape.Name}");
                Console.WriteLine($"ROCK {rock.Shape.Name}: gap {gap:0.000}, biggest step {most:0.00}, {rock.Shape.Perches.Length} places to sit, room for {rock.PerchRoom}");
                bird.Pose = BirdPose.Idle;
                bird.Heading = 0.4f - 0.1f * i;
                return bird;
            }
        });

        // The shadows on the ground (GroundShadows.cs): rocks, both feeders, four birds standing and one flying low, at noon,
        // an hour before sunset, at night and from inside. Last, as it empties its patch of garden.
        shots.Scene("shadows", () =>
        {
            Vector2 spot = ClearGround(4.5f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground");
            FairCover(0f);
            engine.View.JumpTo(spot);
            engine.View.Zoom = 1.6f;
            Close();
            Advance(40f);
            foreach (Entity thing in World.Instance.Entities.Where(e => e is Bird or Rock || e is Food { Feeder: null }).ToList()) World.Instance.RemoveEntity(thing);
            World.Instance.FlushChanges();
            PlaceFeeder(FeederStyle.Tray, spot + new Vector2(1.7f, -0.9f), SeedType.Millet);
            PlaceFeeder(FeederStyle.Tube, spot + new Vector2(-1.6f, -1.3f), SeedType.Thistle);
            foreach (Entity thing in World.Instance.Entities.Where(e => e is Bird || e is Food { Feeder: null }).ToList()) World.Instance.RemoveEntity(thing);
            foreach (var (x, z, r, look) in new[] { (-2.1f, 1.0f, 0.75f, 25), (0.0f, -1.7f, 0.6f, 11), (2.3f, 1.5f, 0.35f, 7) })
                World.Instance.AddEntity(new Rock(new Vector3(spot.X + x, 0f, spot.Y + z), r, look));
            Species[] kinds = { Species.Emberwing, Species.DuskDove, Species.Gildfinch, Species.Frostcrest, Species.Emberwing };
            (float X, float Z, float Up, float Turn)[] spots = { (-0.6f, 1.3f, 0f, 0.6f), (-0.7f, 0.0f, 0f, 2.2f), (0.4f, 0.9f, 0f, 0.9f), (0.9f, 1.9f, 0f, 1.5f), (0.3f, -0.6f, 0.8f, 1.9f) };
            for (int i = 0; i < spots.Length; i++)
            {
                Bird bird = new Bird(kinds[i], "") { Quiet = true };
                bird.UseLook(kinds[i].BuiltInLooks[0]);
                Vector3 at = new(spot.X + spots[i].X, 0f, spot.Y + spots[i].Z);
                bird.Position = at with { Y = Terrain.HeightAt(at) + bird.GroundY + spots[i].Up };
                bird.Heading = spots[i].Turn;
                bird.HopPhase = MathF.PI / 2f;
                bird.Pose = spots[i].Up > 0f ? BirdPose.Fly : i == 3 ? BirdPose.Peck : BirdPose.Idle;
                World.Instance.AddEntity(bird);
            }
            World.Instance.FlushChanges();
            engine.Paused = true;
            Bare(() =>
            {
                Close();
                Hour(12f); Frames(60); shots.Picture("shadows");
                Hour(engine.Clock.Sunset - 1f); shots.Picture("shadows-sunset");
                Hour(0.5f); shots.Picture("shadows-night");
                Hour(10f);
                engine.View.Zoom = 1f;
                engine.Camera.EnterHologramView();
                FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                engine.Camera.HoloPitch = 0.3f;
                Frames(90); shots.Picture("shadows-inside");
                engine.Camera.LeaveHologramView();
                FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
                Hour(12f);
            });
            engine.Paused = false;
        });

        // The feeders (5.77.0): the three tubes and two trays at noon, close by, before sunset, at night and from inside;
        // hovered, and see-through while placing. Also checks that a tube keeps its look through a save and that the rarest look comes next.
        shots.Scene("feeders", () =>
        {
            Vector2 spot = ClearGround(4.5f, avoidFeeders: true) ?? throw new InvalidOperationException("no clear ground");
            FairCover(0f);
            engine.View.JumpTo(spot);
            Close();
            Advance(40f);
            foreach (Entity thing in World.Instance.Entities.Where(e => e is Bird or Rock or Feeder or Food).ToList()) World.Instance.RemoveEntity(thing);
            World.Instance.FlushChanges();
            Feeder Put(FeederStyle style, float x, float z, params (SeedType, float)[] seeds)
            {
                Feeder feeder = new Feeder(style) { Look = style == FeederStyle.Tube ? engine.Placer.NextLook() : 0 };
                feeder.PlaceAt(new Vector3(spot.X + x, 0f, spot.Y + z));
                World.Instance.FlushChanges();
                foreach (var (seed, amount) in seeds) { feeder.Catch(new() { [seed] = amount }); World.Instance.FlushChanges(); }
                return feeder;
            }
            Feeder tray = Put(FeederStyle.Tray, -1.6f, 1.1f, (SeedType.Millet, 3f), (SeedType.Corn, 2.5f), (SeedType.Wild, 3f));
            Put(FeederStyle.Tray, -2.3f, -1.7f, (SeedType.Thistle, 2.5f));
            Feeder first = Put(FeederStyle.Tube, 1.7f, 1.0f, (SeedType.Thistle, 3f), (SeedType.Corn, 1.7f), (SeedType.Millet, 1.7f));
            Feeder second = Put(FeederStyle.Tube, 0.2f, -1.5f, (SeedType.Millet, 2.5f));
            Feeder third = Put(FeederStyle.Tube, 2.5f, -1.5f);
            if (first.Look != 0 || second.Look != 1 || third.Look != 2 || engine.Placer.NextLook() != 0) throw new InvalidOperationException("the tubes do not take turns with their colors");
            if (Feeder.FromSave(third.ToSave(), 0).Look != 2) throw new InvalidOperationException("a tube loses its color in a save");
            Advance(6f);
            foreach (Entity thing in World.Instance.Entities.Where(e => e is Bird).ToList()) World.Instance.RemoveEntity(thing);
            World.Instance.FlushChanges();
            void Add(Species kind, Vector3 at, float turn, BirdPose pose)
            {
                Bird bird = new Bird(kind, "") { Quiet = true };
                bird.UseLook(kind.BuiltInLooks[0]);
                bird.Position = at + new Vector3(0f, bird.GroundY, 0f);
                bird.Heading = turn;
                bird.HopPhase = MathF.PI / 2f;
                bird.Pose = pose;
                World.Instance.AddEntity(bird);
            }
            Add(Species.Gildfinch, first.Position + new Vector3(first.Info.PerchRadius, first.Info.PerchHeight, 0f), -MathF.PI / 2f, BirdPose.Idle);
            Add(Species.DuskDove, tray.Position + new Vector3(0.45f, tray.Info.PerchHeight, -0.35f), -0.9f, BirdPose.Idle);
            World.Instance.FlushChanges();
            engine.Paused = true;
            Bare(() =>
            {
                void Look(string name) { Frames(2); FramesUntil(() => Input.GetTime() * 0.9 % 10.2 < 0.3, 400, "the bright band passing"); shots.Picture(name); }
                engine.View.Zoom = 1.3f; Close(); Input.SetMousePosition(5, 5); Hour(12f); Frames(60); Look("feeders-noon");
                Hour(engine.Clock.Sunset - 1f); Look("feeders-sunset");
                Hour(0.5f); Look("feeders-night");
                Hour(12f);
                engine.View.Zoom = 2.4f; engine.View.JumpTo(MathEx.Flat(tray.Position)); Look("feeders-tray");
                foreach (Feeder tube in new[] { first, second, third })
                {
                    engine.View.Zoom = 2.1f; engine.View.JumpTo(MathEx.Flat(tube.Position)); engine.Camera.Distance = 21f;
                    Look($"feeders-tube-{tube.Look}");
                }
                Close();
                engine.View.Zoom = 1f; engine.View.JumpTo(spot);
                engine.Camera.EnterHologramView();
                FramesUntil(() => engine.Camera.Immersion >= 1f && !engine.Camera.IsChangingView, 900, "the dive into the garden");
                engine.Camera.HoloPitch = -0.05f;
                Frames(90); Look("feeders-inside");
                engine.Camera.LeaveHologramView();
                FramesUntil(() => engine.Camera.Immersion <= 0f && !engine.Camera.IsChangingView, 900, "the way back out");
            });
            engine.View.Zoom = 1.6f; engine.View.JumpTo(spot); Close();
            void PointAt(Vector3 world)
            {
                Vector2 at = Raylib.GetWorldToScreen(engine.View.BoxToScene(engine.View.ToLocal(world)), engine.Camera.HologramCamera);
                Input.SetMousePosition((int)at.X, (int)at.Y);
                Frames(5);
            }
            PointAt(tray.Position + new Vector3(0f, tray.Info.SeedHeight, 0f)); shots.Picture("feeders-hover");
            engine.Placer.PickUp(first);
            World.Instance.FlushChanges();
            PointAt(new Vector3(spot.X + 0.9f, 0f, spot.Y + 1.9f)); shots.Picture("feeders-placing");
            engine.Placer.Restore(new(), null);
            ParkMouse();
            engine.Paused = false;
        });
    }
}

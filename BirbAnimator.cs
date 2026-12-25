using BirbEngine;
using Raylib_cs;

// Draw side only: turns a bird's Pose (set by BirdMover) into part motions. Nothing here changes the simulation.
// When the pose changes, the bird eases from where it was into the new pose over BlendTime.
// The sizes and speeds of each movement come from the birb's MotionStyle.
// How a motion moves each part is in BirbMotion.cs.
public partial class BirbAnimator
{
    private const float BlendTime = 0.2f;     // seconds to ease into a new pose
    private const float FlickTime = 0.45f;    // tail flick after landing

    // SQUASH AND STRETCH
    private const float HopStretch = 0.08f;       // taller at the top of each hop
    private const float HopSquash = 0.12f;        // flatter for a moment as each hop lands
    private const float LandSquash = 0.2f;        // flatter for a moment after a flight lands

    // BLINKS
    private const float BlinkTime = 0.2f;         // shuts quickly, opens a little slower
    private const float BlinkGapMin = 1.5f, BlinkGapMax = 4.5f;
    private const float DoubleBlink = 0.2f, DoubleGap = 0.12f;    // the chance of a second blink right after one, and the pause between
    private const float TurnBlink = 0.5f;         // the chance of blinking as the head starts a quick turn...
    private const float TurnSpeed = 90f;          // ...of at least this many degrees a second...
    private const float TurnRest = 0.6f;          // ...unless it blinked this recently (seconds)
    private const float SleepyBlink = 0.18f;      // the chance that a bird standing calmly blinks slowly, the eyes only partly shut
    private const float SleepyTime = 0.9f, SleepyDepth = 0.62f;

    // IDLE ACTS: now and then a standing bird fluffs up, stretches a wing, preens or scratches
    private const float IdleGapMin = 4f, IdleGapMax = 10f;
    private const float FluffTime = 1.2f, FluffAmount = 0.12f;
    private const float StretchTime = 1.4f, StretchAngle = 60f;
    private const float PreenTime = 2.4f;         // head turned back into the left shoulder, nibbling
    private const float PreenTurn = 110f;         // degrees the head turns back
    private const float PreenNibbles = 14f;       // nibble speed (radians per second)
    private const float ScratchTime = 1.6f;       // left foot up to the head, scratching fast
    private const float ScratchLift = 70f;        // degrees the left leg swings up
    private const float ScratchSpeed = 40f;       // scratch speed (radians per second)
    // How often each act is picked (shares, not chances; they needn't add up to 1)
    private const float FluffShare = 0.25f, StretchShare = 0.2f, PreenShare = 0.35f, ScratchShare = 0.2f;

    // REACTIONS (Bird.Acts.cs). Fright: how thin and tall it goes.
    private const float FrightStretch = 0.25f;     // taller and thinner
    private const float FrightSleek = 0.07f;      // feathers pressed flat
    private const float FrightHunchRate = 8f;     // out of a rain hunch this quickly (per second)
    private const float ReliefFluff = 0.16f;
    private const float DelightWag = 24f;         // degrees the tail swings each way

    // ROOSTING (asleep for the night)
    private const float RoostFluff = 0.1f;        // how puffed up
    private const float RoostSquash = 0.06f;      // how much lower and rounder it sits

    // HUNCHED IN THE RAIN (birds that aren't Rain-proud; at full rain, drizzle does a share): puffed, low, head drawn in, tail down
    private const float RainFluff = 0.07f;
    private const float RainSquash = 0.05f;
    private const float RainHeadIn = 0.035f;      // birb units the head pulls back into the shoulders
    private const float RainHeadDown = 6f;        // degrees
    private const float RainTailDown = 6f;
    private const float HunchRate = 0.6f;         // how quickly a bird hunches or straightens up (per second)

    // What the animator remembers about one bird between frames.
    private class BirdAnim
    {
        public BirdPose Pose;
        public BirbMotion From;       // where the last blend started
        public BirbMotion Shown;      // what was drawn last frame
        public float Blend = 1f;      // 0 = just changed pose, 1 = fully in it
        public float Clock;           // this bird's own animation time
        public float FlickTimer;      // also times the squash after a flight lands
        public GameRandom Chance = null!;    // its own rolls for blinking, so blinks never change what happens in the garden
        public float BlinkTimer;      // > 0 while blinking
        public float BlinkLength;     // how long this blink takes
        public float BlinkDepth;      // how far it shuts the eyes: 1 all the way
        public float NextBlink;       // seconds until the next blink
        public float SinceBlink;
        public float LastYaw;         // where the head pointed last frame, to notice a quick turn
        public bool Turning;
        public IdleAct Act;           // the idle act playing, if any
        public float ActTimer;        // > 0 while it plays
        public float NextAct;         // seconds of standing about until the next one
        public float Hunch;           // 0 standing tall, 1 fully hunched against the rain
        public bool Seen;
    }

    private enum IdleAct { None, Fluff, Stretch, Preen, Scratch }

    private readonly Dictionary<int, BirdAnim> anims = new();

    public BirbMotion Animate(Bird bird, float dt)
    {
        if (!anims.TryGetValue(bird.EntityID, out BirdAnim? a))
        {
            // A random start time keeps birds from moving in step.
            a = new BirdAnim
            {
                Pose = bird.Pose,
                Clock = Rng.Range(0f, 10f),
                Chance = new GameRandom(bird.EntityID),
                LastYaw = PoseMotion(bird.Pose, 0f, bird.PosePhase, bird.Shape.Style).HeadYaw,
                NextAct = Rng.Range(IdleGapMin, IdleGapMax),
            };
            a.NextBlink = a.Chance.Range(0f, BlinkGapMax);
            anims[bird.EntityID] = a;
        }
        a.Seen = true;
        a.Clock += dt;

        if (bird.Pose != a.Pose)
        {
            if (a.Pose == BirdPose.Fly) a.FlickTimer = FlickTime;    // just landed
            a.From = a.Shown;
            a.Pose = bird.Pose;
            a.Blend = 0f;
        }
        a.Blend = MathF.Min(1f, a.Blend + dt / BlendTime);

        MotionStyle style = bird.Shape.Style;
        BirbMotion target = PoseMotion(a.Pose, a.Clock, bird.PosePhase, style);
        a.Shown = BirbMotion.Lerp(a.From, target, MathEx.Smooth(a.Blend));

        BirbMotion shown = a.Shown;
        if (a.FlickTimer > 0f)
        {
            a.FlickTimer -= dt;
            float done = 1f - a.FlickTimer / FlickTime;
            shown.TailPitch += MathF.Sin(done * MathF.PI) * style.TailFlick;
            shown.Squash -= MathF.Sin(MathF.Min(1f, done * 2f) * MathF.PI) * LandSquash;    // squash in the first half
        }
        if (a.Pose is not (BirdPose.Roost or BirdPose.Fright)) AddBlink(a, ref shown, dt);    // asleep the eyes stay shut, in a fright wide open
        AddIdleAct(a, ref shown, dt);
        AddHunch(a, bird, ref shown, dt);
        return shown;
    }

    // In the rain a bird that minds it hunches up on the ground (not while flying, asleep or bathing), easing in and out.
    private static void AddHunch(BirdAnim a, Bird bird, ref BirbMotion m, float dt)
    {
        bool onGround = a.Pose is not (BirdPose.Fly or BirdPose.Roost or BirdPose.Bathe or BirdPose.Fright);
        float target = onGround && !bird.Nature.RainProud ? Weather.Instance.Rain : 0f;
        a.Hunch = a.Hunch < target ? MathF.Min(target, a.Hunch + HunchRate * dt) : MathF.Max(target, a.Hunch - (a.Pose == BirdPose.Fright ? FrightHunchRate : HunchRate) * dt);
        if (a.Hunch <= 0f) return;

        m.Fluff += RainFluff * a.Hunch;
        m.Squash -= RainSquash * a.Hunch;
        m.HeadForward -= RainHeadIn * a.Hunch;
        m.HeadPitch += RainHeadDown * a.Hunch;
        m.TailPitch -= RainTailDown * a.Hunch;
    }

    // Every few seconds the eyes shut for a moment, each bird on its own rhythm: sometimes twice in a row, often as the
    // head turns, and now and then slowly and only partway when it is standing calmly.
    private static void AddBlink(BirdAnim a, ref BirbMotion m, float dt)
    {
        if (dt <= 0f)    // paused: hold the lids where they are
        {
            if (a.BlinkTimer > 0f) m.EyeClose = MathF.Max(m.EyeClose, Lids(1f - a.BlinkTimer / a.BlinkLength) * a.BlinkDepth);
            return;
        }
        bool turning = MathF.Abs(m.HeadYaw - a.LastYaw) > TurnSpeed * dt;
        if (turning && !a.Turning && a.SinceBlink > TurnRest && a.Chance.Chance(TurnBlink)) a.NextBlink = 0f;
        a.Turning = turning;
        a.LastYaw = m.HeadYaw;

        if (a.BlinkTimer > 0f)
        {
            a.BlinkTimer = MathF.Max(0f, a.BlinkTimer - dt);
            m.EyeClose = MathF.Max(m.EyeClose, Lids(1f - a.BlinkTimer / a.BlinkLength) * a.BlinkDepth);
            return;
        }
        a.SinceBlink += dt;
        a.NextBlink -= dt;
        if (a.NextBlink > 0f) return;

        bool sleepy = a.Pose == BirdPose.Idle && !turning && a.Chance.Chance(SleepyBlink);
        a.BlinkLength = a.BlinkTimer = sleepy ? SleepyTime : BlinkTime;
        a.BlinkDepth = sleepy ? SleepyDepth : 1f;
        a.NextBlink = !sleepy && a.Chance.Chance(DoubleBlink) ? DoubleGap : a.Chance.Range(BlinkGapMin, BlinkGapMax);
        a.SinceBlink = 0f;
    }

    // How far shut the lids are partway through a blink (done from 0 to 1): down fast, a moment's rest, back up slower.
    private static float Lids(float done) => done < 0.35f ? MathEx.Smooth(done / 0.35f) : done < 0.48f ? 1f : 1f - MathEx.Smooth((done - 0.48f) / 0.52f);

    // While standing about (idle or looking around), a bird now and then fluffs its feathers, stretches a wing,
    // preens or scratches its head. Any other pose cuts the act short; the pose blend smooths that over.
    private static void AddIdleAct(BirdAnim a, ref BirbMotion m, float dt)
    {
        bool standing = a.Pose == BirdPose.Idle || a.Pose == BirdPose.LookAround;
        if (!standing)
        {
            a.Act = IdleAct.None;
            return;
        }

        if (a.Act == IdleAct.None)
        {
            a.NextAct -= dt;
            if (a.NextAct > 0f) return;
            a.Act = PickAct();
            a.ActTimer = ActLength(a.Act);
            a.NextAct = Rng.Range(IdleGapMin, IdleGapMax);
        }

        a.ActTimer -= dt;
        if (a.ActTimer <= 0f)
        {
            a.Act = IdleAct.None;
            return;
        }

        float length = ActLength(a.Act);
        float done = 1f - a.ActTimer / length;    // 0 at the start of the act, 1 at the end
        switch (a.Act)
        {
            case IdleAct.Fluff:
            {
                // Puff up, give a quick shiver at the fullest, settle back down
                float bump = MathF.Sin(done * MathF.PI);
                m.Fluff += bump * FluffAmount;
                m.BodyLift += MathF.Sin(a.ActTimer * 60f) * 0.01f * bump;
                break;
            }
            case IdleAct.Stretch:
            {
                // Reach the left wing out, tail lifting and head turning to match, then fold it back
                AddStretch(ref m, MathF.Sin(done * MathF.PI));
                break;
            }
            case IdleAct.Preen:
            {
                // Turn the head back over the left shoulder and down into the feathers, nibble a few times
                // (beak dips and small head jabs), the wing held a little away from the body, then turn back
                float hold = Envelope(done, 0.2f, 0.2f);
                float nibble = MathF.Abs(MathF.Sin(a.ActTimer * PreenNibbles)) * hold;
                m.HeadYaw += hold * PreenTurn;
                m.HeadPitch += hold * 30f;
                m.HeadTilt -= hold * 10f;
                m.BeakDip += nibble * 14f;
                m.HeadForward += nibble * 0.015f;
                m.WingStretch += hold * 12f;
                m.Fluff += hold * 0.04f;
                m.TailPitch -= hold * 4f;
                break;
            }
            case IdleAct.Scratch:
            {
                // Lift the left foot up and forward, tip the head down and over to meet it, scratch quickly, put it back
                float hold = Envelope(done, 0.25f, 0.2f);
                float scratch = MathF.Sin(a.ActTimer * ScratchSpeed) * hold;
                m.LegLift += hold * ScratchLift + scratch * 10f;
                m.HeadTilt -= hold * 25f + scratch * 4f;
                m.HeadPitch += hold * 15f;
                m.HeadYaw += hold * 20f;
                m.BodyPitch += hold * 6f;
                m.EyeClose = MathF.Max(m.EyeClose, hold * 0.6f);    // eyes half shut, the way birds look mid-scratch
                break;
            }
        }
    }

    // The left wing reached out, tail lifting and head turning to match. share: 0 folded, 1 all the way out.
    private static void AddStretch(ref BirbMotion m, float share)
    {
        m.WingStretch += share * StretchAngle;
        m.TailPitch += share * 10f;
        m.HeadYaw += share * 15f;
    }

    // A random idle act, by the shares at the top.
    private static IdleAct PickAct()
    {
        float roll = Rng.Range(0f, FluffShare + StretchShare + PreenShare + ScratchShare);
        if ((roll -= FluffShare) < 0f) return IdleAct.Fluff;
        if ((roll -= StretchShare) < 0f) return IdleAct.Stretch;
        if ((roll -= PreenShare) < 0f) return IdleAct.Preen;
        return IdleAct.Scratch;
    }

    // How long an idle act plays, in seconds.
    private static float ActLength(IdleAct act) => act switch
    {
        IdleAct.Fluff => FluffTime,
        IdleAct.Stretch => StretchTime,
        IdleAct.Preen => PreenTime,
        IdleAct.Scratch => ScratchTime,
        _ => 1f,
    };

    // 0 to 1 over the first `rise` share of t, holds at 1, back to 0 over the last `fall` share. Eased both ways.
    private static float Envelope(float t, float rise, float fall)
    {
        if (t < rise) return MathEx.Smooth(t / rise);
        if (t > 1f - fall) return MathEx.Smooth((1f - t) / fall);
        return 1f;
    }

    // Call once after drawing all birds: forgets birds that weren't drawn (out of view or gone).
    public void ForgetUnseen()
    {
        foreach (int id in anims.Keys.ToList())
        {
            if (!anims[id].Seen) anims.Remove(id);
            else anims[id].Seen = false;
        }
    }

    // ---------------- POSES ----------------

    // The motion a pose aims for, with no blending. time: seconds; phase: the bird's PosePhase (its hop and peck rhythm, or
    // how far through a greeting, relief or delight it is, 0 to 1).
    // Static so the Birb Designer can preview a pose without a real bird.
    public static BirbMotion PoseMotion(BirdPose pose, float time, float phase, MotionStyle style)
    {
        BirbMotion m = new BirbMotion();
        if (pose is BirdPose.Greet or BirdPose.Relief or BirdPose.Delight) phase -= MathF.Floor(phase);    // the Designer runs them over and over
        float peck = MathF.Abs(MathF.Sin(phase));    // 0 to 1 and back for each peck

        switch (pose)
        {
            case BirdPose.Idle:
                m.BodyLift = MathF.Sin(time * 2f) * 0.02f;
                m.HeadYaw = MathF.Sin(time * 0.6f) * 10f;
                m.TailPitch = MathF.Sin(time * 1.3f) * 3f;
                break;

            case BirdPose.Hop:
                // Matches BirdMover's bursts: an arc while in the air, then a rest on the ground.
                float progress = BirdMover.HopProgress(phase);
                float air = progress < BirdMover.HopAirShare ? MathF.Sin(progress / BirdMover.HopAirShare * MathF.PI) : 0f;
                m.Bounce = air * style.HopHeight;
                m.Squash = air * HopStretch - LandingBump(progress) * HopSquash;
                m.HeadForward = -air * style.HeadBob * 0.5f;    // head pulls back in the air
                m.BodyPitch = -air * 4f;
                m.LegTuck = air * 25f;
                m.TailPitch = -air * 8f;
                break;

            case BirdPose.Walk:
                // Each step is half a turn of the phase. The legs take turns swinging.
                m.LegSwing = MathF.Sin(phase) * style.StepSwing;
                m.HeadForward = HeadThrust(phase) * style.HeadBob;
                m.TailPitch = MathF.Sin(phase * 2f) * 3f;
                break;

            case BirdPose.Peck:
                m.BodyPitch = 25f;
                m.HeadPitch = 15f + peck * 40f;
                m.BeakDip = peck * 10f;
                m.TailPitch = 8f;
                break;

            case BirdPose.LookAround:
                m.HeadYaw = LookTurn(time, style.LookStep, seed: 0f) * style.LookAngle;
                m.HeadTilt = LookTurn(time, style.LookStep, seed: 50f) * style.LookAngle * 0.35f;
                m.HeadPitch = -5f;
                break;

            case BirdPose.Roost:
                // Puffed up and low, head drawn in and tipped down, eyes shut, breathing slowly
                m.Fluff = RoostFluff;
                m.Squash = -RoostSquash;
                m.HeadPitch = 18f;
                m.HeadForward = -0.04f;
                m.TailPitch = -4f;
                m.BodyLift = MathF.Sin(time * 1.2f) * 0.015f;
                m.EyeClose = 1f;
                break;

            case BirdPose.Sip:
                // One sip per turn of the phase: the head scoops down into the water (body tipping forward),
                // then comes up and tips back to swallow, the way birds drink
                float turn = phase / MathF.Tau - MathF.Floor(phase / MathF.Tau);
                float down = MathF.Sin(Math.Clamp(turn / 0.55f, 0f, 1f) * MathF.PI);
                float up = MathF.Sin(Math.Clamp((turn - 0.55f) / 0.45f, 0f, 1f) * MathF.PI);
                m.BodyPitch = 30f * down;
                m.HeadPitch = 50f * down - 30f * up;
                m.BeakDip = 8f * down;
                m.TailPitch = 8f * down - 3f * up;
                break;

            case BirdPose.Bathe:
                // Crouched low in the shallows, chest dipping, wings half open and fluttering, tail flicking
                m.Squash = -0.15f;
                m.Fluff = 0.06f;
                m.BodyPitch = 15f + MathF.Sin(phase) * 12f;
                m.HeadPitch = 10f + MathF.Sin(phase) * 15f;
                m.HeadTilt = MathF.Sin(phase * 0.5f) * 15f;
                m.WingSpread = style.WingSpread * 0.45f;
                m.WingFlap = MathF.Sin(phase * 1.7f) * style.FlapAngle * 0.4f;
                m.TailPitch = 12f + MathF.Sin(phase * 0.9f) * 10f;
                break;

            case BirdPose.ShakeOff:
                // Fluffed right up and shivering the water off: quick small shakes of the body, head and tail
                m.Fluff = 0.13f;
                m.BodyLift = MathF.Sin(time * 55f) * 0.012f;
                m.HeadYaw = MathF.Sin(time * 30f) * 12f;
                m.WingFlap = MathF.Sin(time * 40f) * 6f;
                m.TailPitch = MathF.Sin(time * 35f) * 8f;
                break;

            case BirdPose.Squabble:
                // Squaring up over seed: puffed up and leaning in, wings half open and flicking, the head jabbing forward,
                // and a little bounce on the spot
                float jab = MathF.Max(0f, MathF.Sin(time * 13f));
                m.Fluff = 0.1f;
                m.BodyPitch = 10f;
                m.HeadPitch = 5f + jab * 25f;
                m.HeadForward = jab * style.HeadBob * 0.6f;
                m.WingSpread = style.WingSpread * 0.5f;
                m.WingFlap = MathF.Sin(time * 24f) * style.FlapAngle * 0.35f;
                m.TailPitch = -10f + MathF.Sin(time * 11f) * 8f;
                m.Bounce = MathF.Max(0f, MathF.Sin(time * 9f)) * style.HopHeight * 0.4f;
                break;

            case BirdPose.Greet:
            {
                // A long wing stretch with the head up, then the tail flicks up twice
                float stretch = Envelope(Math.Clamp(phase / 0.62f, 0f, 1f), 0.3f, 0.3f);
                float flick = Math.Clamp((phase - 0.62f) / 0.38f, 0f, 1f);
                AddStretch(ref m, stretch);
                m.HeadPitch = -8f * Envelope(phase, 0.15f, 0.2f);
                m.TailPitch += MathF.Abs(MathF.Sin(flick * MathF.Tau)) * style.TailFlick;
                break;
            }

            case BirdPose.Fright:
                // Nothing here follows the time: it does not move at all
                m.Squash = FrightStretch;
                m.Fluff = -FrightSleek;
                m.BodyPitch = -8f;
                m.HeadPitch = 2f;
                m.TailPitch = -10f;
                break;

            case BirdPose.Relief:
            {
                // Shakes itself hard from head to tail, then the feathers stand out and slowly settle
                float shake = Envelope(Math.Clamp(phase / 0.55f, 0f, 1f), 0.15f, 0.35f);
                m.Fluff = Envelope(phase, 0.2f, 0.5f) * ReliefFluff;
                m.BodyLift = MathF.Sin(time * 55f) * 0.014f * shake;
                m.HeadYaw = MathF.Sin(time * 30f) * 18f * shake;
                m.HeadTilt = MathF.Sin(time * 30f + 1f) * 10f * shake;
                m.WingFlap = MathF.Sin(time * 40f) * 8f * shake;
                m.TailYaw = MathF.Sin(time * 35f) * 14f * shake;
                break;
            }

            case BirdPose.Delight:
            {
                // Two hops on the spot, head up, then the tail wags as it settles
                float hops = Math.Clamp(phase / 0.5f, 0f, 1f);
                float lift = MathF.Abs(MathF.Sin(hops * MathF.Tau));
                float wag = Envelope(Math.Clamp((phase - 0.4f) / 0.6f, 0f, 1f), 0.15f, 0.3f);
                m.Bounce = lift * style.HopHeight;
                m.Squash = lift * HopStretch;
                m.LegTuck = lift * 25f;
                m.HeadPitch = -10f * Envelope(phase, 0.15f, 0.2f);
                m.HeadTilt = MathF.Sin(phase * MathF.Tau * 2f) * 8f;
                m.TailPitch = 10f * wag;
                m.TailYaw = MathF.Sin(phase * MathF.Tau * 5f) * DelightWag * wag;
                break;
            }

            case BirdPose.Fly:
                m.WingSpread = style.WingSpread;
                m.WingFlap = MathF.Sin(time * style.FlapSpeed) * style.FlapAngle;
                m.LegTuck = 70f;
                m.BodyPitch = -8f;
                m.TailPitch = 5f;
                break;
        }
        return m;
    }

    // 0 to 1 and back over the moment just after a hop touches down, for the landing squash.
    private static float LandingBump(float progress)
    {
        const float Share = 0.12f;    // share of each hop spent squashed
        float t = (progress - BirdMover.HopAirShare) / Share;
        return t > 0f && t < 1f ? MathF.Sin(t * MathF.PI) : 0f;
    }

    // The pigeon head bob, -1 (back) to 1 (forward), once per step. The head snaps forward quickly,
    // then holds still in the air while the body walks under it, which looks like a slow slide back.
    private static float HeadThrust(float phase)
    {
        const float SnapShare = 0.25f;    // share of each step spent snapping forward
        float t = BirdMover.HopProgress(phase);
        if (t < SnapShare) return float.Lerp(-1f, 1f, MathEx.Smooth(t / SnapShare));
        return float.Lerp(1f, -1f, (t - SnapShare) / (1f - SnapShare));
    }

    // Birds look around in quick snaps, not smooth sweeps: every lookStep seconds a new direction
    // from -1 to 1 is picked, and the head turns to it over the first 0.15 seconds.
    private static float LookTurn(float time, float lookStep, float seed)
    {
        float steps = time / lookStep;
        float n = MathF.Floor(steps);
        float secondsIn = (steps - n) * lookStep;
        float t = MathEx.Smooth(MathF.Min(1f, secondsIn / 0.15f));
        return float.Lerp(Random01(n - 1f + seed), Random01(n + seed), t) * 2f - 1f;
    }

    // The same "random" 0..1 number every time for the same n, so a look direction holds still.
    private static float Random01(float n)
    {
        float x = MathF.Sin(n * 12.9898f) * 43758.5453f;
        return x - MathF.Floor(x);
    }
}

// The Birb Cube's power: off, starting up, on, or shutting down. Pressing the power button on the control deck flips it (see GameEngine).
// Like a real projector it takes a moment to start: the lens behind the logo lights first, then the beams
// sputter on, then the cube rises up out of its floor. Shutting down runs the same steps backward, faster.
// Off means off: the garden inside only lives while GardenRuns, from the moment the cube starts to rise until the
// button is pressed again. Off, it stands still and is silent (GameEngine.GardenPaused, Sounds.Update).
// This holds state only. Pedestal, FieldEdges, HologramRenderer and Sounds read the levels.
public class Projector
{
    public bool IsOn { get; private set; }    // starts off; the player switches it on
    public bool LogoHovered;                  // set by GameEngine, so the logo can hint that it's a button

    // START-UP TIMING (seconds into the start-up): each level eases from 0 to 1 between its two times
    private const float LensStart = 0f, LensEnd = 0.6f;
    private const float BeamStart = 0.5f, BeamEnd = 1.5f;
    private const float CubeStart = 1.3f, CubeEnd = 3.2f;
    private const float ShutDownSpeed = 3.5f;    // shutting down runs this many times faster than starting
    private const float FlickerStep = 0.05f;     // how often the sputtering beams pick a new brightness

    // POWER BUTTON TAP: the logo plate dips in, holds a moment, then springs back out
    private const float PushIn = 0.04f, PushHold = 0.05f, PushOut = 0.16f;

    private float progress;    // seconds into the start-up, 0 to CubeEnd
    private float flicker = 1f, flickerTimer;
    private float pressAge = PushIn + PushHold + PushOut;    // seconds since the button was last pressed; starts at rest

    // Set only by GameEngine.WarmUp at start-up: every level reads as fully up, so one hidden frame draws the
    // whole hologram and the graphics driver does its first-use work then, not on the player's first click.
    public bool Warming;

    private float lens, beams, cube;
    public float Lens => Warming ? 1f : lens;      // the lens, the logo, the readouts and LEDs, and the hum
    public float Beams => Warming ? 1f : beams;    // the beams and the pyramid of light
    public float Cube => Warming ? 1f : cube;      // how much of the cube has risen: 0 none, 1 all of it
    public float ButtonPush { get; private set; }    // how far the power button is pushed in: 0 at rest, 1 all the way

    public bool Showing => Cube > 0f;            // anything of the hologram to draw
    public bool GardenRuns => IsOn && Cube > 0f; // the birds, the clock and the weather only move on while this is true
    public bool Ready => IsOn && Cube >= 1f;     // fully up, so the box takes clicks

    // soundDelay: seconds before the whir starts, so a button click can be heard first.
    public void Toggle(float soundDelay = 0f)
    {
        IsOn = !IsOn;
        Sounds.PlayProjector(IsOn, soundDelay);
    }

    public void TurnOn()
    {
        if (!IsOn) Toggle();
    }

    // The player pressing the power button (the logo): it dips in with a click, then the power flips.
    public void PressButton()
    {
        pressAge = 0f;
        Sounds.PlayPowerClick();
        Toggle(Sounds.PowerClickLead);
    }

    // Moves along the start-up (or back down it) and works out each level, and the button's tap.
    public void Update(float dt)
    {
        progress = IsOn ? MathF.Min(CubeEnd, progress + dt) : MathF.Max(0f, progress - dt * ShutDownSpeed);

        pressAge = MathF.Min(pressAge + dt, PushIn + PushHold + PushOut);
        ButtonPush = ButtonPushAt(pressAge);

        flickerTimer -= dt;
        if (flickerTimer <= 0f)
        {
            flicker = Rng.Loose.Range(0.25f, 1f);
            flickerTimer = FlickerStep;
        }

        lens = Stage(LensStart, LensEnd);
        float beamLevel = Stage(BeamStart, BeamEnd);
        beams = IsOn && beamLevel < 1f ? beamLevel * flicker : beamLevel;    // they only sputter while catching
        cube = Stage(CubeStart, CubeEnd);
    }

    // How far in the button is this long after a press: quickly in, a short hold, then easing back out.
    private static float ButtonPushAt(float age)
    {
        if (age < PushIn) return age / PushIn;
        if (age < PushIn + PushHold) return 1f;
        float t = Math.Clamp((age - PushIn - PushHold) / PushOut, 0f, 1f);
        return 1f - MathEx.Smooth(t);
    }

    // 0 before start, 1 after end, easing in and out between.
    private float Stage(float start, float end)
    {
        float t = Math.Clamp((progress - start) / (end - start), 0f, 1f);
        return MathEx.Smooth(t);
    }
}

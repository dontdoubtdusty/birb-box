using System.Numerics;
using Raylib_cs;

// The set on the table beside the pedestal: the radio or the TV, one at a time (Esc menu, Settings).
// GameEngine drives whichever is out through this, so input, hands, drawing and the room's light don't care which it is.
public interface ITableSet
{
    // True while the mouse is over the set or holding one of its controls, so it doesn't reach the hologram.
    bool UsingMouse { get; }

    // How loud the set is right now (0 to 1); the forest and the creek step back behind it.
    float Heard { get; }

    // The soft shadow under it on the table: middle, and the radius where it starts to fade.
    Vector3 ShadowCenter { get; }
    float ShadowRadius { get; }

    // Every frame, even while the Esc menu is open (ducked). observer: how far into the Hologram View (0 to 1).
    void Update(float dt, bool ducked, float observer);

    // Mouse input. ray: from the camera through the mouse, in room space. blocked: something else has the mouse.
    void HandleInput(Ray ray, bool blocked);

    // Where a hand should go for the control under the mouse (see Radio.HandTarget). False when none.
    bool HandTarget(out Vector3 point, out Vector3 facing, out bool isKnob, out bool holding, out float twist);

    // Put away: switch off and let go of anything open.
    void SwitchOff();

    // Draws into its own textures, before the frame's 3D passes start (the TV's screen). Nothing for the radio.
    void PrepareDraw();

    // The light it throws on the room this frame (Backdrop.SetScreenLight), set before the room is drawn.
    void LightRoom(Backdrop backdrop);

    // The solid parts, lit by the room; called from Backdrop.Draw.
    void Draw(Backdrop backdrop);

    // Soft glow, in Backdrop's see-through additive pass.
    void DrawGlow();

    // The hover tag, 2D, over everything.
    void DrawLabel(Camera3D camera, Color accent);
}

// Which set is on the table. Saved in the settings file.
public enum TableSetKind
{
    Radio,
    Tv,
}

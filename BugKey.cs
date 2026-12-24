using System.Numerics;
using System.Runtime.InteropServices;
using BirbEngine;
using Raylib_cs;

// The bug report key (F8, Birb Engine BugReport): a picture, a one-line note, copies of the save and settings, the Bird
// Log and the last minute of input go into a folder under bugs\ beside the save. This file says what Birb Cube adds:
// the state lines, mostly about the mouse (where the game and Windows each think it is, what blocks it, what it is on),
// because the "no hand on the power button after Alt+Tab" bug needs exactly those. Reads only; it changes nothing.
public static class BugKey
{
    private static List<string> atPress = new();    // the state when F8 was pressed, before the mouse moves on

    public static BugReport Make(GameEngine engine) => new(new BugReportOptions
    {
        Folder = Path.GetDirectoryName(SaveGame.FilePath) ?? AppContext.BaseDirectory,
        App = "Birb Cube",
        Version = GameEngine.Version.Replace("Birb Cube ", ""),
        SaveFiles = () => new[] { SaveGame.FilePath, Settings.FilePath },    // as last saved: a report never writes the save
        LogTail = () => EventLog.Entries,
        Seed = () => Rng.Seed.ToString(),
        State = () => atPress,
        Pause = opened => { if (opened) atPress = Lines(engine); },
    });

    // Each part on its own, so one that fails still leaves the others in the report.
    private static List<string> Lines(GameEngine engine)
    {
        List<string> lines = new();
        foreach (Func<string> part in new Func<string>[]
        {
            Window, () => Pointer(), () => Blockers(engine), () => Targets(engine), () => View(engine), () => World(engine),
        })
        {
            try { lines.Add(part()); }
            catch (Exception e) { lines.Add($"(could not be read: {e.Message})"); }
        }
        return lines;
    }

    // The window as Raylib sees it. Screen and render size should match, or pointing lands in the wrong place.
    private static string Window()
    {
        Vector2 at = Raylib.GetWindowPosition();
        int monitor = Raylib.GetCurrentMonitor();
        return $"window: screen {Raylib.GetScreenWidth()}x{Raylib.GetScreenHeight()}, render {Raylib.GetRenderWidth()}x{Raylib.GetRenderHeight()}, " +
               $"at {at.X:0},{at.Y:0}, monitor {monitor} {Raylib.GetMonitorWidth(monitor)}x{Raylib.GetMonitorHeight(monitor)}, " +
               $"scale {Raylib.GetWindowScaleDPI().X:0.##}, fullscreen {GameEngine.Instance.Window.IsFullscreen} (true {GameEngine.Instance.Window.TrueFullscreen}), " +
               $"focused {Raylib.IsWindowFocused()}, minimized {Raylib.IsWindowMinimized()}, text size scale {UiSpace.Scale:0.##}";
    }

    // The game's pointer and Windows' own, both in window pixels: they differ when the game has lost track of the mouse.
    private static string Pointer()
    {
        Vector2 game = Input.GetMousePosition(), raylib = Raylib.GetMousePosition(), window = Raylib.GetWindowPosition();
        string windows = GetCursorPos(out ScreenPoint p) ? $"{p.X - window.X:0},{p.Y - window.Y:0}" : "unknown";
        return $"pointer: game {game.X:0},{game.Y:0}, raylib {raylib.X:0},{raylib.Y:0}, Windows {windows}, " +
               $"on the window {Raylib.IsCursorOnScreen()}, left button down {Input.IsMouseButtonDown(MouseButton.Left)}";
    }

    // Everything that can keep the mouse from the room (the same list as GameEngine.ReadInput and UpdateRoomControls).
    private static string Blockers(GameEngine engine)
    {
        ImGuiNET.ImGuiIOPtr io = ImGuiNET.ImGui.GetIO();
        return $"blocked by: ImGui {io.WantCaptureMouse}, tip {engine.Tips.Covers(UiSpace.Mouse)}, card {engine.Hud.IsMouseOver(engine)}, " +
               $"side columns {engine.Sides.IsMouseOver()}, price tag {engine.Tag.IsMouseOver(engine.Store)}, ledger {engine.Ledger.IsMouseOver()}, " +
               $"radio or TV {engine.TableSet.UsingMouse}, room hidden {engine.Camera.RoomHidden}, menu {engine.Menu.IsOpen}, " +
               $"ImGui keyboard {io.WantCaptureKeyboard}, ring turning {engine.Camera.IsTurning}, holding {engine.Camera.IsHolding}";
    }

    // Whether the ray through the pointer hits the power button and the rocker, and what the hands are doing.
    private static string Targets(GameEngine engine)
    {
        Ray ray = engine.Mouse.RayInRoom();
        Vector2 button = Raylib.GetWorldToScreen(ControlDeck.PowerFace(out _), engine.Camera.Camera);
        return $"pointing at: power button {ControlDeck.RayHitsPower(ray)} (counted as hovered {engine.Projector.LogoHovered}, it is at {button.X:0},{button.Y:0}), " +
               $"rocker {Rocker.RayHits(ray, out _)}, ray from {ray.Position:0.00} toward {ray.Direction:0.000}; hands: {engine.Hands.Describe()}";
    }

    private static string View(GameEngine engine)
    {
        HoloCamera camera = engine.Camera;
        return $"box: on {engine.Projector.IsOn}, cube {engine.Projector.Cube:0.00}, showing {engine.Mode.Showing}, Hologram View {camera.InHologramView} ({camera.Immersion:0.00}), " +
               $"camera {camera.Camera.Position:0.00} looking at {camera.Camera.Target:0.00}, distance {camera.Distance:0.0}, view centre {engine.View.Center:0.00}, zoom {engine.View.Zoom:0.00}, turned {engine.View.Yaw:0.00}";
    }

    private static string World(GameEngine engine)
    {
        return $"world: day {engine.Clock.Days:0.00}, hour {engine.Clock.Hour:0.0}, birds {engine.World.GetAllEntities<Bird>().Count()}, " +
               $"paused {engine.Paused}, speed {engine.SimSpeed:0.##}, on the table {engine.OnTable}, running for {Raylib.GetTime():0} s";
    }

    // Windows' own idea of where the pointer is, in screen pixels.
    private struct ScreenPoint { public int X, Y; }
    [DllImport("user32.dll")]
    private static extern bool GetCursorPos(out ScreenPoint point);
}

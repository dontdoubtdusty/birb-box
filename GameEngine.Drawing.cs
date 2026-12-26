using Raylib_cs;
using rlImGui_cs;
using BirbEngine;

// Draws the frame, a partial class with GameEngine.cs: the room and hologram (HologramRenderer), then the panels, tips and
// menus over them. Changes nothing in the simulation. Also the update and draw steps the tool runs call.
public partial class GameEngine
{
    // ---------------- DRAW (no simulation changes) ----------------

    // Tool runs (WikiShots, SmokeTest) step the game themselves: one update with a set step, or one drawn frame.
    // HideUi leaves out the side columns, panels and windows, so a picture shows only the room and the hologram.
    // ShotUpdate reads the next scripted input frame first. PlayFrame is a whole frame for record and replay, which
    // read the input frame themselves (InputRuns).
    internal void ShotUpdate(float dt)
    {
        Input.NextFrame();
        Update(dt);
    }
    internal void ShotDraw() => Draw();
    internal void PlayFrame(float dt)
    {
        Update(dt);
        Draw();
    }
    public bool HideUi;

    private void Draw()
    {
        drawClock.Restart();
        drawPhases.Begin();
        Raylib.BeginDrawing();
            Color accent = Palette.ToColor(Renderer.HoloColor);
            TableSet.PrepareDraw();    // the TV paints its screen before the 3D passes
            drawPhases.Mark("TV screen");
            Renderer.Draw(Camera, View, Mode, Store, SelectedBird, HoveredBird, Designer, TableSet, Projector, Hands, Rocker);
            drawPhases.Mark("renderer");
            if (!HideUi) DrawPanels(accent);
            else Tips.Close();
            ColorFilter.Apply();    // the colorblind aid, over everything drawn (Esc > Accessibility)
            UiSpace.Begin();    // grows with the player's text size, like the side panels
            Tofu.Draw();        // its tag, the note box, and the picture of the last tofu frame
            if (!HideUi && !Tofu.IsOpen && !bugs.IsOpen) Checks.Draw();    // the checklist, or its corner card
            UiSpace.End();
            bugs.Draw();        // the F8 note box; takes its picture first, so nothing covers the frame
            drawPhases.Mark("colorblind aid");
            drawPhases.Finish();

            // Measured before EndDrawing, which waits for the screen to be ready.
            float ms = (float)drawClock.Elapsed.TotalMilliseconds;
            rawDrawMs = ms;
            DrawMs += (ms - DrawMs) * 0.05f;
            DrawStats.EndFrame();
            LoadingScreen.DrawOver();    // while it is up, and as it fades off the room

            Window.TakeRequestedScreenshot();
            Clips.Draw();    // last: takes this frame for a clip, then shows its red dot, which is not in the clip
        Raylib.EndDrawing();
    }

    // The tips the panels asked for this frame, over them (Birb Engine NestedTips: links lock after a second, or at once
    // on a middle click). None while the Esc menu or the Designer is open.
    private void DrawTips(Color accent)
    {
        if (Menu.IsOpen || Designer.IsOpen)
        {
            Tips.Close();
            return;
        }
        Glossary.SetAccent(Tips, accent);
        Rectangle bounds = new Rectangle(0, 0, UiSpace.ScreenWidth, UiSpace.ScreenHeight);
        Tips.Update(UiSpace.Mouse, Input.GetFrameTime(), bounds, Input.IsMouseButtonPressed(MouseButton.Middle));
        Tips.Draw();
    }

    // A part of a panel whose tip (Glossary key) opens beside it while the mouse rests on it, unless a tip covers it.
    // Panels call it as they draw, in UiSpace.
    public void TipArea(Rectangle area, string key)
    {
        TipAreas.Add((area, key));
        if (Raylib.CheckCollisionPointRec(UiSpace.Mouse, area) && !Tips.Covers(UiSpace.Mouse)) Tips.Source(key, area);
    }

    // The 2D layer over the room: side columns, HUD, map, bucket, store panels, ImGui windows and the Esc menu.
    private void DrawPanels(Color accent)
    {
        TipAreas.Clear();
        Title.Draw(Camera.Camera, accent);
        UiSpace.Begin();    // the columns, HUD, map and bucket, grown with the player's text size (SidePanels.Layout)
            FeederGauge.Draw(this, accent);    // first, so the columns cover it
            Sides.Draw(this, accent);
            Hud.Draw(this, accent);
            Map.Draw(this, accent);
            Bucket.Draw(accent);
            DrawTips(accent);
        UiSpace.End();
        Tag.Draw(Store, Camera.HologramCamera, accent);    // the tag's string runs to an item in the hologram
        Ledger.Draw(Store, Camera.HologramCamera, accent);    // and the ledger's to the book
        TableSet.DrawLabel(Camera.Camera, accent);
        UiSpace.Begin();
            if (!Menu.IsOpen && !Designer.IsOpen) ClickNotes.Draw(accent);    // after the tag and ledger, so neither covers it
        UiSpace.End();
        drawPhases.Mark("panels");

        ImGuiHost.Begin();    // fed from Birb Engine Input, so a replay drives the ImGui windows too
            // Not under the checklist either: ImGui reads the mouse itself, so its windows would take the list's clicks
            if (!Menu.IsOpen && !Designer.IsOpen && !Checks.IsOpen) UI.Draw(this);
            if (!Menu.IsOpen && !Designer.IsOpen && !Checks.IsOpen && OnTable == TableSetKind.Radio) Radio.Finder.Draw();    // the station finder, opened from the radio's dial
            if (!Menu.IsOpen) Designer.DrawWindow(this);
        ImGuiHost.End();
        drawPhases.Mark("ImGui");
        Menu.Draw(this, accent);
        drawPhases.Mark("menu");
    }
}

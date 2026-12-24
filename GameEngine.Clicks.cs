using Raylib_cs;
using BirbEngine;

// What a click in the box does, a partial class with GameEngine.cs: the logo and the rocker, the store's shelves, and on the
// birds' floor setting down a feeder, picking up a feather, or selecting a bird or feeder.
public partial class GameEngine
{
    // Clicks and pouring: carrying a feeder, pressing the logo or the rocker, the store's shelves,
    // and clicking or pouring seed on the birds' floor.
    private void UpdateBoxClicks(float dt, FrameInput input)
    {
        Placer.Update(input.BirdsShowing);
        PlacingSpot = Placer.Carried != null && input.BirdsShowing && !input.MouseBlocked && !input.MouseOverRocker ? Mouse.FloorPoint() : null;
        bool pointing = Placer.Carried == null && input.BirdsShowing && !input.MouseBlocked && !input.MouseOverRocker && !Mode.InStore;
        Ray pointRay = Mouse.RayInBox();
        Renderer.HoveredFeather = pointing ? Mouse.PickFeather(pointRay) : null;    // lifts under the mouse (WorldDrawer.DrawFeathers)
        // The feeder a click would select: not while pouring, and not when a feather or bird is in front (they win the click)
        bool feederFree = pointing && !Pour.IsPouring && Renderer.HoveredFeather == null && Mouse.PickBird(pointRay) == null;
        Renderer.HoveredFeeder = feederFree ? Mouse.PickFeeder(pointRay) : null;    // drawn lighter (WorldDrawer.DrawFeeders)
        bool overClickable = Renderer.HoveredFeather != null || Renderer.HoveredFeeder != null;
        if (overClickable != featherCursorOn) Raylib.SetMouseCursor(overClickable ? MouseCursor.PointingHand : MouseCursor.Default);    // only on change, so ImGui keeps its own cursors
        featherCursorOn = overClickable;

        if (Camera.ClickedThisFrame && !input.MouseBlocked)
        {
            if (input.MouseOverLogo)
            {
                Projector.PressButton();
                Hands.Tap(HandSide.Right);
            }
            else if (input.RockerHalf != null)
            {
                Hands.Tap(HandSide.Right);
                PressRocker(input.RockerHalf.Value, input.BoxReady);
            }
            else if (input.InStore && input.BoxReady) ClickInStore();
            else if (input.BirdsShowing && !input.DoubleClickFollowed) HandleClick();    // the double-click's second click already picked its bird
        }
        bool pourBlocked = input.MouseBlocked || !input.BirdsShowing || input.MouseOverRocker;
        Pour.Update(dt, pourBlocked, Mouse, Bucket.Bucket, FoodSpawner, View);
    }

    // On a double-click, the bird under the mouse (if any) is selected and followed. Not while carrying a feeder.
    private bool FollowBirdOnDoubleClick()
    {
        if (!Camera.DoubleClickedThisFrame || Placer.Carried != null) return false;

        Bird? bird = Mouse.PickBird(Mouse.RayInBox());
        if (bird == null) return false;
        SelectedBird = bird;
        FollowedBird = bird;
        return true;
    }

    // In the store, clicking a jar, sack or feeder hangs its price tag where you clicked; the ledger on the counter opens
    // the feather swap, and the signpost's arrows swap which seeds are in the stalls.
    // Clicking anything else just closes an open tag or ledger; only the rocker leaves the store.
    private void ClickInStore()
    {
        ShelfItem? hit = Store.HoveredItem;
        switch (hit?.Kind)
        {
            case null:
                Store.SelectedItem = null;
                Ledger.Close();
                break;
            case ItemKind.Ledger:
                Store.SelectedItem = null;
                Ledger.Open(Input.GetMousePosition());
                break;
            case ItemKind.PageBack:
                Store.TurnPage(-1);
                break;
            case ItemKind.PageNext:
                Store.TurnPage(1);
                break;
            default:
                Ledger.Close();
                Store.SelectedItem = hit;
                Tag.HangAt(Input.GetMousePosition());
                break;
        }
    }

    // A click sets down a carried feeder. Otherwise it picks up a feather, selects a bird, or selects a feeder
    // (its card has a Move button). Clicking empty floor deselects.
    private void HandleClick()
    {
        if (Placer.Carried != null)
        {
            if (PlacingSpot != null) Placer.TryPlace(View.ToWorld(PlacingSpot.Value));
            return;
        }

        Ray ray = Mouse.RayInBox();

        Feather? hitFeather = Mouse.PickFeather(ray);
        if (hitFeather != null)
        {
            hitFeather.Collect();
            return;
        }

        Bird? hitBird = Mouse.PickBird(ray);
        if (hitBird != null)
        {
            SelectedBird = hitBird;
            hitBird.Call();
            return;
        }

        Feeder? hitFeeder = Mouse.PickFeeder(ray);
        if (hitFeeder != null)
        {
            SelectedFeeder = hitFeeder;
            return;
        }

        SelectedBird = null;
        SelectedFeeder = null;
    }
}

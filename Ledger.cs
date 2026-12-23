using BirbEngine;
using System.Numerics;
using Raylib_cs;

// The shopkeeper's ledger: click the book on the counter and a panel opens where you swap feathers between
// neighbouring tiers: FeatherPurse.ExchangeRate of a tier for one of the next tier up, or one for that many of the tier
// below. Pick a trade from the list (only tiers you have collected are offered), then press Trade. It stays until you
// close it or click something else in the store.
// Like the price tag it is a stand-in for something in the room; the book itself is on the counter (StoreRenderer).
// This class holds the panel's state, places it and handles its clicks; Draw only draws.
public class Ledger
{
    private const int Width = 360, Pad = 10;
    private const int RowHeight = 26, MaxRows = 8;
    private const int HeaderHeight = 76, FooterHeight = 46;
    private const int ButtonHeight = 26, ButtonGap = 6;
    private const int SmallText = 12, BigText = 20, RowText = 14;

    // One trade on offer: this many of one tier for this many of another.
    private readonly record struct Offer(FeatherTier Give, int GiveCount, FeatherTier Get, int GetCount);

    public bool IsOpen { get; private set; }

    private Offer? picked;
    private Vector2 anchor;                    // where the panel hangs: to the right of where the book was clicked
    private int scroll;                        // the first row shown, when there are more trades than fit

    private Rectangle rect, tradeRect, closeRect, listRect;

    // Opens the panel near the click and starts a fresh trade.
    public void Open(Vector2 point)
    {
        IsOpen = true;
        anchor = point;
        picked = null;
        scroll = 0;
        Layout();
    }

    public void Close()
    {
        IsOpen = false;
    }

    public bool IsMouseOver()
    {
        return IsOpen && Raylib.CheckCollisionPointRec(Input.GetMousePosition(), rect);
    }

    // Every trade between neighbouring collected tiers, both ways, lowest tier first.
    private static List<Offer> Offers()
    {
        FeatherPurse purse = GameEngine.Instance.Feathers;
        List<Offer> offers = new();
        foreach (FeatherTier give in purse.Collected())
        {
            foreach (FeatherTier get in purse.Collected())
            {
                if (FeatherPurse.TradeBetween(give, get) is (int takes, int receives)) offers.Add(new Offer(give, takes, get, receives));
            }
        }
        return offers;
    }

    private static bool CanAfford(Offer offer) => GameEngine.Instance.Feathers.CountOf(offer.Give) >= offer.GiveCount;

    // Works out where everything is, for the number of trades on offer. Called before every click and draw.
    private void Layout()
    {
        int rows = Math.Clamp(Offers().Count, 1, MaxRows);
        int height = HeaderHeight + rows * RowHeight + FooterHeight;

        float x = Math.Clamp(anchor.X + 24, 8, Raylib.GetScreenWidth() - Width - 8);
        float y = Math.Clamp(anchor.Y - height / 2f, 8, Raylib.GetScreenHeight() - height - 8);
        rect = new Rectangle(x, y, Width, height);
        listRect = new Rectangle(x + Pad, y + HeaderHeight, Width - Pad * 2, rows * RowHeight);

        float buttonWidth = (Width - Pad * 2 - ButtonGap) / 2f;
        float buttonY = y + height - Pad - ButtonHeight;
        tradeRect = new Rectangle(x + Pad, buttonY, buttonWidth, ButtonHeight);
        closeRect = new Rectangle(x + Pad + buttonWidth + ButtonGap, buttonY, buttonWidth, ButtonHeight);
    }

    // ---------------- UPDATE (no drawing) ----------------

    public void Update(SeedStore store)
    {
        if (!IsOpen) return;
        Layout();

        List<Offer> offers = Offers();
        if (IsMouseOver() && offers.Count > MaxRows)
        {
            scroll = Math.Clamp(scroll - (int)Input.GetMouseWheelMove(), 0, offers.Count - MaxRows);
        }
        if (!Input.IsMouseButtonPressed(MouseButton.Left)) return;

        Vector2 mouse = Input.GetMousePosition();
        if (Raylib.CheckCollisionPointRec(mouse, closeRect))
        {
            Close();
        }
        else if (Raylib.CheckCollisionPointRec(mouse, tradeRect))
        {
            Trade(store);
        }
        else if (Raylib.CheckCollisionPointRec(mouse, listRect))
        {
            int index = scroll + (int)((mouse.Y - listRect.Y) / RowHeight);
            if (index >= 0 && index < offers.Count && CanAfford(offers[index])) picked = offers[index];
        }
    }

    // A trade row's rectangle on screen, as last laid out (the shots run clicks it).
    public Rectangle RowRect(int row) => new Rectangle(listRect.X, listRect.Y + row * RowHeight, listRect.Width, RowHeight - 2);

    private bool CanTrade() => picked is Offer offer && CanAfford(offer);

    // Swaps the feathers, tells the log, and makes the keeper happy.
    private void Trade(SeedStore store)
    {
        if (picked is not Offer offer || !CanTrade()) return;
        if (!GameEngine.Instance.Feathers.Exchange(offer.Give, offer.Get)) return;

        EventLog.Add($"Traded {offer.GiveCount} {offer.Give.FeatherName}{Plural(offer.GiveCount)} for {offer.GetCount} {offer.Get.FeatherName}{Plural(offer.GetCount)}.");
        store.Keeper.Celebrate();
        if (!CanAfford(offer)) picked = null;
    }

    private static string Plural(int count) => count == 1 ? "" : "s";

    // ---------------- DRAW (no simulation changes) ----------------

    public void Draw(SeedStore store, Camera3D camera, Color accent)
    {
        if (!IsOpen) return;
        Layout();

        FeatherPurse purse = GameEngine.Instance.Feathers;
        List<Offer> offers = Offers();
        int x = (int)rect.X, y = (int)rect.Y;

        // The string runs from the book on the counter to the panel's hole
        Vector2 bookOnScreen = Raylib.GetWorldToScreen(store.ToScene(store.LedgerBook.Center), camera);
        Vector2 hole = new Vector2(x + 14, y + 14);
        Raylib.DrawLineEx(bookOnScreen, hole, 1.5f, Raylib.Fade(accent, 0.7f));
        Raylib.DrawCircleV(bookOnScreen, 3f, accent);

        UiDraw.Panel(rect, accent, Palette.CardFill);
        Raylib.DrawCircleV(hole, 5f, Palette.PanelDark);
        Raylib.DrawCircleLinesV(hole, 5f, accent);

        UiText.Draw("THE LEDGER", x + 26, y + Pad, SmallText, accent);
        UiText.Draw("Trade feathers", x + Pad, y + Pad + 18, BigText, Palette.BrassLight);
        UiText.Draw($"{FeatherPurse.ExchangeRate} of a tier for 1 of the next up, or 1 for {FeatherPurse.ExchangeRate} down.", x + Pad, y + Pad + 44, SmallText, Palette.DimText);

        if (offers.Count == 0)
        {
            string line = purse.CollectedCount == 0 ? "You hold no feathers yet." : "Collect a second tier of feather to trade.";
            UiText.Draw(line, x + Pad, y + HeaderHeight + 4, RowText, Palette.DimText);
        }
        else
        {
            DrawList(offers, accent);
        }

        DrawAction(tradeRect, "Trade", CanTrade(), accent);
        UiDraw.Button(closeRect, "Close", accent);
    }

    // The trades on offer: a dot in the tier it gives, then "3 Common Feathers  >  1 Uncommon Feather", dimmed if you can't afford it.
    private void DrawList(List<Offer> offers, Color accent)
    {
        Vector2 mouse = Input.GetMousePosition();
        int shown = Math.Min(MaxRows, offers.Count);
        for (int row = 0; row < shown; row++)
        {
            Offer offer = offers[scroll + row];
            Rectangle r = new Rectangle(listRect.X, listRect.Y + row * RowHeight, listRect.Width, RowHeight - 2);

            bool usable = CanAfford(offer);
            if (picked is Offer chosen && chosen == offer) Raylib.DrawRectangleRec(r, Raylib.Fade(accent, 0.35f));
            else if (usable && Raylib.CheckCollisionPointRec(mouse, r)) Raylib.DrawRectangleRec(r, Raylib.Fade(accent, 0.18f));

            float fade = usable ? 1f : 0.4f;    // the dot only; the words stay readable when you can't afford it
            Raylib.DrawCircleV(new Vector2(r.X + 11, r.Y + r.Height / 2f), 5f, Raylib.Fade(offer.Give.Color, fade));
            string text = $"{offer.GiveCount} {offer.Give.Name}  >  {offer.GetCount} {offer.Get.Name}";
            UiText.Draw(text, (int)r.X + 24, (int)r.Y + 4, RowText, usable ? Palette.Text : Palette.FaintText);

            string held = $"have {GameEngine.Instance.Feathers.CountOf(offer.Give)}";
            int heldWidth = UiText.Measure(held, SmallText);
            UiText.Draw(held, (int)(r.X + r.Width - heldWidth - 6), (int)r.Y + 6, SmallText, usable ? Palette.DimText : Palette.FaintText);
        }
    }

    // A flat button that dims when it can't be used.
    private static void DrawAction(Rectangle r, string label, bool enabled, Color accent)
    {
        if (enabled)
        {
            UiDraw.Button(r, label, accent);
            return;
        }
        Raylib.DrawRectangleRec(r, Raylib.Fade(accent, 0.08f));
        int width = UiText.Measure(label, 20);
        UiText.Draw(label, (int)(r.X + (r.Width - width) / 2), (int)(r.Y + (r.Height - 20) / 2), 20, Palette.DimText);
    }
}

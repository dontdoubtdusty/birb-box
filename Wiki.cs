// The Birb Cube wiki: pages read from resources/wiki.txt (format at its top), written as one web page that stands
// alone (Birb Cube Wiki.html) by Birb Engine's Wiki. The game writes it and opens it in the browser (F1, or Wiki in the
// Esc menu); the build writes it with --wiki-html and copies it to the website. This file holds only what is Birb
// Cube's own: the name, the colors and the {{traits}} table.
public static class Wiki
{
    static readonly BirbEngine.Wiki book = new(new BirbEngine.WikiOptions
    {
        App = "Birb Cube",
        Theme = Theme,
        Macros = { ["traits"] = TraitRows },
    });

    // Writes the page next to the game (the temp folder if that fails) and opens it in the browser, on one page if given.
    public static void OpenInBrowser(string? page = null)
    {
        string? error = book.OpenInBrowser(GameEngine.Version, page);
        EventLog.Add(error == null ? "The wiki opened in your browser." : $"The wiki couldn't be written: {error}");
    }

    // Writes the whole wiki as one web page and returns the problems found (broken links, missing pictures).
    public static List<string> WriteHtml(string path, string version) => book.WriteHtml(path, version);

    // The trait table, straight from Traits.cs, so the wiki always has the names and lines the bird card shows.
    static IEnumerable<string> TraitRows()
    {
        yield return "| Scale | Trait | What it is like |";
        foreach (TraitScale scale in Traits.Scales)
            foreach (Trait trait in Traits.All.Where(t => Traits.Get(t).Scale == scale))
            {
                TraitInfo info = Traits.Get(trait);
                yield return $"| {scale} | {info.Name} | {Glossary.Plain(info.Flavor)} |";
            }
    }

    // The look: by day a warm cabin page with a walnut header and brass edges, by night the dark cabin with the
    // hologram's teal for links. Follows the system's light or dark setting; the switch in the header overrides it.
    const string Theme = """
:root { --bg:#d8d0bf; --page:#fbf8f1; --side:#efe8d9; --ink:#24201a; --muted:#6c6455; --link:#17676b; --link2:#1f8f94;
  --edge:#bcae94; --head:#e3d5b8; --head2:#ece2cd; --zebra:#f5efe3; --topbar:#2e1f15; --topink:#f0e2c2; --brass:#b08a3e; --shadow:rgba(50,30,10,.18); }
:root[data-theme="dark"] { --bg:#0a0f14; --page:#111921; --side:#0e151c; --ink:#dce5e9; --muted:#8b9ba6; --link:#5ccfcb; --link2:#8eeeea;
  --edge:#25343f; --head:#1a2a33; --head2:#15212a; --zebra:#15212a; --topbar:#06090c; --topink:#e4d09e; --brass:#c9a252; --shadow:rgba(0,0,0,.45); }
@media (prefers-color-scheme: dark) { :root:not([data-theme="light"]) { --bg:#0a0f14; --page:#111921; --side:#0e151c; --ink:#dce5e9; --muted:#8b9ba6; --link:#5ccfcb; --link2:#8eeeea;
  --edge:#25343f; --head:#1a2a33; --head2:#15212a; --zebra:#15212a; --topbar:#06090c; --topink:#e4d09e; --brass:#c9a252; --shadow:rgba(0,0,0,.45); } }
""";
}

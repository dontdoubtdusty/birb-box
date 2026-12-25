// The Birb Cube wiki: pages read from resources/wiki.txt (format at its top), written as one web page that stands
// alone (Birb Cube Wiki.html) by Birb Engine's Wiki. The game writes it and opens it in the browser (F1, or Wiki in the
// Esc menu); the build writes it with --wiki-html and copies it to the website. This file holds only what is Birb
// Cube's own: the name, the look and the {{traits}} table.
public static class Wiki
{
    static readonly BirbEngine.Wiki book = new(new BirbEngine.WikiOptions
    {
        App = "Birb Cube",
        Theme = Theme,
        ExtraCss = FontFace() + Layout,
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

    // Birb Engine's heading font, put inside the page so it needs no internet. Without the file the headings use Segoe UI.
    static string FontFace()
    {
        string file = BirbEngine.Paths.Resource("fonts/ChakraPetch-Medium.ttf");
        if (!File.Exists(file)) return "";
        return $"@font-face {{ font-family:\"Chakra Petch\"; src:url(data:font/ttf;base64,{Convert.ToBase64String(File.ReadAllBytes(file))}); }}\n";
    }

    // The colors are the Birb Engine manual's (birb-engine/map/page.js): teal, mint paper, coral links and amber marks.
    // Follows the system's light or dark setting; the switch in the header overrides it. --band and the names after it
    // are used only by the layout below.
    const string Light = """
--bg:#d3eeeb; --page:#fafffe; --side:#e3f6f4; --ink:#12343a; --muted:#47686d; --link:#c4321f; --link2:#a02515;
  --edge:#b9e0dd; --head:#c9ebe8; --head2:#e3f6f4; --zebra:#eefaf8; --topbar:#00565d; --topink:#ffffff; --brass:#ffb52e; --shadow:rgba(0,60,66,.16);
  --band:#006d75; --bandink:#ffffff; --bandsoft:#d3f5f2; --title:#006a73; --yellow:#ffe08a; --here:#ffb52e; --hereink:#2b1c00; --note:#fff0cf;
""";
    const string Dark = """
--bg:#061e22; --page:#0b2a2f; --side:#0f353b; --ink:#e4f7f5; --muted:#a3c9c8; --link:#ff9d85; --link2:#ffc0b0;
  --edge:#24565c; --head:#14464d; --head2:#103b41; --zebra:#0f343a; --topbar:#00565d; --topink:#ffffff; --brass:#ffb52e; --shadow:rgba(0,0,0,.4);
  --band:#07393f; --bandink:#e9fbf9; --bandsoft:#a9d3d1; --title:#6fe6dc; --yellow:#ffe08a; --here:#ffb52e; --hereink:#2b1c00; --note:#40351a;
""";
    const string Theme = ":root {" + Light + "}\n:root[data-theme=\"dark\"] {" + Dark + "}\n"
        + "@media (prefers-color-scheme: dark) { :root:not([data-theme=\"light\"]) {" + Dark + "} }\n";

    // The layout, on top of Birb Engine's: a teal navigation column, teal title bars on infoboxes, tables and navboxes,
    // and big pictures on the main page's tiles.
    const string Layout = """
.brand, .bh, h1.title, h2, .infobox caption, .infobox .ib-sec, .toc-h, .navbox summary, .ptitle { font-family:"Chakra Petch", "Segoe UI", sans-serif; font-weight:500; }
.top { padding:10px 20px; border-bottom:4px solid var(--brass); } .brand { font-size:26px; letter-spacing:0; } .brand img { width:42px; height:42px; }
#q { border-color:var(--page); } #theme { border-color:var(--bandsoft); }
.top :focus-visible, .side :focus-visible { outline:2px solid var(--brass); outline-offset:1px; }
.layout { max-width:1320px; gap:20px; padding-top:20px; }
.side { width:232px; top:86px; max-height:calc(100vh - 106px); background:var(--band); border-radius:6px; padding:6px 0 10px; scrollbar-color:var(--bandsoft) transparent; }
.side .box { background:none; border:0; border-radius:0; margin:0; }
.side .bh { background:none; border:0; border-radius:0; color:var(--yellow); font-size:16px; padding:9px 14px 4px; }
.side details.grp > summary.bh::before { color:var(--bandsoft); }
.side .box a { color:var(--bandink); padding:4px 14px 4px 26px; } .side .box a:hover { background:var(--topbar); color:var(--bandink); text-decoration:none; }
.side .box a.on { background:var(--here); color:var(--hereink); font-weight:600; }
main { border-radius:6px; padding:22px 32px 26px; }
article, article h2 { scroll-margin-top:130px; } article h2 { display:flow-root; }
h1.title { font-size:36px; color:var(--title); border-bottom:0; padding:0; } .sub { border-bottom:1px solid var(--edge); padding-bottom:10px; margin-bottom:16px; }
h2 { font-size:24px; color:var(--title); border-bottom:2px solid var(--edge); margin-top:28px; }
.hatnote { background:var(--note); border-left:4px solid var(--brass); padding:8px 14px; color:var(--ink); }
.infobox { width:320px; margin-left:24px; background:var(--page); }
.infobox caption { background:var(--topbar); color:var(--topink); font-size:20px; border:0; border-bottom:4px solid var(--brass); border-radius:6px 6px 0 0; padding:9px; }
.infobox .ib-sec { background:var(--head); color:var(--title); font-size:15px; } .infobox .ib-img { padding:0; } .ibpic { border:0; } .ib-cap { padding:7px 10px; }
.toc { border:0; border-left:4px solid var(--brass); padding:10px 22px 10px 14px; } .toc-h { text-align:left; color:var(--title); font-size:16px; }
.wikitable th { background:var(--topbar); color:var(--topink); } .wikitable th a { color:var(--yellow); }
.navbox { border-radius:6px; overflow:hidden; } .navbox summary { background:var(--topbar); color:var(--topink); font-size:17px; padding:7px; }
.catlinks { border-radius:6px; }
.mainrow { gap:24px; } .grid { grid-template-columns:repeat(auto-fill, minmax(230px, 1fr)); gap:16px; }
.portal { display:block; padding:0; border-radius:6px; overflow:hidden; border-bottom:4px solid var(--brass); }
.portal .pimg { display:block; width:100%; } .portal .ppic { width:100%; height:140px; border:0; border-radius:0; }
.portal > div { padding:10px 14px 12px; } .ptitle { font-size:20px; } .plinks { line-height:1.7; }
.dyk { background:var(--note); border:0; border-left:4px solid var(--brass); border-radius:0; padding:8px 18px 12px; } .dyk h2 { border:0; margin-bottom:4px; }
#lb { background:rgba(0,30,34,.93); } .lb-cap { color:#e4f7f5; } .lb-cap a { color:#ff9d85; } .lb-hint { color:#a3c9c8; }
@media (max-width:820px) {
  .top { padding:8px 14px; gap:10px; } .brand { font-size:22px; flex:1; } .brand img { width:34px; height:34px; } .layout { padding:12px 10px 20px; }
  .side { width:100%; max-height:none; } main { width:100%; padding:16px; } h1.title { font-size:29px; } .infobox { width:100%; margin-left:0; }
  .dyk { width:100%; }
}
""";
}

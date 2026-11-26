using System.Diagnostics;
using System.Net;
using System.Text;

// One wiki page: its text blocks plus the wiki furniture (infobox, categories, See also; portals and facts on the
// main page). Category pages are made from the @cat lines and have no group, so they stay out of the contents.
public sealed class WikiPage
{
    public string Id = "", Title = "", Group = "";
    public List<(char Kind, string Text)> Blocks = new();   // 'p' paragraph, 'b' bullet, 'h' heading, 't' table row, 'n' hatnote
    public string Image = "", Caption = "";                  // "shot:name": resources/wiki-images/name.jpg (or .png)
    public List<(string Label, string Value)> Info = new();
    public List<string> Cats = new(), See = new(), Facts = new();
    public List<(string Group, string Image)> Portals = new();
    public bool HasInfobox => Image.Length > 0 || Info.Count > 0;
}

// The Birb Cube wiki: pages read from resources/wiki.txt (format at its top), written as one web page that stands
// alone (Birb Cube Wiki.html). The game writes it and opens it in the browser (F1, or Wiki in the Esc menu); the
// build writes it with --wiki-html and copies it to the website. Ported from the Dotburg wiki (dotburg-app Wiki.cs).
public static class Wiki
{
    public const string FileName = "Birb Cube Wiki.html";

    static List<WikiPage>? pages;
    public static string Dir => Path.Combine(AppContext.BaseDirectory, "resources");

    // Every page in file order (category pages last), read once.
    public static List<WikiPage> Pages => pages ??= Load(Path.Combine(Dir, "wiki.txt"));

    public static WikiPage? Find(string id) => Pages.FirstOrDefault(p => p.Id == id);

    // The group names in the order they first appear (category pages have none).
    public static List<string> Groups => Pages.Where(p => p.Group.Length > 0).Select(p => p.Group).Distinct().ToList();
    public static IEnumerable<WikiPage> InGroup(string g) => Pages.Where(p => p.Group == g);

    // Reads the page file (format at its top), then adds a page per category and a page listing the categories.
    public static List<WikiPage> Load(string path)
    {
        var list = new List<WikiPage>();
        if (!File.Exists(path))
        {
            var p = new WikiPage { Id = "main", Title = "The wiki is missing", Group = "Getting started" };
            p.Blocks.Add(('p', "The wiki's pages (resources/wiki.txt) were not found next to Birb Cube."));
            list.Add(p);
            return list;
        }
        WikiPage? page = null;
        var para = new StringBuilder();
        void EndPara()
        {
            if (page != null && para.Length > 0) page.Blocks.Add(('p', para.ToString()));
            para.Clear();
        }
        static List<string> Csv(string s) => s.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        foreach (var raw in File.ReadAllLines(path))
        {
            string line = raw.TrimEnd();
            if (line.StartsWith("=="))
            {
                EndPara();
                var parts = line[2..].Split('|').Select(s => s.Trim()).ToArray();
                page = new WikiPage { Id = parts[0], Title = parts.Length > 1 ? parts[1] : parts[0], Group = parts.Length > 2 ? parts[2] : "" };
                list.Add(page);
                continue;
            }
            if (page == null) continue;
            if (line.StartsWith('@'))
            {
                EndPara();
                int sp = line.IndexOf(' ');
                string key = sp < 0 ? line[1..] : line[1..sp], val = sp < 0 ? "" : line[(sp + 1)..].Trim();
                switch (key)
                {
                    case "image": page.Image = val; break;
                    case "caption": page.Caption = val; break;
                    case "info": int c = val.IndexOf(':'); page.Info.Add(c < 0 ? (val, "") : (val[..c].Trim(), val[(c + 1)..].Trim())); break;
                    case "cat": page.Cats.AddRange(Csv(val)); break;
                    case "see": page.See.AddRange(Csv(val)); break;
                    case "fact": page.Facts.Add(val); break;
                    case "portal": var pp = val.Split('|'); page.Portals.Add((pp[0].Trim(), pp.Length > 1 ? pp[1].Trim() : "")); break;
                }
                continue;
            }
            if (line.Trim() == "{{traits}}") { EndPara(); AddTraitTable(page); continue; }
            if (line.StartsWith("## ")) { EndPara(); page.Blocks.Add(('h', line[3..].Trim())); continue; }
            if (line.StartsWith('#')) continue;
            if (line.Length == 0) { EndPara(); continue; }
            if (line.StartsWith("- ")) { EndPara(); page.Blocks.Add(('b', line[2..].Trim())); continue; }
            if (line.StartsWith("> ")) { EndPara(); page.Blocks.Add(('n', line[2..].Trim())); continue; }
            if (line.StartsWith('|')) { EndPara(); page.Blocks.Add(('t', line)); continue; }
            if (para.Length > 0) para.Append(' ');
            para.Append(line.Trim());
        }
        EndPara();

        // A page for each category, listing its pages, and one listing every category.
        var cats = list.SelectMany(p => p.Cats).Distinct().OrderBy(c => c).ToList();
        foreach (var cat in cats)
        {
            var cp = new WikiPage { Id = "cat:" + cat, Title = "Category: " + cat };
            cp.Blocks.Add(('p', $"Pages in the category \"{cat}\"."));
            foreach (var p in list.Where(p => p.Cats.Contains(cat)).OrderBy(p => p.Title)) cp.Blocks.Add(('b', $"[[{p.Id}]]"));
            cp.Cats.Add("Categories");
            list.Add(cp);
        }
        var all = new WikiPage { Id = "categories", Title = "Categories" };
        all.Blocks.Add(('p', "Every category in the wiki."));
        foreach (var cat in cats) all.Blocks.Add(('b', $"[[cat:{cat}|{cat}]] ({list.Count(p => p.Cats.Contains(cat))})"));
        list.Add(all);
        return list;
    }

    // The trait table, straight from Traits.cs, so the wiki always has the names and lines the bird card shows.
    static void AddTraitTable(WikiPage page)
    {
        page.Blocks.Add(('t', "| Scale | Trait | What it is like |"));
        foreach (TraitScale scale in Traits.Scales)
            foreach (Trait trait in Traits.All.Where(t => Traits.Get(t).Scale == scale))
            {
                TraitInfo info = Traits.Get(trait);
                page.Blocks.Add(('t', $"| {scale} | {info.Name} | {info.Flavor} |"));
            }
    }

    // The cells of a table row "| a | b |".
    public static string[] Cells(string row)
    {
        var s = row.Trim();
        if (s.StartsWith('|')) s = s[1..];
        if (s.EndsWith('|')) s = s[..^1];
        // Split on bars outside [[links]], since a link's own bar separates its page from its words.
        var cells = new List<string>();
        int depth = 0, start = 0;
        for (int i = 0; i < s.Length; i++)
        {
            if (i + 1 < s.Length && s[i] == '[' && s[i + 1] == '[') { depth++; i++; }
            else if (i + 1 < s.Length && s[i] == ']' && s[i + 1] == ']') { depth--; i++; }
            else if (s[i] == '|' && depth == 0) { cells.Add(s[start..i].Trim()); start = i + 1; }
        }
        cells.Add(s[start..].Trim());
        return cells.ToArray();
    }

    // Splits text into runs of plain words and links: [[id]] shows the page's title, [[id|words]] shows the words,
    // [[cat:Name]] shows the name.
    public static List<(string Text, string? Link)> Runs(string text)
    {
        var runs = new List<(string, string?)>();
        int i = 0;
        while (i < text.Length)
        {
            int open = text.IndexOf("[[", i, StringComparison.Ordinal);
            int close = open < 0 ? -1 : text.IndexOf("]]", open, StringComparison.Ordinal);
            if (open < 0 || close < 0) { runs.Add((text[i..], null)); break; }
            if (open > i) runs.Add((text[i..open], null));
            string inner = text[(open + 2)..close];
            int bar = inner.IndexOf('|');
            string id = (bar < 0 ? inner : inner[..bar]).Trim();
            string shown = bar >= 0 ? inner[(bar + 1)..] : id.StartsWith("cat:") ? id[4..] : Find(id)?.Title ?? id;
            runs.Add((shown, id));
            i = close + 2;
        }
        return runs;
    }

    // The text with links reduced to their words.
    public static string Plain(string text) => string.Concat(Runs(text).Select(r => r.Text));

    // The headings of a page, which make its Contents box when there are three or more.
    public static List<string> Headings(WikiPage p) => p.Blocks.Where(b => b.Kind == 'h').Select(b => b.Text).ToList();

    // Links that name no page, pages with the same id, and pictures that are missing, for the build to report.
    public static List<string> Problems()
    {
        var bad = new List<string>();
        foreach (var dup in Pages.GroupBy(p => p.Id).Where(g => g.Count() > 1)) bad.Add($"page id used twice: {dup.Key}");
        foreach (var p in Pages)
        {
            var texts = p.Blocks.Select(b => b.Text).Concat(p.Info.Select(i => i.Value)).Concat(p.Facts).Append(p.Caption);
            foreach (var t in texts)
                foreach (var r in Runs(t))
                    if (r.Link != null && Find(r.Link) == null) bad.Add($"{p.Id}: link to missing page '{r.Link}'");
            foreach (var s in p.See) if (Find(s) == null) bad.Add($"{p.Id}: See also names missing page '{s}'");
            foreach (var g in p.Portals.Select(x => x.Group)) if (!InGroup(g).Any()) bad.Add($"{p.Id}: portal names missing group '{g}'");
            foreach (var img in p.Portals.Select(x => x.Image).Append(p.Image).Where(x => x.Length > 0))
                if (PicturePath(img) == null) bad.Add($"{p.Id}: missing picture '{img}'");
        }
        return bad;
    }

    // ---------- pictures ----------

    // The file behind a "shot:name" picture (a .jpg, else a .png), or null if there is none.
    public static string? PicturePath(string img)
    {
        if (!img.StartsWith("shot:")) return null;
        foreach (string ext in new[] { ".jpg", ".png" })
        {
            string path = Path.Combine(Dir, "wiki-images", img[5..] + ext);
            if (File.Exists(path)) return path;
        }
        return null;
    }

    // ---------- opening it from the game ----------

    // Writes the page next to the game (the temp folder if that fails) and opens it in the browser, on one page if given.
    public static void OpenInBrowser(string? page = null)
    {
        string path = Path.Combine(AppContext.BaseDirectory, FileName);
        try { WriteHtml(path, GameEngine.Version); }
        catch
        {
            path = Path.Combine(Path.GetTempPath(), FileName);
            try { WriteHtml(path, GameEngine.Version); }
            catch (Exception e) { EventLog.Add($"The wiki couldn't be written: {e.Message}"); return; }
        }
        string url = new Uri(path).AbsoluteUri + (page != null ? "#" + Uri.EscapeDataString(page) : "");
        try { Process.Start(new ProcessStartInfo("explorer.exe", $"\"{url}\"") { UseShellExecute = true }); }
        catch { try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); } catch { } }
        EventLog.Add("The wiki opened in your browser.");
    }

    // ---------- the web page ----------

    // Writes the whole wiki as one web page in the look of a game wiki: header with search and a light or dark
    // switch, a navigation sidebar, and one article at a time (picked by the address's #id, so Back works), each
    // with its infobox, Contents box, See also, the navbox of its group and its categories. Pictures are embedded
    // once each (in the PICS list the script fills the images from), so the file stands alone. Returns the problems found.
    public static List<string> WriteHtml(string path, string version)
    {
        string E(string s) => WebUtility.HtmlEncode(s);
        string Href(string id) => "#" + Uri.EscapeDataString(id);
        string Inline(string text) => string.Concat(Runs(text).Select(r =>
            r.Link == null ? E(r.Text) : $"<a href=\"{Href(r.Link)}\">{E(r.Text)}</a>"));
        string Slug(string s) => new string(s.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray());

        var pics = Pages.SelectMany(p => p.Portals.Select(x => x.Image).Append(p.Image))
            .Where(i => PicturePath(i) != null).Distinct().ToList();
        string Pic(string img, string cls) => pics.Contains(img) ? $"<img class=\"{cls}\" data-pic=\"{E(img[5..])}\" alt=\"\">" : "";

        string logo = "";
        string iconPath = Path.Combine(Dir, "icon.png");
        if (File.Exists(iconPath)) logo = "data:image/png;base64," + Convert.ToBase64String(File.ReadAllBytes(iconPath));

        var sb = new StringBuilder();
        sb.Append("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\">\n");
        sb.Append("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">\n<title>Birb Cube Wiki</title>\n");
        if (logo.Length > 0) sb.Append($"<link rel=\"icon\" href=\"{logo}\">\n");
        sb.Append("<style>\n").Append(Css).Append("</style></head><body>\n");

        // Header: logo, name, search with suggestions, the light/dark switch.
        sb.Append("<header class=\"top\"><a class=\"brand\" href=\"#main\">");
        if (logo.Length > 0) sb.Append($"<img src=\"{logo}\" alt=\"\" width=\"34\" height=\"34\">");
        sb.Append("<span>Birb Cube Wiki</span></a>\n<div class=\"search\"><input id=\"q\" type=\"search\" placeholder=\"Search the Birb Cube Wiki\" aria-label=\"Search\" autocomplete=\"off\"><div id=\"sugg\" hidden></div></div>\n");
        sb.Append("<button id=\"theme\" type=\"button\" aria-label=\"Switch light or dark\" title=\"Light or dark\"><svg viewBox=\"0 0 24 24\" width=\"20\" height=\"20\" aria-hidden=\"true\"><path fill=\"currentColor\" d=\"M12 3a9 9 0 1 0 9 9 7 7 0 0 1-9-9z\"/></svg></button></header>\n");

        // Sidebar: navigation, then every group, folded except the one being read.
        sb.Append("<div class=\"layout\"><nav class=\"side\"><div class=\"box\"><div class=\"bh\">Navigation</div>");
        sb.Append("<a href=\"#main\">Main page</a><a href=\"#\" id=\"random\">Random page</a><a href=\"#categories\">Categories</a></div>\n");
        foreach (var g in Groups)
        {
            sb.Append($"<details class=\"box grp\" data-group=\"{E(g)}\"><summary class=\"bh\">{E(g)}</summary>");
            foreach (var p in InGroup(g)) sb.Append($"<a href=\"{Href(p.Id)}\" data-id=\"{E(p.Id)}\">{E(p.Title)}</a>");
            sb.Append("</details>\n");
        }
        sb.Append("</nav>\n<main id=\"content\">\n");

        foreach (var p in Pages)
        {
            bool isMain = p.Id == Pages[0].Id;
            sb.Append($"<article id=\"{E(p.Id)}\" data-group=\"{E(p.Group)}\" hidden>\n");
            sb.Append($"<h1 class=\"title\">{E(isMain ? "Welcome to the Birb Cube Wiki" : p.Title)}</h1>\n");
            if (!isMain && p.Group.Length > 0) sb.Append($"<div class=\"sub\">From the Birb Cube Wiki, in <a href=\"{Href(InGroup(p.Group).First().Id)}\">{E(p.Group)}</a></div>\n");

            // The infobox floats right of the text.
            if (p.HasInfobox)
            {
                sb.Append($"<table class=\"infobox\"><caption>{E(p.Title)}</caption>");
                string pic = p.Image.Length > 0 ? Pic(p.Image, "ibpic") : "";
                if (pic.Length > 0)
                {
                    sb.Append($"<tr><td colspan=\"2\" class=\"ib-img\"><button type=\"button\" class=\"zoom\" title=\"View full size\">{pic}</button>");
                    if (p.Caption.Length > 0) sb.Append($"<div class=\"ib-cap\">{Inline(p.Caption)}</div>");
                    sb.Append("</td></tr>");
                }
                if (p.Info.Count > 0) sb.Append("<tr><th colspan=\"2\" class=\"ib-sec\">Information</th></tr>");
                foreach (var (label, value) in p.Info) sb.Append($"<tr><th>{E(label)}</th><td>{Inline(value)}</td></tr>");
                sb.Append("</table>\n");
            }

            // Text, with the Contents box before the first heading when there are three or more.
            var heads = Headings(p);
            bool tocDone = heads.Count < 3;
            for (int bi = 0; bi < p.Blocks.Count; bi++)
            {
                var (kind, text) = p.Blocks[bi];
                if (kind == 'h' && !tocDone)
                {
                    tocDone = true;
                    sb.Append("<div class=\"toc\"><div class=\"toc-h\">Contents</div><ol>");
                    foreach (var h in heads) sb.Append($"<li><a href=\"{Href(p.Id)}\" data-to=\"{E(p.Id + "--" + Slug(Plain(h)))}\">{E(Plain(h))}</a></li>");
                    sb.Append("</ol></div>\n");
                }
                switch (kind)
                {
                    case 'h': sb.Append($"<h2 id=\"{E(p.Id + "--" + Slug(Plain(text)))}\">{Inline(text)}</h2>\n"); break;
                    case 'n': sb.Append($"<div class=\"hatnote\">{Inline(text)}</div>\n"); break;
                    case 'b':
                        if (bi == 0 || p.Blocks[bi - 1].Kind != 'b') sb.Append("<ul>");
                        sb.Append($"<li>{Inline(text)}</li>");
                        if (bi + 1 >= p.Blocks.Count || p.Blocks[bi + 1].Kind != 'b') sb.Append("</ul>\n");
                        break;
                    case 't':
                        bool first = bi == 0 || p.Blocks[bi - 1].Kind != 't';
                        if (first) sb.Append("<div class=\"tablewrap\"><table class=\"wikitable\">");
                        string cell = first ? "th" : "td";
                        sb.Append("<tr>").Append(string.Concat(Cells(text).Select(c => $"<{cell}>{Inline(c)}</{cell}>"))).Append("</tr>");
                        if (bi + 1 >= p.Blocks.Count || p.Blocks[bi + 1].Kind != 't') sb.Append("</table></div>\n");
                        break;
                    default: sb.Append($"<p>{Inline(text)}</p>\n"); break;
                }
            }

            // The main page: portals for every group and a "Did you know..." box.
            if (isMain)
            {
                sb.Append("<div class=\"mainrow\"><section class=\"portals\"><h2>Explore</h2><div class=\"grid\">");
                foreach (var (g, img) in p.Portals)
                {
                    var gp = InGroup(g).ToList();
                    if (gp.Count == 0) continue;
                    sb.Append($"<div class=\"portal\"><a class=\"pimg\" href=\"{Href(gp[0].Id)}\">{Pic(img, "ppic")}</a><div><a class=\"ptitle\" href=\"{Href(gp[0].Id)}\">{E(g)}</a><div class=\"plinks\">");
                    sb.Append(string.Join(" &middot; ", gp.Select(x => $"<a href=\"{Href(x.Id)}\">{E(x.Title)}</a>")));
                    sb.Append("</div></div></div>");
                }
                sb.Append("</div></section>\n<aside class=\"dyk\"><h2>Did you know...</h2><ul>");
                foreach (var f in p.Facts) sb.Append($"<li>{Inline(f)}</li>");
                sb.Append($"</ul><p class=\"count\">The wiki has {Pages.Count(x => x.Group.Length > 0)} pages.</p></aside></div>\n");
            }

            if (p.See.Count > 0)
            {
                sb.Append("<h2>See also</h2><ul>");
                foreach (var s in p.See) sb.Append($"<li><a href=\"{Href(s)}\">{E(Find(s)?.Title ?? s)}</a></li>");
                sb.Append("</ul>\n");
            }

            // The navbox of the page's group, then the category bar.
            if (!isMain && p.Group.Length > 0)
            {
                sb.Append($"<details class=\"navbox\" open><summary>{E(p.Group)}</summary><div class=\"nb-links\">");
                sb.Append(string.Join(" &middot; ", InGroup(p.Group).Select(x => x.Id == p.Id ? $"<strong>{E(x.Title)}</strong>" : $"<a href=\"{Href(x.Id)}\">{E(x.Title)}</a>")));
                sb.Append("</div></details>\n");
            }
            if (p.Cats.Count > 0)
                sb.Append("<div class=\"catlinks\"><a href=\"#categories\">Categories</a>: ")
                  .Append(string.Join(" | ", p.Cats.Select(c => $"<a href=\"{Href("cat:" + c)}\">{E(c)}</a>"))).Append("</div>\n");
            sb.Append("</article>\n");
        }
        sb.Append("<article id=\"search\" hidden><h1 class=\"title\">Search results</h1><div id=\"results\"></div></article>\n");
        sb.Append($"<footer>{E(version)} &middot; the player's guide to Birb Cube, made from resources/wiki.txt.</footer>\n");
        sb.Append("</main></div>\n<div id=\"lb\" hidden><div class=\"lb-pic\"></div><div class=\"lb-cap\"></div><div class=\"lb-hint\">Click anywhere or press Esc to close</div></div>\n<script>\n");

        // Each picture once, by name; the script hands them to the <img> tags that ask for them.
        sb.Append("const PICS = {\n");
        foreach (var img in pics)
        {
            string file = PicturePath(img)!;
            string mime = file.EndsWith(".png") ? "image/png" : "image/jpeg";
            sb.Append($"\"{img[5..]}\": \"data:{mime};base64,{Convert.ToBase64String(File.ReadAllBytes(file))}\",\n");
        }
        sb.Append("};\n").Append(Js.Replace("FIRST", Pages[0].Id)).Append("\n</script></body></html>\n");
        File.WriteAllText(path, sb.ToString());
        return Problems();
    }

    // The look: by day a warm cabin page with a walnut header and brass edges, by night the dark cabin with the
    // hologram's teal for links. Follows the system's light or dark setting; the switch in the header overrides it.
    const string Css = """
:root { --bg:#d8d0bf; --page:#fbf8f1; --side:#efe8d9; --ink:#24201a; --muted:#6c6455; --link:#17676b; --link2:#1f8f94;
  --edge:#bcae94; --head:#e3d5b8; --head2:#ece2cd; --zebra:#f5efe3; --topbar:#2e1f15; --topink:#f0e2c2; --brass:#b08a3e; --shadow:rgba(50,30,10,.18); }
:root[data-theme="dark"] { --bg:#0a0f14; --page:#111921; --side:#0e151c; --ink:#dce5e9; --muted:#8b9ba6; --link:#5ccfcb; --link2:#8eeeea;
  --edge:#25343f; --head:#1a2a33; --head2:#15212a; --zebra:#15212a; --topbar:#06090c; --topink:#e4d09e; --brass:#c9a252; --shadow:rgba(0,0,0,.45); }
@media (prefers-color-scheme: dark) { :root:not([data-theme="light"]) { --bg:#0a0f14; --page:#111921; --side:#0e151c; --ink:#dce5e9; --muted:#8b9ba6; --link:#5ccfcb; --link2:#8eeeea;
  --edge:#25343f; --head:#1a2a33; --head2:#15212a; --zebra:#15212a; --topbar:#06090c; --topink:#e4d09e; --brass:#c9a252; --shadow:rgba(0,0,0,.45); } }
* { box-sizing:border-box; }
body { margin:0; background:var(--bg); color:var(--ink); font:15px/1.6 "Segoe UI", Tahoma, Verdana, sans-serif; }
a { color:var(--link); text-decoration:none; } a:hover { color:var(--link2); text-decoration:underline; }
.top { position:sticky; top:0; z-index:5; display:flex; align-items:center; gap:16px; padding:8px 16px; background:var(--topbar); color:var(--topink); border-bottom:2px solid var(--brass); box-shadow:0 2px 6px var(--shadow); }
.brand { display:flex; align-items:center; gap:10px; color:var(--topink); font:bold 22px Georgia, "Times New Roman", serif; letter-spacing:.5px; }
.brand:hover { color:#fff; text-decoration:none; } .brand img { border-radius:6px; }
.search { position:relative; flex:1; max-width:460px; margin-left:auto; }
#q { width:100%; padding:7px 10px; border:1px solid var(--edge); border-radius:4px; background:var(--page); color:var(--ink); font:inherit; }
#sugg { position:absolute; left:0; right:0; top:100%; margin-top:2px; background:var(--page); border:1px solid var(--edge); border-radius:4px; box-shadow:0 4px 10px var(--shadow); overflow:hidden; }
#sugg a { display:block; padding:5px 10px; color:var(--ink); } #sugg a.on, #sugg a:hover { background:var(--head); text-decoration:none; }
#sugg .all { border-top:1px solid var(--edge); color:var(--muted); font-style:italic; }
#theme { background:none; border:1px solid rgba(255,255,255,.3); color:var(--topink); border-radius:4px; padding:5px 7px; cursor:pointer; display:flex; }
.layout { display:flex; gap:14px; max-width:1240px; margin:0 auto; padding:14px 16px 24px; align-items:flex-start; }
.side { width:200px; flex:none; position:sticky; top:66px; max-height:calc(100vh - 80px); overflow:auto; }
.box { background:var(--side); border:1px solid var(--edge); border-radius:4px; margin-bottom:8px; padding:0 0 4px; }
.bh { display:block; font:bold 14px Georgia, serif; padding:5px 10px; border-bottom:1px solid var(--edge); background:var(--head2); border-radius:4px 4px 0 0; cursor:pointer; list-style:none; }
.bh::-webkit-details-marker { display:none; }
details.grp > summary.bh::before { content:"+ "; color:var(--muted); } details.grp[open] > summary.bh::before { content:"- "; }
.box a { display:block; padding:2px 10px 2px 14px; font-size:14px; }
.box a.on { font-weight:bold; color:var(--ink); background:var(--head); }
main { flex:1; min-width:0; background:var(--page); border:1px solid var(--edge); border-radius:4px; padding:16px 26px 20px; box-shadow:0 1px 4px var(--shadow); }
h1.title { font:normal 30px/1.25 Georgia, "Times New Roman", serif; margin:0 0 2px; padding-bottom:4px; border-bottom:1px solid var(--edge); }
.sub { color:var(--muted); font-size:13px; margin:4px 0 12px; }
h2 { font:normal 22px Georgia, serif; border-bottom:1px solid var(--edge); padding-bottom:2px; margin:22px 0 8px; clear:none; }
p, li { margin:0 0 10px; } ul { padding-left:22px; margin:0 0 12px; } ul li { margin-bottom:4px; }
.hatnote { font-style:italic; color:var(--muted); padding-left:24px; margin-bottom:10px; }
.infobox { float:right; clear:right; width:300px; margin:4px 0 14px 18px; border:1px solid var(--edge); background:var(--side); border-collapse:collapse; font-size:14px; }
.infobox caption { font:bold 16px Georgia, serif; background:var(--head); border:1px solid var(--edge); border-bottom:2px solid var(--brass); padding:6px; }
.infobox th, .infobox td { border:1px solid var(--edge); padding:4px 8px; text-align:left; vertical-align:top; }
.infobox th { width:42%; background:var(--head2); font-weight:bold; }
.infobox .ib-sec { width:auto; text-align:center; background:var(--head); font:bold 14px Georgia, serif; }
.ib-img { text-align:center; background:var(--page); }
.ibpic { display:block; width:100%; height:auto; border:1px solid var(--edge); }
.zoom { display:block; width:100%; padding:0; margin:0; border:0; background:none; cursor:zoom-in; font:inherit; color:inherit; }
.zoom:focus-visible { outline:2px solid var(--link); outline-offset:2px; }
#lb { position:fixed; inset:0; z-index:20; display:flex; flex-direction:column; align-items:center; justify-content:center; gap:8px;
  padding:16px; background:rgba(4,8,12,.9); cursor:zoom-out; } #lb[hidden] { display:none; }
#lb .lb-pic img { display:block; margin:0; border:1px solid var(--edge); max-width:92vw; max-height:calc(100vh - 110px); width:auto; height:auto; }
.lb-cap { color:#e9e0cb; font-size:14px; text-align:center; max-width:90vw; } .lb-cap a { color:#8eeeea; }
.lb-hint { color:#9aa8b0; font-size:12px; }
.ib-cap { font-size:13px; color:var(--muted); padding:4px 2px 2px; }
.toc { display:inline-block; background:var(--side); border:1px solid var(--edge); padding:6px 16px 6px 10px; margin:4px 0 12px; font-size:14px; }
.toc-h { font-weight:bold; text-align:center; margin-bottom:2px; } .toc ol { margin:0; padding-left:22px; } .toc li { margin:0; }
.tablewrap { overflow-x:auto; margin:0 0 14px; }
.wikitable { border-collapse:collapse; background:var(--page); font-size:14px; }
.wikitable th, .wikitable td { border:1px solid var(--edge); padding:5px 9px; text-align:left; vertical-align:top; }
.wikitable th { background:var(--head); font-weight:bold; }
.wikitable tr:nth-child(odd) td { background:var(--zebra); }
.navbox { clear:both; border:1px solid var(--edge); margin-top:22px; font-size:14px; background:var(--side); }
.navbox summary { background:var(--head); font:bold 15px Georgia, serif; text-align:center; padding:5px; cursor:pointer; }
.nb-links { padding:8px 12px; text-align:center; line-height:1.9; }
.catlinks { clear:both; border:1px solid var(--edge); background:var(--side); padding:6px 10px; margin-top:12px; font-size:14px; }
.mainrow { display:flex; gap:16px; align-items:flex-start; clear:both; }
.portals { flex:2; min-width:0; } .portals h2, .dyk h2 { margin-top:6px; }
.grid { display:grid; grid-template-columns:repeat(auto-fill, minmax(260px, 1fr)); gap:10px; }
.portal { display:flex; gap:10px; border:1px solid var(--edge); background:var(--side); border-radius:4px; padding:8px; }
.pimg { flex:none; width:96px; } .ppic { width:96px; height:64px; object-fit:cover; display:block; border:1px solid var(--edge); border-radius:3px; }
.ptitle { font:bold 16px Georgia, serif; display:block; margin-bottom:2px; }
.plinks { font-size:13px; line-height:1.55; }
.dyk { flex:1; min-width:220px; border:1px solid var(--edge); background:var(--side); border-radius:4px; padding:4px 14px 8px; }
.dyk li { font-size:14px; } .count { color:var(--muted); font-size:13px; margin:0; }
.result { margin-bottom:12px; } .result .snip { color:var(--muted); font-size:14px; }
footer { clear:both; margin-top:28px; padding-top:8px; border-top:1px solid var(--edge); color:var(--muted); font-size:12px; }
@media (max-width:820px) {
  .layout { flex-direction:column; padding:10px 16px; } .side { width:100%; position:static; max-height:none; order:2; }
  main { padding:12px 16px; } .infobox { float:none; width:100%; margin:0 0 14px; } .mainrow { flex-direction:column; }
  .top { flex-wrap:wrap; } .search { max-width:none; order:3; flex-basis:100%; }
}
""";

    // Fills the pictures, shows the article named by the address, marks it in the sidebar, keeps the theme, offers
    // search suggestions (titles) and full-text results, picks a random page, and shows a picture full size on a click.
    const string Js = """
document.querySelectorAll('img[data-pic]').forEach(i => { const s = PICS[i.dataset.pic]; if (s) i.src = s; });
const arts = [...document.querySelectorAll('article')].filter(a => a.id !== 'search');
const links = [...document.querySelectorAll('.side .box a[data-id]')];
const root = document.documentElement;
function store(k, v) { try { if (v === undefined) return localStorage.getItem(k); localStorage.setItem(k, v); } catch (e) { return null; } }
const saved = store('birbcube-wiki-theme'); if (saved) root.dataset.theme = saved;
document.getElementById('theme').onclick = () => {
  const dark = root.dataset.theme ? root.dataset.theme === 'dark' : matchMedia('(prefers-color-scheme: dark)').matches;
  root.dataset.theme = dark ? 'light' : 'dark'; store('birbcube-wiki-theme', root.dataset.theme);
};
function titleOf(a) { return a.querySelector('h1').textContent; }
function show() {
  const raw = decodeURIComponent(location.hash.slice(1));
  if (raw.startsWith('search=')) return results(raw.slice(7));
  const page = document.getElementById(raw) || document.getElementById('FIRST');
  document.querySelectorAll('article').forEach(a => a.hidden = a !== page);
  links.forEach(l => l.classList.toggle('on', l.dataset.id === page.id));
  document.querySelectorAll('details.grp').forEach(d => { if (d.dataset.group === page.dataset.group) d.open = true; });
  document.title = (page.id === 'FIRST' ? 'Birb Cube Wiki' : titleOf(page) + ' - Birb Cube Wiki');
  toTop();
}
// The browser jumps to an article's anchor on its own; go back to the top of the page after it does.
function toTop() { window.scrollTo(0, 0); setTimeout(() => window.scrollTo(0, 0), 0); }
document.addEventListener('click', e => {
  const t = e.target.closest('a[data-to]');
  if (t) { e.preventDefault(); document.getElementById(t.dataset.to).scrollIntoView({ behavior: 'smooth' }); }
});
document.getElementById('random').onclick = e => {
  e.preventDefault(); const pool = links.map(l => l.dataset.id);
  location.hash = pool[Math.floor(Math.random() * pool.length)];
};
// A click on an infobox picture shows it full size over the page (smaller if the window is); a click anywhere or Esc closes it.
const lb = document.getElementById('lb');
document.addEventListener('click', e => {
  const z = e.target.closest('.zoom');
  if (!z) return;
  const pic = z.querySelector('img').cloneNode(true);
  pic.className = '';
  lb.querySelector('.lb-pic').replaceChildren(pic);
  const cap = z.parentElement.querySelector('.ib-cap');
  lb.querySelector('.lb-cap').innerHTML = cap ? cap.innerHTML : '';
  lb.hidden = false;
});
lb.addEventListener('click', () => { lb.hidden = true; });
document.addEventListener('keydown', e => { if (e.key === 'Escape') lb.hidden = true; });
window.addEventListener('hashchange', () => { lb.hidden = true; });
window.addEventListener('hashchange', show);
window.addEventListener('load', () => { if (!location.hash.startsWith('#search=')) toTop(); });
const q = document.getElementById('q'), sugg = document.getElementById('sugg');
let pick = -1;
function esc(s) { return s.replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c])); }
function hits(text) { const t = text.toLowerCase(); return arts.filter(a => titleOf(a).toLowerCase().includes(t)).slice(0, 8); }
q.addEventListener('input', () => {
  const t = q.value.trim(); pick = -1;
  if (!t) { sugg.hidden = true; return; }
  sugg.innerHTML = hits(t).map(a => `<a href="#${encodeURIComponent(a.id)}">${esc(titleOf(a))}</a>`).join('') +
    `<a class="all" href="#search=${encodeURIComponent(t)}">Search for pages containing "${esc(t)}"</a>`;
  sugg.hidden = false;
});
q.addEventListener('keydown', e => {
  const items = [...sugg.querySelectorAll('a')];
  if (e.key === 'ArrowDown' || e.key === 'ArrowUp') {
    e.preventDefault(); if (!items.length) return;
    pick = (pick + (e.key === 'ArrowDown' ? 1 : -1) + items.length) % items.length;
    items.forEach((a, i) => a.classList.toggle('on', i === pick));
  } else if (e.key === 'Enter') {
    const t = q.value.trim(); if (!t) return;
    const h = hits(t);
    location.hash = pick >= 0 ? items[pick].getAttribute('href').slice(1) : h.length && titleOf(h[0]).toLowerCase() === t.toLowerCase() ? h[0].id : 'search=' + encodeURIComponent(t);
    sugg.hidden = true; q.blur();
  } else if (e.key === 'Escape') sugg.hidden = true;
});
document.addEventListener('click', e => { if (!e.target.closest('.search')) sugg.hidden = true; else if (e.target.closest('#sugg a')) { sugg.hidden = true; q.value = ''; } });
// An article's searchable text: its paragraphs, list items, cells and headings, with a space between each.
function textOf(a) { return [...a.querySelectorAll('h2, p, li, th, td, .hatnote, .ib-cap')].map(e => e.textContent).join(' '); }
function results(t) {
  const lower = t.toLowerCase();
  const found = arts.filter(a => textOf(a).toLowerCase().includes(lower));
  const out = document.getElementById('results');
  out.innerHTML = `<p>${found.length} page${found.length === 1 ? '' : 's'} mention "${esc(t)}".</p>` + found.map(a => {
    const text = textOf(a).replace(/\s+/g, ' '), i = text.toLowerCase().indexOf(lower);
    const snip = text.slice(Math.max(0, i - 60), i + 90);
    return `<div class="result"><a href="#${encodeURIComponent(a.id)}">${esc(titleOf(a))}</a><div class="snip">...${esc(snip)}...</div></div>`;
  }).join('');
  document.querySelectorAll('article').forEach(a => a.hidden = a.id !== 'search');
  links.forEach(l => l.classList.remove('on'));
  window.scrollTo(0, 0);
}
show();
""";
}

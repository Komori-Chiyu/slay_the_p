using System.Net;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace Tea;

// Use the same metadata as scripts/generate.py without loading the game assemblies.
internal static class HeroCatalog
{
    public static readonly Dictionary<(string, string), string> Tags = [];
}

internal static class Program
{
    private const string Usage = """
        dotnet run --project tests/TeaArtPreview -- [角色 牌号] [--out 目录]
        不写角色和牌号时，导出七个徽记和每人三条路线的代表牌。
        角色支持 Nano、Komori、Rin、Aine、Oto、Uru、Shiori，也可填中文名。
        牌号如 C03、R12。输入 badge 可单独导出角色徽记。
        """;

    private const string Page = """
        <!doctype html>
        <html lang="zh-CN"><meta charset="utf-8">
        <meta name="viewport" content="width=device-width, initial-scale=1">
        <title>小菜茶会 · 纹章图鉴</title>
        <style>
        *{box-sizing:border-box}
        body{background:#101124;color:#fff3d4;font-family:system-ui,sans-serif;margin:0;padding:clamp(18px,4vw,60px)}
        main{margin:auto;max-width:1340px}
        h1{font:600 clamp(27px,3vw,42px)/1.3 serif;letter-spacing:.06em;margin:0 0 10px}
        p{font-size:14px;color:#babbd1;margin:0 0 1.2rem}
        section{display:grid;grid-template-columns:150px repeat(3,1fr);align-items:center;
          gap:20px;border-top:1px solid #34334e;padding:22px 0}
        section.single{display:block;max-width:680px}
        a{display:block;text-decoration:none;color:inherit;min-width:0}
        a:hover,a:focus-visible{color:var(--tint)}
        img{display:block;width:100%;border-radius:6px}
        a.badge{color:var(--tint);text-align:center}
        a.badge img{width:76%;max-width:224px;margin:auto}
        strong{display:block;margin-top:8px;font-size:16px}
        span{display:block;margin-top:3px;color:#babbd1;font-size:13px;line-height:1.5}
        @media(max-width:880px){section{grid-template-columns:repeat(2,1fr)}a.badge img{width:51%}}
        @media(max-width:500px){section{grid-template-columns:1fr}a.badge img{max-width:140px}}
        </style>
        <main><h1>小菜茶会 · 纹章图鉴</h1><p>点击图案保存 SVG。大图对应主要流派，双流派牌的副图案标出第二条路线。</p>
        """;

    static int Main(string[] args)
    {
        if (args.Contains("--help")) { Console.WriteLine(Usage); return 0; }
        var output = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../preview"));
        var words = new List<string>();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--out" && i + 1 < args.Length) output = Path.GetFullPath(args[++i]);
            else words.Add(args[i]);
        }
        if (words.Count is not (0 or 2)) { Console.Error.WriteLine(Usage); return 2; }
        bool single = words.Count == 2;
        string data = Path.Combine(AppContext.BaseDirectory, "data");
        using var heroes = JsonDocument.Parse(File.ReadAllText(Path.Combine(data, "heroes.json")));
        var html = new StringBuilder(Page);
        var pictures = new Dictionary<string, string>();
        int checkedCount = 0;

        foreach (var hero in heroes.RootElement.EnumerateObject())
        {
            string key = hero.Name, name = hero.Value[0].GetString()!, color = hero.Value[2].GetString()!;
            bool include = !single || key.Equals(words[0], StringComparison.OrdinalIgnoreCase) || name == words[0];
            var samples = new HashSet<string>();
            var cards = File.ReadLines(Path.Combine(data, key + ".txt")).Select(s => s.Split('|'))
                .Prepend(["", name, "", "", hero.Value[3].GetString()!]);
            if (include) html.Append($"<section style='--tint:#{color}' class='{(single ? "single" : "row")}'>");
            foreach (var row in cards)
            {
                string id = row[0], tag = row[4];
                bool badge = id == "";
                string suffix = badge ? "badge" : id;
                if (!badge) HeroCatalog.Tags.Add((key, id), tag);
                string svg = TeaArt.Svg(key, id, color);
                var root = XDocument.Parse(svg).Root!;
                if (root.Name != XNamespace.Get("http://www.w3.org/2000/svg") + "svg" ||
                    (string?)root.Attribute("width") != (badge ? "224" : "400") ||
                    (string?)root.Attribute("height") != (badge ? "224" : "200"))
                    throw new InvalidDataException($"无效的 SVG · {key} {suffix}");
                checkedCount++;
                if (single)
                {
                    if (!include || !suffix.Equals(words[1], StringComparison.OrdinalIgnoreCase)) continue;
                }
                else if (!badge && (tag == "通用" || tag.Contains('/') || !samples.Add(tag))) continue;

                string file = $"{key}_{suffix}.svg";
                pictures.Add(file, svg);
                string uri = "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));
                string caption = WebUtility.HtmlEncode(badge ? name : $"{id} · {row[1]}");
                string note = WebUtility.HtmlEncode((single && !badge ? name + " · " : "") + tag.Replace("/", " ＋ "));
                html.Append($"<a class='{(badge ? "badge" : "card")}' href='{uri}' download='{file}'>" +
                    $"<img src='{uri}' alt='{caption}'><strong>{caption}</strong><span>{note}</span></a>");
            }
            if (!single && samples.Count != 3) throw new InvalidDataException($"{name} 缺少三条路线的独立牌面。");
            if (include) html.Append("</section>");
        }
        if (pictures.Count == 0) { Console.Error.WriteLine("未找到对应角色或牌号。\n" + Usage); return 2; }
        Directory.CreateDirectory(output);
        foreach (var pair in pictures) File.WriteAllText(Path.Combine(output, pair.Key), pair.Value);
        string path = Path.Combine(output, single ? Path.ChangeExtension(pictures.Keys.Single(), "html") : "index.html");
        File.WriteAllText(path, html.Append("</main></html>").ToString());
        Console.WriteLine($"校验通过 {checkedCount} 份 SVG，已导出 {pictures.Count} 份。\n{path}");
        return 0;
    }
}

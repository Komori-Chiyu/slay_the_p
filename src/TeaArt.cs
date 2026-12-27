#if !TEA_ART_PREVIEW
using Godot;
#endif
using System.Text;

namespace Tea;

// A hand-drawn emblem for each hero and variations for their three card families.
// Coordinates in the emblem are relative to its centre, roughly -80 to 80.
internal static partial class TeaArt
{
#if !TEA_ART_PREVIEW
    private static readonly Dictionary<(string, string, string), Texture2D> Cache = new();

    public static Texture2D Portrait(string hero, string id, string hex) => CardArt.Get(hero,id) ?? Texture(hero, id, hex);
    public static Texture2D Badge(string hero, string hex) => Texture(hero, "", hex);

    private static Texture2D Texture(string hero, string id, string hex)
    {
        lock (Cache)
        {
            var key = (hero, id, hex);
            if (Cache.TryGetValue(key, out var cached) && GodotObject.IsInstanceValid(cached)) return cached;
            using var image = new Godot.Image();
            if (image.LoadSvgFromString(Svg(hero, id, hex)) != Error.Ok)
            {
                GD.PushWarning($"TeaParty: could not draw {hero} {id}.");
                using var tile = Godot.Image.CreateEmpty(16, 16, false, Godot.Image.Format.Rgba8);
                tile.Fill(new Color(hex));
                return Cache[key] = ImageTexture.CreateFromImage(tile);
            }
            image.GenerateMipmaps();
            return Cache[key] = ImageTexture.CreateFromImage(image);
        }
    }
#endif

    private const string Ink = "#16172e", Light = "#fff3d4", Gem = "url(#gem)";
    private static string Path(string d, string fill = Gem, string line = Ink, int w = 4) =>
        $"<path d='{d}' fill='{fill}' stroke='{line}' stroke-width='{w}'/>";
    private static string Pen(string d, string line = Light, int w = 4) => Path(d, "none", line, w);
    private static string Oval(int x, int y, int rx, int ry, string fill, string line = Ink, int w = 4) =>
        $"<ellipse cx='{x}' cy='{y}' rx='{rx}' ry='{ry}' fill='{fill}' stroke='{line}' stroke-width='{w}'/>";
    private static string Disc(int x, int y, int r, string fill, string line = Ink, int w = 4) =>
        Oval(x, y, r, r, fill, line, w);
    private static string Group(string transform, string content) =>
        $"<g transform='{transform}'>{content}</g>";
    private static string Mirror(string part) => part + Group("scale(-1 1)", part);
    private static string Turn(int angle, string part) => Group($"rotate({angle})", part);
    private static string Star(int x, int y, int r, string color = Light) =>
        Group($"translate({x} {y}) scale({r})", "<path d='M0 -1 Q.13 -.15 .73 0 Q.13 .15 0 1 Q-.13 .15 -.73 0 Q-.13 -.15 0 -1Z' fill='" + color + "'/>");

    private static string Bat(string accent) =>
        Mirror(Path("M0 10 Q19 -44 86 -46 Q60 -20 75 9 Q43 -2 40 29 Q20 20 0 56Z") +
               Pen("M7 14 Q28 -16 63 -32 M40 23 Q37 -1 63 -32", Ink, 3)) +
        Path("M-23 -31 L0 -14 L23 -31 L17 7 L0 39 L-17 7Z", accent) +
        Star(0, 1, 18);

    private static string Drop(string accent) =>
        Path("M0 -71 C-4 -39 -46 -15 -46 15 A46 46 0 0 0 46 15 C46 -15 4 -39 0 -71Z", accent) +
        Pen("M-27 1 Q-39 24 -15 37", Light, 6) + Star(7, 3, 22);

    private static string Keys(string accent) =>
        Group("rotate(-12)", Path("M-62 -32 L62 -32 L62 42 L-62 42Z", Light) +
            Pen("M-37 -32V42 M-12 -32V42 M12 -32V42 M37 -32V42", Ink, 3) +
            Path("M-44 -32H-30V11H-44Z M-19 -32H-5V11H-19Z M30 -32H44V11H30Z", Ink) +
            Path("M-62 -44H62V-32H-62Z", accent)) + Star(35, -56, 19);

    private static string Swap(string accent) =>
        Turn(-15, Path("M-61 0 Q-42 -44 9 -41 L9 -64 L63 -24 L9 10 L9 -11 Q-32 -18 -61 0Z", Light) +
            Turn(180, Path("M-61 0 Q-42 -44 9 -41 L9 -64 L63 -24 L9 10 L9 -11 Q-32 -18 -61 0Z", accent)));

    private static string Penguin() =>
        Path("M-47 -4 C-48 -80 48 -80 47 -4 L66 35 L42 23 Q0 84 -42 23 L-66 35Z", Ink, Light, 5) +
        Path("M0 -12 C-32 -48 -45 7 -24 29 Q0 60 24 29 C45 7 32 -48 0 -12Z", Light) +
        Mirror(Disc(18, -3, 4, Ink)) + Path("M-13 6 L0 19 L13 6 L0 1Z", "#f7af49", Ink, 2);

    private static string ThreadBat(string accent) =>
        Mirror(Path("M29-2Q47-4 49-35Q74-26 86 9Q65-1 57 14Q47 10 34 18Z",
            "#090912", accent, 5)) +
        Path("M-43 6Q-43-24-18-47L0-30L18-47Q43-24 43 6C43 57-43 57-43 6Z",
            "#080811", accent, 5) +
        Mirror(Turn(32, Oval(13,-8,6,12,"#ff263f","none",0)));

    private static string RourouFace() =>
        Mirror(Path("M39-8L60-28Q78-20 84 0Q71-5 65 8Q56 1 49 13L36 6Z",
            "#655e78", Light, 4)) +
        Path("M-49 1Q-68-62-19-46Q0-40 19-46Q68-62 49 1Q71 59 24 48Q0 42-24 48Q-71 59-49 1Z",
            "#d67513", Light, 5) +
        Path("M-46 0Q-63-55-18-42Q0-36 18-42Q63-55 46 0Q54 43 20 31Q0 27-20 31Q-54 43-46 0Z",
            "#ffa348","none",0) +
        Mirror(Disc(17,-14,5,"#44232b","none",0) + Disc(34,-30,5,"#ffebb8","none",0)) +
        Pen("M-10-2Q-5 6 0-1Q5 6 10-2","#9e3714",4);

    private static string StarBear() =>
        Pen("M-2-42L3-53 -3-59 4-66",Light,5) + Disc(4,-66,8,"#ffe175",Light,2) +
        Mirror(Disc(36,-35,20,"#a1dfb3",Light,4) + Disc(36,-35,11,"#fff2c1","none",0)) +
        Oval(0,1,50,45,"#a1df91",Light,4) + Oval(0,-3,48,39,"#d8f9a2","none",0) +
        Mirror(Oval(17,-12,4,10,"#182437","none",0) + Disc(25,3,3,"#ffffff","none",0)) +
        Turn(-17, Pen("M-48-7C-100-4-89 24 0 24S100-4 48-7", Ink,10) +
            Pen("M-48-7C-100-4-89 24 0 24S100-4 48-7",Light,6));

    private static string Halo(string accent) =>
        Mirror(Turn(-32, Oval(0, 0, 76, 25, "none", Ink, 14) +
                         Oval(0, 0, 76, 25, "none", Light, 7))) +
        Group("scale(.61)", Drop(accent)) + Star(0, -54, 13);

    private static string Healing(string accent) =>
        Path("M-20 -60H20V-20H60V20H20V60H-20V20H-60V-20H-20Z", Light) +
        Path("M0 -7 C-19 -30 -35 -6 0 20 C35 -6 19 -30 0 -7Z", accent, Ink, 2);

    private static string Ice() =>
        string.Concat(Enumerable.Range(0, 6).Select(i => Turn(i * 60,
            Pen("M0 0V-63 M-18 -47L0 -32L18 -47", Ink, 13) +
            Pen("M0 0V-63 M-18 -47L0 -32L18 -47", "#a8f4ff", 7)))) +
        Path("M0 -24L21 -12V12L0 24L-21 12V-12Z", Light) + Star(0, 0, 15, "#4086bf");

    private static string Fire() =>
        Path("M-4 -74 C12 -34 -29 -36 -18 1 Q-36 -6 -38 -24 C-87 58 -3 79 31 51 Q71 25 41 -36 Q38 -10 27 -8 Q31 -50 -4 -74Z", "#ff785d") +
        Path("M4 -11 C4 7 -23 20 -18 39 Q-1 63 19 39 Q30 18 4 -11Z", "#ffe396", "#ffe396", 1);

    private static string Peach() =>
        Path("M1 -26 Q-9 -67 -56 -61 Q-41 -21 1 -26 Q16 -77 56 -63 Q37 -25 1 -26Z", "#94e4ac") +
        Path("M0 -20 C-53 -61 -92 18 0 62 C92 18 53 -61 0 -20Z", "#fe937f") +
        Path("M0 -20 C-53 -61 -92 18 0 62 Q-30 6 0 -20Z", "#98eaff") +
        Star(-27, -3, 13) + Star(28, 9, 22);

    private static string Coin() =>
        Disc(0, 0, 60, Gem) + Disc(0, 0, 48, "none", Light, 3) +
        Path("M0 -34L32 0L0 34L-32 0Z", Ink) + Star(0, 0, 21, "#ffe8a3") +
        Star(-36, -44, 24);

    private static string Talons(string accent) =>
        Disc(0, 0, 53, "#852e22", Ink, 4) +
        Path("M-54 45 Q-51 -12 -16 -52 L-16 -22 Q-39 2 -54 45Z", accent) +
        Path("M-29 65 Q-21 -16 28 -67 L24 -28 Q-5 -3 -29 65Z", Light) +
        Path("M9 56 Q18 -3 61 -41 L51 -8 Q29 10 9 56Z", Gem) +
        Star(-46, -46, 20, accent);

    private static string Paw(string accent) =>
        Mirror(Turn(13, Oval(19, -41, 14, 22, Light)) + Turn(31, Oval(37, -34, 13, 20, accent))) +
        Path("M0 -11 Q-21 -14 -47 29 Q-56 69 -10 53 L0 50 L10 53 Q56 69 47 29 Q21 -14 0 -11Z") +
        Star(0, 23, 26, Ink) + Star(0, 23, 16, accent);

    private static string Planet(string accent) =>
        Disc(0, 0, 47, Gem) +
        Turn(-24, Pen("M-42 -17C-109 -8 -85 17 0 17S109 -8 42 -17", Ink, 13) +
                  Pen("M-42 -17C-109 -8 -85 17 0 17S109 -8 42 -17", accent, 7)) +
        Star(-12, -12, 21) + Star(32, -50, 12);

    private static string Moon(string accent) =>
        Path("M16 -65 C-56 -70 -89 26 -16 57 Q41 83 68 10 Q26 45 -4 9 Q-32 -22 16 -65Z", Light) +
        Star(32, -22, 32, accent) + Star(1, -3, 12) + Star(6, 42, 11, Ink);

    private static string Pillow() =>
        Turn(-18, Path("M-50 -30 Q-70 -67 -31 -44 Q0 -51 31 -44 Q70 -67 50 -30 Q60 0 50 30 Q70 67 31 44 Q0 51 -31 44 Q-70 67 -50 30 Q-60 0 -50 -30Z", Light) +
            Pen("M-37 -25L-24 -14 M24 14L37 25 M-37 25L-24 14 M24 -14L37 -25", "#8f80be", 5) + Star(0, 0, 18, "#8f80be"));

    private static string Sound(string accent) =>
        Mirror(Pen("M17 -37V37 M35 -20V20 M53 -10V10", accent, 10)) +
        Pen("M0 -56V56", Light, 10) + Star(51, -41, 16);

    private static string Emblem(string hero, string tag, string accent) => (hero, tag) switch
    {
        ("Nano", "离场") => Group("scale(.85)", Drop("#ef5b70")) + Mirror(Star(49, -11, 15)),
        ("Nano", "合奏") => Keys(accent),
        ("Nano", "养蝠") => Group("scale(.86)", ThreadBat(Light)),
        ("Nano", _) => Bat(accent),
        ("Komori", "企鹅") => Penguin(),
        ("Komori", "肉肉") => Group("scale(.86)", RourouFace()),
        ("Komori", _) => Swap(accent),
        ("Rin", "残血") => Drop(accent),
        ("Rin", "回血追击") => Healing(accent),
        ("Rin", _) => Halo(accent),
        ("Aine", "冷藏") => Ice(),
        ("Aine", "热端") => Fire(),
        ("Aine", _) => Peach(),
        ("Oto", "物理") => Talons(accent),
        ("Oto", "花钱") => Group("translate(27 -19) scale(.67)", Coin()) + Group("translate(-20 14) scale(.85)", Coin()),
        ("Oto", _) => Coin(),
        ("Uru", "轮换") => Planet(accent),
        ("Uru", "自动") => Group("scale(.86)", StarBear()),
        ("Uru", "蓄力") => Path("M10 -77L-48 11H-8L-23 73L51 -14H13L33 -77Z", accent) + Star(44, -41, 15),
        ("Uru", _) => Paw(accent),
        ("Shiori", "物理") => Pillow(),
        ("Shiori", "持续") => Sound(accent),
        _ => Moon(accent)
    };

    internal static string Svg(string hero, string id, string hex)
    {
        bool badge = id.Length == 0;
        string primary = "#" + hex;
        var (shade, shine, accent) = hero switch
        {
            "Nano" => ("#412042", "#ffe997", "#ef6770"),
            "Komori" => ("#233663", "#f7f8ff", "#f3969d"),
            "Rin" => ("#521838", "#ffbb74", "#ff4c54"),
            "Aine" => ("#522164", "#ffbcbc", "#83f8ff"),
            "Oto" => ("#4f3024", "#ffed71", "#7ef7ec"),
            "Uru" => ("#084755", "#81ffbd", "#ffe79d"),
            _ => ("#2e265b", "#cac3ff", "#ffd795")
        };
        var tags = HeroCatalog.Tags.GetValueOrDefault((hero, id), "").Split('/');
        // Use a stable seed: process-local hashes would change the art on every launch.
        int seed = 1;
        foreach (char c in hero + id) seed = unchecked(seed * 31 + c);
        var random = new System.Random(seed);
        string glyph = Emblem(hero, tags[0], accent);
        if (hero=="Komori" && id is "T01" or "T02")
            glyph += id=="T01"
                ? Path("M-42 58L-2 31L-5 46L42 25L10 59L10 50Z", "#ff5645", Light, 4)
                : Path("M14 24L39 16L64 24Q64 54 39 69Q14 54 14 24Z", "#347ee0", Light, 4)
                    + Star(39, 40, 14);
        var body = new StringBuilder();
        if (badge)
        {
            body.Append(Disc(0, 0, 103, "url(#sky)", Ink, 7));
            body.Append(Disc(0, 0, 94, "none", primary, 5));
            body.Append(Disc(0, 0, 87, "none", Light, 1));
            for (int i = 0; i < 8; i++)
                body.Append(Turn(45 * i, Path("M0 -103L7 -93L0 -82L-7 -93Z", shine, Ink, 3)));
            body.Append(glyph);
        }
        else
        {
            string edge = id[0] switch { 'R' or 'A' => "#ffdb7c", 'U' or 'M' => "#b7e2fa", _ => primary };
            int x = random.Next(-35, 36), y = random.Next(-8, 9);
            int tilt = random.Next(-23, 24);
            int rays = random.Next(8, 16);
            body.Append("<rect width='400' height='200' x='-200' y='-100' fill='url(#sky)'/>");
            var scene = new StringBuilder();
            // Faceted rays and orbit lines extend beyond the crop of the in-game frame.
            for (int i = 0; i < rays; i++)
            {
                int angle = tilt + i * 360 / rays;
                string ray = $"M0 0L-12 -290L{random.Next(28, 86)} -290Z";
                scene.Append(Turn(angle, Path(ray, i % 2 == 0 ? primary : Ink, "none", 0)));
            }
            body.Append(Group($"translate({x} {y})", $"<g opacity='.17'>{scene}</g>"));
            for (int i = 0; i < 39; i++)
            {
                int px = random.Next(-196, 197), py = random.Next(-96, 97);
                if (Math.Abs(px - x) < 77) continue;
                body.Append(i % 4 == 0 ? Star(px, py, random.Next(4, 13), i % 8 == 0 ? shine : Light)
                    : Disc(px, py, random.Next(1, 3), i % 2 == 0 ? edge : primary, "none", 0));
            }
            var backdrop = new StringBuilder();
            int curve = random.Next(24, 76);
            backdrop.Append(Turn(tilt, Oval(0, 0, 186, curve, "none", primary, 3) +
                Oval(0, 0, 197, curve + 6, "none", Light, 1)));
            backdrop.Append(Turn(-tilt * 2, Oval(0, 0, 142, 68, "none", edge, 1)));
            if (id[0] is 'R' or 'A')
            {
                for (int i = 0; i < 12; i++)
                    backdrop.Append(Turn(tilt + i * 30, Path("M-13 -78L0 -110L13 -78Z", edge, Ink, 2)));
            }
            backdrop.Append(Disc(0, 0, 83, "url(#sky)", Ink, 8));
            backdrop.Append(Disc(0, 0, 83, "none", edge, 3));
            backdrop.Append(Disc(0, 0, 77, "none", primary, 1));
            int markers = random.Next(3, 9);
            for (int i = 0; i < markers; i++)
                backdrop.Append(Turn(tilt + i * 360 / markers, Star(0, -82, 10, Light)));
            backdrop.Append(Turn(tilt / 2, glyph));
            body.Append(Group($"translate({x} {y})", backdrop.ToString()));
            // Hybrid cards carry the secondary motif on the same orbit.
            if (tags.Length > 1)
            {
                int side = x > 0 ? -1 : 1;
                string companion = Disc(0, 0, 88, Ink, edge, 8) + Emblem(hero, tags[1], accent);
                body.Append(Group($"translate({x + side * 99} {y + 33}) scale(.36)", companion));
            }
            body.Append(Mirror(Path("M200 -100L160 -100L192 -84V-38L200 -27Z M200 100L155 100L192 85V55L200 41Z",
                Ink, edge, 2)));
        }
        string size = badge ? "width='224' height='224' viewBox='-112 -112 224 224'"
                            : "width='400' height='200' viewBox='-200 -100 400 200'";
        return $"""
            <svg xmlns="http://www.w3.org/2000/svg" {size}>
            <defs>
              <linearGradient id="gem" x1="0%" x2="25%" y1="0%" y2="100%">
                <stop offset="0%" stop-color="{shine}"/><stop offset="100%" stop-color="{primary}"/>
              </linearGradient>
              <radialGradient id="sky">
                <stop offset="0%" stop-color="{primary}"/><stop offset="54%" stop-color="{shade}"/>
                <stop offset="100%" stop-color="{Ink}"/>
              </radialGradient>
            </defs>
            <g stroke-linejoin="round" stroke-linecap="round">{body}</g>
            </svg>
            """;
    }
}

using Godot;

namespace Tea;

// Reuse the card emblems with simpler silhouettes and a high-contrast rim.
// Counter glyphs share a 256-unit canvas with the three Komori stances.
internal static partial class TeaArt
{
    internal static Image PowerImage(PowerModel power)
    {
        var image=new Image();
        var svg=$"<svg xmlns='http://www.w3.org/2000/svg' width='256' height='256' viewBox='0 0 256 256'>{CounterIcon(power)}</svg>";
        if(image.LoadSvgFromString(svg)!=Error.Ok || !image.GetUsedRect().HasArea())
        {
            image.Dispose();
            throw new InvalidDataException($"Empty status icon {power.GetType().Name}");
        }
        image.Resize(128,128,Image.Interpolation.Lanczos);
        image.FixAlphaEdges();
        return image;
    }

    // The two bats have different wing poses, palettes and foreground symbols.
    // The lower-right corner is reserved for the game's stack count.
    static string BatBadge(bool guarding)
    {
        string edge=guarding?"#ffcf72":"#cfadff";
        string wing=Mirror(
            Path("M19-18Q42-19 53-48Q77-36 84 0Q65-9 56 13Q46 5 31 21Z","#574171",edge,5)+
            Pen("M33-10L52-35L57-5","#b5a0e9",4));
        string head=Path("M-38 7Q-49-19-31-53L-7-36H8L31-53Q49-19 38 7Q22 40 0 43Q-26 38-38 7Z",
            "#211934",edge,5)+
            Mirror(Turn(34,Oval(9,-18,7,14,"#ff4661","none",0)))+
            Mirror(Path("M11 5H21L15 15Z",Light,"none",0));
        return Group("translate(0 -6)",wing+head)+(guarding
            ? Path("M-39 15L0 4L39 15Q37 56 0 73Q-37 56-39 15Z","#d94537",Light,6)+
              Path("M0 10L33 20Q30 52 0 66Z","#922042","none",0)+Star(0,36,25,"#ffea87")
            : Path("M-66 26L7 0L-2 24L62 7L-41 73L-16 40Z","#ff4455",Light,6));
    }

    static string SlumberMoon() =>
        Path("M6-68A68 68 0 1 0 68 10Q32 41-3 8Q-35-26 6-68Z","#ffc15d",Light,5)+
        Path("M-10-59Q-39-19-10 14Q14 41 48 32Q11 62-28 39Q-83-4-10-59Z","#ffeb9e","none",0)+
        Pen("M-53-3Q-45 10-35-2","#673458",6)+
        Pen("M14-60H54L16-20H56","#e8ceff",10)+Star(6,-1,15)+Star(63,-39,9);

    static string CounterIcon(PowerModel power)
    {
        const string mint = "#63edbc", sky = "#80ddff", lilac = "#c3a3ff",
            pink = "#ff84a0", gold = "#ffc458", red = "#ff725e";
        var (color, glyph) = power switch
        {
            TeaHomeStance => (sky, Path("M0-71L57-47Q56 34 0 72Q-56 34-57-47Z","#455482",Light,6)+
                Group("translate(-6 -5) scale(.57)",Moon(gold))+Star(22,-22,16)),
            TeaMoriStance => (mint, Turn(11, Mirror(Path("M8 13L61-44L47 22L6 54Z","#3ca6a0",mint,5))+
                Path("M13-74L-42 11H-8L-22 68L44-14H9L32-74Z",Light,Ink,5))),
            TeaPenguinStance => (sky, Group("translate(0 9) scale(1.1)",Penguin())+
                Path("M-28-40L-38-65L-12-56L0-76L14-56L37-65L28-40Z",gold,Light,4)),
            TeaTransformCharge => (sky, Group("translate(-11 -6) scale(.87)",Penguin())+
                Path("M32-22L-9 30H16L3 69L61 8H35L52-22Z",gold,Light,5)+Star(-48,-41,20)),
            TeaFormChanges => (mint, Swap(mint)),
            TeaRourou => (gold, Turn(-9, RourouFace())),
            TeaFrontBat => (gold, BatBadge(true)),
            TeaRearBat => (lilac, Turn(10,BatBadge(false))),
            TeaBatExit => (pink, Group("translate(-9 9) rotate(-15) scale(.82)",ThreadBat(pink))+
                Pen("M-48 52L47-55",Ink,21)+Pen("M-48 52L47-55","#ff6786",12)+Star(44,-54,19)),
            TeaAlternation => (gold, Group("translate(0 2) scale(.91)",Keys(gold))+
                Turn(-12, Pen("M-39-53H16M4-66L19-53L4-41",gold,9)+
                    Pen("M34 57H-24M-12 45L-27 57L-12 69",sky,9))),
            TeaBatEcho => (red, Group("translate(-21 0) scale(.68)",ThreadBat(red))+
                Pen("M36-31Q59 0 36 31M51-48Q84 0 51 48",gold,8)),
            TeaBatDouble => (sky, Group("translate(0 -35) scale(.72)", ThreadBat(lilac)) +
                Group("translate(0 31) scale(.72)", ThreadBat(gold))),
            TeaPetLine => (mint, StarBear()),
            TeaEvoke => (gold, Planet(Light)),
            TeaFocus => (red, Disc(0,0,48,"none",Light,9) + Disc(0,0,19,red) +
                Pen("M-72 0H-36M36 0H72M0-72V-36M0 36V72", red, 14)),
            TeaSleepiness => (lilac, SlumberMoon()),
            TeaAsleep => (sky, Group("translate(-6 13) scale(.92)",Pillow())+
                Pen("M5-61H49L9-23H53",Ink,16)+Pen("M5-61H49L9-23H53",sky,10)),
            TeaSleepWard => (lilac, Path("M0-66L57-40Q55 27 0 68Q-55 27-57-40Z","#594592",lilac,7)+
                Group("translate(-3 -5) scale(.54)",Moon(gold))+
                Pen("M-42 44L46-41",Ink,16)+Pen("M-42 44L46-41",red,9)),
            TeaScales => (mint, Path("M0-68Q25-28 54-18Q49 30 0 66Q-49 30-54-18Q-25-28 0-68Z") +
                Pen("M-43 2L0 31 43 2", Ink, 7) + Star(0,-9,25)),
            TeaInterest => (gold, Coin()),
            TeaClaw => (red, Talons(gold)),
            TeaZeroAttacks => (sky, Oval(0,0,41,56,"none",sky,13) +
                Path("M19-72L-53 6H-7L-21 74 56-14H10Z", Light)),
            TeaDeals => (gold, Emblem("Oto", "花钱", gold)),
            TeaHalo => (pink, Pen("M0 18V60M-31 62H31",Light,12)+
                Path("M-49-65H49Q67 19 0 26Q-67 19-49-65Z","#6a3a65",Light,8)+
                Path("M-43-33Q-24-44 0-32T43-33Q44 15 0 19Q-44 15-43-33Z","#e92f58",pink,4)+
                Pen("M-31-41Q-34-19-21-8",Light,7)+Star(52,-47,21)),
            TeaHits => (red, Path("M-65-45L-13-25 27-69 23-19 71-9 29 21 44 61-7 40-54 62-39 10Z")
                + Star(0,0,43)),
            TeaHealing => (mint, Healing("#37bd95")),
            TeaLowHealth => (red, Path("M0-25C-52-88-108-4 0 61C108-4 52-88 0-25Z", red)
                + Pen("M-65 0H-23L-8 25 9-22 23 0H65", Light, 10)),
            TeaCold => (sky, Ice()),
            TeaHot => (red, Fire()),
            TeaFrozen => (sky, Turn(-10, Path("M-48-62H48V62H-48Z", Gem, Light, 6)
                + Group("scale(.63)", Ice()))),
            TeaContrast => (pink, Peach()),
            TeaHotAttack => (gold, Path("M-65 9L2-46V-20L59-59V-9L-10 43V18L-65 63Z", gold)
                + Star(-36,-36,27)),
            TeaProjection => (lilac,
                Path("M0-65Q23-48 54-46Q59 30 0 71Q-59 30-54-46Q-23-48 0-65Z","#653faa",Light,6) +
                Path("M0-54Q18-41 44-38Q45 17 0 57Z","#b898ff","none",0) +
                Star(-6,-8,39) + Star(26,-31,16)),
            TeaSolar => (gold, string.Concat(Enumerable.Range(0,8).Select(i =>
                Turn(45*i, Path("M-13-43L0-76 13-43Z",gold,"none",0)))) +
                Disc(0,0,36,"#ff983a",Light,5) + Star(0,0,29)),
            TeaDraft => (sky, Turn(10,
                Path("M-42-50H48V53H-42Z","#daf5ff","#458bdc",5) +
                Path("M-50-60H36Q57-60 48-39H-42Q-34-55-50-60ZM50 59H-36Q-57 59-48 38H42Q34 54 50 59Z",
                    "#64b6ef",Light,4) +
                Pen("M-27 16L-8-8 8 8 19-4 33 13","#365795",7) + Disc(15,-19,7,"#458bdc","none",0))),
            _ => throw new ArgumentOutOfRangeException(nameof(power),power.GetType().Name)
        };
        return $"""
            <defs><linearGradient id="gem" x1="0%" x2="40%" y1="0%" y2="100%">
            <stop offset="0%" stop-color="{Light}"/><stop offset="100%" stop-color="{color}"/>
            </linearGradient>
            <linearGradient id="enamel" x1="0%" x2="25%" y1="0%" y2="100%">
            <stop offset="0%" stop-color="#514567"/><stop offset="68%" stop-color="#27203d"/>
            <stop offset="100%" stop-color="#151731"/></linearGradient></defs>
            <g transform="translate(128 128)" stroke-linecap="round" stroke-linejoin="round">
            {Disc(0,0,119,Ink,Ink,9)}{Disc(0,0,110,"url(#enamel)",color,10)}
            {Pen("M-91-61 Q-66-101-28-106",Light,6)}
            {Group("translate(-3 -4) scale(1.34)", glyph)}
            </g>
            """;
    }
}

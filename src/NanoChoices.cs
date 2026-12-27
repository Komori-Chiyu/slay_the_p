using Godot;

namespace Tea;

internal sealed partial class NanoKit
{
    // Use native select/skip and multiplayer choice signalling, exactly like
    // the Rourou orders. Only the chosen position is needed for resolution.
    Task<int> PickBat(string prompt,string frontText,string? rearText,bool optional=false) =>
        TeaChoice.Present(this,ModelDb.Card<NanoFrontChoice>(),frontText,
            ModelDb.Card<NanoRearChoice>(),rearText,optional);
}

public abstract class NanoBatChoice(bool rear) : TeaChoice(rear?"后蝠":"前蝠")
{
    public override CardPoolModel Pool => ModelDb.CardPool<NanoCards>();
    public override Texture2D CustomPortrait => TeaArt.BatOption(rear);
}

public sealed class NanoFrontChoice() : NanoBatChoice(false);
public sealed class NanoRearChoice() : NanoBatChoice(true);

internal static partial class TeaArt
{
    internal static Texture2D BatOption(bool rear)
    {
        string keyName=rear?"RearChoice":"FrontChoice";
        var key=("Nano",keyName,HeroCatalog.Nano.Color);
        lock(Cache)
        {
            if(Cache.TryGetValue(key,out var cached) && GodotObject.IsInstanceValid(cached))return cached;
            string tint=rear?"#fc677b":"#77c8f5";
            string badge=rear
                ? Path("M-30 23L-4-17L12-26L-3 5L29-14L12 18L-2 23L7 8Z",tint,Light,4)
                : Path("M0-31L28-20L26 4Q23 23 0 34Q-23 23-26 4L-28-20Z",tint,Light,5)+Star(0,0,15);
            string art=Disc(0,0,87,tint,Ink,5)+Disc(0,0,79,Ink,Light,3)
                +Mirror(Star(123,-21,17)+Star(99,37,10,tint))
                +Group("translate(0 -9) scale(1.18)",ThreadBat(Light))
                +Group("translate(0 46)",badge);
            using var image=new Image();
            if(image.LoadSvgFromString($"<svg xmlns='http://www.w3.org/2000/svg' width='400' height='200' viewBox='-200 -100 400 200'><rect x='-200' y='-100' width='400' height='200' fill='{(rear?"#52203c":"#1b395a")}'/>{art}</svg>")!=Error.Ok)
                return Portrait("Nano","B03",HeroCatalog.Nano.Color);
            image.GenerateMipmaps();
            return Cache[key]=ImageTexture.CreateFromImage(image);
        }
    }
}

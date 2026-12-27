using Godot;

namespace Tea;

internal static class CompendiumArt
{
    // Match the dimensions of the native compendium and dialogue icons.
    const int Size=85, Margin=3;
    static readonly Lazy<Dictionary<string,byte[]>> portraits=new(Slice);

    static Dictionary<string,byte[]> Slice()
    {
        using var stream=typeof(CompendiumArt).Assembly.GetManifestResourceStream("Tea.compendium.png")
            ?? throw new InvalidDataException("Missing compendium sheet");
        var png=new byte[stream.Length];
        stream.ReadExactly(png);
        using var sheet=new Image();
        if(sheet.LoadPngFromBuffer(png)!=Error.Ok || sheet.GetSize()!=new Vector2I(1774,887))
            throw new InvalidDataException("Invalid compendium sheet");
        sheet.Convert(Image.Format.Rgba8);
        // Each cell is trimmed inside the transparent gutters of the drawing.
        Dictionary<string,Rect2I> cells=new(){
            ["Nano"]=new(0,0,437,437), ["Komori"]=new(438,0,445,437),
            ["Rin"]=new(886,0,445,437), ["Aine"]=new(1333,0,441,437),
            ["Oto"]=new(0,446,440,436), ["Uru"]=new(446,446,436,436),
            ["Shiori"]=new(886,446,441,436)
        };
        Dictionary<string,byte[]> result=[];
        foreach(var (key,rect) in cells)
        {
            using var head=sheet.GetRegion(rect);
            head.FixAlphaEdges();
            head.Resize(Size-2*Margin,Size-2*Margin,Image.Interpolation.Lanczos);
            using var padded=Image.CreateEmpty(Size,Size,false,Image.Format.Rgba8);
            padded.BlitRect(head,new Rect2I(Vector2I.Zero,head.GetSize()),new Vector2I(Margin,Margin));
            padded.FixAlphaEdges();
            result[key]=padded.GetData();
        }
        return result;
    }

    internal static Image Draw(HeroData hero,bool outline)
    {
        var rgba=portraits.Value[hero.Key];
        if(!outline)return Image.CreateFromData(Size,Size,false,Image.Format.Rgba8,rgba);
        // The dialogue draws this behind the portrait and supplies its tint.
        var mask=new byte[rgba.Length];
        for(int y=Margin;y<Size-Margin;y++)
        for(int x=Margin;x<Size-Margin;x++)
        {
            byte alpha=rgba[(y*Size+x)*4+3];
            if(alpha<48)continue;
            for(int dy=-2;dy<=2;dy++)
            for(int dx=-2;dx<=2;dx++)
            {
                if(dx*dx+dy*dy>5)continue;
                int p=((y+dy)*Size+x+dx)*4;
                mask[p]=mask[p+1]=mask[p+2]=255;
                mask[p+3]=Math.Max(mask[p+3],alpha);
            }
        }
        return Image.CreateFromData(Size,Size,false,Image.Format.Rgba8,mask);
    }
}

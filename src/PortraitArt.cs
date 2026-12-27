using System.Buffers.Binary;
using Godot;

namespace Tea;

// Transparent PNG and WebP images. All paths are built from the
// seven model keys or display names and a fixed set of pose names.
internal static class PortraitArt
{
    static readonly Dictionary<string,Texture2D?> cache = [];
    static readonly Dictionary<string,Texture2D> faces = [];
    static Texture2D? builtInNano;
    static readonly System.Reflection.Assembly assembly = typeof(PortraitArt).Assembly;
    static readonly string? directory = Path.GetDirectoryName(assembly.Location);

    // A neutral pose can serve both scenes. Do not use a menu-only bust in combat.
    internal static Texture2D? Menu(HeroData hero) =>
        Find(hero,".select") ?? Find(hero,"") ?? Find(hero,".battle");

    internal static Texture2D? Battle(HeroData hero) =>
        Find(hero,".battle") ?? Find(hero,"");

    internal static Texture2D? Shop(HeroData hero) =>
        Find(hero,".shop") ?? Find(hero,"") ?? Battle(hero);

    internal static Texture2D? Camp(HeroData hero)
    {
        if(Find(hero,".camp") is {} local)return local;
        // The revised companion and controller poses are on their own sheet.
        // Leave a transparent gutter around every pose, including hats and wings.
        var (sheet,rect)=hero.Key switch {
            "Nano"   => ("tea-camp",new Rect2(9,22,416,422)),
            "Komori" => ("tea-camp-games",new Rect2(40,38,790,849)),
            "Rin"    => ("tea-camp-games",new Rect2(891,0,862,887)),
            "Aine"   => ("tea-camp",new Rect2(1340,9,420,435)),
            "Oto"    => ("tea-camp",new Rect2(6,448,415,435)),
            "Uru"    => ("tea-camp",new Rect2(453,459,425,427)),
            "Shiori" => ("tea-camp",new Rect2(926,466,407,412)),
            _        => throw new ArgumentOutOfRangeException(nameof(hero))
        };
        if(CardArt.Load(sheet) is not {} texture || texture.GetSize()!=new Vector2(1774,887))
            return Shop(hero);
        return cache[hero.Key+".camp"]=new AtlasTexture {
            Atlas=texture, Region=rect, FilterClip=true, ResourceName="TeaCamp/"+hero.Key
        };
    }

    // External poses use the same resource name, but have different pivots.
    internal static bool UsesBuiltInNano(HeroData hero) =>
        hero.Key=="Nano" && Battle(hero) is {} art && art==builtInNano;

    internal static Texture2D? Alternate(HeroData hero,int cell) =>
        cell switch { 2=>Find(hero,".mori"), 3=>Find(hero,".penguin"), _=>null };
    internal static Texture2D? Rush(HeroData hero) => Find(hero,".rush");
    internal static Texture2D? Mask(HeroData hero) => Find(hero,".mask");

    // Positions in the full-body drawings. Share the main texture
    // and select a small region for both the menu row and the top panel.
    internal static Texture2D Face(HeroData hero)
    {
        if(faces.TryGetValue(hero.Key,out var saved) && GodotObject.IsInstanceValid(saved))return saved;
        if(Find(hero,".face") is {} face)
        {
            face.ResourceName="TeaFace/"+hero.Key;
            return faces[hero.Key]=face;
        }
        if(Find(hero,"") is not {} art)return TeaArt.Badge(hero.Key,hero.Color);
        var (center,top,size)=hero.Key switch {
            "Nano"   => (.480f,.016f,.182f),
            "Komori" => (.463f,.025f,.197f),
            "Rin"    => (.503f,.062f,.188f),
            "Aine"   => (.491f,.030f,.184f),
            "Oto"    => (.529f,.052f,.179f),
            "Uru"    => (.486f,.010f,.185f),
            "Shiori" => (.486f,.065f,.183f),
            _        => (.50f,.000f,.210f)
        };
        var h=art.GetHeight();
        var w=art.GetWidth();
        var side=Math.Clamp(Mathf.RoundToInt(size*h),1,w);
        var x=Math.Clamp(Mathf.RoundToInt(w*center-side/2f),0,w-side);
        return faces[hero.Key]=new AtlasTexture {
            Atlas=art,Region=new Rect2(x,Mathf.RoundToInt(top*h),side,side),
            FilterClip=true,ResourceName="TeaFace/"+hero.Key
        };
    }

    static Texture2D? Find(HeroData hero,string suffix)
    {
        var key=hero.Key+suffix;
        if(cache.TryGetValue(key,out var found) && (found==null || GodotObject.IsInstanceValid(found)))
            return found;
        foreach(bool local in new[]{true,false})
        foreach(var name in new[]{key,hero.Name+suffix})
        foreach(var ext in new[]{".png",".webp"})
        {
            var file=name+ext;
            try
            {
                using var stream=Open(file,local);
                if(stream==null)continue;
                var texture=Decode(stream,local?null:key);
                if(!local && key=="Nano")builtInNano=texture;
                texture.ResourceName="TeaPortrait/"+key;
                GD.Print($"[TeaParty] 立绘 {file} · {texture.GetWidth()} × {texture.GetHeight()}");
                return cache[key]=texture;
            }
            catch(Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                GD.PushWarning($"[TeaParty] 忽略立绘 {file}，{e.Message}");
            }
        }
        return cache[key]=null;
    }

    static Stream? Open(string file,bool local)
    {
        if(!local)return assembly.GetManifestResourceStream("Tea.Portraits."+file);
        if(string.IsNullOrEmpty(directory))return null;
        string path=Path.Combine(directory,"portraits",file);
        return File.Exists(path)?File.OpenRead(path):null;
    }

    static Texture2D Decode(Stream stream,string? embeddedPose)
    {
        // Check declared dimensions before the decoder allocates a full image.
        Span<byte> header=stackalloc byte[30];
        long length=stream.Length;
        if(length<header.Length || length>32*1024*1024)
            throw new InvalidDataException("文件不完整或超过 32 MiB");
        stream.ReadExactly(header);
        bool webp=header[..4].SequenceEqual("RIFF"u8) && header[8..12].SequenceEqual("WEBP"u8);
        uint w,h;
        if(webp && header[12..16].SequenceEqual("VP8X"u8) && (header[20]&2)==0)
        {
            // Extended WebP stores canvas width/height minus one as two 24-bit integers.
            w=1+(BinaryPrimitives.ReadUInt32LittleEndian(header[24..])&0xffffff);
            h=1+(BinaryPrimitives.ReadUInt32LittleEndian(header[26..])>>8);
        }
        else if(webp && header[12..16].SequenceEqual("VP8L"u8) && header[20]==0x2f)
        {
            uint size=BinaryPrimitives.ReadUInt32LittleEndian(header[21..]);
            w=1+(size&0x3fff);
            h=1+((size>>14)&0x3fff);
        }
        else if(header[0]==0x89 && header[1..8].SequenceEqual("PNG\r\n\u001a\n"u8) &&
                header[12..16].SequenceEqual("IHDR"u8))
        {
            w=BinaryPrimitives.ReadUInt32BigEndian(header[16..]);
            h=BinaryPrimitives.ReadUInt32BigEndian(header[20..]);
        }
        else throw new InvalidDataException("需要透明 PNG 或静态 WebP");
        if(w==0 || h==0 || w>8192 || h>8192 || (long)w*h>16777216)
            throw new InvalidDataException("图片尺寸超限");
        byte[] input=new byte[length];
        header.CopyTo(input);
        stream.ReadExactly(input.AsSpan(header.Length));
        using var image=new Image();
        if((webp?image.LoadWebpFromBuffer(input):image.LoadPngFromBuffer(input))!=Error.Ok ||
            image.GetWidth()!=w || image.GetHeight()!=h)
            throw new InvalidDataException("无法读取立绘");
        var rect=image.GetUsedRect();
        if(!rect.HasArea() || image.DetectAlpha()==Image.AlphaMode.None)
            throw new InvalidDataException("需要透明背景和可见内容");
        // The built-in sprites are aligned on a common canvas. Keep the
        // horizontal pivot when hair disappears under the hood or a sleeve
        // moves. Leave the automatic trim for user-supplied art.
        if(embeddedPose!=null && w==1024 && h==1536)
        {
            int bottom=embeddedPose switch {
                "Komori" or "Komori.mori"=>1488, "Uru"=>1502, _=>1536
            };
            rect=new Rect2I(0,0,1024,bottom);
        }
        else if(embeddedPose=="Aine" && w==992 && h==1586)
            rect=new Rect2I(0,0,992,1586);
        using var trimmed=image.GetRegion(rect);
        if(trimmed.GetFormat()!=Image.Format.Rgba8)trimmed.Convert(Image.Format.Rgba8);
        if(Math.Max(rect.Size.X,rect.Size.Y)>1600)
        {
            float scale=1600f/Math.Max(rect.Size.X,rect.Size.Y);
            trimmed.Resize(Math.Max(1,Mathf.RoundToInt(rect.Size.X*scale)),
                Math.Max(1,Mathf.RoundToInt(rect.Size.Y*scale)),Image.Interpolation.Lanczos);
        }
        trimmed.FixAlphaEdges();
        trimmed.GenerateMipmaps();
        return ImageTexture.CreateFromImage(trimmed);
    }
}

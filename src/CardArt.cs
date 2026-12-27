using Godot;

namespace Tea;

// Original illustrations are embedded as lossless PNGs. Godot shares each
// source texture between eight portraits. Keep UV coordinates inside each panel.
internal static class CardArt
{
    static readonly Dictionary<string,Texture2D> textures=[];
    internal static Texture2D? Load(string resource)
    {
        lock(textures)
        {
            if(textures.TryGetValue(resource,out var t) && GodotObject.IsInstanceValid(t))return t;
            using var stream=typeof(CardArt).Assembly.GetManifestResourceStream("Tea."+resource+".png");
            if(stream==null)return null;
            byte[] bytes=new byte[stream.Length];
            stream.ReadExactly(bytes);
            using var image=new Image();
            if(image.LoadPngFromBuffer(bytes)!=Error.Ok)return null;
            image.GenerateMipmaps();
            return textures[resource]=ImageTexture.CreateFromImage(image);
        }
    }

    static readonly string[] heroes=["Nano","Komori","Rin","Aine","Oto","Uru","Shiori"];
    static readonly string[] highlights=["R04","R04","R02","R01","R02","R02","A02"];
    // Each column corresponds to the same hero across all three route sheets.
    static readonly string[][] routes=[
        ["C13","C01","C01","C13","C04","C12","C16"],
        ["C06","C02","C02","C02","C02","C13","C06"],
        ["C08","C15","C12","C06","C07","C07","C03"]
    ];
    static readonly Dictionary<(string,int),AtlasTexture> cards=[];
    internal static Texture2D? Get(string hero,string id)
    {
        int index=Array.IndexOf(heroes,hero);
        if(index<0)return null;
        (string sheet,int cell) = id switch {
            "Visit" => ("visits",index),
            "B01" => ("strike",index),
            "B02" => ("guard",index),
            "B03" => ("opening",index),
            "B04" => ("second",index),
            "U_TeaDuet" => ("opening",7),
            "U_TeaSwapPlates" => ("strike",7),
            "U_TeaEighthSlice" => ("guard",7),
            "R_shop" => ("rare",7),
            "C03" when hero=="Oto" => ("second",7),
            "U_TeaMisread" => ("route1",7),
            "U_TeaFriendlyChat" => ("route2",7),
            "U_TeaEarlyCall" => ("route3",7),
            _ when id==routes[0][index] => ("route1",index),
            _ when id==routes[1][index] => ("route2",index),
            _ when id==routes[2][index] => ("route3",index),
            _ when id==highlights[index] => ("rare",index),
            _ => ("",-1)
        };
        if(cell<0)return null;
        lock(cards)
        {
            if(cards.TryGetValue((sheet,cell),out var result))return result;
            if(Load(sheet) is not {} texture)return null;
            // All panels use a 1254 × 1254 canvas, with 1–3 px seams.
            // The central 608 × 304 pixels of each panel form a 2:1 portrait.
            if(texture.GetWidth()!=1254 || texture.GetHeight()!=1254)return null;
            ReadOnlySpan<int> rows = [4,317,631,945];
            var rect=new Rect2(9 + cell%2*627,rows[cell/2],608,304);
            return cards[(sheet,cell)]=new AtlasTexture{Atlas=texture,Region=rect,FilterClip=true};
        }
    }
}

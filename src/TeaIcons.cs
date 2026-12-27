using Godot;

namespace Tea;

// Each inventory entry needs its own persistent resource path. Sharing the
// starter path here made every potion and keepsake look like its owner.
internal static class TeaIcons
{
    private static readonly Dictionary<string,Texture2D> registered=new();
    private static readonly Dictionary<Type,(string Sheet,int Cell)> cells=new() {
        [typeof(TomatoJuice)]=("drinks",0), [typeof(PenguinSoda)]=("drinks",1),
        [typeof(DoubleGrapeJuice)]=("drinks",2), [typeof(CrushedIceSoda)]=("drinks",3),
        [typeof(BottledPalace)]=("drinks",4), [typeof(PetCannedFood)]=("drinks",5),
        [typeof(ThroatTea)]=("drinks",6), [typeof(WakeUpTea)]=("drinks",7),
        [typeof(RainbowSoda)]=("drinks",8),
        [typeof(BatMusicStand)]=("keepsakes",0), [typeof(RourouBadge)]=("keepsakes",1),
        [typeof(StarlightKey)]=("keepsakes",2), [typeof(OvenGloves)]=("keepsakes",3),
        [typeof(HeartCurl)]=("keepsakes",4), [typeof(StarBearMedal)]=("keepsakes",5),
        [typeof(DreamHeadphones)]=("keepsakes",6), [typeof(SeventhChair)]=("keepsakes",7),
        [typeof(SparePlug)]=("keepsakes",8),
        [typeof(ChocolateRadio)]=("promises",0), [typeof(TeaSleepy)]=("promises",1),
        [typeof(TeaReceipt)]=("promises",2), [typeof(TeaPackedCake)]=("promises",3),
        [typeof(TeaHotDish)]=("promises",4), [typeof(TeaPetErrand)]=("promises",5),
    };

    private static Texture2D? Art(HeroData info,object? model)
    {
        if(model is TeaVisit)return CardArt.Get(info.Key,"Visit");
        if(model==null || !cells.TryGetValue(model.GetType(),out var item) ||
           CardArt.Load(item.Sheet) is not {} tex)return null;
        int cell=tex.GetWidth()/3;
        if(cell<=0 || tex.GetHeight()!=cell*(item.Sheet=="promises"?2:3))return null;
        // The last row of the keepsake sheet begins a few pixels above the
        // mathematical grid line. Sample inside the transparent gutter.
        int x=item.Cell%3*cell, y=item.Cell/3*cell;
        if(item.Sheet=="keepsakes" && item.Cell>=6)y-=10;
        return new AtlasTexture {
            Atlas=tex, FilterClip=true, Region=new Rect2(x,y,cell,cell)
        };
    }
    public static string Path(HeroData info,object? model=null) =>
        Register(model?.GetType().Name ?? info.Key, () => Art(info,model) ?? TeaArt.Badge(info.Key,info.Color));

    internal static string Power(PowerModel model) => Register(model.GetType().Name, () =>
    {
        using var image=TeaArt.PowerImage(model);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    });

    internal static string Compendium(HeroData hero,bool outline) =>
        Register("Avatar_"+hero.Key+(outline?"_outline":""), () =>
        {
            using var image=CompendiumArt.Draw(hero,outline);
            image.GenerateMipmaps();
            return ImageTexture.CreateFromImage(image);
        });

    // AssetCache releases loose textures at room changes. Atlas views follow
    // the same lifetime rules as the game's own persistent UI sprite sheets.
    private static string Register(string key,Func<Texture2D> create)
    {
        string path="res://TeaParty/"+key+".tres";
        lock(registered)
        {
            if (!registered.TryGetValue(path,out var tex) || !GodotObject.IsInstanceValid(tex) ||
                tex is AtlasTexture atlas && !GodotObject.IsInstanceValid(atlas.Atlas))
            {
                var source=create();
                tex=source is AtlasTexture ? source : new AtlasTexture {
                    Atlas=source, Region=new Rect2(Vector2.Zero,source.GetSize()), FilterClip=true
                };
                tex.ResourceName="TeaParty/"+key;
                registered[path]=tex;
            }
            if(tex.ResourcePath!=path) tex.TakeOverPath(path);
        }
        return path;
    }
}

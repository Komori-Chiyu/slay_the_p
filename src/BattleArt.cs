using BaseLib.Utils.NodeFactories;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace Tea;

// Keep the original atlas available for slots without a supplied portrait.
internal static class BattleArt
{
    static readonly AtlasTexture?[] Portraits=new AtlasTexture?[9];
    static int Index(string hero)=>hero switch {
        "Nano"=>0,"Komori"=>1,"Rin"=>4,"Aine"=>5,"Oto"=>6,"Uru"=>7,"Shiori"=>8,
        _=>throw new ArgumentOutOfRangeException(nameof(hero))
    };
    static Texture2D? Frame(int cell)
    {
        if(Portraits[cell] is {} frame && GodotObject.IsInstanceValid(frame))return frame;
        if(CardArt.Load("tea-guests") is not {} sheet || sheet.GetSize()!=new Vector2(1254,1254))return null;
        // The painted sprites are not precisely centered. Boundaries run
        // through alpha-only gutters, including the sheep's left tassel.
        ReadOnlySpan<int> x=[0,410,826,1254],y=[0,405,812,1254];
        int col=cell%3,row=cell/3;
        return Portraits[cell]=new AtlasTexture {
            Atlas=sheet,FilterClip=true,
            Region=new Rect2(x[col],y[row],x[col+1]-x[col],y[row+1]-y[row])
        };
    }
    static void Dress(Sprite2D body,HeroData hero,int cell,bool mask=false,bool rush=false)
    {
        if(PortraitArt.Battle(hero) is {} normal)
        {
            var pose=hero.Key=="Komori"?PortraitArt.Alternate(hero,cell):
                rush?PortraitArt.Rush(hero):mask?PortraitArt.Mask(hero):null;
            var image=pose??normal;
            if(body.Texture!=image)
            {
                float ratio=Math.Min(228f/image.GetWidth(),StandingHeight(hero)/image.GetHeight());
                body.Texture=image;
                body.TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps;
                body.Scale=Vector2.One*ratio;
                body.Position=new Vector2(0,-.5f*ratio*image.GetHeight());
            }
            if(hero.Key=="Komori")
            {
                // Separate from texture changes: a single supplied drawing is
                // enough for the whole fight. Restore its colours on return.
                body.SelfModulate=pose!=null?Colors.White:cell switch {
                    2=>new Color("ffbdc3"),3=>new Color("ffe993"),_=>Colors.White
                };
            }
            return;
        }
        if(Frame(cell) is not {} art || body.Texture==art)return;
        body.Texture=art;
        float factor=254f/Math.Max(art.GetWidth(),art.GetHeight());
        body.Scale=Vector2.One*factor;
        body.Position=new Vector2(0,-.5f*factor*art.GetHeight()+12);
    }
    static float StandingHeight(HeroData hero)=>hero.Key=="Uru"?300f:326f;
    internal static float PetRow(HeroData hero)=>PortraitArt.Battle(hero)==null?-299f:-StandingHeight(hero)-78f;
    internal static Texture2D? Guest(HeroData info)=>Frame(Index(info.Key));
    internal static NCreatureVisuals Create(HeroData info)
    {
        var visuals=NodeFactory<NCreatureVisuals>.CreateFromResource(TeaArt.Badge(info.Key,info.Color));
        Dress(visuals.GetNode<Sprite2D>("%Visuals"),info,Index(info.Key));
        if(PortraitArt.Battle(info)!=null)
        {
            // The factory normally derives the hitbox from the source pixels.
            // Keep all poses anchored just above the same health bar instead.
            float height=StandingHeight(info)+4;
            var bounds=visuals.GetNode<Control>("%Bounds");
            bounds.Position=new(-120,-height);
            bounds.Size=new(240,height);
            visuals.GetNode<Marker2D>("%CenterPos").Position=new(0,-height*.48f);
            visuals.GetNode<Marker2D>("IntentPos").Position=new(0,-height-70);
            var shadow=Shadow(164,24,new(0,-2));
            visuals.AddChild(shadow);
            visuals.MoveChild(shadow,0);
        }
        return visuals;
    }
    internal static Sprite2D Shadow(int width,int height,Vector2 position)=>new() {
        Name="TeaShadow",Position=position,Texture=new GradientTexture2D {
            Width=width,Height=height,Fill=GradientTexture2D.FillEnum.Radial,
            FillFrom=new(.5f,.5f),FillTo=new(1,.5f),
            Gradient=new Gradient {Colors=[new Color("07051cc0"),new Color("07051c00")]}
        }
    };
    internal static void Refresh(Kit k)
    {
        if(k is KomoriKit or OtoKit or RinKit && NCombatRoom.Instance?.GetCreatureNode(k.Me)?.Visuals is {} visuals &&
           GodotObject.IsInstanceValid(visuals) && visuals.GetNodeOrNull<Sprite2D>("%Visuals") is {} sprite)
            Dress(sprite,k.Info,k is KomoriKit komori?komori.BattleFrame:Index(k.Info.Key),
                k is OtoKit { StartedWithFullScales:true },k is RinKit { Low:true });
    }
}

internal sealed partial class KomoriKit
{
    internal int BattleFrame=>form switch { Form.Mori=>2,Form.Penguin=>3,_=>1 };
}

[HarmonyPatch(typeof(NCombatRoom),nameof(NCombatRoom.SetUpBackground))]
internal static class Terrace
{
    static void Postfix(NCombatRoom __instance,IRunState __0)
    {
        if(__0.Act is not TeaAct || __instance.Background is not {} bg ||
           CardArt.Load("tea-sky") is not {} art)return;
        var sky=new TextureRect {
            Name="TeaTerrace",Texture=art,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter=Control.MouseFilterEnum.Ignore
        };
        bg.AddChild(sky);
        // Combat backgrounds are zero-sized controls at the camera origin.
        // Overscan slightly for screen shake and the camera's cursor parallax.
        void Fit()
        {
            if(!GodotObject.IsInstanceValid(sky))return;
            var area=__instance.GetViewportRect().Size;
            sky.Size=area*1.07f;
            sky.Position=-sky.Size/2;
        }
        Fit();
        __instance.Resized+=Fit;
    }
}

using BaseLib.Utils.NodeFactories;
using Godot;
using MegaCrit.Sts2.Core.Nodes.Combat;

namespace Tea;

public sealed partial class Sketch
{
    public override NCreatureVisuals CreateCustomVisuals()
    {
        if(!Family)return base.CreateCustomVisuals();
        // Only the frame is shared. Each drawing uses the actual players who
        // were alive when it was summoned, in the same order as its tooltip.
        var mount=TeaCanvas.Icon("res://TeaParty/family.tres",236,"""
            <path fill="#753c47" d="M26 32 216 16 239 216 44 237Z"/>
            <path fill="#e0ab68" stroke="#522a40" stroke-width="5" d="M11 45 218 17 246 217 36 243Z"/>
            <rect x="15" y="26" width="226" height="203" rx="10" fill="#fff0c2" stroke="#48253b" stroke-width="6"/>
            <rect x="26" y="37" width="204" height="181" rx="5" fill="#392442" stroke="#c67a3a" stroke-width="4"/>
            <path fill="#873145" d="M30 105Q128 172 226 105V214H30Z"/>
            <path fill="#ba3c41" stroke="#551e34" stroke-width="3" d="M128 29 86 8 90 44 128 35 166 44 170 8Z"/>
            <path fill="#ffdf71" stroke="#914625" stroke-width="3" d="M128 6 136 21 152 24 139 36 141 51 128 44 115 51 117 36 104 24 120 21Z"/>
            <path fill="#ffdc76" d="M37 43 40 55 51 59 40 62 37 73 34 62 24 59 34 55ZM218 43 221 55 232 59 221 62 218 73 215 62 205 59 215 55Z"/>
            """);
        var body=NodeFactory<NCreatureVisuals>.CreateFromResource(mount);
        var root=body.GetNode<Sprite2D>("%Visuals");
        int count=Subjects.Length;
        int cols=(int)Math.Ceiling(Math.Sqrt(count));
        int rows=(count+cols-1)/cols;
        float size=Math.Min(180f/cols,148f/rows);
        for(int i=0;i<count;i++)
        {
            var model=Subjects[i].Guest.Character;
            var icon=model is TeaHero tea ? PortraitArt.Face(tea.Info) : model.IconTexture;
            int row=i/cols, width=Math.Min(cols,count-row*cols);
            var pos=new Vector2((i%cols-(width-1)*.5f)*(size+6),6+(row-(rows-1)*.5f)*(size+5));
            var frame=new Sprite2D {
                Name="TeaFamilyFace"+i, Texture=icon,
                TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
                Position=pos, Scale=Vector2.One*size/Math.Max(icon.GetWidth(),icon.GetHeight())
            };
            root.AddChild(frame);
        }
        return body;
    }
}

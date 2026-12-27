using Godot;

namespace Tea;

internal static class MkkArt
{
    static readonly AtlasTexture?[] poses=new AtlasTexture?[2];
    internal static Texture2D? Get(int breed)
    {
        int i=breed-3;
        if(i<0 || i>=poses.Length)return null;
        if(poses[i] is {} old && GodotObject.IsInstanceValid(old))return old;
        if(CardArt.Load("tea-mkk") is not {} sheet)return null;
        int side=sheet.GetWidth()/2;
        return poses[i]=new AtlasTexture {
            Atlas=sheet,Region=new Rect2(i*side,0,side,sheet.GetHeight()),
            FilterClip=true,ResourceName="TeaCompanion/"+(6+breed)
        };
    }
}

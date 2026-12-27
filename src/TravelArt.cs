using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.RestSite;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Shops;

namespace Tea;

// Keep the game's scene, animation callbacks and player ordering. Only replace
// the visible artwork, once we have both a valid pose and a matching player.
[HarmonyPatch]
internal static class TravelArt
{
    static Sprite2D Place(Node parent,Texture2D pose,Vector2 ground,float height,float maxWidth)
    {
        float scale=Math.Min(height/pose.GetHeight(),maxWidth/pose.GetWidth());
        var figure=new Sprite2D {
            Name="TeaTravel",Texture=pose,TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps,
            Position=ground,Offset=new(0,-pose.GetHeight()*.5f),Scale=Vector2.One*scale
        };
        var shadow=BattleArt.Shadow(Mathf.RoundToInt(pose.GetWidth()*scale),Mathf.RoundToInt(height*.1f),
            ground-new Vector2(0,height*.027f));
        parent.AddChild(shadow);
        parent.AddChild(figure);
        return figure;
    }

    [HarmonyPostfix,HarmonyPatch(typeof(NRestSiteCharacter),"_Ready")]
    static void AtFire(NRestSiteCharacter __instance)
    {
        if(__instance.Player.Character is not TeaHero hero ||
            PortraitArt.Camp(hero.Info) is not {} pose)return;
        // ControlRoot follows the game's FlipX, and keeps the reticle above us.
        var hit=__instance.Hitbox;
        var root=hit.GetParent();
        if(root.HasNode("TeaTravel"))return;
        var ground=hit.Position+hit.Size*new Vector2(.5f,.94f);
        var figure=Place(root,pose,ground,hit.Size.Y*.91f,hit.Size.X*1.34f);
        root.MoveChild(figure,0);
        root.MoveChild(root.GetNode("TeaShadow"),0);
        foreach(var child in __instance.GetChildren().OfType<CanvasItem>())
            if(child.GetClass()=="SpineSprite")child.Hide();

        // The opening camp has a yellow-green flame. Keep some of the
        // surrounding shade even at the brightest point of the firelight.
        bool first=__instance.Player.RunState.CurrentActIndex==0;
        var low=new Color(first?"d5cdbb":"e7c8b8");
        var high=new Color(first?"f5efcd":"ffe9d8");
        figure.SelfModulate=low;
        var light=figure.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
        light.TweenProperty(figure,"self_modulate",high,.47);
        light.TweenProperty(figure,"self_modulate",low,.71);
        figure.SetMeta("tea_light",light);
    }

    [HarmonyPostfix,HarmonyPatch(typeof(NRestSiteCharacter),"HideFlameGlow")]
    static void FireOut(NRestSiteCharacter __instance)
    {
        if(__instance.Player.Character is not TeaHero)return;
        var figure=__instance.Hitbox.GetParent().GetNodeOrNull<Sprite2D>("TeaTravel");
        if(figure==null || !figure.HasMeta("tea_light"))return;
        figure.GetMeta("tea_light").As<Tween>().Kill();
        figure.RemoveMeta("tea_light");
        figure.CreateTween().TweenProperty(figure,"self_modulate",new Color("c6c4d7"),.4);
    }

    [HarmonyPostfix,HarmonyPatch(typeof(NMerchantRoom),"AfterRoomIsLoaded")]
    static void AtShop(NMerchantRoom __instance,List<Player> ____players)
    {
        // The shop inserts every new scene at child index zero. The parallel
        // lists, unlike the node tree, agree on the local player's index.
        var visuals=__instance.PlayerVisuals;
        for(int i=0;i<Math.Min(____players.Count,visuals.Count);i++)
        {
            var actor=visuals[i];
            if(____players[i].Character is not TeaHero hero || actor.HasNode("TeaTravel") ||
                PortraitArt.Shop(hero.Info) is not {} pose)continue;
            // PlayAnimation still addresses child zero even after a reparent.
            var original=actor.GetChild<CanvasItem>(0);
            var figure=Place(actor,pose,Vector2.Zero,396f,270f);
            figure.SelfModulate=new Color("eedbdd");
            original.Hide();
            var idle=figure.CreateTween().SetLoops().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            idle.TweenProperty(figure,"scale:y",figure.Scale.Y*1.009f,1.6);
            idle.TweenProperty(figure,"scale:y",figure.Scale.Y,1.6);
        }
    }

    [HarmonyPostfix,HarmonyPatch(typeof(NMerchantCharacter),"PlayAnimation")]
    static void ShopDefeat(NMerchantCharacter __instance,string __0)
    {
        if(__0!="die" || __instance.GetNodeOrNull<Sprite2D>("TeaTravel") is not {} figure)return;
        var fall=figure.CreateTween().SetParallel();
        fall.TweenProperty(figure,"rotation",-.5f,.45).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        fall.TweenProperty(figure,"modulate:a",0f,.55);
    }
}

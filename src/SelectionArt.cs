using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;

namespace Tea;

// BaseLib handles the menu, character pages and navigation. Replace only
// the selected tea character's backdrop and its short starter summary.
[HarmonyPatch(typeof(NCharacterSelectScreen),nameof(NCharacterSelectScreen.SelectCharacter))]
internal static class SelectionArt
{
    private static readonly Dictionary<string,Texture2D> seals = new();
    private static Texture2D Emblem(HeroData hero)
    {
        if(seals.TryGetValue(hero.Key,out var cached)) return cached;
        using var img=new Image();
        if(img.LoadSvgFromString(TeaArt.Svg(hero.Key,"",hero.Color),2.5f)!=Error.Ok)
            return TeaArt.Badge(hero.Key,hero.Color);
        img.GenerateMipmaps();
        return seals[hero.Key] = ImageTexture.CreateFromImage(img);
    }
    // Anchor the ring to the feet even when a wide costume fits to width.
    static void Footlight(TextureRect figure,HeroData hero)
    {
        var light=new Control { Name="TeaFootlight", MouseFilter=Control.MouseFilterEnum.Ignore,
            ShowBehindParent=true };
        figure.AddChild(light);
        light.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        light.Draw+=()=>
        {
            var box=figure.Size;
            var pixels=figure.Texture.GetSize();
            float h=Math.Min(box.Y,box.X*pixels.Y/pixels.X);
            if(h<=0)return;
            var feet=new Vector2(box.X/2,(box.Y+h)/2-h*.016f);
            light.DrawSetTransform(feet,0,new(1,.132f));
            float r=Math.Min(box.X*.37f,h*.292f);
            Color accent=new(hero.Color);
            light.DrawCircle(Vector2.Zero,r,new Color("1e224e88"));
            for(int i=0;i<12;i++)
                light.DrawCircle(Vector2.Zero,r*(1-i*.065f),new Color(accent,.055f));
            light.DrawSetTransform(Vector2.Zero);
            var rim=new Vector2[129];
            foreach(float radius in new[]{r,r*.91f})
            {
                for(int i=0;i<rim.Length;i++)
                {
                    float angle=Mathf.Tau*i/(rim.Length-1);
                    rim[i]=feet+new Vector2(Mathf.Cos(angle),.132f*Mathf.Sin(angle))*radius;
                }
                light.DrawPolyline(rim,new Color("ffe4aebe"),radius==r?2f:1f,true);
            }
            foreach(float side in new[]{-1f,1f})
            {
                var point=feet+new Vector2(side*r,0);
                light.DrawColoredPolygon([point+new Vector2(0,-12),point+new Vector2(6,0),
                    point+new Vector2(0,12),point+new Vector2(-6,0)],new Color("ffe5a2"));
            }
        };
    }
    // The native panel shrinks long relic descriptions to fit three
    // lines. Keep the full relic text discoverable on hover without
    // mutating the relic or changing the other characters' labels.
    static string Summary(HeroData info)=>info.Key switch
    {
        "Nano"=>"前蝠承伤，后蝠出击，双蝠在场即合奏。\n交替打出攻击和技能能养大牵丝蝠。",
        "Komori"=>"开战获得 1 费保留牌《翻面》。\n回古守获 3 临时敏捷，小森攻击多打 50%。",
        "Rin"=>"起始 6 点红酒。酿酒后当回合命中 3 段，\n将损失的生命酿成红酒。胜利按余量回血。",
        "Aine"=>"最左触发冷冻，最右触发炙热。\n同回合集齐两种词条制造温差，独张可双触发。",
        "Oto"=>"胜利收 6 金，每满 100 金多收 3 金。\n开战每 40 金亮一鳞，满六鳞戴上头套。",
        "Uru"=>"在头顶的宠物位编排五种 MKK。\n没有空位时，召唤会先激发队首。",
        "Shiori"=>"开战有 6 层困意，次回合起每回合加 2 层。\n3 层可用枕头重击，9 层可让敌人入眠。",
        _=>info.Description
    };
    static string Rules(string text)
    {
        // Break long sentences at a clause boundary, keeping the actual
        // relic wording intact and short fragments off lines of their own.
        return string.Join("\n",text.Split('。',StringSplitOptions.RemoveEmptyEntries).Select(s=>{
            if(s.Length<33)return s+"。";
            int cut=Enumerable.Range(6,s.Length-12).Where(i=>s[i]=='，')
                .OrderBy(i=>Math.Abs(i-s.Length/2)).FirstOrDefault();
            return (cut==0?s:s.Insert(cut+1,"\n"))+"。";
        }));
    }
    static void FullDescription(Control slot,HeroData info)
    {
        var hit=new Control {Name="TeaRelicDetails",MouseFilter=Control.MouseFilterEnum.Pass,
            MouseDefaultCursorShape=Control.CursorShape.Help};
        slot.AddChild(hit);
        hit.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        // The base label clips its children. Keep this panel in an overlay
        // owned by the selected label, and leave click handling to the game.
        var overlay=new CanvasLayer {Name="Overlay",Layer=10};
        hit.AddChild(overlay);
        var panel=new PanelContainer {Name="Panel",Visible=false,MouseFilter=Control.MouseFilterEnum.Ignore};
        var box=new StyleBoxFlat {BgColor=new("15182afc"),BorderColor=new("d8ae66"),
            ContentMarginLeft=22,ContentMarginRight=22,ContentMarginTop=14,ContentMarginBottom=16};
        box.SetBorderWidthAll(2);box.SetCornerRadiusAll(10);
        panel.AddThemeStyleboxOverride("panel",box);
        overlay.AddChild(panel);
        var col=new VBoxContainer {Name="Text",MouseFilter=Control.MouseFilterEnum.Ignore};
        col.AddThemeConstantOverride("separation",8);
        panel.AddChild(col);
        var title=new Label {Text=info.Relic,MouseFilter=Control.MouseFilterEnum.Ignore};
        title.AddThemeColorOverride("font_color",new("ffdc89"));
        title.AddThemeFontSizeOverride("font_size",26);
        col.AddChild(title);
        var full=new Label {Name="Rules",Text=Rules(info.Description),
            CustomMinimumSize=new Vector2(742,0),AutowrapMode=TextServer.AutowrapMode.WordSmart,
            MouseFilter=Control.MouseFilterEnum.Ignore};
        full.AddThemeColorOverride("font_color",new("fffae9"));
        full.AddThemeFontSizeOverride("font_size",23);
        full.AddThemeConstantOverride("line_spacing",5);
        col.AddChild(full);
        hit.MouseEntered+=()=>
        {
            var area=slot.GetGlobalRect();
            var viewport=hit.GetViewportRect().Size;
            panel.Position=new Vector2(Math.Max(12,Math.Min(area.End.X+32,viewport.X-814)),
                Math.Max(12,Math.Min(area.Position.Y-45,viewport.Y-408)));
            panel.Show();
        };
        hit.MouseExited+=panel.Hide;
        hit.VisibilityChanged+=()=>{if(!hit.IsVisibleInTree())panel.Hide();};
    }
    [HarmonyPostfix]
    static void Decorate(NCharacterSelectButton __0,Control ____bgContainer,RichTextLabel ____relicDescription)
    {
        var slot=____relicDescription;
        if(slot.GetNodeOrNull<Control>("TeaRelicDetails") is {} previous)
        {
            slot.RemoveChild(previous);
            previous.QueueFree();
        }
        if(__0.IsRandom || __0.IsLocked || __0.Character is not TeaHero hero) return;
        slot.Text=Summary(hero.Info);
        FullDescription(slot,hero.Info);
        var backdrop=CardArt.Load("tea-room");
        var canvas = new TextureRect { Name="TeaRoom", Texture=backdrop,
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCovered,
            MouseFilter=Control.MouseFilterEnum.Ignore };
        if(backdrop!=null)
            foreach(var old in ____bgContainer.GetChildren().OfType<CanvasItem>()) old.Hide();
        ____bgContainer.AddChild(canvas);
        canvas.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var portrait=PortraitArt.Menu(hero.Info);
        var sigil = new TextureRect { Name="TeaSeal", Texture=portrait??BattleArt.Guest(hero.Info)??Emblem(hero.Info),
            ExpandMode=TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode=TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter=Control.MouseFilterEnum.Ignore };
        canvas.AddChild(sigil);
        if(portrait!=null)
        {
            sigil.TextureFilter=CanvasItem.TextureFilterEnum.LinearWithMipmaps;
            // AnimatedBg is larger than the viewport. Allow for its zoom on
            // both axes, including the confirm button next to a wide pose.
            sigil.AnchorLeft=.532f; sigil.AnchorTop=.155f; sigil.AnchorRight=.79f; sigil.AnchorBottom=.715f;
            Footlight(sigil,hero.Info);
        }
        else
        {
            sigil.AnchorLeft=.55f; sigil.AnchorTop=.16f; sigil.AnchorRight=.81f; sigil.AnchorBottom=.62f;
        }
        sigil.OffsetLeft=sigil.OffsetTop=sigil.OffsetRight=sigil.OffsetBottom=0;
    }
}

// BaseLib 3.4.10 interpolates the horizontal row by delta * 15. Slow
// frames can overshoot both ends. Limit only this menu's animation step.
[HarmonyPatch(typeof(BaseLib.BaseLibScenes.NHorizontalScrollContainer), "_Process")]
internal static class TeaCharacterRow
{
    static void Prefix(BaseLib.BaseLibScenes.NHorizontalScrollContainer __instance, ref double __0)
    {
        if (__0 > 1d / 15 && __instance.GetParent() is NCharacterSelectScreen &&
            __instance.Name == "CharSelectButtons")
            __0 = 1d / 15;
    }
}

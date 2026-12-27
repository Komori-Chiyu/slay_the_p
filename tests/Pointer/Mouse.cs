// Temporary probe extension. Deliver the pointer events to Godot's viewport
// so the usual hit testing and event consumption still apply.
using Godot;
using MegaCrit.Sts2.Core.Events;
using MegaCrit.Sts2.Core.Nodes.Rooms;

public static partial class Probe
{
    static Vector2 Center(Control c)=>c.GetGlobalTransformWithCanvas()*(c.Size*.5f);
    static async Task Point(Control c,Vector2 at)
    {
        var view=c.GetViewport();
        view.WarpMouse(at);
        await Delay(.20);
        view.PushInput(new InputEventMouseMotion{Position=at,GlobalPosition=at},true);
        await Delay(.15);
    }
    static async Task Click(Control c,string action,Control? scroll=null)
    {
        await Delay(.25);
        var v=c.GetViewport();
        var bounds=v.GetVisibleRect();
        for(int attempt=0;attempt<12 && scroll!=null && !bounds.Grow(-32f).HasPoint(Center(c));attempt++)
        {
            var middle=Center(scroll);
            await Point(scroll,middle);
            var wheel=Center(c).X>middle.X?MouseButton.WheelDown:MouseButton.WheelUp;
            foreach(bool down in new[]{true,false})
                v.PushInput(new InputEventMouseButton{Position=middle,GlobalPosition=middle,
                    ButtonIndex=wheel,Pressed=down,Factor=1f},true);
            GD.Print($"TEAPOINTER wheel {wheel} {Center(c)}");
            await Delay(.45);
        }
        // A hand card can rise while hovered. Move to the final hitbox, then
        // validate the same position we will actually press and release.
        // Cards can hang off the bottom of the hand, and the confirm button
        // extends beyond the right edge. Use a point inside the visible part.
        var inner=bounds.Grow(-28f);
        Vector2 VisiblePoint()=>Center(c).Clamp(inner.Position,inner.End);
        var pos=VisiblePoint();
        await Point(c,pos);
        if(pos.DistanceTo(VisiblePoint())>4f)
        {
            pos=VisiblePoint();
            await Point(c,pos);
        }
        Check(bounds.HasPoint(pos),$"{action} at {pos} outside {bounds}");
        var hover=v.GuiGetHoveredControl();
        GD.Print($"TEAPOINTER click {action} at {pos} hover={hover?.Name}");
        if(hover==null || (hover!=c && !c.IsAncestorOf(hover)))
        {
            await Capture("hit");
            throw new Exception($"unexpected hit for {action} at {pos}: {hover?.GetPath()}");
        }
        foreach(bool down in new[]{true,false})
        {
            v.PushInput(new InputEventMouseButton{Position=pos,GlobalPosition=pos,
                ButtonIndex=MouseButton.Left,Pressed=down,ButtonMask=down?MouseButtonMask.Left:0},true);
            await Delay(.12);
        }
    }

    internal static Task ClickEventOption(EventOption option,string action)
    {
        var button=NEventRoom.Instance!.Layout!.OptionButtons.Single(b=>b.Option==option);
        return Click(button,action);
    }
}

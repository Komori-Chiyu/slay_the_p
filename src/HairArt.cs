using Godot;

namespace Tea;

// The original drawing is the fully released pose. Two independently
// suspended locks are drawn behind it in the same space as the bat sprites.
internal static class HairArt
{
    internal static readonly Vector2 Right = new(130,-265), Left = new(-125,-263);
    const int TailLength = 132;
    // Leave the held lock completely visible between the bat and its HP.
    internal static readonly Vector2 BarOffset = new(0, TailLength + 24);
    static Lock? right, left;

    internal static void Clear()
    {
        right?.Free();
        left?.Free();
        right=left=null;
    }

    internal static void Update(Node player, NanoKit kit)
    {
        if (right == null || !right.On(player))
        {
            Clear();
            right=new Lock(player, true);
            left=new Lock(player, false);
        }
        right.Hold(kit.Hairstyle is NanoKit.HairPose.Full or NanoKit.HairPose.RearGone);
        left!.Hold(kit.Hairstyle is NanoKit.HairPose.Full or NanoKit.HairPose.FrontGone);
    }

    sealed class Lock
    {
        readonly Node2D root;
        readonly Vector2 scalp, grip, rest;
        readonly int side;
        readonly Line2D[] loop, tail;
        Tween? motion;
        bool? held;
        float lift;

        internal Lock(Node player, bool front)
        {
            side=front ? 1 : -1;
            root=new Node2D { Name=front ? "TeaLockRight" : "TeaLockLeft" };
            player.AddChild(root);
            player.MoveChild(root,player.GetNode<Sprite2D>("%Visuals").GetIndex());
            scalp=front ? new(8,-290) : new(-33,-288);
            grip=(front ? Right : Left) + (front ? new Vector2(0,12) : new Vector2(8,9));
            rest=front ? new(37,-185) : new(-65,-189);
            loop=Layers(false);
            tail=Layers(true);
        }

        // Each lock narrows at the grip and tapers at the ends. Dark rim,
        // shaded edge, blonde mid-tone, light streak, and a loose fine strand.
        Line2D[] Layers(bool tip)
        {
            var curve=new Curve();
            curve.AddPoint(new(0,tip ? .51f : .85f));
            curve.AddPoint(new(.38f,1));
            curve.AddPoint(new(.78f,tip ? .68f : .79f));
            curve.AddPoint(new(1,tip ? 0 : .5f));
            Line2D Draw(float width,string color)
            {
                var line=new Line2D { Width=width,WidthCurve=curve,DefaultColor=new Color(color),
                    Antialiased=true,JointMode=Line2D.LineJointMode.Round };
                root.AddChild(line);
                return line;
            }
            return [Draw(18,"643e35"),Draw(16,"d2a489"),Draw(12,"ffe2b9"),
                Draw(3.5f,"fff7dc"),Draw(2,"ffedc9")];
        }

        internal bool On(Node player) => GodotObject.IsInstanceValid(root) && root.GetParent()==player;
        internal void Free()
        {
            if (GodotObject.IsInstanceValid(root)) root.QueueFree();
        }

        internal void Hold(bool next)
        {
            if(held==next)return;
            bool initial=held==null;
            held=next;
            motion?.Kill();
            float target=next ? 1 : 0;
            if(initial){Pose(target);return;}
            // Interruption (e.g. immediate rescue) starts from the current
            // curve instead of replaying the drop or removing a new lock.
            motion=root.CreateTween().SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
            motion.TweenMethod(Callable.From<float>(Pose),lift,target,.32);
        }

        void Pose(float amount)
        {
            lift=amount;
            root.Visible=amount>.001f;
            if(!root.Visible)return;
            var knot=rest.Lerp(grip,amount);
            float swing=4*amount*(1-amount);
            knot.Y+=24*swing;
            var tip=knot+new Vector2(side*(7+24*swing),TailLength-9*swing);
            for(int i=0;i<loop.Length;i++)
            {
                float offset=i switch {2=>2,3=>4,4=>14,_=>0};
                var a=scalp+new Vector2(side*(10+22*amount),56-offset);
                var b=knot+new Vector2(-side*(8+21*amount),-16+117*amount-1.6f*offset);
                loop[i].Points=Bezier(scalp,a,b,knot);
                var c=knot+new Vector2(side*(20+offset),32);
                var d=tip+new Vector2(side*(10+offset-19*swing),-43);
                tail[i].Points=Bezier(knot,c,d,tip+new Vector2(side*offset,-offset*2));
            }
        }

        static Vector2[] Bezier(Vector2 start,Vector2 a,Vector2 b,Vector2 end)
        {
            var points=new Vector2[25];
            for(int j=0;j<points.Length;j++)points[j]=start.BezierInterpolate(a,b,end,j/24f);
            return points;
        }
    }
}

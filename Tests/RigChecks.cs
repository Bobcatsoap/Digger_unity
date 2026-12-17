using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using DiggerPC;

static class RigChecks
{
    static int count;
    static void Check(bool v,string msg)
    {
        count++;
        if(!v)throw new InvalidOperationException(msg);
    }
    static P Fields(JsonElement q) => new P(q.GetProperty("x").GetSingle(),q.GetProperty("y").GetSingle(),q.GetProperty("z").GetSingle());
    static P XYZ(JsonElement q)=>new P(q[0].GetSingle(),q[1].GetSingle(),q[2].GetSingle());
    static void Main(string[] args)
    {
        if(args.Length!=1)throw new ArgumentException("Path to Rig.json required");
        using var json=JsonDocument.Parse(File.ReadAllText(args[0]));var r=json.RootElement;
        P p(string name)=>XYZ(r.GetProperty(name));
        var a=p("A");var b=p("B");var c=p("C");var d=p("D");var e=p("E");
        var f=p("F");var j=p("J");var k=p("K");var s=p("S");var t=p("T");
        var hull=r.GetProperty("hull").EnumerateArray().Select(Fields).ToArray();
        var lift=XYZ(r.GetProperty("cylinders")[0].GetProperty("a"));
        var model=new RigMath(a,b,c,d,e,f,j,k,s,t,lift,hull);
        float err1=(k-j).Length,err2=(k-e).Length;
        var park=JointPose.Park;
        Check(model.Solve(park).Feasible,"Park pose must leave clearance");
        var raw=model.Solve(new JointPose(0,0,0));
        Check((raw.K-k).Length<.0001f,"H-link must use original circle branch");
        Check((raw.D-d).Length<.00001f,"Bucket pivot must not move at reference pose");
        float minY=100f,maxY=-10f,travel=0f;
        var rng=new Random(20261217);
        var q=park;
        for(int i=0;i<42000;i++)
        {
            if(i%1500==0)q=park;
            int cmd=rng.Next(1,7);float amt=(float)rng.NextDouble()*.89f;
            var before=q; q=model.Step(q,(cmd==1?amt:cmd==2?-amt:0),(cmd==3?amt:cmd==4?-amt:0),(cmd==5?amt:cmd==6?-amt:0));
            var pose=model.Solve(q);
            Check(pose.Feasible&&pose.GroundGap>=RigMath.FloorGap,"Ground clipping or out-of-stroke at "+i);
            Check(MathF.Abs((pose.K-pose.J).Length-err1)<.000014f &&
              MathF.Abs((pose.K-pose.E).Length-err2)<.000014f,"Leaky four-bar closure at "+i);
            Check(MathF.Abs((pose.B-model.A).Length-5.7f)<.001f &&
              MathF.Abs((pose.D-pose.B).Length-2.9f)<.001f,"Rigid dimension changed");
            Check(q.Boom>=-37.01&&q.Boom<=39.01&&q.Stick>=-64.01&&q.Stick<=78.01&&q.Curl>=-79.01&&q.Curl<=90.01,"Limit exceeded");
            minY=MathF.Min(minY,pose.GroundGap);maxY=MathF.Max(maxY,pose.GroundGap);
            travel+=MathF.Abs(q.Boom-before.Boom)+MathF.Abs(q.Stick-before.Stick)+MathF.Abs(q.Curl-before.Curl);
        }
        Check(travel>1000,"Tests must exercise movement, not reject all pose updates");
        foreach(int axis in new[]{0,1,2})
        {
            q=new JointPose(22,-12,10);
            Check(model.Solve(q).Feasible,"Manual stroke test start pose");
            float initial=axis==0?q.Boom:axis==1?q.Stick:q.Curl;
            for(int i=0;i<88;i++)q=model.Step(q,axis==0?.65f:0,axis==1?.65f:0,axis==2?.65f:0);
            float raised=axis==0?q.Boom:axis==1?q.Stick:q.Curl;
            Check(raised-initial>6,"Positive range too small, axis "+axis);
            for(int i=0;i<155;i++)q=model.Step(q,axis==0?-.71f:0,axis==1?-.71f:0,axis==2?-.71f:0);
            float lowered=axis==0?q.Boom:axis==1?q.Stick:q.Curl;
            Check(raised-lowered>13,"Negative range too small, axis "+axis);
        }

        var baseRig=new DrivePose();
        const float dt=1f/120f;
        for(int i=0;i<240;i++)baseRig.Step(1,0,false,false,2.38f,dt);
        Check(baseRig.Position.Z>2&&baseRig.Position.X==0&&MathF.Abs(baseRig.Heading)<.001f,"Forward drive");
        for(int i=0;i<180;i++)baseRig.Step(-1,0,false,false,2.38f,dt);
        Check(baseRig.Position.Z<2,"Reverse drive");
        baseRig=default;
        for(int i=0;i<100;i++)baseRig.Step(0,1,false,false,2.38f,dt);
        Check(baseRig.Position.Length<.001f&&baseRig.Heading>16&&baseRig.LeftDistance>0&&baseRig.RightDistance<0,"Counter-rotating tracks, right");
        baseRig=default;
        for(int i=0;i<100;i++)baseRig.Step(0,-1,false,false,2.38f,dt);
        Check(baseRig.Heading< -16,"Counter-rotating tracks, left");
        for(int i=0;i<120;i++)baseRig.Step(1,0,true,false,2.38f,dt);
        Check(MathF.Abs(baseRig.Left-.72f)<.001f&&MathF.Abs(baseRig.Right-.72f)<.001f,"Creep speed");
        for(int i=0;i<60;i++)baseRig.Step(1,1,false,true,2.38f,dt);
        Check(MathF.Abs(baseRig.Left)+MathF.Abs(baseRig.Right)<.001f,"Service brake overrides input");
        for(int i=0;i<3800;i++)baseRig.Step(1,0,false,false,2.38f,dt);
        Check(MathF.Abs(baseRig.Position.Z)<=17&&MathF.Abs(baseRig.Position.X)<=17,"Yard travel boundary");

        // Search actual feasible tool poses, varying slew, to verify the practice marker can be reached.
        P dock=new P(-1.6f,0,2.5f), goal=new P(4.4f,.74f,4.6f);
        P zero=new P(0,0,0);
        float nearest=100;
        JointPose winning=default;float chosen=0;
        for(int boom=-8;boom<=30;boom+=2)for(int stick=-45;stick<=40;stick+=3)
          for(int curl=-50;curl<=83;curl+=3)
        {
            q=new JointPose(boom,stick,curl);
            var pose=model.Solve(q);if(!pose.Feasible)continue;
            P h=pose.D+new P(0,-.69f,.23f).Tilt(q.Pitch);
            P goalAt=goal-dock;
            float alpha=MathF.Atan2(goalAt.X,goalAt.Z)/RigMath.Deg-MathF.Atan2(h.X,h.Z)/RigMath.Deg;
            P tip=h.Yaw(alpha)+dock;
            if((tip-goal).Length<nearest){nearest=(tip-goal).Length;winning=q;chosen=alpha;}
        }
        Check(nearest<.7f,"Practice target must be reachable");
        // Verify a conservative path from the home pose to an accepting finish; solver may trim a joint.
        q=park;
        for(int i=0;i<3600;i++)q=model.Step(q,
            RigMath.Clamp(winning.Boom-q.Boom,-.16f,.16f),
            RigMath.Clamp(winning.Stick-q.Stick,-.24f,.24f),
            RigMath.Clamp(winning.Curl-q.Curl,-.27f,.27f));
        var end=model.Solve(q);
        P actual=(end.D+new P(0,-.69f,.23f).Tilt(q.Pitch)).Yaw(chosen)+dock;
        Check(MathF.Abs(actual.Y-goal.Y)<.55f&&MathF.Sqrt(MathF.Pow(actual.X-goal.X,2)+MathF.Pow(actual.Z-goal.Z,2))<.86f,"Practice path from Park");
        Console.WriteLine($"PASS: {count} checks; 42000 feasible motion steps, 6 joint directions; bucket min {minY:F4} m; cam-independent tracks tested.");
        Console.WriteLine($"Reachable marker: {nearest:F3} m error; B={winning.Boom}° S={winning.Stick}° C={winning.Curl}° slew={chosen:F1}°.");
    }
}

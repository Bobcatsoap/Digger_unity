using System;

namespace DiggerPC
{
    // Meters, +Z forward, +Y up, +X right. Joint angles are incremental degrees
    // from the transferred Blender pose; engine-independent by design.
    public readonly struct P
    {
        public readonly float X, Y, Z;
        public P(float x, float y, float z) { X=x; Y=y; Z=z; }
        public static P operator +(P a, P b) => new P(a.X+b.X,a.Y+b.Y,a.Z+b.Z);
        public static P operator -(P a, P b) => new P(a.X-b.X,a.Y-b.Y,a.Z-b.Z);
        public static P operator *(P a, float f) => new P(a.X*f,a.Y*f,a.Z*f);
        public float Length => MathF.Sqrt(X*X+Y*Y+Z*Z);
        public P Tilt(float degrees)
        {
            float s=MathF.Sin(degrees*RigMath.Deg),c=MathF.Cos(degrees*RigMath.Deg);
            return new P(X,Y*c+Z*s,Z*c-Y*s);
        }
        public P Yaw(float degrees)
        {
            float s=MathF.Sin(degrees*RigMath.Deg),c=MathF.Cos(degrees*RigMath.Deg);
            return new P(X*c+Z*s,Y,Z*c-X*s);
        }
        public float Elevation => MathF.Atan2(Y,Z)/RigMath.Deg;
    }

    public struct JointPose
    {
        public float Boom, Stick, Curl;
        public JointPose(float boom,float stick,float curl) { Boom=boom;Stick=stick;Curl=curl; }
        public static JointPose Park => new JointPose(7f,-9f,24f);
        public float Pitch => Boom+Stick+Curl;
    }

    public struct RigResult
    {
        public P B,C,D,E,F,J,K,S,T;
        public float Rocker,Link,LiftLength,StickLength,ToolLength,GroundGap;
        public bool Feasible;
    }

    public sealed class RigMath
    {
        public const float Deg = MathF.PI / 180f;
        public const float FloorGap = 0.006f;
        public readonly P A,B,C,D,E,F,J,K,S,T;
        public readonly P[] Hull;
        readonly float rockerLength, linkLength;
        readonly P liftA;
        readonly float branch;

        public RigMath(P a,P b,P c,P d,P e,P f,P j,P k,P s,P t,P liftAnchor,P[] hull)
        {
            A=a;B=b;C=c;D=d;E=e;F=f;J=j;K=k;S=s;T=t;liftA=liftAnchor;Hull=hull;
            rockerLength=(K-J).Length;linkLength=(K-E).Length;
            P mid = E-J, rock = K-J;
            branch = MathF.Sign(mid.Z*rock.Y-mid.Y*rock.Z);
            if (MathF.Abs((B-A).Length-5.7f)>.002f || MathF.Abs((D-B).Length-2.9f)>.002f
                 || MathF.Abs(rockerLength-.628f)>.002f || MathF.Abs(linkLength-.599f)>.002f
                 || Hull==null || Hull.Length<5 || branch==0) throw new ArgumentException("Wrong or incomplete CAT 320 link hardpoints");
        }

        public static float Clamp(float v,float a,float b) => MathF.Min(b,MathF.Max(a,v));
        public static float Approach(float from,float target,float step) => from+Clamp(target-from,-step,step);
        public static float Wrap(float a,float m) => a-m*MathF.Floor(a/m);
        public static P Around(P point,P originalPivot,P newPivot,float pitch) => newPivot+(point-originalPivot).Tilt(pitch);

        public RigResult Solve(JointPose q)
        {
            var p=new RigResult();
            p.B=Around(B,A,A,q.Boom);
            p.C=Around(C,A,A,q.Boom);
            p.S=Around(S,A,A,q.Boom);
            float tilt=q.Boom+q.Stick;
            p.D=Around(D,B,p.B,tilt);
            p.J=Around(J,B,p.B,tilt);
            p.T=Around(T,B,p.B,tilt);
            p.F=Around(F,B,p.B,tilt);
            p.E=Around(E,D,p.D,q.Pitch);
            P delta=p.E-p.J;
            float d=MathF.Sqrt(delta.Y*delta.Y+delta.Z*delta.Z);
            if (d<MathF.Abs(rockerLength-linkLength)+.002f || d>rockerLength+linkLength-.002f) return p;
            float s=(d*d+rockerLength*rockerLength-linkLength*linkLength)/(2*d);
            float h2=rockerLength*rockerLength-s*s;
            if (h2<=0) return p;
            P u=delta*(1/d), perp=new P(0,u.Z,-u.Y);
            p.K=p.J+u*s+perp*(branch*MathF.Sqrt(h2));
            p.Rocker=(p.K-p.J).Elevation-(K-J).Elevation;
            p.Link=(p.K-p.E).Elevation-(K-E).Elevation;
            p.LiftLength=(p.C-liftA).Length;p.StickLength=(p.T-p.S).Length;p.ToolLength=(p.K-p.F).Length;
            p.GroundGap=float.PositiveInfinity;
            // The complete bucket cross-section hull preserves the floor constraint through tool rotation.
            foreach (var v in Hull)
            {
                P vNow=Around(v,D,p.D,q.Pitch);
                p.GroundGap=MathF.Min(p.GroundGap,vNow.Y);
                // Keep the bucket clear of the front of the rotating machine.
                if (vNow.Z<1.72f && vNow.Y<2.4f) p.GroundGap=-1f;
            }

            p.Feasible=p.GroundGap>=FloorGap
                && p.LiftLength>=1.94f && p.LiftLength<=2.99f
                && p.StickLength>=2.065f && p.StickLength<=3.53f
                && p.ToolLength>=1.618f && p.ToolLength<=2.715f;
            return p;
        }

        public JointPose Step(JointPose from,float boom,float stick,float curl)
        {
            JointPose proposed = Clamped(new JointPose(from.Boom+boom,from.Stick+stick,from.Curl+curl));
            if (Solve(proposed).Feasible) return proposed;
            // Keep other valid controls moving when one axis is held against a stop.
            from=Axis(from,proposed,0);from=Axis(from,proposed,1);return Axis(from,proposed,2);
        }

        static JointPose Clamped(JointPose p) => new JointPose(Clamp(p.Boom,-37,39),Clamp(p.Stick,-64,78),Clamp(p.Curl,-79,90));

        JointPose Axis(JointPose q,JointPose request,int i)
        {
            JointPose candidate=q;
            if(i==0)candidate.Boom=request.Boom;
            else if(i==1)candidate.Stick=request.Stick;
            else candidate.Curl=request.Curl;
            if(Solve(candidate).Feasible)return candidate;
            float lo=0,hi=1;
            for(int j=0;j<7;j++)
            {
                float t=(lo+hi)*.5f;
                var blend=new JointPose(q.Boom+(candidate.Boom-q.Boom)*t,q.Stick+(candidate.Stick-q.Stick)*t,q.Curl+(candidate.Curl-q.Curl)*t);
                if(Solve(blend).Feasible)lo=t;else hi=t;
            }
            return new JointPose(q.Boom+(candidate.Boom-q.Boom)*lo,q.Stick+(candidate.Stick-q.Stick)*lo,q.Curl+(candidate.Curl-q.Curl)*lo);
        }
    }

    public struct DrivePose
    {
        public P Position;
        public float Heading, LeftDistance, RightDistance;
        public float Left, Right;
        public void Step(float forward,float turn,bool slow,bool brake,float gauge,float dt)
        {
            float lf=forward+turn,rt=forward-turn,n=MathF.Max(1,MathF.Max(MathF.Abs(lf),MathF.Abs(rt)));
            float power=brake?0:(slow?.72f:1.42f);
            Left=RigMath.Approach(Left,lf/n*power,(brake?5:2.35f)*dt);
            Right=RigMath.Approach(Right,rt/n*power,(brake?5:2.35f)*dt);
            float dist=(Left+Right)*.5f*dt;
            float spin=(Left-Right)/gauge*dt/RigMath.Deg;
            P move=new P(0,0,dist).Yaw(Heading+spin*.5f);
            P candidate=Position+move;
            if (MathF.Abs(candidate.X)>17f || MathF.Abs(candidate.Z)>17f)
            {
                candidate=new P(RigMath.Clamp(candidate.X,-17,17),0,RigMath.Clamp(candidate.Z,-17,17));
                if ((candidate-Position).Length<MathF.Abs(dist)*.1f) Left=Right=0;
            }
            Position=candidate;
            Heading=RigMath.Wrap(Heading+spin+180,360)-180;
            LeftDistance+=Left*dt; RightDistance+=Right*dt;
        }
    }
}

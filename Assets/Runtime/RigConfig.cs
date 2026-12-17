using System;
using UnityEngine;

namespace DiggerPC
{
    [Serializable] public sealed class LiftConfig
    {
        public string label,barrel,rod,parentA,parentB;
        public float[] a,b;
        public float barrelLength,radius;
    }
    [Serializable] public sealed class HoseConfig
    {
        public string name,parentA,parentB;
        public float radius;
        public PointData[] points;
        public float[] weights;
    }
    [Serializable] public sealed class PointData
    {
        public float x,y,z;
        public Vector3 Vector => new Vector3(x,y,z);
    }
    [Serializable] public sealed class TrackSample
    {
        public float distance,forward,height;
    }
    [Serializable] public sealed class RigPivot
    {
        public string name;
        public float[] point;
    }
    [Serializable] public sealed class RigConfig
    {
        public string model;
        public float[] A,B,C,D,E,F,J,K,S,T,eye,phases;
        public float gauge;
        public int shoeCount,triangleCountUnique,trianglesMoving;
        public LiftConfig[] cylinders;
        public RigPivot[] pivots;
        public HoseConfig[] hoses;
        public TrackSample[] track;
        public PointData[] hull;
        public static Vector3 Vector(float[] p) => new Vector3(p[0],p[1],p[2]);
        public static P Point(float[] p) => new P(p[0],p[1],p[2]);
        public static Vector3 Vector(P p) => new Vector3(p.X,p.Y,p.Z);
        public RigMath ToMath()
        {
            var pts=Array.ConvertAll(hull,p=>new P(p.x,p.y,p.z));
            return new RigMath(Point(A),Point(B),Point(C),Point(D),Point(E),Point(F),Point(J),Point(K),Point(S),Point(T),Point(cylinders[0].a),pts);
        }
    }
}

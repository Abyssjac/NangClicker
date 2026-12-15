using System;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    // Axial waypoints, expanded once. Only identical suffixes may be shared.
    public static class ValePaths
    {
        public static readonly HexCoordinate[][] Lanes =
        {
            Trace((-20,18), (-13,18), (-9,14), (-9,9), (-14,9), (-17,12), (-17,6), (-10,-1), (-4,-1), (-4,7), (0,3), (0,0)),
            Trace((-12,23), (-6,17), (-1,17), (5,11), (5,6), (1,6), (1,11), (-4,11), (-4,7), (0,3), (0,0)),
            Trace((20,-1), (15,4), (12,4), (12,-3), (16,-7), (19,-7), (19,-12), (13,-12), (8,-7), (8,0), (5,0), (5,-4), (2,-1), (2,0), (0,2), (0,0))
        };
        public static readonly HexCoordinate[] Gates = {Lanes[0][0],Lanes[1][0],Lanes[2][0]};
        static readonly Dictionary<HexCoordinate, HexCoordinate> Forks = new();
        static HexCoordinate[] Trace(params (int x,int y)[] points)
        {
            var list=new List<HexCoordinate>();
            foreach(var (x,y) in points)
            {
                var end=HexCoordinate.FromAxial(x,y);
                if(list.Count==0){list.Add(end);continue;}
                var a=list[list.Count-1];
                int n=a.DistanceTo(end);
                var step=HexCoordinate.FromAxial((x-a.A)/n,(y-a.B)/n);
                if(step.DistanceTo(default)!=1)throw new InvalidOperationException("Invalid bend "+end);
                for(int j=0;j<n;j++){a+=step;list.Add(a);}
                if(a!=end)throw new InvalidOperationException("Not axial "+end);
            }
            return list.ToArray();
        }
        static ValePaths()
        {
            foreach(var lane in Lanes)
            {
                var visited=new HashSet<HexCoordinate>();
                for(int i=0;i<lane.Length-1;i++)
                {
                    var c=lane[i];
                    if(c==default || !visited.Add(c) || (Forks.TryGetValue(c,out var next)&&next!=lane[i+1]))
                        throw new InvalidOperationException("Road conflict at "+c);
                    Forks[c]=lane[i+1];
                }
                if(lane[lane.Length-1]!=default)throw new InvalidOperationException("Road misses Core");
            }
        }
        public static bool Road(HexCoordinate c)=>c==default||Forks.ContainsKey(c);
        public static bool Next(HexCoordinate c,out HexCoordinate next)=>Forks.TryGetValue(c,out next);

        // The editor and the forest use this same outline. k is twice world z in hex spacings.
        public static bool Court(HexCoordinate c)
        {
            int x=Mathf.Abs(c.A), k=c.A+2*c.B;
            return x<=21 && k>=-18 && k<=38 && k+x<=49 && 2*x-k<=47 &&
                (c.A<10||k+x<44) && (x>=5||k>=-13) && (x<=18||k<22);
        }
        public static int Landmark(HexCoordinate c)
        {
            if(!Court(c)||Road(c))return 0;
            int x=c.A,k=x+2*c.B;
            // Walled spring pools and small ruins within the bends.
            int Dist(int a,int z)=>c.DistanceTo(HexCoordinate.FromAxial(a,(z-a)/2));
            if(Dist(-10,-2)<=2 || Dist(-12,-4)<=1 || Dist(14,14)<=1 ||
                Dist(15,13)<=1 || Dist(10,26)<=2 || Dist(-8,30)<=1)return 2;
            if(Dist(14,-4)<=1 || Dist(-13,15)<=1 || Dist(-17,25)<=1 ||
                Dist(0,28)<=1 || Dist(8,18)<=1 || Dist(-7,17)<=1 ||
                Dist(4,-6)<=1 || Dist(-7,-7)<=1 || Dist(18,8)<=1)return 1;
            return 0;
        }
    }
}
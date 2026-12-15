using System;
using System.Collections.Generic;

namespace NangClicker.HexWave
{
    /// <summary>Gate-to-Core routes in portal order. The terrain painter, preview
    /// and simulation all use these same cells, including both junctions.</summary>
    public static class GrovePaths
    {
        public static readonly HexCoordinate[][] Lanes =
        {
            // A: west switchback into the four-cell straight.
            new[]
            {
                C(-9,9), C(-8,8), C(-8,7), C(-8,6), C(-7,6), C(-6,6),
                C(-5,6), C(-4,6), C(-4,5), C(-4,4), C(-3,4), C(-2,4),
                C(-1,4), C(0,4), C(0,3), C(0,2), C(0,1), C(0,0)
            },
            // B: short approach along the tutorial Lance's axis.
            new[]
            {
                C(0,9), C(1,8), C(2,7), C(2,6), C(1,6), C(0,6),
                C(0,5), C(0,4), C(0,3), C(0,2), C(0,1), C(0,0)
            },
            // C doubles back beside the shared lane before the second junction.
            new[]
            {
                C(9,0), C(8,0), C(7,0), C(6,0), C(5,0), C(4,0),
                C(3,1), C(3,2), C(3,3), C(2,3), C(1,3), C(1,2),
                C(0,2), C(0,1), C(0,0)
            }
        };

        static HexCoordinate C(int a,int b) => HexCoordinate.FromAxial(a,b);
        static readonly Dictionary<HexCoordinate,HexCoordinate> Successors = new();

        static GrovePaths()
        {
            // Every shared cell has a unique successor. Adjacent switchbacks
            // never become shortcuts, even if the navigation field is rebuilt.
            foreach (var lane in Lanes)
            {
                if (lane.Length < 2 || lane[lane.Length-1] != HexCoordinate.Origin)
                    throw new InvalidOperationException("Grove lane must end at the Core.");
                for (int i=0; i<lane.Length-1; i++)
                {
                    var from = lane[i];
                    var to = lane[i+1];
                    if (from == HexCoordinate.Origin || from.DistanceTo(to) != 1 ||
                        (Successors.TryGetValue(from, out var existing) && existing != to))
                        throw new InvalidOperationException("Invalid Grove junction at " + from);
                    Successors[from] = to;
                }
            }
        }

        public static bool Road(HexCoordinate c) => c == HexCoordinate.Origin || Successors.ContainsKey(c);
        internal static bool Next(HexCoordinate from,out HexCoordinate to) => Successors.TryGetValue(from,out to);
    }
}

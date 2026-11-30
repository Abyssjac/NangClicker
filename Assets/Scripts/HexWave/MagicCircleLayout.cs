using System;
using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    public enum MagicCircleLayoutMode { Single, PerCell, Authored }
    public enum MagicCircleCellSource { ImpactCells, Region }

    [Serializable]
    public struct MagicCirclePlacement
    {
        public HexCoordinate offset;
        [Range(0, 1)] public float appearAt;
        [Min(0.01f)] public float scale;
        public float angleOffset;
    }

    [Serializable]
    public sealed class MagicCircleLayout
    {
        public MagicCircleLayoutMode mode;
        public MagicCircleCellSource cellSource;
        [Range(0, 1)] public float firstAt;
        [Range(0, 1)] public float lastAt = 0.7f;
        [Min(0.01f)] public float sizeInTiles = 1;
        public List<MagicCirclePlacement> authored = new List<MagicCirclePlacement>();

        internal readonly struct Placement
        {
            public readonly HexCoordinate Cell;
            public readonly float AppearAt;
            public readonly float Size;
            public readonly float AngleOffset;

            public Placement(HexCoordinate cell, float appearAt, float size, float angleOffset = 0)
            {
                Cell = cell;
                AppearAt = Mathf.Clamp01(appearAt);
                Size = Mathf.Max(0.01f, size);
                AngleOffset = angleOffset;
            }
        }

        internal IEnumerable<Placement> BuildPlacements(HexSpellWave cast, HexWaveManager map)
        {
            if (mode == MagicCircleLayoutMode.Single)
            {
                yield return new Placement(cast.Origin, firstAt, sizeInTiles);
                yield break;
            }

            if (mode == MagicCircleLayoutMode.Authored)
            {
                foreach (var entry in authored)
                {
                    if (!entry.offset.IsValid) continue;
                    var cell = cast.Origin + entry.offset.Rotate(cast.Direction);
                    if (map.IsMovable(cell))
                        yield return new Placement(cell, entry.appearAt, entry.scale * sizeInTiles, entry.angleOffset);
                }
                yield break;
            }

            var unique = new HashSet<HexCoordinate>();
            if (cellSource == MagicCircleCellSource.ImpactCells)
                cast.CollectImpactCells(unique);
            else
                for (int i = 0; i < cast.CellCount; i++)
                    unique.Add(cast.GetCoordinate(i));

            var cells = new List<HexCoordinate>(unique);
            cells.RemoveAll(cell => !map.IsMovable(cell));
            var forward = HexCoordinate.GetNeighborDirection(1).Rotate(cast.Direction).ToLocalPosition(1).normalized;
            cells.Sort((left, right) =>
            {
                int leftProjection = Mathf.RoundToInt(2 * Vector3.Dot(left.ToLocalPosition(1), forward));
                int rightProjection = Mathf.RoundToInt(2 * Vector3.Dot(right.ToLocalPosition(1), forward));
                int order = leftProjection.CompareTo(rightProjection);
                if (order == 0) order = left.DistanceTo(cast.Origin).CompareTo(right.DistanceTo(cast.Origin));
                return order != 0 ? order : left.CompareTo(right);
            });

            for (int i = 0; i < cells.Count; i++)
            {
                float order = cells.Count == 1 ? 0 : (float)i / (cells.Count - 1);
                yield return new Placement(cells[i], Mathf.Lerp(firstAt, Mathf.Max(firstAt, lastAt), order), sizeInTiles);
            }
        }
    }
}

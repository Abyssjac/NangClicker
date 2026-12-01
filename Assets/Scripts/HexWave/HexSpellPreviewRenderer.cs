using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace NangClicker.HexWave
{
    [DisallowMultipleComponent]
    public sealed class HexSpellPreviewRenderer : MonoBehaviour
    {
        [SerializeField] private Material overlayMaterial;
        [SerializeField] private Material validRangeMaterial;
        [SerializeField] private Material invalidRangeMaterial;
        private sealed class Marker
        {
            public GameObject root;
            public MeshRenderer fill;
            public LineRenderer outline;
        }

        private readonly List<Marker> markers = new List<Marker>();
        private Mesh mesh;

        public void Hide()
        {
            foreach (var marker in markers) marker.root.SetActive(false);
        }

        public void Show(HexWaveManager map, HexSpellProperty spell, HexCoordinate origin, int direction, float multiplier)
        {
            if (validRangeMaterial == null || invalidRangeMaterial == null || map == null || spell == null)
            { Hide(); return; }
            EnsureMesh();
            bool allowed = map.CanCastSpell(spell, origin, direction, multiplier);
            int index = 0;
            foreach (var offset in spell.region)
            {
                var cell = origin + offset.Rotate(direction);
                if (!map.TryGetCell(cell, out var tile)) continue;
                if (index == markers.Count) markers.Add(CreateMarker());
                var marker = markers[index++];
                marker.root.SetActive(true);
                marker.root.transform.SetPositionAndRotation(tile.SurfacePoint + map.CellsRoot.up * 0.075f, map.CellsRoot.rotation);
                marker.root.transform.localScale = Vector3.one * map.Spacing * 0.97f;
                bool validCell = allowed && map.IsMovable(cell);
                marker.fill.sharedMaterial = validCell ? validRangeMaterial : invalidRangeMaterial;
                marker.outline.startColor = marker.outline.endColor =
                    validCell ? new Color(0.35f, 0.78f, 1, 0.46f) : new Color(1, 0.35f, 0.32f, 0.46f);
            }
            for (int i = index; i < markers.Count; i++) markers[i].root.SetActive(false);
        }

        private static Vector3 Corner(int i)
        {
            float angle = i * Mathf.PI / 3;
            return new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) / Mathf.Sqrt(3);
        }

        private void EnsureMesh()
        {
            if (mesh != null) return;
            mesh = HexColumnMeshBuilder.Build(1f / Mathf.Sqrt(3), 0.065f);
            var vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i].y -= HexColumnMeshBuilder.TopDatum;
            mesh.vertices = vertices;
            mesh.RecalculateBounds();
            mesh.name = "Spell Range Field Hex";
        }

        private Marker CreateMarker()
        {
            var root = new GameObject("Spell Range Hex", typeof(MeshFilter), typeof(MeshRenderer));
            root.transform.SetParent(transform, false);
            root.GetComponent<MeshFilter>().sharedMesh = mesh;
            var fill = root.GetComponent<MeshRenderer>();
            fill.sharedMaterial = validRangeMaterial;
            fill.shadowCastingMode = ShadowCastingMode.Off;
            fill.receiveShadows = false;
            var lineObject = new GameObject("Hex Edge", typeof(LineRenderer));
            lineObject.transform.SetParent(root.transform, false);
            var line = lineObject.GetComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.sharedMaterial = overlayMaterial;
            line.positionCount = 7;
            for (int i = 0; i <= 6; i++) line.SetPosition(i, Corner(i));
            line.widthMultiplier = 0.011f;
            line.shadowCastingMode = ShadowCastingMode.Off;
            return new Marker { root = root, fill = fill, outline = line };
        }

        private void OnDisable() => Hide();
        private void OnDestroy() { if (mesh != null) Destroy(mesh); }
    }
}

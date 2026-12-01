using System.Collections.Generic;
using UnityEngine;

namespace NangClicker.HexWave
{
    [RequireComponent(typeof(HexWaveManager))]
    public sealed class HexSpellReleaseVisual : MonoBehaviour
    {
        [SerializeField] private ParticleSystem releasePrefab;
        private readonly List<HexSpellWave> tracked = new List<HexSpellWave>();
        private HexWaveManager map;

        private void Awake() => map = GetComponent<HexWaveManager>();

        internal void Track(HexSpellWave cast)
        {
            if (releasePrefab == null || cast == null || tracked.Contains(cast)) return;
            cast.LiftReleased += Emit;
            tracked.Add(cast);
        }

        private void Emit(HexCoordinate cell, float height)
        {
            if (!map.TryGetSurfacePoint(cell, out var point)) return;
            // Keep particles in world space as the terrain starts descending.
            var effect = Instantiate(releasePrefab, point + map.CellsRoot.up * 0.035f, map.CellsRoot.rotation, transform);
            effect.transform.localScale = Vector3.one * map.Spacing * Mathf.Lerp(0.65f, 1.1f, Mathf.Clamp01(Mathf.Abs(height)));
            effect.Play(true);
            Destroy(effect.gameObject, 1.8f);
        }

        private void Update()
        {
            for (int i = tracked.Count - 1; i >= 0; i--)
            {
                if (!tracked[i].IsFinished) continue;
                tracked[i].LiftReleased -= Emit;
                tracked.RemoveAt(i);
            }
        }

        private void OnDisable()
        {
            foreach (var cast in tracked) cast.LiftReleased -= Emit;
            tracked.Clear();
        }
    }
}

using UnityEngine;

namespace NangClicker.HexWave
{
    // Only used by the infinite-core showcase. Enemy routing owns the arrival count.
    [DisallowMultipleComponent]
    public sealed class HexShowcaseCore : MonoBehaviour
    {
        [SerializeField] private Sprite crystal;
        [SerializeField] private Sprite rune;
        private HexWaveManager map;
        private HexEnemyManager enemies;
        private SpriteRenderer gem, halo;
        private Transform label;
        private Camera viewCamera;
        private int arrivals;
        private float flash;

        private SpriteRenderer CreateSprite(string title, Sprite sprite, float width)
        {
            var view = new GameObject(title, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            view.transform.SetParent(transform, false);
            view.sprite = sprite;
            view.transform.localScale = Vector3.one * (width * map.Spacing / sprite.bounds.size.x);
            return view;
        }

        private void Start()
        {
            map = GetComponent<HexWaveManager>();
            enemies = GetComponent<HexEnemyManager>();
            if (map == null || enemies == null || crystal == null || rune == null)
            {
                enabled = false;
                return;
            }
            gem = CreateSprite("Endgame Core", crystal, 1.38f);
            gem.gameObject.AddComponent<HexFacingCamera>();
            halo = CreateSprite("Core rune", rune, 2.1f);
            var text = new GameObject("Core label", typeof(TextMesh)).GetComponent<TextMesh>();
            label = text.transform;
            label.SetParent(transform, false);
            text.text = "CORE  ∞";
            text.anchor = TextAnchor.MiddleCenter;
            text.fontSize = 64;
            text.fontStyle = FontStyle.Bold;
            text.characterSize = 0.054f;
            text.color = new Color(0.75f, 1f, 1f);
        }

        private void LateUpdate()
        {
            if (!map.TryGetSurfacePoint(HexCoordinate.Origin, out var point)) return;
            if (enemies.Escaped > arrivals) flash = 1;
            arrivals = enemies.Escaped;
            flash = Mathf.MoveTowards(flash, 0, Time.deltaTime * 2);
            Color hit = new Color(1f, 0.18f, 0.1f);
            gem.color = Color.Lerp(Color.white, hit, flash);
            halo.color = Color.Lerp(new Color(0.18f, 1f, 1f), hit, flash);
            halo.transform.SetPositionAndRotation(point + Vector3.up * 0.037f, Quaternion.Euler(90, Time.time * 21, 0));
            if (viewCamera == null) viewCamera = Camera.main;
            if (viewCamera != null) label.rotation = viewCamera.transform.rotation;
            var bounds = gem.sprite.bounds;
            float bottom = 0.13f - bounds.min.y * gem.transform.localScale.y;
            gem.transform.position = point + Vector3.up * (bottom + 0.085f * Mathf.Sin(Time.time * 3));
            label.position = point + Vector3.up * (bottom + bounds.max.y * gem.transform.localScale.y + 0.22f);
        }
    }
}

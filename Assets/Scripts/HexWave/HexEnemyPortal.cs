using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed class HexEnemyPortal : MonoBehaviour
    {
        [SerializeField] private HexPortalId id;
        [SerializeField] private HexCoordinate cell;
        [SerializeField] private SpriteRenderer marker;
        [SerializeField] private Color glow = new Color(0.6f, 1f, 0.9f);
        [SerializeField, Min(0)] private int spawnRadius=2;
        public int SpawnRadius => spawnRadius;
        public HexPortalId Id => id;
        public HexCoordinate Cell => cell;

        public void Configure(HexPortalId portal, HexCoordinate coordinate, SpriteRenderer view, Color activeColor)
        {
            id = portal;
            cell = coordinate;
            marker = view;
            glow = activeColor;
        }

        public void SetHighlighted(bool highlighted)
        {
            if (marker != null) marker.color = highlighted ? glow : Color.Lerp(glow, Color.black, 0.45f);
        }
    }
}
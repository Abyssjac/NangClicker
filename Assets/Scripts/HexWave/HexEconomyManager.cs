using System.Collections.Generic;
using JackyUtility;
using UnityEngine;

namespace NangClicker.HexWave
{
    [DefaultExecutionOrder(-60), DisallowMultipleComponent]
    public sealed class HexEconomyManager : MonoBehaviour
    {
        [SerializeField] private Key_HexEconomyPP settings = Key_HexEconomyPP.Main;
        private HexEconomyProperty config;
        private HexWallet wallet;
        private Material trailMaterial;
        private sealed class Pickup { public Transform view; public float age; }
        private readonly List<Pickup> pickups = new List<Pickup>();
        public HexWallet Wallet { get { EnsureReady(); return wallet; } }

        private void Start() => EnsureReady();
        private void EnsureReady()
        {
            if (wallet != null || PropertyDatabaseManager.Instance == null) return;
            var database = PropertyDatabaseManager.Instance.GetDatabase<HexEconomyDatabase>();
            config = database != null ? database.GetByEnum(settings) : null;
            if (config != null) wallet = new HexWallet(config.initialCurrency, config.initiallyUnlocked);
        }
        public void ResetRun()
        {
            GetComponent<HexBuildManager>()?.CancelCurrent();
            EnsureReady();
            if (config == null) return;
            wallet = new HexWallet(config.initialCurrency, config.initiallyUnlocked);
            foreach (var pickup in pickups) if (pickup.view != null) Destroy(pickup.view.gameObject);
            pickups.Clear();
        }
        public bool TryUnlock(HexBuildableProperty data) => data != null && Wallet != null && Wallet.TryUnlock(data.EnumKey, data.unlockCost);
        public void RewardKill(HexEnemyProperty enemy, Vector3 position)
        {
            if (enemy == null || enemy.infiniteHealth || enemy.currencyReward <= 0 || Wallet == null) return;
            wallet.Grant(enemy.currencyReward);
            SpawnTrail(position);
        }
        private void SpawnTrail(Vector3 position)
        {
            if (trailMaterial == null) trailMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            trailMaterial.SetColor("_BaseColor", new Color(3, 1.8f, 0.25f));
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Currency (already credited)";
            go.transform.SetParent(transform, true);
            go.transform.position = position + Vector3.up * 0.35f;
            go.transform.localScale = Vector3.one * 0.10f;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = trailMaterial;
            var trail = go.AddComponent<TrailRenderer>();
            trail.sharedMaterial = trailMaterial;
            trail.time = 0.3f;
            trail.startWidth = 0.08f; trail.endWidth = 0;
            trail.startColor = new Color(1, 0.8f, 0.2f); trail.endColor = new Color(1, 0.5f, 0.1f, 0);
            pickups.Add(new Pickup { view = go.transform });
        }
        private void Update()
        {
            EnsureReady();
            if (wallet != null && !SpellManager.EditingText() && Input.GetKeyDown(KeyCode.F8)) wallet.Infinite = !wallet.Infinite;
            var player = PlayerManager.Instance != null ? PlayerManager.Instance.ActivePlayer : null;
            for (int i = pickups.Count - 1; i >= 0; i--)
            {
                var pickup = pickups[i]; pickup.age += Time.deltaTime;
                if (pickup.view == null) { pickups.RemoveAt(i); continue; }
                if (player != null)
                {
                    var destination = player.transform.position + Vector3.up * 0.7f;
                    pickup.view.position = Vector3.MoveTowards(pickup.view.position, destination, (2 + pickup.age * 14) * Time.deltaTime);
                    if (Vector3.SqrMagnitude(pickup.view.position - destination) < 0.015f)
                    { GetComponent<HexGameplayAudioController>()?.CoinCollected(); pickup.age = 3; }
                }
                if (pickup.age < 3) continue;
                Destroy(pickup.view.gameObject); pickups.RemoveAt(i);
            }
        }
        private void OnDestroy() { if (trailMaterial != null) Destroy(trailMaterial); }
    }
}

using Abyss.Audio;
using JackyUtility;
using UnityEngine;
namespace NangClicker.HexWave
{
    [DefaultExecutionOrder(30), DisallowMultipleComponent]
    public sealed class HexGameplayAudioController : MonoBehaviour
    {
        [SerializeField] private AudioManager audioManager;
        [SerializeField] private Key_HexGameplayAudioPP profile = Key_HexGameplayAudioPP.Default;
        private HexGameplayAudioDatabase profiles;
        private HexSpellSfxDatabase sounds;
        private HexGameplayAudioProperty data;
        private SfxHandle walking;
        private bool walkActive;
        private int lastMotionFrame = -1;
        public void ReportMotion(Vector3 displacement, bool grounded)
        {
            if (grounded && new Vector2(displacement.x, displacement.z).sqrMagnitude > 0.00000001f)
                lastMotionFrame = Time.frameCount;
        }
        private void Resolve()
        {
            var registry = PropertyDatabaseManager.Instance;
            if (registry == null) return;
            if (profiles == null) profiles = registry.GetDatabase<HexGameplayAudioDatabase>();
            if (sounds == null) sounds = registry.GetDatabase<HexSpellSfxDatabase>();
            if (data == null && profiles != null) data = profiles.GetByEnum(profile);
        }
        private SfxHandle Play(Key_HexSpellSfxPP key)
        {
            Resolve();
            var sound = sounds != null ? sounds.GetByEnum(key) : null;
            return audioManager != null && sound != null && sound.cue != null ? audioManager.PlaySfx(sound.cue) : default;
        }
        public void CoinCollected() { Resolve(); if (data != null) Play(data.coinCollected); }
        public void EnemyDefeated() { Resolve(); if (data != null) Play(data.enemyDefeated); }
        public void BuildComplete() { Resolve(); if (data != null) Play(data.buildComplete); }
        private void Update()
        {
            Resolve();
            bool moving = Time.timeScale > 0 && lastMotionFrame == Time.frameCount && data != null;
            if (moving && (!walkActive || !walking.IsValid)) { walking = Play(data.walking); walkActive = walking.IsValid; }
            else if (!moving && walkActive) StopWalking();
        }
        private void StopWalking() { walking.Stop(0.08f); walking = default; walkActive = false; }
        private void OnDisable() => StopWalking();
    }
}

using UnityEngine;

namespace NangClicker.HexWave
{
    public sealed partial class GroveMage
    {
        AudioSource hum;
        AudioClip chord;

        // Integer frequencies meet seamlessly at the one-second loop boundary.
        void BeginSound()
        {
            if (!sound || sound.Muted) return;
            if (!hum)
            {
                hum = gameObject.AddComponent<AudioSource>();
                hum.playOnAwake = false;
                hum.loop = true;
                hum.spatialBlend = 0;
                const int rate = 24000;
                var samples = new float[rate];
                for (int i = 0; i < rate; i++)
                {
                    float a = 2 * Mathf.PI * i / rate;
                    samples[i] = .13f * Mathf.Sin(294 * a) + .09f * Mathf.Sin(440 * a)
                        + .04f * Mathf.Sin(589 * a) + .02f * Mathf.Sin(882 * a);
                }
                chord = AudioClip.Create("Grove • chant", rate, 1, rate, false);
                chord.SetData(samples, 0);
                hum.clip = chord;
            }
            UpdateSound(false);
            hum.Play();
        }

        void UpdateSound(bool ready)
        {
            if (!hum || !sound) return;
            if (sound.Muted) { hum.Stop(); return; }
            float root = Selected == 2 ? .75f : Selected == 1 ? 1.26f : 1;
            hum.pitch = root * Mathf.Lerp(.88f, 1, Progress);
            hum.volume = .38f * Mathf.SmoothStep(0, 1, Progress * 2) * (Progress >= 1 ? .65f : 1);
            if (ready) sound.Cue(9);
        }

        void StopSound()
        {
            if (hum && hum.isPlaying) hum.Stop();
        }

        void OnDestroy()
        {
            if (vale) DisposeValeEffects();
            if (hum) Destroy(hum);
            if (chord) Destroy(chord);
        }
    }
}

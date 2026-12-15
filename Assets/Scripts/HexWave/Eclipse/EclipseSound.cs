using System;
using UnityEngine;

namespace NangClicker.HexWave
{
    /// <summary>Short, locally synthesized glass and resonator cues for Eclipse.</summary>
    [DisallowMultipleComponent]
    public sealed class EclipseSound : MonoBehaviour
    {
        const int Rate = 24000;
        const double Tau = 2 * Math.PI;
        readonly AudioClip[] clips = new AudioClip[10];
        readonly double[] nextPlay = new double[10];
        AudioSource output;
        bool muted;

        public bool Muted
        {
            get => muted;
            set
            {
                muted = value;
                if (value && output != null) output.Stop();
            }
        }

        void Awake()
        {
            output = gameObject.AddComponent<AudioSource>();
            output.playOnAwake = false;
            output.spatialBlend = 0f;
            output.bypassReverbZones = true;

            // A D-major pentatonic scale keeps building and combat cues consonant.
            const float d = 293.665f, e = 329.628f, fs = 369.994f, a = 440f, b = 493.883f;
            Make(0, "Seat", .33f, (0, d, .17f), (.042f, a * 2, .09f));
            Make(1, "Lift", .32f, (0, a, .14f), (.06f, d, .13f));
            Make(2, "Gate", .92f, (0, d / 2, .17f), (.09f, a, .14f), (.21f, b, .13f));
            Make(3, "Ripple", .23f, (0, d, .056f), (.015f, a, .027f));
            Make(4, "Fracture", .48f, (0, d / 2, .24f), (.04f, 139f, .16f));
            Make(5, "Return", .74f, (0, a, .15f), (.13f, d * 2, .16f));
            Make(6, "Dawn", 1.85f, (0, d, .17f), (.14f, fs, .14f), (.27f, a, .15f),
                (.42f, b, .12f), (.65f, d * 2, .19f), (.66f, d / 2, .16f), (.81f, a * 2, .08f));
            Make(7, "Dusk", 1.62f, (0, e, .16f), (.17f, d, .16f),
                (.39f, a / 2, .16f), (.64f, b / 4, .21f));
            Make(8, "Invoke", .70f, (0, e / 2, .18f), (.046f, a, .13f), (.11f, e * 2, .095f));
            Make(9, "Turn", .14f, (0, fs * 2, .092f));
        }

        public void Cue(int id)
        {
            if ((uint)id >= clips.Length || muted || !isActiveAndEnabled ||
                output == null || !output.isActiveAndEnabled || clips[id] == null) return;

            // One ripple represents all simultaneous firings, even at fast-forward speed.
            double now = Time.unscaledTimeAsDouble;
            if (now < nextPlay[id]) return;
            nextPlay[id] = now + (id == 3 ? .145 : id == 4 ? .25 : .06);
            if (id == 6 || id == 7) output.Stop();
            output.PlayOneShot(clips[id]);
        }

        void Make(int id, string title, float duration, params (float start, float hz, float gain)[] notes)
        {
            var samples = new float[Mathf.CeilToInt(duration * Rate)];
            foreach (var note in notes)
            {
                int first = (int)(note.start * Rate);
                double length = samples.Length - first;
                double step = Tau * note.hz / Rate;
                // Integrate a linear pitch glide. Only the transient and spell cues slide.
                double bend = id == 3 ? -.36 : id == 4 ? -.44 : id == 8 ? .22 : 0;
                for (int i = first; i < samples.Length; i++)
                {
                    int n = i - first;
                    double t = n / length;
                    double phase = step * n * (1 + .5 * bend * t);
                    double attack = Math.Min(1, n / (Rate * .007));
                    double tail = (1 - t) * (1 - t);
                    // The bright, slightly detuned partials fade before the fundamental.
                    double glass = .21 * Math.Sin(phase * 2.003) + .11 * Math.Sin(phase * 4.012);
                    samples[i] += (float)(note.gain * attack * tail * (Math.Sin(phase) + glass * tail));
                }
            }
            var clip = AudioClip.Create("Eclipse " + title, samples.Length, 1, Rate, false);
            clips[id] = clip;
            clip.SetData(samples, 0);
        }

        void OnDisable()
        {
            if (output != null) output.Stop();
        }

        void OnDestroy()
        {
            if (output != null) Destroy(output);
            foreach (var clip in clips)
                if (clip != null) Destroy(clip);
        }
    }
}

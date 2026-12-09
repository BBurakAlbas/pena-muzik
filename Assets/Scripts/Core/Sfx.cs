using System;
using System.Collections.Generic;
using UnityEngine;

namespace Riff
{
    // Tüm sesler prosedürel: gitar notaları Karplus-Strong ile, efektler sentezle üretilir.
    public static class Sfx
    {
        const int SR = 44100;
        static readonly Dictionary<int, AudioClip> plucks = new();
        static readonly Dictionary<string, AudioClip> fx = new();
        static AudioSource[] pool;
        static int next;

        public static void Init(Transform root)
        {
            pool = new AudioSource[24];
            for (int i = 0; i < pool.Length; i++)
            {
                var s = new GameObject("Sfx" + i).AddComponent<AudioSource>();
                s.transform.SetParent(root, false);
                s.playOnAwake = false;
                s.rolloffMode = AudioRolloffMode.Linear;
                s.minDistance = 6f;
                s.maxDistance = 45f;
                pool[i] = s;
            }
        }

        public static void Play(AudioClip clip, Vector3? pos = null, float vol = 1f, float pitch = 1f)
        {
            if (pool == null || clip == null) return;
            var s = pool[next = (next + 1) % pool.Length];
            s.Stop();
            s.clip = clip;
            s.volume = vol;
            s.pitch = pitch;
            s.spatialBlend = pos.HasValue ? 0.55f : 0f;
            if (pos.HasValue) s.transform.position = pos.Value;
            s.Play();
        }

        // tone: 0 akustik, 1 elektro (distorsiyon), 2 bas, 3 naylon/klasik, 4 berbat troll tonu
        public static AudioClip Pluck(int midi, int tone)
        {
            int key = midi * 8 + tone;
            if (plucks.TryGetValue(key, out var c)) return c;
            float freq = 440f * Mathf.Pow(2f, (midi - 69) / 12f);
            float dur = tone == 2 ? 2f : 1.6f;
            int n = (int)(SR * dur);
            var data = new float[n];
            int period = Mathf.Max(2, Mathf.RoundToInt(SR / freq));
            var buf = new float[period];
            var rng = new System.Random(key);
            for (int i = 0; i < period; i++) buf[i] = (float)(rng.NextDouble() * 2 - 1);
            if (tone == 3 || tone == 2) // yumuşak atak: başlangıç gürültüsünü süz
                for (int k = 0; k < 2; k++)
                    for (int i = 1; i < period; i++) buf[i] = (buf[i] + buf[i - 1]) * 0.5f;
            float decay = tone == 2 ? 0.998f : tone == 3 ? 0.995f : 0.996f;
            for (int i = 0, idx = 0; i < n; i++)
            {
                int nx = (idx + 1) % period;
                data[i] = buf[idx];
                buf[idx] = decay * 0.5f * (buf[idx] + buf[nx]);
                idx = nx;
            }
            float gain = tone switch { 1 => 5f, 4 => 9f, 2 => 1.4f, _ => 1f };
            for (int i = 0; i < n; i++)
            {
                float v = data[i] * gain;
                if (tone == 1 || tone == 4) v = (float)Math.Tanh(v) * 0.45f;
                if (tone == 4) v = Mathf.Sign(v) * Mathf.Min(Mathf.Abs(v), 0.3f) * 1.6f; // sert kırpma, rahatsız edici
                float fade = Mathf.Clamp01((n - i) / (SR * 0.15f));
                data[i] = v * 0.6f * fade;
            }
            c = AudioClip.Create("pluck" + key, n, 1, SR, false);
            c.SetData(data, 0);
            return plucks[key] = c;
        }

        static AudioClip Synth(string name, float dur, Func<float, System.Random, float> f)
        {
            if (fx.TryGetValue(name, out var c)) return c;
            int n = (int)(SR * dur);
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)SR, rng), -1f, 1f);
            c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            return fx[name] = c;
        }

        static float Sin(float hz, float t) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Noise(System.Random r) => (float)(r.NextDouble() * 2 - 1);

        public static AudioClip Ching => Synth("ching", 0.9f, (t, r) =>
            (Sin(1318.5f, t) * 0.5f + Sin(1975.5f, t) * 0.3f) * Mathf.Exp(-t * 5f) * (t > 0.08f ? 1f : 0.4f)
            + Sin(2637f, t) * Mathf.Exp(-t * 9f) * 0.25f + Noise(r) * Mathf.Exp(-t * 60f) * 0.3f);

        public static AudioClip Punch => Synth("punch", 0.35f, (t, r) =>
            Sin(Mathf.Lerp(160f, 45f, t * 3f), t) * Mathf.Exp(-t * 12f) * 0.9f + Noise(r) * Mathf.Exp(-t * 35f) * 0.6f);

        public static AudioClip Whoosh => Synth("whoosh", 0.3f, (t, r) =>
            Noise(r) * Mathf.Sin(Mathf.PI * t / 0.3f) * 0.25f);

        public static AudioClip Bell => Synth("bell", 1.2f, (t, r) =>
            (Sin(1046.5f, t) * 0.4f + Sin(1568f, t) * 0.25f * (t > 0.18f ? 1f : 0f)) * Mathf.Exp(-t * 3.5f));

        public static AudioClip Click => Synth("click", 0.07f, (t, r) => Sin(720f, t) * Mathf.Exp(-t * 60f) * 0.5f);

        public static AudioClip Boo => Synth("boo", 0.5f, (t, r) =>
            Mathf.Sign(Sin(110f + Mathf.Sin(t * 30f) * 8f, t)) * 0.18f * Mathf.Exp(-t * 3f));

        public static AudioClip Fanfare => Synth("fanfare", 1.4f, (t, r) =>
        {
            float[] notes = { 523.25f, 659.25f, 783.99f, 1046.5f };
            int i = Mathf.Min(3, (int)(t / 0.14f));
            float lt = t - i * 0.14f;
            return (Sin(notes[i], t) + Sin(notes[i] * 2f, t) * 0.3f) * 0.3f * Mathf.Exp(-lt * (i == 3 ? 2f : 6f));
        });
    }
}

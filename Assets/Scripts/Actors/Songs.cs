using System.Collections;
using UnityEngine;

namespace Riff
{
    // Prosedürel şarkı üretici: beceri 0 acemi tek nota, 1 akor ritmi, 2 hızlı pentatonik solo; troll = kakofoni.
    public static class Songs
    {
        static readonly int[] Penta = { 0, 3, 5, 7, 10, 12, 15, 17, 19, 22, 24 };
        static readonly int[][] Chords =
        {
            new[] { 0, 7, 12, 15, 19, 24 }, new[] { 8, 12, 15, 20, 24 }, new[] { 3, 7, 10, 15, 19, 27 }, new[] { 10, 17, 22, 26 }
        };

        public static IEnumerator Play(Transform src, float dur, int tone, int skill, float vol = 1f)
        {
            bool troll = tone == 4;
            int baseNote = tone == 2 ? 28 : 40;
            float amp = (0.55f + Game.I.Data.amp * 0.15f) * vol;
            int deg = 4, ci = Random.Range(0, 4);
            float t = 0;
            while (t < dur && src)
            {
                float wait;
                var pos = src.position;
                if (troll)
                {
                    int r = baseNote + Random.Range(0, 14);
                    for (int i = 0; i < 3; i++) Sfx.Play(Sfx.Pluck(r + Random.Range(0, 3), 4), pos, vol, Random.Range(0.97f, 1.03f));
                    wait = Random.Range(0.16f, 0.35f);
                    if (Random.value < 0.3f) Hud.I.Float(pos + Vector3.up * 2f, "DIIIN!", Hud.Red, 0.8f);
                    Game.I.Annoy(pos, 4.5f);
                }
                else if (skill == 1)
                {
                    var ch = Chords[ci++ % Chords.Length];
                    for (int k = 0; k < 2; k++)
                    {
                        foreach (var n in ch)
                        {
                            Sfx.Play(Sfx.Pluck(baseNote + n, tone), pos, amp * 0.5f);
                            yield return new WaitForSeconds(0.022f);
                        }
                        yield return new WaitForSeconds(k == 0 ? 0.45f : 0.3f);
                    }
                    t += 1.5f;
                    wait = 0.05f;
                }
                else
                {
                    deg = Mathf.Clamp(deg + Random.Range(-2, 3), 0, Penta.Length - 1);
                    int note = baseNote + 12 + Penta[deg];
                    if (skill == 0 && Random.value < 0.18f) note += 1; // acemi: yanlış nota
                    Sfx.Play(Sfx.Pluck(note, tone), pos, amp, skill == 2 && Random.value < 0.15f ? 1.06f : 1f);
                    wait = skill == 2 ? Random.Range(0.09f, 0.16f) : Random.Range(0.4f, 0.65f);
                }
                if (!troll && Random.value < 0.22f)
                    Hud.I.Float(pos + Vector3.up * 2f + Random.insideUnitSphere * 0.3f, Random.value < 0.5f ? "♪" : "♫", Hud.Note, 1.1f);
                yield return new WaitForSeconds(wait);
                t += wait;
            }
        }
    }
}

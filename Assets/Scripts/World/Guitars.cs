using UnityEngine;

namespace Riff
{
    public enum GuitarKind { Klasik, Akustik, Elektro, Bas, Vintage }

    public class GuitarSpec
    {
        public GuitarKind kind;
        public string name;
        public int cost, price, tone;
        public float quality;
        public string[] colors;

        public GuitarSpec(GuitarKind k, string n, int cost, int price, int tone, float q, params string[] colors)
        {
            kind = k; name = n; this.cost = cost; this.price = price; this.tone = tone; quality = q; this.colors = colors;
        }
    }

    public static class Guitars
    {
        public static readonly GuitarSpec[] All =
        {
            new(GuitarKind.Klasik, "Klasik Gitar", 60, 150, 3, 0.35f, "#d9a066", "#c98b4f", "#e7b980"),
            new(GuitarKind.Akustik, "Akustik Gitar", 120, 290, 0, 0.5f, "#e0b07a", "#8a3b12", "#1d1d1f", "#8c1c1c"),
            new(GuitarKind.Elektro, "Elektro Gitar", 250, 620, 1, 0.68f, "#d7263d", "#2e86de", "#f1f1f1", "#7fd1b9", "#222222"),
            new(GuitarKind.Bas, "Bas Gitar", 300, 720, 2, 0.62f, "#1b4f8a", "#222222", "#f1f1f1", "#9b2226"),
            new(GuitarKind.Vintage, "Vintage Gitar", 900, 2400, 1, 0.95f, "#9b2226", "#d4af37", "#5a3416"),
        };

        public static GuitarSpec Get(GuitarKind k) => All[(int)k];

        static readonly Color Wood = Art.Hex("#6b3e1f"), Board = Art.Hex("#2b1a10"), Metal = Art.Hex("#c9c9c9"), Gold = Art.Hex("#e2b84a");

        // Kök: gövdenin altı. Sap +Y yönünde, ön yüz -Z yönünde.
        public static GameObject Build(GuitarKind kind, Transform parent, int colorIndex = -1)
        {
            var spec = Get(kind);
            var col = Art.Hex(spec.colors[colorIndex < 0 ? Random.Range(0, spec.colors.Length) : colorIndex % spec.colors.Length]);
            var root = new GameObject(spec.name).transform;
            root.SetParent(parent, false);
            float neckBase, neckLen = 0.48f;
            Color hw = kind == GuitarKind.Vintage ? Gold : Metal;

            switch (kind)
            {
                case GuitarKind.Klasik:
                case GuitarKind.Akustik:
                    Disc(root, new Vector3(0, 0.21f, 0), 0.40f, 0.11f, col);
                    Disc(root, new Vector3(0, 0.45f, 0), 0.31f, 0.11f, col);
                    Disc(root, new Vector3(0, 0.37f, -0.056f), 0.09f, 0.004f, Color.black);
                    Art.Box(root, new Vector3(0, 0.13f, -0.057f), new Vector3(0.12f, 0.025f, 0.012f), Board);
                    if (kind == GuitarKind.Akustik)
                        Art.Box(root, new Vector3(0.09f, 0.3f, -0.057f), new Vector3(0.07f, 0.1f, 0.004f), Color.Lerp(col, Color.black, 0.5f));
                    neckBase = 0.58f;
                    break;
                case GuitarKind.Vintage:
                    Disc(root, new Vector3(0, 0.19f, 0), 0.37f, 0.06f, Art.Hex("#3b1d0e"));
                    Disc(root, new Vector3(-0.03f, 0.37f, 0), 0.27f, 0.06f, Art.Hex("#3b1d0e"));
                    Disc(root, new Vector3(0, 0.2f, -0.031f), 0.31f, 0.004f, col);
                    Disc(root, new Vector3(-0.03f, 0.37f, -0.031f), 0.21f, 0.004f, col);
                    Art.Box(root, new Vector3(0, 0.3f, -0.036f), new Vector3(0.08f, 0.03f, 0.012f), Art.Hex("#f3e5c0"));
                    Art.Box(root, new Vector3(0, 0.2f, -0.036f), new Vector3(0.08f, 0.03f, 0.012f), Art.Hex("#f3e5c0"));
                    for (int i = 0; i < 4; i++)
                        Disc(root, new Vector3(0.09f + (i % 2) * 0.04f, 0.1f + (i / 2) * 0.05f, -0.036f), 0.025f, 0.015f, hw);
                    neckBase = 0.5f;
                    break;
                default: // Elektro, Bas
                    bool bass = kind == GuitarKind.Bas;
                    float s = bass ? 1.12f : 1f;
                    Art.Box(root, new Vector3(0, 0.22f * s, 0), new Vector3(0.32f, 0.26f, 0.045f) * s, col);
                    Disc(root, new Vector3(0, 0.12f * s, 0), 0.34f * s, 0.045f * s, col);
                    Horn(root, new Vector3(-0.11f, 0.4f, 0) * s, 14f, col, s);
                    Horn(root, new Vector3(0.1f, 0.37f, 0) * s, -14f, col, s);
                    Art.Box(root, new Vector3(0.04f, 0.2f, -0.025f) * s, new Vector3(0.17f, 0.2f, 0.004f) * s, Color.Lerp(Color.white, col, 0.15f));
                    for (int i = 0; i < (bass ? 1 : 2); i++)
                        Art.Box(root, new Vector3(0, (0.3f - i * 0.1f) * s, -0.03f * s), new Vector3(0.075f, 0.025f, 0.01f), Board);
                    Disc(root, new Vector3(0.1f, 0.08f, -0.03f) * s, 0.025f, 0.015f, hw);
                    Disc(root, new Vector3(0.13f, 0.12f, -0.03f) * s, 0.025f, 0.015f, hw);
                    neckBase = 0.4f * s;
                    if (bass) neckLen = 0.64f;
                    break;
            }

            float ny = neckBase + neckLen * 0.5f;
            Art.Box(root, new Vector3(0, ny, 0), new Vector3(0.052f, neckLen, 0.03f), Wood);
            Art.Box(root, new Vector3(0, ny, -0.017f), new Vector3(0.054f, neckLen, 0.006f), Board);
            Art.Box(root, new Vector3(0, ny, -0.021f), new Vector3(0.03f, neckLen, 0.002f), new Color(0.85f, 0.85f, 0.8f));
            var head = Art.Box(root, new Vector3(0, neckBase + neckLen + 0.08f, 0.005f), new Vector3(0.085f, 0.17f, 0.025f),
                kind == GuitarKind.Klasik || kind == GuitarKind.Akustik ? Wood : col).transform;
            head.localRotation = Quaternion.Euler(-8f, 0, 0);
            for (int i = 0; i < 3; i++)
            {
                float y = neckBase + neckLen + 0.03f + i * 0.045f;
                Art.Box(root, new Vector3(-0.055f, y, 0.005f), new Vector3(0.025f, 0.015f, 0.015f), hw);
                Art.Box(root, new Vector3(0.055f, y, 0.005f), new Vector3(0.025f, 0.015f, 0.015f), hw);
            }
            return root.gameObject;
        }

        static void Disc(Transform p, Vector3 pos, float d, float depth, Color c)
        {
            var g = Art.Cyl(p, pos, new Vector3(d, depth, d), c);
            g.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        }

        static void Horn(Transform p, Vector3 pos, float angle, Color c, float s)
        {
            var g = Art.Box(p, pos, new Vector3(0.08f, 0.15f, 0.045f) * s, c);
            g.transform.localRotation = Quaternion.Euler(0, 0, angle);
        }
    }
}

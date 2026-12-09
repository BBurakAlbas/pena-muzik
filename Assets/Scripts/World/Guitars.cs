using System;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = UnityEngine.Random;

namespace Riff
{
    public enum GuitarKind { Klasik, Akustik, Elektro, Bas, Vintage }

    [Serializable]
    public class GuitarSpec
    {
        public GuitarKind kind;
        public string name;
        [Tooltip("Toptan alış fiyatı (stoklama maliyeti)")] public int cost;
        [Tooltip("Satış fiyatı")] public int price;
        [Tooltip("Ses: 0 akustik, 1 elektro, 2 bas, 3 klasik/naylon")] [Range(0, 3)] public int tone;
        [Tooltip("Deneme keyfine etkisi")] [Range(0f, 1f)] public float quality;
        [Tooltip("Gövde renk seçenekleri")] public Color[] colors;
        [Tooltip("Model prefab'ı; renkler 'Body' adlı parçalara uygulanır")] public GameObject prefab;
    }

    public static class Guitars
    {
        static GuitarSpec[] all = Defaults();

        // Editörde sahne kurulurken prefab'ları bağlantılı (prefab instance) oluşturmak için.
        public static Func<GameObject, Transform, GameObject> EditorInstantiate;

        public static GuitarSpec[] Defaults() => new[]
        {
            Spec(GuitarKind.Klasik, "Klasik Gitar", 60, 150, 3, 0.35f, "#d9a066", "#c98b4f", "#e7b980"),
            Spec(GuitarKind.Akustik, "Akustik Gitar", 120, 290, 0, 0.5f, "#e0b07a", "#8a3b12", "#1d1d1f", "#8c1c1c"),
            Spec(GuitarKind.Elektro, "Elektro Gitar", 250, 620, 1, 0.68f, "#d7263d", "#2e86de", "#f1f1f1", "#7fd1b9", "#222222"),
            Spec(GuitarKind.Bas, "Bas Gitar", 300, 720, 2, 0.62f, "#1b4f8a", "#222222", "#f1f1f1", "#9b2226"),
            Spec(GuitarKind.Vintage, "Vintage Gitar", 900, 2400, 1, 0.95f, "#9b2226", "#d4af37", "#5a3416"),
        };

        static GuitarSpec Spec(GuitarKind k, string n, int cost, int price, int tone, float q, params string[] hex)
        {
            var cols = new Color[hex.Length];
            for (int i = 0; i < hex.Length; i++) cols[i] = Art.Hex(hex[i]);
            return new GuitarSpec { kind = k, name = n, cost = cost, price = price, tone = tone, quality = q, colors = cols };
        }

        // Game Inspector'daki katalog kodun varsayılanlarının yerine geçer.
        public static void Use(GuitarSpec[] catalog)
        {
            if (catalog == null) return;
            var fresh = Defaults();
            foreach (var s in catalog)
                if (s != null && (int)s.kind >= 0 && (int)s.kind < fresh.Length) fresh[(int)s.kind] = s;
            foreach (var s in fresh)
                if (s.colors == null || s.colors.Length == 0) s.colors = new[] { Color.white };
            all = fresh;
        }

        public static GuitarSpec[] All => all;
        public static GuitarSpec Get(GuitarKind k) => all[(int)k];

        static readonly Color Wood = Art.Hex("#6b3e1f"), Board = Art.Hex("#2b1a10"), Metal = Art.Hex("#c9c9c9"), Gold = Art.Hex("#e2b84a");

        public static GameObject Build(GuitarKind kind, Transform parent, int colorIndex = -1)
        {
            var spec = Get(kind);
            var col = spec.colors[colorIndex < 0 ? Random.Range(0, spec.colors.Length) : colorIndex % spec.colors.Length];
            if (spec.prefab)
            {
                var go = !Application.isPlaying && EditorInstantiate != null
                    ? EditorInstantiate(spec.prefab, parent)
                    : Object.Instantiate(spec.prefab, parent, false);
                go.name = spec.name;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                Recolor(go, col);
                return go;
            }
            return BuildMesh(kind, parent, col);
        }

        // 'Body' gövde rengini, 'BodyDark' koyu tonunu, 'BodyLight' açık tonunu alır.
        public static void Recolor(GameObject g, Color c)
        {
            foreach (var r in g.GetComponentsInChildren<MeshRenderer>(true))
                switch (r.gameObject.name)
                {
                    case "Body": r.sharedMaterial = Art.Mat(c); break;
                    case "BodyDark": r.sharedMaterial = Art.Mat(Color.Lerp(c, Color.black, 0.5f)); break;
                    case "BodyLight": r.sharedMaterial = Art.Mat(Color.Lerp(Color.white, c, 0.15f)); break;
                }
        }

        // Kök: gövdenin altı. Sap +Y yönünde, ön yüz -Z yönünde.
        public static GameObject BuildMesh(GuitarKind kind, Transform parent, Color col)
        {
            var root = new GameObject(Get(kind).name).transform;
            root.SetParent(parent, false);
            root.gameObject.AddComponent<GuitarModel>();
            float neckBase, neckLen = 0.48f;
            Color hw = kind == GuitarKind.Vintage ? Gold : Metal;

            switch (kind)
            {
                case GuitarKind.Klasik:
                case GuitarKind.Akustik:
                    Disc(root, new Vector3(0, 0.21f, 0), 0.40f, 0.11f, col, "Body");
                    Disc(root, new Vector3(0, 0.45f, 0), 0.31f, 0.11f, col, "Body");
                    Disc(root, new Vector3(0, 0.37f, -0.056f), 0.09f, 0.004f, Color.black, "SoundHole");
                    Art.Box(root, new Vector3(0, 0.13f, -0.057f), new Vector3(0.12f, 0.025f, 0.012f), Board, false, "Bridge");
                    if (kind == GuitarKind.Akustik)
                        Art.Box(root, new Vector3(0.09f, 0.3f, -0.057f), new Vector3(0.07f, 0.1f, 0.004f), Color.Lerp(col, Color.black, 0.5f), false, "BodyDark");
                    neckBase = 0.58f;
                    break;
                case GuitarKind.Vintage:
                    Disc(root, new Vector3(0, 0.19f, 0), 0.37f, 0.06f, Art.Hex("#3b1d0e"), "Rim");
                    Disc(root, new Vector3(-0.03f, 0.37f, 0), 0.27f, 0.06f, Art.Hex("#3b1d0e"), "Rim");
                    Disc(root, new Vector3(0, 0.2f, -0.031f), 0.31f, 0.004f, col, "Body");
                    Disc(root, new Vector3(-0.03f, 0.37f, -0.031f), 0.21f, 0.004f, col, "Body");
                    Art.Box(root, new Vector3(0, 0.3f, -0.036f), new Vector3(0.08f, 0.03f, 0.012f), Art.Hex("#f3e5c0"), false, "Pickup");
                    Art.Box(root, new Vector3(0, 0.2f, -0.036f), new Vector3(0.08f, 0.03f, 0.012f), Art.Hex("#f3e5c0"), false, "Pickup");
                    for (int i = 0; i < 4; i++)
                        Disc(root, new Vector3(0.09f + (i % 2) * 0.04f, 0.1f + (i / 2) * 0.05f, -0.036f), 0.025f, 0.015f, hw, "Knob");
                    neckBase = 0.5f;
                    break;
                default: // Elektro, Bas
                    bool bass = kind == GuitarKind.Bas;
                    float s = bass ? 1.12f : 1f;
                    Art.Box(root, new Vector3(0, 0.22f * s, 0), new Vector3(0.32f, 0.26f, 0.045f) * s, col, false, "Body");
                    Disc(root, new Vector3(0, 0.12f * s, 0), 0.34f * s, 0.045f * s, col, "Body");
                    Horn(root, new Vector3(-0.11f, 0.4f, 0) * s, 14f, col, s);
                    Horn(root, new Vector3(0.1f, 0.37f, 0) * s, -14f, col, s);
                    Art.Box(root, new Vector3(0.04f, 0.2f, -0.025f) * s, new Vector3(0.17f, 0.2f, 0.004f) * s, Color.Lerp(Color.white, col, 0.15f), false, "BodyLight");
                    for (int i = 0; i < (bass ? 1 : 2); i++)
                        Art.Box(root, new Vector3(0, (0.3f - i * 0.1f) * s, -0.03f * s), new Vector3(0.075f, 0.025f, 0.01f), Board, false, "Pickup");
                    Disc(root, new Vector3(0.1f, 0.08f, -0.03f) * s, 0.025f, 0.015f, hw, "Knob");
                    Disc(root, new Vector3(0.13f, 0.12f, -0.03f) * s, 0.025f, 0.015f, hw, "Knob");
                    neckBase = 0.4f * s;
                    if (bass) neckLen = 0.64f;
                    break;
            }

            float ny = neckBase + neckLen * 0.5f;
            Art.Box(root, new Vector3(0, ny, 0), new Vector3(0.052f, neckLen, 0.03f), Wood, false, "Neck");
            Art.Box(root, new Vector3(0, ny, -0.017f), new Vector3(0.054f, neckLen, 0.006f), Board, false, "Fretboard");
            Art.Box(root, new Vector3(0, ny, -0.021f), new Vector3(0.03f, neckLen, 0.002f), new Color(0.85f, 0.85f, 0.8f), false, "Strings");
            bool woodHead = kind == GuitarKind.Klasik || kind == GuitarKind.Akustik;
            var head = Art.Box(root, new Vector3(0, neckBase + neckLen + 0.08f, 0.005f), new Vector3(0.085f, 0.17f, 0.025f),
                woodHead ? Wood : col, false, woodHead ? "Headstock" : "Body").transform;
            head.localRotation = Quaternion.Euler(-8f, 0, 0);
            for (int i = 0; i < 3; i++)
            {
                float y = neckBase + neckLen + 0.03f + i * 0.045f;
                Art.Box(root, new Vector3(-0.055f, y, 0.005f), new Vector3(0.025f, 0.015f, 0.015f), hw, false, "Tuner");
                Art.Box(root, new Vector3(0.055f, y, 0.005f), new Vector3(0.025f, 0.015f, 0.015f), hw, false, "Tuner");
            }
            return root.gameObject;
        }

        static void Disc(Transform p, Vector3 pos, float d, float depth, Color c, string name)
        {
            var g = Art.Cyl(p, pos, new Vector3(d, depth, d), c, false, name);
            g.transform.localRotation = Quaternion.Euler(90f, 0, 0);
        }

        static void Horn(Transform p, Vector3 pos, float angle, Color c, float s)
        {
            var g = Art.Box(p, pos, new Vector3(0.08f, 0.15f, 0.045f) * s, c, false, "Body");
            g.transform.localRotation = Quaternion.Euler(0, 0, angle);
        }
    }
}

using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Riff
{
    // Dükkânı, sokağı ve dekoru Game.Data'ya göre sıfırdan kurar; ardından NavMesh'i pişirir.
    public class Store : MonoBehaviour
    {
        public static readonly Vector2[] Sizes = { new(12, 9), new(16, 11), new(20, 13), new(24, 15) };
        public static readonly int[] StandCap = { 4, 8, 12, 18 };
        public static readonly int[] BoothCap = { 1, 2, 2, 3 };
        public static readonly string[] LevelNames = { "Garaj Dükkânı", "Mahalle Mağazası", "Müzik Merkezi", "Mega Mağaza" };
        static readonly string[] Accents = { "#ff4fa3", "#38e1c6", "#ffbe0b" };

        public float W, D;
        public Counter counter;
        public readonly List<Stand> stands = new();
        public readonly List<Booth> booths = new();
        public readonly List<Light> nightLights = new();
        public Transform stagePoint, coffeePoint;
        public TextMesh openSign;
        NavMeshSurface surface;

        public Vector3 DoorIn => new(0, 0, 1.4f);
        public Vector3 DoorOut => new(0, 0, -1.5f);
        public Vector3 Spawn(int side) => new(side * (W / 2f + 10f), 0, -1.9f);
        public Vector3 PlayerStart => new(W / 2f - 2.2f, 0, D - 1.3f);

        public bool Inside(Vector3 p) => p.z > 0.2f && Mathf.Abs(p.x) < W / 2f && p.z < D;

        public List<Vector3> StandSlots()
        {
            var list = new List<Vector3>();
            for (float z = 2.7f; z <= D - 4f + 0.01f; z += 2.3f)
                for (float x = -W / 2f + 1.3f; x <= W / 2f - 3.8f; x += 1.5f)
                    if (Mathf.Abs(x) > 0.95f) list.Add(new Vector3(x, 0, z));
            // Merkezden dışa doğru sırala: az stand varken bile dükkânın ortası dolu görünür.
            var c = new Vector3((-W / 2f + 1.3f + W / 2f - 3.8f) / 2f, 0, (2.7f + D - 4f) / 2f);
            float Score(Vector3 p) => Mathf.Abs(p.x - c.x) + Mathf.Abs(p.z - c.z) * 1.3f + p.z * 0.01f + p.x * 0.001f;
            list.Sort((a, b) => Score(a).CompareTo(Score(b)));
            return list;
        }

        public void Rebuild()
        {
            for (int i = transform.childCount - 1; i >= 0; i--) DestroyImmediate(transform.GetChild(i).gameObject);
            stands.Clear();
            booths.Clear();
            nightLights.Clear();
            Interactables.All.RemoveAll(x => x == null || (x is Object o && o == null));

            var g = Game.I.Data;
            W = Sizes[g.level].x;
            D = Sizes[g.level].y;
            var r = transform;

            Street(r);
            Shell(r, g);
            counter = Counter.Create(r, new Vector3(W / 2f - 2.2f, 0, D - 2.5f));

            for (int i = 0; i < Mathf.Min(g.booths, BoothCap[g.level]); i++)
                booths.Add(Booth.Create(r, new Vector3(-W / 2f + 1.7f + i * 2.6f, 0, D - 1.6f), g.amp, Art.Hex(Accents[i % 3])));

            var slots = StandSlots();
            for (int i = 0; i < g.stands.Count && i < slots.Count; i++) stands.Add(Stand.Create(r, slots[i], i));

            if (g.stage && g.level >= 2) Stage(r);
            if (g.coffee) Coffee(r);
            Decor(r, g.decor);

            if (!surface)
            {
                surface = gameObject.AddComponent<NavMeshSurface>();
                surface.collectObjects = CollectObjects.Children;
                surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            }
            surface.BuildNavMesh();
        }

        void Street(Transform r)
        {
            float ext = W / 2f + 22f;
            Art.Box(r, new Vector3(0, -0.25f, (D - 12f) / 2f), new Vector3(ext * 2f, 0.5f, D + 14f), Art.Hex("#55624f"), true, "Ground");
            Art.Box(r, new Vector3(0, 0.005f, -2f), new Vector3(ext * 2f, 0.01f, 4f), Art.Hex("#b9b2a6"));
            for (float x = -ext; x < ext; x += 1.2f)
                Art.Box(r, new Vector3(x, 0.011f, -2f), new Vector3(0.03f, 0.01f, 4f), Art.Hex("#a39c90"));
            Art.Box(r, new Vector3(0, 0.06f, -4.05f), new Vector3(ext * 2f, 0.12f, 0.18f), Art.Hex("#8f8a82"));
            Art.Box(r, new Vector3(0, 0.004f, -8f), new Vector3(ext * 2f, 0.01f, 7.9f), Art.Hex("#2f3136"));
            for (float x = -ext; x < ext; x += 3f)
                Art.Box(r, new Vector3(x, 0.012f, -8f), new Vector3(1.5f, 0.01f, 0.15f), Art.Hex("#e9d985"));

            for (int s = -1; s <= 1; s += 2)
            {
                float bx = s * (W / 2f + 0.3f + 4.5f);
                string[] facades = { "#c97b63", "#7d9d9c", "#d4a373", "#6d6875" };
                var c = Art.Hex(facades[(s + 1 + (int)W) % facades.Length]);
                // Komşu dükkân: alçak tutuldu ki üstten kamera dükkânı görsün; çatıda klima ve baca.
                Art.Box(r, new Vector3(bx, 1.7f, D / 2f + 0.2f), new Vector3(9f, 3.4f, D), c, true, "Building");
                Art.Box(r, new Vector3(bx, 3.45f, D / 2f + 0.2f), new Vector3(9.2f, 0.12f, D + 0.2f), Color.Lerp(c, Color.white, 0.35f));
                Art.Box(r, new Vector3(bx, 3.42f, D / 2f + 0.2f), new Vector3(8.6f, 0.12f, D - 0.4f), Art.Hex("#4a4e57"));
                Art.Box(r, new Vector3(bx - s * 1.5f, 3.8f, D * 0.6f), new Vector3(1.4f, 0.7f, 1f), Art.Hex("#b8bcc4"));
                Art.Box(r, new Vector3(bx + s * 2f, 3.7f, D * 0.3f), new Vector3(0.9f, 0.5f, 0.9f), Art.Hex("#9aa0a8"));
                Art.Box(r, new Vector3(bx, 2.75f, 0.1f), new Vector3(8.4f, 0.35f, 0.25f), Art.Hex(s < 0 ? "#2a9d8f" : "#e76f51"));
                for (int i = 0; i < 3; i++)
                {
                    float wx = bx - 2.8f + i * 2.8f;
                    Art.Prim(PrimitiveType.Cube, r, new Vector3(wx, 1.35f, 0.17f), new Vector3(1.8f, 1.8f, 0.05f), Art.Glow(Art.Hex("#ffe8b0"), 0.6f));
                }
                Lamp(r, new Vector3(s * (W / 2f + 2.5f), 0, -3.6f));
                Lamp(r, new Vector3(s * (W / 2f + 12f), 0, -3.6f));
                Tree(r, new Vector3(s * (W / 2f + 7f), 0, -3.3f));
                Car(r, new Vector3(s * (W / 2f + 5f + s * 2f), 0, -5.2f), Art.Hex(s < 0 ? "#3a86ff" : "#e63946"));
            }
        }

        void Lamp(Transform r, Vector3 p)
        {
            Art.Cyl(r, p + new Vector3(0, 1.75f, 0), new Vector3(0.1f, 3.5f, 0.1f), Art.Hex("#2b2b2b"), true);
            Art.Prim(PrimitiveType.Sphere, r, p + new Vector3(0, 3.6f, 0), Vector3.one * 0.38f, Art.Glow(Art.Hex("#ffe2a8"), 2.5f));
            var l = Art.Node(r, "LampLight", p + new Vector3(0, 3.3f, 0)).gameObject.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = Art.Hex("#ffcf8a");
            l.range = 9f;
            l.intensity = 2.5f;
            nightLights.Add(l);
        }

        void Tree(Transform r, Vector3 p)
        {
            Art.Cyl(r, p + new Vector3(0, 0.03f, 0), new Vector3(1.2f, 0.06f, 1.2f), Art.Hex("#5b4636"));
            Art.Cyl(r, p + new Vector3(0, 1.1f, 0), new Vector3(0.22f, 2.2f, 0.22f), Art.Hex("#6b4f3a"), true);
            Art.Ball(r, p + new Vector3(0, 2.6f, 0), new Vector3(2f, 1.7f, 2f), Art.Hex("#4f772d"));
            Art.Ball(r, p + new Vector3(0.4f, 3.2f, 0.2f), new Vector3(1.3f, 1.1f, 1.3f), Art.Hex("#6a994e"));
        }

        void Car(Transform r, Vector3 p, Color c)
        {
            var t = Art.Node(r, "Car", p);
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.7f, 0);
            col.size = new Vector3(3.8f, 1.4f, 1.7f);
            Art.Box(t, new Vector3(0, 0.6f, 0), new Vector3(3.8f, 0.7f, 1.7f), c);
            Art.Box(t, new Vector3(-0.2f, 1.2f, 0), new Vector3(2f, 0.55f, 1.5f), Color.Lerp(c, Color.white, 0.15f));
            Art.Prim(PrimitiveType.Cube, t, new Vector3(-0.2f, 1.2f, 0), new Vector3(2.02f, 0.4f, 1.52f), Art.Glass(new Color(0.2f, 0.3f, 0.4f, 0.8f)));
            for (int i = 0; i < 4; i++)
                Art.Cyl(t, new Vector3(i < 2 ? -1.2f : 1.2f, 0.35f, i % 2 == 0 ? -0.8f : 0.8f), new Vector3(0.7f, 0.25f, 0.7f), Art.Hex("#111111"))
                    .transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Art.Prim(PrimitiveType.Cube, t, new Vector3(1.91f, 0.7f, 0.55f), new Vector3(0.02f, 0.15f, 0.3f), Art.Glow(Color.white, 2f));
            Art.Prim(PrimitiveType.Cube, t, new Vector3(1.91f, 0.7f, -0.55f), new Vector3(0.02f, 0.15f, 0.3f), Art.Glow(Color.white, 2f));
        }

        void Shell(Transform r, SaveData g)
        {
            // Zemin: ahşap parke
            Art.Box(r, new Vector3(0, 0.01f, D / 2f), new Vector3(W, 0.02f, D), Art.Hex("#8a5a3b"));
            int n = 0;
            for (float x = -W / 2f + 0.3f; x < W / 2f; x += 0.6f, n++)
                Art.Box(r, new Vector3(x, 0.021f, D / 2f), new Vector3(0.57f, 0.004f, D), Art.Hex(n % 3 == 0 ? "#9b6a48" : n % 3 == 1 ? "#8f603f" : "#a77552"));

            var wall = Art.Hex(g.level >= 2 ? "#283845" : "#2f4858");
            var trim = Art.Hex("#1b1b1b");
            Art.Box(r, new Vector3(0, 1.6f, D + 0.1f), new Vector3(W + 0.4f, 3.2f, 0.2f), wall, true, "BackWall");
            Art.Box(r, new Vector3(0, 0.45f, D - 0.01f), new Vector3(W, 0.9f, 0.02f), Art.Hex("#5c3d2e"));
            for (int s = -1; s <= 1; s += 2)
            {
                Art.Box(r, new Vector3(s * (W / 2f + 0.1f), 1.4f, D / 2f), new Vector3(0.2f, 2.8f, D + 0.2f), wall, true, "SideWall");
                Art.Box(r, new Vector3(s * (W / 2f - 0.01f), 0.45f, D / 2f), new Vector3(0.02f, 0.9f, D), Art.Hex("#5c3d2e"));
                // Ön cephe: alçak duvar + cam + kapı direkleri
                float half = (W / 2f - 1.2f);
                float cx = s * (1.2f + half / 2f);
                Art.Box(r, new Vector3(cx, 0.45f, -0.1f), new Vector3(half, 0.9f, 0.2f), wall, true, "FrontWall");
                Art.Prim(PrimitiveType.Cube, r, new Vector3(cx, 1.75f, -0.1f), new Vector3(half, 1.7f, 0.06f), Art.Glass(new Color(0.75f, 0.9f, 1f, 0.12f)));
                Art.Box(r, new Vector3(s * 1.25f, 1.4f, -0.1f), new Vector3(0.18f, 2.8f, 0.3f), trim, true);
                Art.Box(r, new Vector3(s * (W / 2f + 0.1f), 1.4f, -0.1f), new Vector3(0.3f, 2.8f, 0.3f), trim);
                for (int k = 1; k < 3; k++)
                    Art.Box(r, new Vector3(s * (1.2f + half * k / 3f), 1.75f, -0.1f), new Vector3(0.06f, 1.7f, 0.1f), trim);
            }
            Art.Box(r, new Vector3(0, 2.7f, -0.1f), new Vector3(W + 0.4f, 0.2f, 0.3f), trim);

            // Tabela
            var sign = Art.Node(r, "Sign", new Vector3(0, 3.35f, -0.25f));
            Art.Box(sign, Vector3.zero, new Vector3(4.6f, 0.95f, 0.15f), Art.Hex("#141414"));
            Art.Prim(PrimitiveType.Cube, sign, new Vector3(0, 0.44f, -0.08f), new Vector3(4.5f, 0.04f, 0.02f), Art.Glow(Art.Hex("#38e1c6"), 4f));
            Art.Prim(PrimitiveType.Cube, sign, new Vector3(0, -0.44f, -0.08f), new Vector3(4.5f, 0.04f, 0.02f), Art.Glow(Art.Hex("#38e1c6"), 4f));
            Art.Label3D(sign, "PENA MÜZİK", new Vector3(0, 0.05f, -0.09f), 0.11f, Art.Hex("#ff7ac0"));
            Art.Label3D(sign, Store.LevelNames[g.level].ToUpperInvariant(), new Vector3(0, -0.3f, -0.09f), 0.035f, Art.Hex("#bff7ee"));
            var sl = Art.Node(sign, "SignLight", new Vector3(0, 0, -1f)).gameObject.AddComponent<Light>();
            sl.type = LightType.Point;
            sl.color = Art.Hex("#ff7ac0");
            sl.range = 5f;
            sl.intensity = 2f;
            nightLights.Add(sl);

            openSign = Art.Label3D(r, "AÇIK", new Vector3(-2.3f, 1.9f, -0.15f), 0.05f, Art.Hex("#7CFC9A"));

            // Paspas
            Art.Box(r, new Vector3(0, 0.03f, 0.7f), new Vector3(2.2f, 0.02f, 1f), Art.Hex("#7a1e2c"));
            var mat = Art.Label3D(r, "HOŞ GELDİN", new Vector3(0, 0.045f, 0.7f), 0.03f, Art.Hex("#f6d6a8"));
            mat.transform.localRotation = Quaternion.Euler(90f, 0, 0);

            // Tavan lambaları (ışık)
            for (float x = -W / 2f + 2.5f; x < W / 2f; x += 5f)
                for (float z = 2f; z < D; z += 4.5f)
                {
                    var l = Art.Node(r, "Ceiling", new Vector3(x, 3.1f, z)).gameObject.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.color = Art.Hex("#ffd9a8");
                    l.range = 9f;
                    l.intensity = 4.5f;
                }

            // Arka duvar: posterler ve duvara asılı gitarlar
            string[] posters = { "#e63946", "#3a86ff", "#ffbe0b", "#8338ec", "#2a9d8f", "#fb5607" };
            int pi = 0;
            for (float x = -W / 2f + 1.5f; x < W / 2f - 1f; x += 2.2f, pi++)
            {
                if (pi % 2 == 0)
                {
                    Art.Box(r, new Vector3(x, 1.95f, D - 0.02f), new Vector3(0.95f, 1.25f, 0.02f), Art.Hex("#f1f1f1"));
                    Art.Box(r, new Vector3(x, 1.95f, D - 0.035f), new Vector3(0.82f, 1.1f, 0.02f), Art.Hex(posters[pi % posters.Length]));
                    Art.Ball(r, new Vector3(x, 2.05f, D - 0.05f), new Vector3(0.45f, 0.45f, 0.02f), Art.Hex("#141414"));
                }
                else
                {
                    var gt = Guitars.Build((GuitarKind)(pi % 5), r, pi);
                    gt.transform.localPosition = new Vector3(x, 1.25f, D - 0.12f);
                }
            }
        }

        void Stage(Transform r)
        {
            var t = Art.Node(r, "Stage", new Vector3(0.6f, 0, D - 1.45f));
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.2f, 0);
            col.size = new Vector3(3.8f, 0.4f, 2.4f);
            Art.Box(t, new Vector3(0, 0.15f, 0), new Vector3(3.8f, 0.3f, 2.4f), Art.Hex("#1d1d1d"));
            Art.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.28f, -1.21f), new Vector3(3.8f, 0.04f, 0.02f), Art.Glow(Art.Hex("#ffbe0b"), 3f));
            // Davul seti
            var dr = Art.Node(t, "Drums", new Vector3(-1f, 0.3f, 0.4f));
            Art.Cyl(dr, new Vector3(0, 0.3f, 0), new Vector3(0.6f, 0.4f, 0.6f), Art.Hex("#b5179e")).transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Art.Cyl(dr, new Vector3(0.45f, 0.5f, -0.2f), new Vector3(0.35f, 0.18f, 0.35f), Art.Hex("#eeeeee"));
            Art.Cyl(dr, new Vector3(-0.4f, 0.55f, -0.1f), new Vector3(0.3f, 0.2f, 0.3f), Art.Hex("#b5179e"));
            Art.Prim(PrimitiveType.Cylinder, dr, new Vector3(0.6f, 0.95f, 0.1f), new Vector3(0.45f, 0.005f, 0.45f), Art.Mat(Art.Hex("#d4af37"), 0.8f, 0.9f));
            Art.Prim(PrimitiveType.Cylinder, dr, new Vector3(-0.6f, 1.05f, 0.2f), new Vector3(0.5f, 0.005f, 0.5f), Art.Mat(Art.Hex("#d4af37"), 0.8f, 0.9f));
            // Mikrofon ve hoparlörler
            Art.Cyl(t, new Vector3(0.6f, 0.95f, -0.55f), new Vector3(0.03f, 1.3f, 0.03f), Art.Hex("#222222"));
            Art.Ball(t, new Vector3(0.6f, 1.62f, -0.55f), Vector3.one * 0.08f, Art.Hex("#888888"));
            for (int s = -1; s <= 1; s += 2)
                Art.Box(t, new Vector3(s * 2.3f, 0.7f, 0.3f), new Vector3(0.6f, 1.4f, 0.5f), Art.Hex("#151515"), true);
            stagePoint = Art.Node(t, "MusicianSpot", new Vector3(0.6f, 0.3f, 0f), Quaternion.Euler(0, 180f, 0));
            var l = Art.Node(t, "StageLight", new Vector3(0, 2.8f, -0.5f)).gameObject.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = 70f;
            l.range = 6f;
            l.intensity = 6f;
            l.color = Art.Hex("#ff9de2");
            l.transform.rotation = Quaternion.Euler(80f, 0, 0);
        }

        void Coffee(Transform r)
        {
            var t = Art.Node(r, "Coffee", new Vector3(-W / 2f + 0.8f, 0, 1.5f));
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.5f, 0);
            col.size = new Vector3(0.9f, 1f, 1.4f);
            Art.Box(t, new Vector3(0, 0.45f, 0), new Vector3(0.8f, 0.9f, 1.3f), Art.Hex("#efe6dd"));
            Art.Box(t, new Vector3(0, 1.15f, 0.2f), new Vector3(0.45f, 0.5f, 0.4f), Art.Hex("#2b2b2b"));
            Art.Prim(PrimitiveType.Cube, t, new Vector3(0.23f, 1.2f, 0.2f), new Vector3(0.01f, 0.15f, 0.25f), Art.Glow(Art.Hex("#ff9f1c"), 2f));
            for (int i = 0; i < 3; i++) Art.Cyl(t, new Vector3(0.1f, 0.96f, -0.2f - i * 0.15f), new Vector3(0.08f, 0.1f, 0.08f), Color.white);
            coffeePoint = Art.Node(t, "CoffeeSpot", new Vector3(0.9f, 0, 0));
        }

        void Decor(Transform r, int lv)
        {
            if (lv >= 1)
            {
                Plant(r, new Vector3(-W / 2f + 0.55f, 0, 0.6f));
                Plant(r, new Vector3(W / 2f - 0.55f, 0, 0.6f));
                Plant(r, new Vector3(-W / 2f + 0.55f, 0, D * 0.5f));
            }
            if (lv >= 2)
            {
                string[] neon = { "#ff4fa3", "#38e1c6" };
                for (int s = -1; s <= 1; s += 2)
                    Art.Prim(PrimitiveType.Cube, r, new Vector3(s * (W / 2f - 0.02f), 2.6f, D / 2f), new Vector3(0.03f, 0.05f, D), Art.Glow(Art.Hex(neon[(s + 1) / 2]), 4f));
                Art.Prim(PrimitiveType.Cube, r, new Vector3(0, 2.95f, D - 0.03f), new Vector3(W, 0.05f, 0.03f), Art.Glow(Art.Hex("#ffbe0b"), 4f));
                Art.Box(r, new Vector3(0, 0.025f, 2.6f), new Vector3(1.6f, 0.01f, 3.4f), Art.Hex("#7a1e2c"));
                for (int i = 0; i < 5; i++)
                {
                    var v = Art.Cyl(r, new Vector3(-W / 2f + 0.03f, 1.4f + (i % 2) * 0.5f, 2f + i * 0.9f), new Vector3(0.45f, 0.01f, 0.45f), Art.Hex("#111111"));
                    v.transform.localRotation = Quaternion.Euler(0, 0, 90f);
                }
            }
            if (lv >= 3)
            {
                var ball = Art.Prim(PrimitiveType.Sphere, r, new Vector3(0, 3.4f, D / 2f), Vector3.one * 0.7f, Art.Mat(Art.Hex("#dcdcdc"), 0.95f, 1f));
                ball.AddComponent<Spin>();
                Art.Cyl(r, new Vector3(0, 3.9f, D / 2f), new Vector3(0.02f, 0.6f, 0.02f), Art.Hex("#444444"));
                string[] cols = { "#ff4fa3", "#38e1c6", "#ffbe0b", "#8338ec" };
                var rig = Art.Node(r, "DiscoRig", new Vector3(0, 3.3f, D / 2f));
                rig.gameObject.AddComponent<Spin>().speed = new Vector3(0, 35f, 0);
                for (int i = 0; i < 4; i++)
                {
                    var l = Art.Node(rig, "Disco", Vector3.zero, Quaternion.Euler(55f, i * 90f, 0)).gameObject.AddComponent<Light>();
                    l.type = LightType.Spot;
                    l.spotAngle = 35f;
                    l.range = 9f;
                    l.intensity = 5f;
                    l.color = Art.Hex(cols[i]);
                }
            }
        }

        void Plant(Transform r, Vector3 p)
        {
            var t = Art.Node(r, "Plant", p);
            var col = t.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.4f, 0);
            col.size = new Vector3(0.5f, 0.8f, 0.5f);
            Art.Cyl(t, new Vector3(0, 0.22f, 0), new Vector3(0.45f, 0.44f, 0.45f), Art.Hex("#c2703d"));
            Art.Ball(t, new Vector3(0, 0.75f, 0), new Vector3(0.6f, 0.7f, 0.6f), Art.Hex("#2d6a4f"));
            Art.Ball(t, new Vector3(0.12f, 1.05f, 0.05f), new Vector3(0.4f, 0.5f, 0.4f), Art.Hex("#40916c"));
        }

        public static Vector3 OnNav(Vector3 p)
        {
            return NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;
        }
    }
}

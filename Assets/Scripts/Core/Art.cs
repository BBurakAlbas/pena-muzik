using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Riff
{
    // Malzeme, primitive ve sprite üretimi. Editörde (sahne kurulurken) malzeme ve sprite'lar
    // Assets/Art altına asset olarak kaydedilir; oyun sırasında bellekte üretilir.
    public static class Art
    {
        public const string MatFolder = "Assets/Art/Materials";
        public const string UiFolder = "Assets/Art/UI";
        static Shader lit;
        static readonly Dictionary<string, Material> cache = new();
        static Font font;
        static Sprite rounded, circle, star;

        static Shader Lit => lit ? lit : (lit = Shader.Find("Universal Render Pipeline/Lit"));

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
        static string Key(Color c) => ColorUtility.ToHtmlStringRGBA(c);

        // Sahne kurulmadan önce çağrılır: Play modundan kalmış, asset olmayan malzeme/sprite'lar sahneye sızmasın.
        public static void ClearCache()
        {
            cache.Clear();
            rounded = circle = star = null;
        }

        static bool Usable(UnityEngine.Object o)
        {
            if (!o) return false;
#if UNITY_EDITOR
            if (!Application.isPlaying && !EditorUtility.IsPersistent(o)) return false;
#endif
            return true;
        }

        static Material Get(string name, Func<Material> make)
        {
            if (cache.TryGetValue(name, out var m) && Usable(m)) return m;
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                string path = $"{MatFolder}/{name}.mat";
                m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (!m)
                {
                    EnsureFolder(MatFolder);
                    m = make();
                    m.name = name;
                    AssetDatabase.CreateAsset(m, path);
                }
                return cache[name] = m;
            }
#endif
            m = make();
            m.name = name;
            return cache[name] = m;
        }

        public static Material Mat(Color c, float smooth = 0.25f, float metal = 0f) =>
            Get($"Lit_{Key(c)}_s{Mathf.RoundToInt(smooth * 100)}_m{Mathf.RoundToInt(metal * 100)}", () =>
            {
                var m = new Material(Lit);
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                m.SetFloat("_Metallic", metal);
                m.enableInstancing = true;
                return m;
            });

        public static Material Glow(Color c, float intensity = 2f) =>
            Get($"Glow_{Key(c)}_i{Mathf.RoundToInt(intensity * 10)}", () =>
            {
                var m = new Material(Lit);
                m.SetColor("_BaseColor", c);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", c * intensity);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                return m;
            });

        public static Material Glass(Color c) =>
            Get($"Glass_{Key(c)}", () =>
            {
                var m = new Material(Lit);
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", 0.95f);
                m.SetFloat("_Surface", 1);
                m.SetFloat("_Blend", 0);
                m.SetOverrideTag("RenderType", "Transparent");
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)RenderQueue.Transparent;
                return m;
            });

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name ?? type.ToString();
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        public static GameObject Box(Transform p, Vector3 pos, Vector3 size, Color c, bool col = false, string name = null)
            => Prim(PrimitiveType.Cube, p, pos, size, Mat(c), col, name);

        // size = (çapX, yükseklik, çapZ)
        public static GameObject Cyl(Transform p, Vector3 pos, Vector3 size, Color c, bool col = false, string name = null)
            => Prim(PrimitiveType.Cylinder, p, pos, new Vector3(size.x, size.y * 0.5f, size.z), Mat(c), col, name);

        public static GameObject Ball(Transform p, Vector3 pos, Vector3 size, Color c, string name = null)
            => Prim(PrimitiveType.Sphere, p, pos, size, Mat(c), false, name);

        public static Transform Node(Transform parent, string name, Vector3 pos, Quaternion? rot = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot ?? Quaternion.identity;
            return t;
        }

        public static TextMesh Label3D(Transform parent, string text, Vector3 pos, float size, Color c, string name = "Label")
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.font = Font;
            tm.text = text;
            tm.characterSize = size;
            tm.fontSize = 64;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = c;
            go.GetComponent<MeshRenderer>().sharedMaterial = Font.material;
            return tm;
        }

        public static Font Font => font ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        // Sahnedeki Hud kendi sprite asset'lerini buraya verir; oyun sırasında üretilen UI aynı sprite'ları kullanır.
        public static void SetSprites(Sprite r, Sprite c, Sprite s)
        {
            if (r) rounded = r;
            if (c) circle = c;
            if (s) star = s;
        }

        public static Sprite Rounded => Usable(rounded) ? rounded : (rounded = SpriteAsset("Rounded", (x, y) => RoundAlpha(x, y, 64, 18), 20));
        public static Sprite Circle => Usable(circle) ? circle : (circle = SpriteAsset("Circle", (x, y) => RoundAlpha(x, y, 64, 32), 0));
        public static Sprite Star => Usable(star) ? star : (star = SpriteAsset("Star", StarAlpha, 0));

        static float RoundAlpha(float x, float y, int size, float r)
        {
            float cx = Mathf.Clamp(x, r, size - r), cy = Mathf.Clamp(y, r, size - r);
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
            return Mathf.Clamp01(r - d + 0.5f);
        }

        static float StarAlpha(float x, float y)
        {
            // 5 köşeli yıldız: kutupsal mesafe testi.
            var p = new Vector2(x - 32f, y - 31f);
            float a = Mathf.Atan2(p.y, p.x) - Mathf.PI / 2f;
            float k = Mathf.Repeat(a, 2f * Mathf.PI / 5f) / (2f * Mathf.PI / 5f);
            float t = Mathf.Abs(k - 0.5f) * 2f;
            float r = Mathf.Lerp(13f, 31f, Mathf.Pow(t, 1.6f));
            return Mathf.Clamp01(r - p.magnitude + 0.5f);
        }

        static Sprite SpriteAsset(string name, Func<float, float, float> alpha, int border)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                string path = $"{UiFolder}/{name}.asset";
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
                    if (o is Sprite existing) return existing;
                EnsureFolder(UiFolder);
                var s = MakeSprite(64, alpha, border);
                s.name = name;
                s.texture.name = name + "Tex";
                AssetDatabase.CreateAsset(s.texture, path);
                AssetDatabase.AddObjectToAsset(s, path);
                AssetDatabase.SaveAssets();
                return s;
            }
#endif
            return MakeSprite(64, alpha, border);
        }

        static Sprite MakeSprite(int size, Func<float, float, float> alpha, int border)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(alpha(x + 0.5f, y + 0.5f) * 255));
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        }

#if UNITY_EDITOR
        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
        }
#endif
    }
}

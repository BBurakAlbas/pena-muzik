using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Riff
{
    // Runtime malzeme, primitive ve sprite üretimi. Projede harici asset yok; her şey koddan.
    public static class Art
    {
        static Shader lit;
        static readonly Dictionary<string, Material> cache = new();
        static Font font;
        static Sprite rounded, circle, star;

        static Shader Lit => lit ??= Shader.Find("Universal Render Pipeline/Lit");

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;

        public static Material Mat(Color c, float smooth = 0.25f, float metal = 0f)
        {
            string key = $"m{c}{smooth}{metal}";
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(Lit);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metal);
            m.enableInstancing = true;
            return cache[key] = m;
        }

        public static Material Glow(Color c, float intensity = 2f)
        {
            string key = $"g{c}{intensity}";
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(Lit);
            m.SetColor("_BaseColor", c);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * intensity);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            return cache[key] = m;
        }

        public static Material Glass(Color c)
        {
            string key = $"t{c}";
            if (cache.TryGetValue(key, out var m)) return m;
            m = new Material(Lit);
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
            return cache[key] = m;
        }

        public static GameObject Prim(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false, string name = null)
        {
            var go = GameObject.CreatePrimitive(type);
            if (name != null) go.name = name;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            return go;
        }

        public static GameObject Box(Transform p, Vector3 pos, Vector3 size, Color c, bool col = false, string name = null)
            => Prim(PrimitiveType.Cube, p, pos, size, Mat(c), col, name);

        // size = (çapX, yükseklik, çapZ)
        public static GameObject Cyl(Transform p, Vector3 pos, Vector3 size, Color c, bool col = false)
            => Prim(PrimitiveType.Cylinder, p, pos, new Vector3(size.x, size.y * 0.5f, size.z), Mat(c), col);

        public static GameObject Ball(Transform p, Vector3 pos, Vector3 size, Color c)
            => Prim(PrimitiveType.Sphere, p, pos, size, Mat(c));

        public static Transform Node(Transform parent, string name, Vector3 pos, Quaternion? rot = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localRotation = rot ?? Quaternion.identity;
            return t;
        }

        public static TextMesh Label3D(Transform parent, string text, Vector3 pos, float size, Color c)
        {
            var go = new GameObject("Label");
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

        public static Font Font => font ??= Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        public static Sprite Rounded => rounded ??= MakeSprite(64, (x, y) => RoundAlpha(x, y, 64, 18), 20);
        public static Sprite Circle => circle ??= MakeSprite(64, (x, y) => RoundAlpha(x, y, 64, 32), 0);
        public static Sprite Star => star ??= MakeSprite(64, StarAlpha, 0);

        static float RoundAlpha(float x, float y, int size, float r)
        {
            float cx = Mathf.Clamp(x, r, size - r), cy = Mathf.Clamp(y, r, size - r);
            float d = Vector2.Distance(new Vector2(x, y), new Vector2(cx, cy));
            return Mathf.Clamp01(r - d + 0.5f);
        }

        static float StarAlpha(float x, float y)
        {
            // 5 köşeli yıldız: kutupsal mesafe testi, 4x süper örnekleme yok, kenar yumuşatma yeter.
            var p = new Vector2(x - 32f, y - 31f);
            float a = Mathf.Atan2(p.y, p.x) - Mathf.PI / 2f;
            float k = Mathf.Repeat(a, 2f * Mathf.PI / 5f) / (2f * Mathf.PI / 5f);
            float t = Mathf.Abs(k - 0.5f) * 2f; // 0: iç köşe, 1: uç
            float r = Mathf.Lerp(13f, 31f, Mathf.Pow(t, 1.6f));
            return Mathf.Clamp01(r - p.magnitude + 0.5f);
        }

        static Sprite MakeSprite(int size, System.Func<float, float, float> alpha, int border)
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
    }
}

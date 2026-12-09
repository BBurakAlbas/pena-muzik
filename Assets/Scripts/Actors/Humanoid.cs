using UnityEngine;

namespace Riff
{
    public struct Look
    {
        public Color skin, shirt, pants, hair, shoes, accent;
        public int hairStyle, hat;
        public bool glasses, apron;
        public float height;

        static readonly string[] Skins = { "#f1c27d", "#e0ac69", "#c68642", "#8d5524", "#ffdbac", "#d4a373" };
        static readonly string[] Shirts = { "#e63946", "#457b9d", "#2a9d8f", "#e9c46a", "#f4a261", "#6d597a", "#f1faee", "#3a86ff", "#8338ec", "#ff006e", "#588157", "#222222" };
        static readonly string[] Pants = { "#1d3557", "#2b2d42", "#4a4e69", "#6c584c", "#22223b", "#3d405b" };
        static readonly string[] Hairs = { "#2b1d14", "#4a2c1a", "#0f0f0f", "#a0522d", "#d8b25a", "#8c8c8c", "#b5651d" };

        public static Look Random()
        {
            Color P(string[] a) => Art.Hex(a[UnityEngine.Random.Range(0, a.Length)]);
            return new Look
            {
                skin = P(Skins), shirt = P(Shirts), pants = P(Pants), hair = P(Hairs), shoes = P(Pants), accent = P(Shirts),
                hairStyle = UnityEngine.Random.Range(0, 5), hat = UnityEngine.Random.value < 0.25f ? UnityEngine.Random.Range(1, 3) : 0,
                glasses = UnityEngine.Random.value < 0.15f, height = UnityEngine.Random.Range(0.92f, 1.06f)
            };
        }
    }

    // Primitive'lerden insan + prosedürel yürüme/oturma/çalma/yumruk animasyonu.
    public class Humanoid : MonoBehaviour
    {
        public Transform hips, torso, head, armL, armR, legL, legR, hold;
        public bool sitting, playing;
        public float punch, hurt, cheer;
        [Tooltip("Kalça yüksekliği (ayakta)")] [SerializeField] float hipY = 0.86f;
        [SerializeField] GameObject held;
        Vector3 lastPos;
        float phase, speed;

        // Sahneden yüklenen karakterde ilk karede sahte hız sıçraması olmasın.
        void OnEnable() => lastPos = transform.position;

        public static Humanoid Build(Transform parent, Look l)
        {
            var root = new GameObject("Body").transform;
            root.SetParent(parent, false);
            root.localScale = Vector3.one * (l.height <= 0 ? 1f : l.height);
            var h = root.gameObject.AddComponent<Humanoid>();
            h.hipY = 0.86f;
            h.hips = Art.Node(root, "Hips", new Vector3(0, h.hipY, 0));
            h.legL = Limb(h.hips, new Vector3(-0.1f, 0, 0), 0.17f, 0.82f, l.pants, l.shoes, true);
            h.legR = Limb(h.hips, new Vector3(0.1f, 0, 0), 0.17f, 0.82f, l.pants, l.shoes, true);
            h.torso = Art.Node(h.hips, "Torso", Vector3.zero);
            Art.Prim(PrimitiveType.Capsule, h.torso, new Vector3(0, 0.33f, 0), new Vector3(0.44f, 0.33f, 0.27f), Art.Mat(l.shirt));
            if (l.apron) Art.Box(h.torso, new Vector3(0, 0.22f, 0.13f), new Vector3(0.34f, 0.5f, 0.02f), l.accent);
            h.armL = Limb(h.torso, new Vector3(-0.28f, 0.58f, 0), 0.13f, 0.6f, l.shirt, l.skin, false);
            h.armR = Limb(h.torso, new Vector3(0.28f, 0.58f, 0), 0.13f, 0.6f, l.shirt, l.skin, false);
            h.head = Art.Node(h.torso, "Head", new Vector3(0, 0.86f, 0));
            Art.Ball(h.head, Vector3.zero, Vector3.one * 0.32f, l.skin);
            Art.Ball(h.head, new Vector3(-0.065f, 0.02f, 0.14f), Vector3.one * 0.045f, Color.black);
            Art.Ball(h.head, new Vector3(0.065f, 0.02f, 0.14f), Vector3.one * 0.045f, Color.black);
            if (l.glasses) Art.Box(h.head, new Vector3(0, 0.025f, 0.155f), new Vector3(0.25f, 0.06f, 0.02f), Art.Hex("#111111"));
            switch (l.hairStyle)
            {
                case 0: Art.Ball(h.head, new Vector3(0, 0.05f, -0.02f), new Vector3(0.34f, 0.27f, 0.33f), l.hair); break;
                case 1:
                    Art.Ball(h.head, new Vector3(0, 0.05f, -0.02f), new Vector3(0.35f, 0.28f, 0.34f), l.hair);
                    Art.Box(h.head, new Vector3(0, -0.12f, -0.1f), new Vector3(0.33f, 0.3f, 0.14f), l.hair);
                    break;
                case 2: Art.Box(h.head, new Vector3(0, 0.17f, -0.02f), new Vector3(0.06f, 0.14f, 0.3f), l.hair); break;
                case 4:
                    Art.Ball(h.head, new Vector3(0, 0.05f, -0.02f), new Vector3(0.34f, 0.27f, 0.33f), l.hair);
                    Art.Ball(h.head, new Vector3(0, 0.15f, -0.13f), Vector3.one * 0.13f, l.hair);
                    break;
            }
            if (l.hat == 1)
            {
                Art.Cyl(h.head, new Vector3(0, 0.12f, 0), new Vector3(0.33f, 0.1f, 0.33f), l.accent);
                Art.Box(h.head, new Vector3(0, 0.08f, 0.18f), new Vector3(0.24f, 0.02f, 0.14f), l.accent);
            }
            else if (l.hat == 2) Art.Ball(h.head, new Vector3(0, 0.09f, -0.01f), new Vector3(0.35f, 0.25f, 0.35f), l.accent);
            h.hold = Art.Node(h.torso, "Hold", new Vector3(0, 0.3f, 0.22f));
            h.lastPos = parent.position;
            return h;
        }

        static Transform Limb(Transform parent, Vector3 pivot, float thick, float len, Color c, Color end, bool leg)
        {
            var p = Art.Node(parent, leg ? "Leg" : "Arm", pivot);
            Art.Prim(PrimitiveType.Capsule, p, new Vector3(0, -len * 0.48f, 0), new Vector3(thick, len * 0.5f, thick), Art.Mat(c));
            if (leg) Art.Box(p, new Vector3(0, -len + 0.03f, 0.05f), new Vector3(thick, 0.08f, 0.27f), end);
            else Art.Ball(p, new Vector3(0, -len + 0.02f, 0), Vector3.one * 0.12f, end);
            return p;
        }

        public void Hold(GameObject g, bool play)
        {
            held = g;
            playing = play && g != null;
            if (g == null) return;
            g.transform.SetParent(hold, false);
            if (play)
            {
                g.transform.localPosition = new Vector3(0.3f, -0.12f, 0.06f);
                g.transform.localRotation = Quaternion.AngleAxis(70f, Vector3.forward) * Quaternion.AngleAxis(180f, Vector3.up);
            }
            else
            {
                g.transform.localPosition = new Vector3(0.22f, -0.55f, 0.02f);
                g.transform.localRotation = Quaternion.AngleAxis(-12f, Vector3.forward) * Quaternion.AngleAxis(180f, Vector3.up);
            }
        }

        public GameObject Release()
        {
            var g = held;
            held = null;
            playing = false;
            return g;
        }

        public bool Holding => held != null;

        void LateUpdate()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var pos = transform.position;
            var v = pos - lastPos;
            v.y = 0;
            lastPos = pos;
            speed = Mathf.Lerp(speed, v.magnitude / dt, dt * 10f);
            float move = Mathf.Clamp01(speed / 2f);
            phase += dt * (3f + speed * 2.2f);
            float swing = Mathf.Sin(phase) * 38f * move;

            punch = Mathf.Max(0, punch - dt * 3.5f);
            hurt = Mathf.Max(0, hurt - dt * 2.5f);
            cheer = Mathf.Max(0, cheer - dt);

            hips.localPosition = new Vector3(0, sitting ? 0.5f : hipY + Mathf.Abs(Mathf.Sin(phase)) * 0.05f * move, 0);
            legL.localRotation = Quaternion.Euler(sitting ? -85f : swing, 0, 0);
            legR.localRotation = Quaternion.Euler(sitting ? -85f : -swing, 0, 0);
            torso.localRotation = Quaternion.Euler(-hurt * 25f + move * 4f, punch * 25f, 0);

            float t = Time.time;
            Quaternion al, ar;
            if (playing)
            {
                al = Quaternion.Euler(-70f, 0, -35f);
                ar = Quaternion.Euler(-40f + Mathf.Sin(t * 18f) * 14f, 0, 18f);
            }
            else if (held != null)
            {
                al = Quaternion.Euler(-25f, 0, 0);
                ar = Quaternion.Euler(-12f + swing * 0.2f, 0, 8f);
            }
            else
            {
                al = Quaternion.Euler(-swing * 0.8f, 0, -4f);
                ar = Quaternion.Euler(swing * 0.8f, 0, 4f);
            }
            if (punch > 0) ar = Quaternion.Euler(-90f * Mathf.Sin(punch * Mathf.PI), -20f, 0);
            if (cheer > 0)
            {
                float w = Mathf.Sin(t * 14f) * 20f;
                al = Quaternion.Euler(0, 0, -160f + w);
                ar = Quaternion.Euler(0, 0, 160f + w);
            }
            if (hurt > 0)
            {
                al = Quaternion.Euler(-30f, 0, -70f * hurt);
                ar = Quaternion.Euler(-30f, 0, 70f * hurt);
            }
            armL.localRotation = Quaternion.Slerp(armL.localRotation, al, dt * 14f);
            armR.localRotation = Quaternion.Slerp(armR.localRotation, ar, dt * 18f);
            head.localRotation = Quaternion.Euler(playing ? 15f : 0f, playing ? Mathf.Sin(t * 2f) * 10f : 0f, playing ? Mathf.Sin(t * 4f) * 6f : 0f);
        }
    }
}

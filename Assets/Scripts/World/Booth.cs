using UnityEngine;

namespace Riff
{
    // Deneme köşesi: tabure + amfi. Müşteri oturup gitarı dener; boşken oyuncu demo solo çalabilir.
    public class Booth : MonoBehaviour, IInteractable
    {
        [Tooltip("Amfi seviyeleri: 0 combo, 1 stack, 2 yarım kule. Oyunda yalnızca satın alınan seviye görünür.")]
        [SerializeField] GameObject[] amps = new GameObject[3];
        [SerializeField] Light boothLight;
        [SerializeField] MeshRenderer rugOuter, rugInner;
        [Tooltip("Demo solo bekleme süresi (sn)")] public float demoCooldown = 25f;
        [System.NonSerialized] public Customer occupant;
        float readyAt;

        public Vector3 Position => transform.position;
        public Vector3 Seat => transform.position + Vector3.up * 0.02f;
        public Vector3 Approach => transform.position + transform.forward * 0.8f;

        void OnEnable() => Interactables.All.Add(this);
        void OnDisable() => Interactables.All.Remove(this);

        public void SetAmp(int level)
        {
            int lv = Mathf.Clamp(level, 0, amps.Length - 1);
            for (int i = 0; i < amps.Length; i++)
                if (amps[i]) amps[i].SetActive(i == lv);
            occupant = null;
            readyAt = 0f;
        }

        public string Prompt(Player p)
        {
            if (occupant != null || p.busy) return null;
            float wait = readyAt - Time.time;
            return wait > 0 ? $"Demo için nefes al... {Mathf.CeilToInt(wait)} sn" : "[E] Demo solo çal: müşterileri coştur!";
        }

        public void Interact(Player p)
        {
            if (occupant != null || p.busy || Time.time < readyAt) return;
            readyAt = Time.time + demoCooldown;
            p.StartCoroutine(p.Demo());
        }

        // Editör: tabure, halı, ışık ve üç amfi seviyesi.
        public static Booth Build(Transform parent)
        {
            var go = new GameObject("Booth");
            go.transform.SetParent(parent, false);
            go.transform.localRotation = Quaternion.Euler(0, 180f, 0); // ön yüz kameraya (-Z)
            var t = go.transform;
            var b = go.AddComponent<Booth>();
            b.rugOuter = Art.Box(t, new Vector3(0.4f, 0.03f, 0.1f), new Vector3(2.3f, 0.012f, 2f), Color.gray, false, "RugOuter").GetComponent<MeshRenderer>();
            b.rugInner = Art.Box(t, new Vector3(0.4f, 0.034f, 0.1f), new Vector3(2.0f, 0.012f, 1.7f), Color.gray, false, "RugInner").GetComponent<MeshRenderer>();
            var stool = Art.Node(t, "Stool", Vector3.zero);
            Art.Cyl(stool, new Vector3(0, 0.03f, 0), new Vector3(0.36f, 0.04f, 0.36f), Art.Hex("#222222"), false, "Foot");
            Art.Cyl(stool, new Vector3(0, 0.26f, 0), new Vector3(0.05f, 0.46f, 0.05f), Art.Hex("#888888"), false, "Pole");
            Art.Cyl(stool, new Vector3(0, 0.5f, 0), new Vector3(0.4f, 0.07f, 0.4f), Art.Hex("#8b1e3f"), false, "Seat");
            var stoolCol = go.AddComponent<BoxCollider>();
            stoolCol.center = new Vector3(0, 0.3f, 0);
            stoolCol.size = new Vector3(0.3f, 0.6f, 0.3f);
            for (int i = 0; i < 3; i++)
            {
                b.amps[i] = Amp(t, i);
                b.amps[i].SetActive(i == 0);
            }
            b.boothLight = Art.Node(t, "BoothLight", new Vector3(0.3f, 2.6f, 0)).gameObject.AddComponent<Light>();
            b.boothLight.type = LightType.Point;
            b.boothLight.range = 4.5f;
            b.boothLight.intensity = 2.2f;
            b.SetAccent(Art.Hex("#ff4fa3"));
            return b;
        }

        // Editör: köşe rengi (halı + ışık).
        public void SetAccent(Color accent)
        {
            rugOuter.sharedMaterial = Art.Mat(Color.Lerp(accent, Color.black, 0.55f));
            rugInner.sharedMaterial = Art.Mat(Color.Lerp(accent, Color.black, 0.25f));
            boothLight.color = accent;
        }

        static GameObject Amp(Transform t, int amp)
        {
            var ampRoot = Art.Node(t, "Amp_" + amp, new Vector3(0.85f, 0, 0.1f));
            float h = amp >= 2 ? 1.25f : amp == 1 ? 0.85f : 0.55f;
            var col = ampRoot.gameObject.AddComponent<BoxCollider>();
            col.center = new Vector3(0, h / 2f, 0);
            col.size = new Vector3(0.62f, h, 0.36f);
            int cabs = amp >= 2 ? 2 : 1;
            float cabH = amp >= 1 ? 0.55f : 0.42f;
            for (int i = 0; i < cabs; i++)
            {
                float y = cabH / 2f + i * cabH;
                Art.Box(ampRoot, new Vector3(0, y, 0), new Vector3(0.62f, cabH, 0.36f), Art.Hex("#151515"), false, "Cabinet");
                Art.Box(ampRoot, new Vector3(0, y, 0.181f), new Vector3(0.54f, cabH - 0.08f, 0.005f), Art.Hex("#3a3a3a"), false, "Grille");
            }
            float headY = cabs * cabH;
            Art.Box(ampRoot, new Vector3(0, headY + 0.1f, 0), new Vector3(0.64f, 0.2f, 0.36f), Art.Hex("#1e1e1e"), false, "Head");
            Art.Box(ampRoot, new Vector3(0, headY + 0.1f, 0.182f), new Vector3(0.58f, 0.12f, 0.005f), amp >= 1 ? Art.Hex("#c9a227") : Art.Hex("#777777"), false, "Panel");
            for (int i = 0; i < 5; i++)
                Art.Cyl(ampRoot, new Vector3(-0.22f + i * 0.09f, headY + 0.1f, 0.19f), new Vector3(0.03f, 0.02f, 0.03f), Color.black, false, "Knob")
                    .transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Art.Prim(PrimitiveType.Sphere, ampRoot, new Vector3(0.26f, headY + 0.1f, 0.185f), Vector3.one * 0.025f, Art.Glow(Color.red, 4f), false, "Led");
            return ampRoot.gameObject;
        }
    }
}

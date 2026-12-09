using UnityEngine;

namespace Riff
{
    // Deneme köşesi: tabure + amfi. Müşteri oturup gitarı dener; boşken oyuncu demo solo çalabilir.
    public class Booth : MonoBehaviour, IInteractable
    {
        public Customer occupant;
        float readyAt;
        public Vector3 Position => transform.position;

        public string Prompt(Player p)
        {
            if (occupant != null || p.busy) return null;
            float wait = readyAt - Time.time;
            return wait > 0 ? $"Demo için nefes al... {Mathf.CeilToInt(wait)} sn" : "[E] Demo solo çal: müşterileri coştur!";
        }

        public void Interact(Player p)
        {
            if (occupant != null || p.busy || Time.time < readyAt) return;
            readyAt = Time.time + 25f;
            p.StartCoroutine(p.Demo());
        }

        void OnDestroy() => Interactables.All.Remove(this);
        public Vector3 Seat => transform.position + Vector3.up * 0.02f;
        public Vector3 Approach => transform.position + transform.forward * 0.8f;
        public Vector3 AmpPos => transform.TransformPoint(new Vector3(0.85f, 0.6f, 0.1f));

        public static Booth Create(Transform parent, Vector3 pos, int amp, Color accent)
        {
            var go = new GameObject("Booth");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0, 180f, 0); // ön yüz kameraya (-Z)
            var t = go.transform;
            Art.Box(t, new Vector3(0.4f, 0.03f, 0.1f), new Vector3(2.3f, 0.012f, 2f), Color.Lerp(accent, Color.black, 0.55f));
            Art.Box(t, new Vector3(0.4f, 0.034f, 0.1f), new Vector3(2.0f, 0.012f, 1.7f), Color.Lerp(accent, Color.black, 0.25f));
            Art.Cyl(t, new Vector3(0, 0.03f, 0), new Vector3(0.36f, 0.04f, 0.36f), Art.Hex("#222222"));
            Art.Cyl(t, new Vector3(0, 0.26f, 0), new Vector3(0.05f, 0.46f, 0.05f), Art.Hex("#888888"));
            Art.Cyl(t, new Vector3(0, 0.5f, 0), new Vector3(0.4f, 0.07f, 0.4f), Art.Hex("#8b1e3f"));

            // Amfi: seviyeye göre combo -> stack -> yarım kule
            var ampRoot = Art.Node(t, "Amp", new Vector3(0.85f, 0, 0.1f));
            var col = ampRoot.gameObject.AddComponent<BoxCollider>();
            float h = amp >= 2 ? 1.25f : amp == 1 ? 0.85f : 0.55f;
            col.center = new Vector3(0, h / 2f, 0);
            col.size = new Vector3(0.62f, h, 0.36f);
            int cabs = amp >= 2 ? 2 : 1;
            float cabH = amp >= 1 ? 0.55f : 0.42f;
            for (int i = 0; i < cabs; i++)
            {
                float y = cabH / 2f + i * cabH;
                Art.Box(ampRoot, new Vector3(0, y, 0), new Vector3(0.62f, cabH, 0.36f), Art.Hex("#151515"));
                Art.Box(ampRoot, new Vector3(0, y, 0.181f), new Vector3(0.54f, cabH - 0.08f, 0.005f), Art.Hex("#3a3a3a"));
            }
            float headY = cabs * cabH;
            Art.Box(ampRoot, new Vector3(0, headY + 0.1f, 0), new Vector3(0.64f, 0.2f, 0.36f), Art.Hex("#1e1e1e"));
            Art.Box(ampRoot, new Vector3(0, headY + 0.1f, 0.182f), new Vector3(0.58f, 0.12f, 0.005f), amp >= 1 ? Art.Hex("#c9a227") : Art.Hex("#777777"));
            for (int i = 0; i < 5; i++)
                Art.Cyl(ampRoot, new Vector3(-0.22f + i * 0.09f, headY + 0.1f, 0.19f), new Vector3(0.03f, 0.02f, 0.03f), Color.black)
                    .transform.localRotation = Quaternion.Euler(90f, 0, 0);
            Art.Prim(PrimitiveType.Sphere, ampRoot, new Vector3(0.26f, headY + 0.1f, 0.185f), Vector3.one * 0.025f, Art.Glow(Color.red, 4f));

            var stoolCol = go.AddComponent<BoxCollider>();
            stoolCol.center = new Vector3(0, 0.3f, 0);
            stoolCol.size = new Vector3(0.3f, 0.6f, 0.3f);

            var light = Art.Node(t, "BoothLight", new Vector3(0.3f, 2.6f, 0)).gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = accent;
            light.range = 4.5f;
            light.intensity = 2.2f;
            var b = go.AddComponent<Booth>();
            Interactables.All.Add(b);
            return b;
        }
    }
}

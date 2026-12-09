using System.Collections.Generic;
using UnityEngine;

namespace Riff
{
    // Kasa. Müşteriler önünde sıraya girer, oyuncu (veya kasiyer) satışı tamamlar.
    public class Counter : MonoBehaviour, IInteractable
    {
        [Tooltip("Sıradaki müşteriler arası mesafe")] public float queueSpacing = 0.9f;
        public readonly List<Customer> queue = new();
        public Vector3 Position => transform.position;
        public Vector3 StaffPoint => transform.TransformPoint(new Vector3(0.6f, 0, 0.95f));
        public Vector3 QueuePos(int i) => transform.TransformPoint(new Vector3(0, 0, -1.05f - queueSpacing * i));

        public Customer Front
        {
            get
            {
                if (queue.Count == 0 || queue[0] == null) return null;
                return queue[0].AtCounter ? queue[0] : null;
            }
        }

        void OnEnable() => Interactables.All.Add(this);
        void OnDisable() => Interactables.All.Remove(this);

        // Editör: kasa tezgâhı, yazar kasa ve KASA tabelası.
        public static Counter Build(Transform parent)
        {
            var go = new GameObject("Counter");
            go.transform.SetParent(parent, false);
            var t = go.transform;
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.5f, 0);
            col.size = new Vector3(2.8f, 1f, 0.8f);
            Art.Box(t, new Vector3(0, 0.48f, 0), new Vector3(2.8f, 0.96f, 0.8f), Art.Hex("#4a2f1d"), false, "Desk");
            Art.Box(t, new Vector3(0, 0.98f, 0), new Vector3(2.95f, 0.05f, 0.92f), Art.Hex("#d9c3a0"), false, "Top");
            Art.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.75f, -0.41f), new Vector3(2.6f, 0.06f, 0.01f), Art.Glow(Art.Hex("#ff4fa3"), 3f), false, "Neon");
            var reg = Art.Node(t, "Register", new Vector3(-0.7f, 0, 0));
            Art.Box(reg, new Vector3(0, 1.1f, 0.1f), new Vector3(0.42f, 0.2f, 0.36f), Art.Hex("#2b2b2b"), false, "Body");
            var scr = Art.Prim(PrimitiveType.Cube, reg, new Vector3(0, 1.3f, 0f), new Vector3(0.32f, 0.2f, 0.02f), Art.Glow(Art.Hex("#38e1c6"), 1.6f), false, "Screen");
            scr.transform.localRotation = Quaternion.Euler(-20f, 0, 0);
            var tray = Art.Node(t, "PickTray", new Vector3(0.6f, 0, 0));
            Art.Box(tray, new Vector3(0, 1.02f, 0f), new Vector3(0.5f, 0.04f, 0.35f), Art.Hex("#9c6644"), false, "Tray");
            for (int i = 0; i < 3; i++)
                Art.Box(tray, new Vector3(-0.15f + i * 0.15f, 1.06f, 0f), new Vector3(0.1f, 0.04f, 0.07f), Art.Hex(i == 1 ? "#f1c40f" : "#e74c3c"), false, "Pick");

            var sign = Art.Node(t, "Sign", new Vector3(0, 3.0f, 1.9f));
            Art.Prim(PrimitiveType.Cube, sign, new Vector3(0, 0, 0.0f), new Vector3(1.35f, 0.46f, 0.012f), Art.Glow(Art.Hex("#ff4fa3"), 2f), false, "Neon");
            Art.Box(sign, new Vector3(0, 0, -0.01f), new Vector3(1.27f, 0.38f, 0.012f), Art.Hex("#111111"), false, "Panel");
            Art.Label3D(sign, "KASA", new Vector3(0, 0, -0.02f), 0.045f, Art.Hex("#ffd1e8"), "Text");

            return go.AddComponent<Counter>();
        }

        public int IndexOf(Customer c) => queue.IndexOf(c);
        public void Join(Customer c) { if (!queue.Contains(c)) queue.Add(c); }
        public void Leave(Customer c) => queue.Remove(c);

        public string Prompt(Player p)
        {
            var f = Front;
            return f == null ? null : $"[E] Satış yap · {f.Spec.name} · {f.Price} TL";
        }

        public void Interact(Player p)
        {
            var f = Front;
            if (f != null) f.Checkout();
        }
    }
}

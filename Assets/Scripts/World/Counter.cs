using System.Collections.Generic;
using UnityEngine;

namespace Riff
{
    // Kasa. Müşteriler önünde sıraya girer, oyuncu (veya kasiyer) satışı tamamlar.
    public class Counter : MonoBehaviour, IInteractable
    {
        public readonly List<Customer> queue = new();
        public Vector3 Position => transform.position;
        public Vector3 StaffPoint => transform.position + new Vector3(0.6f, 0, 0.95f);
        public Vector3 QueuePos(int i) => transform.position + new Vector3(0, 0, -1.05f - 0.9f * i);

        public Customer Front
        {
            get
            {
                if (queue.Count == 0 || queue[0] == null) return null;
                return queue[0].AtCounter ? queue[0] : null;
            }
        }

        public static Counter Create(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Counter");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var t = go.transform;
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.5f, 0);
            col.size = new Vector3(2.8f, 1f, 0.8f);
            Art.Box(t, new Vector3(0, 0.48f, 0), new Vector3(2.8f, 0.96f, 0.8f), Art.Hex("#4a2f1d"));
            Art.Box(t, new Vector3(0, 0.98f, 0), new Vector3(2.95f, 0.05f, 0.92f), Art.Hex("#d9c3a0"));
            Art.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.75f, -0.41f), new Vector3(2.6f, 0.06f, 0.01f), Art.Glow(Art.Hex("#ff4fa3"), 3f));
            Art.Box(t, new Vector3(-0.7f, 1.1f, 0.1f), new Vector3(0.42f, 0.2f, 0.36f), Art.Hex("#2b2b2b"));
            var scr = Art.Prim(PrimitiveType.Cube, t, new Vector3(-0.7f, 1.3f, 0f), new Vector3(0.32f, 0.2f, 0.02f), Art.Glow(Art.Hex("#38e1c6"), 1.6f));
            scr.transform.localRotation = Quaternion.Euler(-20f, 0, 0);
            Art.Box(t, new Vector3(0.6f, 1.02f, 0f), new Vector3(0.5f, 0.04f, 0.35f), Art.Hex("#9c6644"));
            for (int i = 0; i < 3; i++)
                Art.Box(t, new Vector3(0.45f + i * 0.15f, 1.06f, 0f), new Vector3(0.1f, 0.04f, 0.07f), Art.Hex(i == 1 ? "#f1c40f" : "#e74c3c"));

            var sign = Art.Prim(PrimitiveType.Cube, t, new Vector3(0, 2.55f, 0.3f), new Vector3(1.3f, 0.42f, 0.06f), Art.Mat(Art.Hex("#111111")));
            Art.Prim(PrimitiveType.Cube, sign.transform, new Vector3(0, 0, -0.5f), new Vector3(1.04f, 1.08f, 0.2f), Art.Glow(Art.Hex("#ff4fa3"), 2f)).transform.localScale = new Vector3(1.04f, 1.1f, 0.2f);
            Art.Box(sign.transform, new Vector3(0, 0, -0.6f), new Vector3(0.98f, 0.9f, 0.2f), Art.Hex("#111111"));
            Art.Label3D(t, "KASA", new Vector3(0, 2.55f, 0.24f), 0.045f, Art.Hex("#ffd1e8"));

            var c = go.AddComponent<Counter>();
            Interactables.All.Add(c);
            return c;
        }

        void OnDestroy() => Interactables.All.Remove(this);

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

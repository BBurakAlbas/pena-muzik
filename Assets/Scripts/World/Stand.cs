using System.Collections.Generic;
using UnityEngine;

namespace Riff
{
    public interface IInteractable
    {
        Vector3 Position { get; }
        string Prompt(Player p);
        void Interact(Player p);
    }

    public static class Interactables
    {
        public static readonly List<IInteractable> All = new();
    }

    // Tek gitarlık sergi standı. Veri Game.Data.stands[index] içinde tutulur.
    public class Stand : MonoBehaviour, IInteractable
    {
        public int index;
        public GameObject guitar;
        public Customer reservedBy;
        public bool fallen;
        TextMesh priceTag;

        StandData D => Game.I.Data.stands[index];
        public GuitarKind Kind => (GuitarKind)D.kind;
        public GuitarSpec Spec => Guitars.Get(Kind);
        public bool Available => guitar != null && guitar.transform.parent == transform && reservedBy == null && !fallen;
        public Vector3 Position => transform.position;
        public Vector3 BrowsePoint => transform.position - transform.forward * 1.0f;

        public static Stand Create(Transform parent, Vector3 pos, int index)
        {
            var go = new GameObject("Stand" + index);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0, 0.5f, 0);
            col.size = new Vector3(0.7f, 1f, 0.55f);
            var t = go.transform;
            var wood = Art.Hex("#3d2b1f");
            Art.Box(t, new Vector3(0, 0.06f, 0), new Vector3(0.7f, 0.12f, 0.55f), wood);
            Art.Box(t, new Vector3(0, 0.125f, 0), new Vector3(0.6f, 0.01f, 0.45f), Art.Hex("#7a1e2c"));
            Art.Box(t, new Vector3(0, 0.6f, 0.17f), new Vector3(0.04f, 1f, 0.04f), Art.Hex("#1a1a1a"));
            Art.Box(t, new Vector3(0, 1.08f, 0.14f), new Vector3(0.14f, 0.03f, 0.06f), Art.Hex("#1a1a1a"));
            var card = Art.Box(t, new Vector3(0.22f, 0.2f, -0.28f), new Vector3(0.24f, 0.13f, 0.01f), Color.white).transform;
            card.localRotation = Quaternion.Euler(-25f, 0, 0);
            var s = go.AddComponent<Stand>();
            s.index = index;
            s.priceTag = Art.Label3D(t, "", new Vector3(0.22f, 0.2f, -0.29f), 0.012f, Color.black);
            s.priceTag.transform.localRotation = Quaternion.Euler(-25f, 0, 0);
            if (s.D.stocked) s.SpawnGuitar();
            s.Refresh();
            Interactables.All.Add(s);
            return s;
        }

        void OnDestroy() => Interactables.All.Remove(this);

        void SpawnGuitar()
        {
            if (D.color < 0) D.color = Random.Range(0, 8);
            guitar = Guitars.Build(Kind, transform, D.color);
            PlaceGuitar();
        }

        void PlaceGuitar()
        {
            guitar.transform.SetParent(transform, false);
            guitar.transform.localPosition = new Vector3(0, 0.13f, 0.02f);
            guitar.transform.localRotation = fallen ? Quaternion.Euler(-80f, 25f, 0) : Quaternion.Euler(10f, 0, 0);
        }

        void Refresh() => priceTag.text = D.stocked ? $"{Spec.price} TL" : "BOŞ";

        // Müşteri gitarı elinden bırakınca standa geri döner.
        public void ReturnGuitar(GameObject g)
        {
            if (g == null) return;
            guitar = g;
            reservedBy = null;
            PlaceGuitar();
        }

        public GameObject Take(Customer c)
        {
            reservedBy = c;
            return guitar;
        }

        // Satış veya hırsızlık: gitar standdan tamamen gider.
        public void Sold()
        {
            if (guitar != null && guitar.transform.IsChildOf(transform)) Destroy(guitar);
            guitar = null;
            reservedBy = null;
            D.stocked = false;
            D.color = -1;
            Refresh();
        }

        public void Knock()
        {
            if (!Available) return;
            fallen = true;
            PlaceGuitar();
            Sfx.Play(Sfx.Punch, transform.position, 0.6f, 0.6f);
        }

        public string Prompt(Player p)
        {
            if (reservedBy != null) return null;
            if (fallen) return "[E] Devrilen gitarı düzelt";
            string cyc = Game.I.UnlockedCount > 1 ? "  ·  [Q] Tür değiştir" : "";
            return D.stocked ? $"{Spec.name} · {Spec.price} TL{cyc}" : $"[E] Stokla: {Spec.name} ({Spec.cost} TL){cyc}";
        }

        public void Interact(Player p)
        {
            if (reservedBy != null) return;
            if (fallen)
            {
                fallen = false;
                PlaceGuitar();
                Sfx.Play(Sfx.Click, transform.position);
                return;
            }
            if (D.stocked) return;
            if (!Game.I.Spend(Spec.cost, "Stok")) return;
            Restock();
            Hud.I.Float(transform.position + Vector3.up * 1.4f, $"-{Spec.cost} TL", Hud.Red);
        }

        public void Restock()
        {
            D.stocked = true;
            SpawnGuitar();
            Refresh();
            Sfx.Play(Sfx.Click, transform.position);
        }

        public void Cycle()
        {
            if (reservedBy != null || fallen) return;
            var next = Game.I.NextUnlocked(Kind);
            if (next == Kind) return;
            if (D.stocked)
            {
                int diff = Guitars.Get(next).cost - Spec.cost;
                if (diff > 0 && !Game.I.Spend(diff, "Stok")) return;
                if (diff < 0) Game.I.Earn(-diff, false);
                if (guitar != null) Destroy(guitar);
                D.kind = (int)next;
                D.color = -1;
                SpawnGuitar();
            }
            else D.kind = (int)next;
            Refresh();
            Sfx.Play(Sfx.Click, transform.position, 1f, 1.2f);
        }
    }
}

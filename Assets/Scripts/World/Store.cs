using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

namespace Riff
{
    // Sahnedeki mağaza seviyelerinden kayıt verisine uyanı açar, standları/köşeleri veriye bağlar
    // ve NavMesh'i yeniden pişirir. Geometri sahnede durur (PENA MÜZİK > Sahneyi Yeniden Oluştur).
    [RequireComponent(typeof(NavMeshSurface))]
    public class Store : MonoBehaviour
    {
        [Tooltip("Seviye 1'den 4'e mağaza düzenleri")] public StoreLevel[] levels;

        StoreLevel L;
        NavMeshSurface surface;
        public readonly List<Stand> stands = new();
        public readonly List<Booth> booths = new();

        public StoreLevel Current => L;
        public int LevelCount => levels.Length;
        public float W => L.size.x;
        public float D => L.size.y;
        public Counter counter => L.counter;
        public Light[] nightLights => L.nightLights;
        public Transform stagePoint => L.stage && L.stage.activeSelf ? L.stagePoint : null;
        public TextMesh openSign => L.openSign;
        public Vector3 DoorIn => L.doorIn.position;
        public Vector3 DoorOut => L.doorOut.position;
        public Vector3 Spawn(int side) => (side < 0 ? L.spawnLeft : L.spawnRight).position;
        public Vector3 PlayerStart => L.playerStart.position;
        public Vector3 GuardHome => L.guardHome.position;

        public string LevelName(int i) => levels[Mathf.Clamp(i, 0, levels.Length - 1)].displayName;
        public int StandCap(int level) => Count<Stand>(level);
        public int BoothCap(int level) => Count<Booth>(level);

        int Count<T>(int level) where T : Component =>
            levels[Mathf.Clamp(level, 0, levels.Length - 1)].GetComponentsInChildren<T>(true).Length;

        public bool Inside(Vector3 p)
        {
            var lp = L.transform.InverseTransformPoint(p);
            return lp.z > 0.2f && Mathf.Abs(lp.x) < W / 2f && lp.z < D;
        }

        public void Apply(SaveData d)
        {
            d.level = Mathf.Clamp(d.level, 0, levels.Length - 1);
            for (int i = 0; i < levels.Length; i++) levels[i].gameObject.SetActive(i == d.level);
            L = levels[d.level];
            L.Collect();

            if (d.stands.Count > L.stands.Length) d.stands.RemoveRange(L.stands.Length, d.stands.Count - L.stands.Length);
            stands.Clear();
            for (int i = 0; i < L.stands.Length; i++)
            {
                bool on = i < d.stands.Count;
                L.stands[i].gameObject.SetActive(on);
                if (!on) continue;
                L.stands[i].Bind(i);
                stands.Add(L.stands[i]);
            }

            booths.Clear();
            int nb = Mathf.Min(d.booths, L.booths.Length);
            for (int i = 0; i < L.booths.Length; i++)
            {
                bool on = i < nb;
                L.booths[i].gameObject.SetActive(on);
                if (!on) continue;
                L.booths[i].SetAmp(d.amp);
                booths.Add(L.booths[i]);
            }

            if (L.counter) L.counter.queue.Clear();
            if (L.stage) L.stage.SetActive(d.stage);
            if (L.coffee) L.coffee.SetActive(d.coffee);
            for (int i = 0; i < L.decor.Length; i++)
                if (L.decor[i]) L.decor[i].SetActive(d.decor > i);

            if (!surface) surface = GetComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
        }

        public static Vector3 OnNav(Vector3 p)
        {
            return NavMesh.SamplePosition(p, out var hit, 3f, NavMesh.AllAreas) ? hit.position : p;
        }
    }
}

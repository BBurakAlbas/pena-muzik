using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Riff
{
    public enum StaffRole { Kasiyer, Guvenlik, Muzisyen }

    // Çalışanlar sahnede durur (pasif). Yükseltme alınınca Game onları açar ve yerlerine koyar.
    public class Staff : MonoBehaviour
    {
        public StaffRole role;
        [SerializeField] Humanoid body;
        [Tooltip("Kasiyerin bir satışı bitirme süresi (sn)")] public float checkoutSeconds = 2.4f;
        [Tooltip("Güvenliğin koşu hızı")] public float guardSpeed = 3.4f;
        Marker marker;
        NavMeshAgent agent;
        Customer target;
        float timer, cd;
        Coroutine music;

        static string Title(StaffRole r) => r == StaffRole.Kasiyer ? "Kasiyer" : r == StaffRole.Guvenlik ? "Güvenlik" : "Müzisyen";

        // Editör: çalışan karakteri.
        public static Staff Build(StaffRole role, Transform parent)
        {
            var go = new GameObject(Title(role));
            go.transform.SetParent(parent, false);
            var s = go.AddComponent<Staff>();
            s.role = role;
            var look = Look.Random();
            look.apron = role == StaffRole.Kasiyer;
            look.accent = Art.Hex("#ff4fa3");
            if (role == StaffRole.Guvenlik) { look.shirt = Art.Hex("#111111"); look.pants = Art.Hex("#111111"); look.glasses = true; look.hat = 0; look.height = 1.1f; }
            if (role == StaffRole.Muzisyen) { look.shirt = Art.Hex("#8338ec"); look.hairStyle = 1; look.glasses = true; }
            s.body = Humanoid.Build(go.transform, look);
            if (role == StaffRole.Muzisyen) s.body.Hold(Guitars.Build(GuitarKind.Vintage, go.transform, 1), true);
            return s;
        }

        void OnDisable()
        {
            marker?.Remove();
            marker = null;
            music = null;
        }

        public void Place()
        {
            var st = Game.I.store;
            if (agent) { Destroy(agent); agent = null; }
            target = null;
            switch (role)
            {
                case StaffRole.Kasiyer:
                    transform.SetPositionAndRotation(st.counter.StaffPoint, st.counter.transform.rotation * Quaternion.Euler(0, 180f, 0));
                    break;
                case StaffRole.Muzisyen:
                    if (st.stagePoint) transform.SetPositionAndRotation(st.stagePoint.position, st.stagePoint.rotation);
                    break;
                case StaffRole.Guvenlik:
                    transform.position = Store.OnNav(st.GuardHome);
                    agent = gameObject.AddComponent<NavMeshAgent>();
                    agent.speed = guardSpeed;
                    agent.angularSpeed = 720f;
                    agent.acceleration = 14f;
                    agent.radius = 0.3f;
                    agent.stoppingDistance = 0.9f;
                    break;
            }
        }

        void Update()
        {
            var g = Game.I;
            if (marker == null && Hud.I)
            {
                marker = Hud.I.Track(transform, 2.2f);
                marker.Icon(Title(role), Hud.Teal);
            }
            bool open = g.State == GameState.Playing || g.State == GameState.Closing;
            switch (role)
            {
                case StaffRole.Kasiyer:
                    var f = g.store.counter ? g.store.counter.Front : null;
                    if (f == null) { timer = 0; break; }
                    timer += Time.deltaTime;
                    if (timer > checkoutSeconds)
                    {
                        timer = 0;
                        body.punch = 0.5f;
                        f.Checkout();
                    }
                    break;
                case StaffRole.Guvenlik:
                    if (!open || agent == null || !agent.isOnNavMesh) break;
                    cd -= Time.deltaTime;
                    if (target == null || !target.Threat) target = g.FindThreat();
                    if (target != null)
                    {
                        agent.SetDestination(target.transform.position);
                        if (Vector3.Distance(transform.position, target.transform.position) < 1.4f && cd <= 0)
                        {
                            cd = 0.9f;
                            body.punch = 1f;
                            var d = target.transform.position - transform.position;
                            d.y = 0;
                            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
                            target.TakeHit(transform.position);
                            if (Random.value < 0.4f) marker?.Say("Dışarı!", 1.2f);
                        }
                    }
                    else if (Vector3.Distance(transform.position, g.store.GuardHome) > 1f) agent.SetDestination(g.store.GuardHome);
                    break;
                case StaffRole.Muzisyen:
                    if (open && music == null && g.store.stagePoint) music = StartCoroutine(Gig());
                    break;
            }
        }

        IEnumerator Gig()
        {
            while (Game.I.State == GameState.Playing || Game.I.State == GameState.Closing)
            {
                yield return Songs.Play(transform, Random.Range(10f, 16f), 1, Random.Range(1, 3), 0.45f);
                Game.I.Inspire(transform.position);
                yield return new WaitForSeconds(Random.Range(3f, 6f));
            }
            music = null;
        }
    }
}

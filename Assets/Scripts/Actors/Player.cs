using System.Collections;
using UnityEngine;
using UnityEngine.AI;

namespace Riff
{
    // Dükkân sahibi: hareket, etkileşim (E), tür değiştirme (Q), tokat (F), demo solo.
    [RequireComponent(typeof(CharacterController))]
    public class Player : MonoBehaviour
    {
        public Humanoid body;
        [Header("Hareket")]
        public float walkSpeed = 4.2f;
        public float runSpeed = 6.5f;
        [Header("Tokat")]
        public float punchRange = 1.9f;
        public float punchCooldown = 0.38f;
        [Header("Demo solo")]
        public float demoSeconds = 5f;

        [System.NonSerialized] public bool busy;
        CharacterController cc;
        IInteractable target;
        float punchCd, vy;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            if (!body) body = GetComponentInChildren<Humanoid>();
        }

        // Editör: oyuncu karakteri (pembe şapka + önlük).
        public static Player Build(Transform parent, Vector3 pos)
        {
            var go = new GameObject("Oyuncu");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, 180f, 0));
            var cc = go.AddComponent<CharacterController>();
            cc.height = 1.8f;
            cc.radius = 0.32f;
            cc.center = new Vector3(0, 0.9f, 0);
            cc.stepOffset = 0.3f;
            var p = go.AddComponent<Player>();
            var look = Look.Random();
            look.shirt = Art.Hex("#1d3557");
            look.accent = Art.Hex("#ff4fa3");
            look.apron = true;
            look.hat = 1;
            look.glasses = false;
            look.height = 1.03f;
            p.body = Humanoid.Build(go.transform, look);
            var obs = go.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Capsule;
            obs.center = new Vector3(0, 0.9f, 0);
            obs.radius = 0.35f;
            obs.height = 1.8f;
            obs.carving = false;
            return p;
        }

        public void Teleport(Vector3 p)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(p, Quaternion.Euler(0, 180f, 0));
            cc.enabled = true;
        }

        void Update()
        {
            var st = Game.I.State;
            bool active = st == GameState.Playing || st == GameState.Closing;
            if (!active || busy) { Hud.I.Prompt(null); return; }

            float dt = Time.deltaTime;
            var m = GameInput.Move;
            var vel = new Vector3(m.x, 0, m.y) * (GameInput.Run ? runSpeed : walkSpeed);
            vy = cc.isGrounded ? -1f : vy - 20f * dt;
            cc.Move((vel + Vector3.up * vy) * dt);
            if (m.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(new Vector3(m.x, 0, m.y)), dt * 14f);
            if (transform.position.y < -5f) Teleport(Game.I.store.PlayerStart);

            punchCd -= dt;
            if (GameInput.Punch && punchCd <= 0) Punch();

            target = FindTarget();
            Hud.I.Prompt(target?.Prompt(this));
            if (target != null)
            {
                if (GameInput.Interact) target.Interact(this);
                else if (GameInput.Cycle && target is Stand s) s.Cycle();
            }
        }

        // Dükkân sahibi elektro gitarla kısa bir solo atar; yakındaki müşteriler coşar.
        public IEnumerator Demo()
        {
            busy = true;
            body.Hold(Guitars.Build(GuitarKind.Elektro, transform, 0), true);
            Hud.I.Float(transform.position + Vector3.up * 2.3f, "SOLO!", Hud.Pink, 1.4f);
            yield return Songs.Play(transform, demoSeconds, 1, 2);
            Game.I.Inspire(transform.position);
            Hud.I.Float(transform.position + Vector3.up * 2.3f, "Alkışlar!", Hud.Green, 1.2f);
            var g = body.Release();
            if (g) Destroy(g);
            busy = false;
        }

        IInteractable FindTarget()
        {
            IInteractable best = null;
            float bestScore = float.MaxValue;
            var fwd = transform.forward;
            foreach (var it in Interactables.All)
            {
                if (it is Object o && o == null) continue;
                var d = it.Position - transform.position;
                d.y = 0;
                float dist = d.magnitude;
                float range = it is Counter ? 2.3f : it is Customer ? 1.9f : 1.5f;
                if (dist > range) continue;
                if (it.Prompt(this) == null) continue;
                float score = dist - Vector3.Dot(fwd, d / Mathf.Max(dist, 0.01f)) * 0.6f + (it is Customer c && c.Threat ? -1f : 0f);
                if (score < bestScore) { bestScore = score; best = it; }
            }
            return best;
        }

        void Punch()
        {
            punchCd = punchCooldown;
            body.punch = 1f;
            Customer hit = null;
            float best = punchRange;
            foreach (var c in Game.I.customers)
            {
                if (!c) continue;
                var d = c.transform.position - transform.position;
                d.y = 0;
                float dist = d.magnitude;
                if (dist > best) continue;
                if (dist > 0.6f && Vector3.Dot(transform.forward, d.normalized) < 0.2f) continue;
                if (c.Threat) dist -= 0.5f;
                if (dist < best) { best = dist; hit = c; }
            }
            if (hit == null)
            {
                Sfx.Play(Sfx.Whoosh, transform.position, 0.6f, 1.4f);
                return;
            }
            var dir = hit.transform.position - transform.position;
            dir.y = 0;
            if (dir.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(dir);
            hit.TakeHit(transform.position);
            Game.I.Shake(0.25f);
        }
    }
}

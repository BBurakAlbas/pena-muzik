using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Riff
{
    public enum Persona { Normal, Merakli, Zengin, Ters, Hirsiz }

    // Müşteri yapay zekâsı: korutin tabanlı sıralı davranış. Darbe/kovulma korutini keser.
    public class Customer : MonoBehaviour, IInteractable
    {
        static readonly string[] LookLines = { "Hmm...", "Şuna bir bakayım.", "Güzel görünüyor.", "Tınısı nasıl acaba?", "Rengi hoşmuş." };
        static readonly string[] BuyLines = { "Bunu alıyorum!", "İşte aradığım!", "Harika, kasaya!", "Aşık oldum!" };
        static readonly string[] PassLines = { "Biraz daha düşüneyim.", "Pek içime sinmedi.", "Sonra gelirim.", "Bakıyordum sadece." };
        static readonly string[] RudeLines = { "Bu ne biçim gitar ya!", "Bedava verseniz almam!", "Ben bundan iyisini çalarım!", "Akort bile yok, rezalet!", "Müdürü çağırın!", "Bu fiyata gitar mı olur?!", "Hepiniz amatörsünüz!", "İndirim yoksa kötü yorum yazarım!" };
        static readonly string[] HurtLines = { "Ay! Tamam tamam!", "Dokunma bana!", "Avukatımı arayacağım!", "Hey! Sakin ol!" };
        static readonly string[] HelpLines = { "Çok sağ olun!", "Hmm, ikna oldum gibi.", "Bilgili satıcı!", "İyi ki sormuşum." };
        static readonly string[] ThanksLines = { "Teşekkürler!", "Yine geleceğim!", "Harika dükkân!", "Hemen çalmaya gidiyorum!" };

        public Persona persona;
        public bool revealed, helped, purchased, AtCounter;
        public GuitarSpec Spec { get; private set; }
        public int Price => Spec != null ? Spec.price : 0;

        Humanoid body;
        NavMeshAgent agent;
        Marker marker;
        Stand from;
        Booth booth;
        int side, hits, budget, skill;
        float patience, maxPatience, rudeTime;
        bool leaving, gone;

        Store S => Game.I.store;
        public Vector3 Position => transform.position;
        public bool Bad => persona == Persona.Ters || persona == Persona.Hirsiz;
        public bool Threat => revealed && Bad && !gone && !leaving;
        public bool Shopping => !leaving && !gone && !Bad;

        public static Customer Spawn(Persona p)
        {
            var s = Game.I.store;
            int side = Random.value < 0.5f ? -1 : 1;
            var t = Game.I.tuning;
            var go = new GameObject("Müşteri (" + p + ")");
            if (Game.I.customersRoot) go.transform.SetParent(Game.I.customersRoot, false);
            go.transform.position = Store.OnNav(s.Spawn(side));
            var look = Look.Random();
            if (p == Persona.Hirsiz) { look.shirt = Art.Hex("#2b2d42"); look.hat = 2; look.accent = Art.Hex("#1b1b1b"); }
            if (p == Persona.Zengin) { look.shirt = Art.Hex("#f1f1f1"); look.accent = Art.Hex("#d4af37"); look.glasses = true; }
            var c = go.AddComponent<Customer>();
            c.persona = p;
            c.side = side;
            c.body = Humanoid.Build(go.transform, look);
            var a = c.agent = go.AddComponent<NavMeshAgent>();
            a.speed = Random.Range(t.walkSpeed.x, t.walkSpeed.y);
            a.angularSpeed = 600f;
            a.acceleration = 10f;
            a.radius = 0.3f;
            a.height = 1.8f;
            a.stoppingDistance = 0.05f;
            a.avoidancePriority = Random.Range(30, 70);
            a.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
            var col = go.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0, 0.9f, 0);
            col.height = 1.8f;
            col.radius = 0.3f;
            col.isTrigger = true;
            c.marker = Hud.I.Track(go.transform, 2.1f);
            c.budget = p switch
            {
                Persona.Zengin => Random.Range(t.budgetRich.x, t.budgetRich.y),
                Persona.Merakli => Random.Range(t.budgetCurious.x, t.budgetCurious.y),
                _ => Random.Range(t.budgetNormal.x, t.budgetNormal.y)
            };
            c.skill = p == Persona.Zengin ? Random.Range(1, 3) : Random.Range(0, 3);
            var g = Game.I.Data;
            c.maxPatience = c.patience = Random.Range(t.patience.x, t.patience.y) * (g.coffee ? 1.3f : 1f) * (1f + g.decor * 0.1f);
            Interactables.All.Add(c);
            c.StartCoroutine(p == Persona.Ters ? c.RudeLife() : p == Persona.Hirsiz ? c.ThiefLife() : c.ShopLife());
            return c;
        }

        void OnDestroy()
        {
            Interactables.All.Remove(this);
            Game.I?.customers.Remove(this);
            if (S && S.counter) S.counter.Leave(this);
            if (booth && booth.occupant == this) booth.occupant = null;
            marker?.Remove();
        }

        void Update()
        {
            if (gone) return;
            float rate = AtCounter || (S.counter && S.counter.IndexOf(this) >= 0) ? 1.4f : 0.45f;
            if (!Bad && !leaving) patience -= Time.deltaTime * rate;
            if (!Bad && !leaving && patience <= 0) AngryLeave();
            if (!Bad && !leaving) marker.Bar(patience < maxPatience * 0.6f || S.counter.IndexOf(this) >= 0 ? patience / maxPatience : -1f);
        }

        // ---------- Yardımcılar ----------
        IEnumerator GoTo(Vector3 p, float timeout = 30f)
        {
            if (!agent.enabled || !agent.isOnNavMesh) yield break;
            agent.isStopped = false;
            agent.SetDestination(p);
            float t = 0;
            while (t < timeout)
            {
                t += Time.deltaTime;
                if (!agent.pathPending && agent.remainingDistance <= 0.2f) break;
                yield return null;
            }
        }

        IEnumerator Face(Vector3 dir, float time = 0.3f)
        {
            dir.y = 0;
            if (dir.sqrMagnitude < 0.001f) yield break;
            var from = transform.rotation;
            var to = Quaternion.LookRotation(dir);
            for (float t = 0; t < time; t += Time.deltaTime)
            {
                transform.rotation = Quaternion.Slerp(from, to, t / time);
                yield return null;
            }
            transform.rotation = to;
        }

        void Say(string s, float d = 2.5f) => marker.Say(s, d);
        static string Pick(string[] a) => a[Random.Range(0, a.Length)];

        IEnumerator Enter()
        {
            yield return GoTo(S.DoorOut);
            Sfx.Play(Sfx.Bell, S.DoorIn, 0.35f);
            yield return GoTo(S.DoorIn);
        }

        Stand PickStand(bool expensive)
        {
            Stand best = null;
            float bestScore = float.MinValue;
            foreach (var s in S.stands)
            {
                if (!s.Available) continue;
                float score = Random.Range(0f, 1f);
                if (expensive) score += s.Spec.price / 1000f;
                else if (s.Spec.price > budget * 1.1f) score -= 0.7f;
                if (score > bestScore) { bestScore = score; best = s; }
            }
            return best;
        }

        Booth FreeBooth()
        {
            foreach (var b in S.booths) if (b.occupant == null) return b;
            return null;
        }

        Booth ReserveBooth()
        {
            var b = FreeBooth();
            if (b) { b.occupant = this; booth = b; }
            return b;
        }

        void Grab(Stand s)
        {
            if (body.Holding || from) DropGuitar();
            from = s;
            Spec = s.Spec;
            body.Hold(s.Take(this), false);
        }

        void DropGuitar()
        {
            if (body.Holding && from) from.ReturnGuitar(body.Release());
            else if (from && from.reservedBy == this) from.reservedBy = null;
            from = null;
        }

        IEnumerator Sit(Booth b)
        {
            yield return GoTo(b.Approach);
            agent.enabled = false;
            transform.SetPositionAndRotation(b.Seat, b.transform.rotation);
            body.sitting = true;
            body.Hold(body.Release(), true);
        }

        void StandUp()
        {
            if (!booth) return;
            if (booth.occupant == this) booth.occupant = null;
            if (body.sitting)
            {
                body.sitting = false;
                if (body.Holding) body.Hold(body.Release(), false);
                agent.enabled = true;
                agent.Warp(Store.OnNav(booth.Approach));
            }
            booth = null;
        }

        IEnumerator PlaySong(float dur, bool troll) => Songs.Play(transform, dur, troll ? 4 : Spec.tone, skill);

        // ---------- Normal müşteri ----------
        IEnumerator ShopLife()
        {
            yield return Enter();
            Stand chosen = null;
            int looks = persona == Persona.Merakli ? Random.Range(2, 5) : Random.Range(1, 4);
            for (int i = 0; i < looks && chosen == null; i++)
            {
                var s = PickStand(persona == Persona.Zengin);
                if (s == null) break;
                yield return GoTo(s.BrowsePoint);
                yield return Face(s.transform.position - transform.position);
                Say(Pick(LookLines));
                yield return new WaitForSeconds(Random.Range(2f, 4f));
                bool afford = s.Spec.price <= budget;
                if (afford && s.Available && Random.value < (helped ? 0.85f : 0.55f)) chosen = s;
            }
            if (chosen == null)
            {
                Say(S.stands.Exists(x => x.Available) ? Pick(PassLines) : "Hiç gitar kalmamış!", 2f);
                yield return new WaitForSeconds(1f);
                yield return Leave();
                yield break;
            }
            Grab(chosen);
            float enjoy = Spec.quality * 0.5f + Game.I.Data.amp * 0.1f + skill * 0.08f + Random.Range(-0.1f, 0.1f);
            var b = Random.value < (persona == Persona.Zengin ? 0.95f : 0.75f) ? ReserveBooth() : null;
            if (b != null)
            {
                yield return Sit(b);
                yield return PlaySong(Random.Range(6f, 10f), false);
                if (skill == 2) Game.I.Inspire(transform.position);
                StandUp();
            }
            else enjoy -= 0.1f;

            float chance = (persona switch { Persona.Zengin => 0.7f, Persona.Merakli => 0.25f, _ => 0.5f })
                           + (enjoy - 0.35f) * 0.7f + (helped ? 0.25f : 0f) + (Game.I.Data.rep - 2.5f) * 0.06f
                           + Game.I.Data.decor * 0.04f + (Game.I.Data.stage ? 0.08f : 0f) + Game.I.Mood;
            if (Random.value < Mathf.Clamp(chance, 0.08f, 0.95f))
            {
                Say(Pick(BuyLines));
                yield return Queue();
            }
            else
            {
                Say(Pick(PassLines));
                if (from) yield return GoTo(from.BrowsePoint);
                DropGuitar();
                yield return Leave();
            }
        }

        IEnumerator Queue()
        {
            var c = S.counter;
            c.Join(this);
            Vector3 last = Vector3.positiveInfinity;
            while (true)
            {
                int i = c.IndexOf(this);
                var target = c.QueuePos(i);
                if ((target - last).sqrMagnitude > 0.01f && agent.enabled)
                {
                    agent.isStopped = false;
                    agent.SetDestination(target);
                    last = target;
                }
                float d = Vector3.Distance(Flat(transform.position), Flat(target));
                AtCounter = i == 0 && d < 0.45f;
                if (d < 0.45f) transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(c.transform.forward), Time.deltaTime * 6f);
                yield return null;
            }
        }

        static Vector3 Flat(Vector3 v) => new(v.x, 0, v.z);

        public void Checkout()
        {
            if (!AtCounter || purchased) return;
            purchased = true;
            AtCounter = false;
            S.counter.Leave(this);
            Game.I.Sale(this);
            if (from) from.Sold();
            from = null;
            StopAllCoroutines();
            marker.Bar(-1);
            Say(Pick(ThanksLines));
            body.cheer = 1.2f;
            StartCoroutine(Leave());
        }

        IEnumerator Leave()
        {
            leaving = true;
            AtCounter = false;
            S.counter.Leave(this);
            if (!agent.enabled) { agent.enabled = true; agent.Warp(Store.OnNav(transform.position)); }
            yield return GoTo(S.DoorIn);
            yield return GoTo(S.DoorOut);
            yield return GoTo(S.Spawn(side), 40f);
            gone = true;
            Destroy(gameObject);
        }

        public void ForceLeave()
        {
            if (leaving || gone) return;
            StopAllCoroutines();
            StandUp();
            DropGuitar();
            Say(Bad ? "Neyse, gidiyorum..." : "Kapanıyormuş, sonra gelirim.");
            StartCoroutine(Leave());
        }

        void AngryLeave()
        {
            if (leaving) return;
            StopAllCoroutines();
            StandUp();
            DropGuitar();
            Say("Bu ne bekleme ya!", 3f);
            Sfx.Play(Sfx.Boo, transform.position, 0.5f);
            Game.I.Rep(-0.08f, "Bekleyen müşteri sinirlenip gitti");
            Game.I.Day.angry++;
            marker.Bar(-1);
            StartCoroutine(Leave());
        }

        public void Annoy(float amount)
        {
            if (Bad || leaving) return;
            patience -= amount;
            if (Random.value < 0.3f) Say(Random.value < 0.5f ? "Of, ne gürültü!" : "Şu adam ne ya...", 1.5f);
        }

        public void Inspired()
        {
            if (Bad || leaving) return;
            patience = Mathf.Min(maxPatience, patience + 15f);
            body.cheer = 1f;
        }

        // ---------- Ters müşteri ----------
        IEnumerator RudeLife()
        {
            yield return Enter();
            var s0 = PickStand(false);
            if (s0) { yield return GoTo(s0.BrowsePoint); yield return new WaitForSeconds(Random.Range(1.5f, 3f)); }
            Reveal("!!", Hud.Red, "Ters müşteri dükkânda! [F] ile tokatla, kapı dışarı et!");
            rudeTime = Random.Range(55f, 75f);
            yield return RudeLoop();
        }

        IEnumerator RudeLoop()
        {
            while (rudeTime > 0)
            {
                float start = Time.time;
                int act = Random.Range(0, 3);
                if (act == 0)
                {
                    var s = PickStand(false);
                    if (s)
                    {
                        yield return GoTo(s.BrowsePoint);
                        if (s.Available) { s.Knock(); Say("Hoppala! Hehe."); Game.I.Rep(-0.05f, null); }
                    }
                }
                else if (act == 1 && FreeBooth() != null && PickStand(false) is Stand st)
                {
                    yield return GoTo(st.BrowsePoint);
                    var b = st.Available ? ReserveBooth() : null;
                    if (b != null)
                    {
                        Grab(st);
                        yield return Sit(b);
                        Say("Dinleyin bunu! DIIIIN!");
                        yield return PlaySong(Random.Range(7f, 10f), true);
                        StandUp();
                        if (from) yield return GoTo(from.BrowsePoint);
                        DropGuitar();
                    }
                }
                else
                {
                    var victim = Game.I.RandomShopper(this);
                    if (victim)
                    {
                        yield return GoTo(victim.transform.position + (transform.position - victim.transform.position).normalized * 1.1f, 8f);
                        victim.Annoy(18f);
                    }
                }
                Say(Pick(RudeLines), 3f);
                Sfx.Play(Sfx.Boo, transform.position, 0.4f, 1.3f);
                yield return new WaitForSeconds(Random.Range(1.5f, 3f));
                rudeTime -= Time.time - start;
            }
            Say("Hahaha! Berbat dükkân!", 3f);
            Game.I.Rep(-0.12f, "Ters müşteri keyfince takılıp gitti");
            yield return Leave();
        }

        void Reveal(string icon, Color c, string toast)
        {
            revealed = true;
            marker.Icon(icon, c);
            Hud.I.Toast(toast, c);
        }

        // ---------- Hırsız ----------
        IEnumerator ThiefLife()
        {
            yield return Enter();
            var s = PickStand(true);
            if (s == null) { yield return Leave(); yield break; }
            yield return GoTo(s.BrowsePoint);
            yield return Face(s.transform.position - transform.position);
            Say(Pick(LookLines));
            yield return new WaitForSeconds(Random.Range(2f, 3.5f));
            if (!s.Available) { yield return Leave(); yield break; }
            Grab(s);
            yield return new WaitForSeconds(Random.Range(0.5f, 1.5f));
            Reveal("!", Hud.Yellow, $"HIRSIZ! {Spec.name} kapıp kaçıyor! Yakala! [F]");
            Sfx.Play(Sfx.Boo, transform.position, 0.6f, 0.8f);
            Say("Hehe, bunu ödünç alıyorum!");
            yield return Flee();
        }

        IEnumerator Flee()
        {
            agent.speed = Game.I.tuning.thiefSpeed;
            yield return GoTo(S.DoorIn);
            yield return GoTo(S.DoorOut);
            leaving = true;
            if (from)
            {
                Game.I.Rep(-0.15f, $"Hırsız kaçtı! {Spec.name} gitti");
                Game.I.Day.stolen++;
                from.Sold();
                from = null;
            }
            yield return GoTo(S.Spawn(side), 40f);
            gone = true;
            Destroy(gameObject);
        }

        // ---------- Etkileşim / dövüş ----------
        public string Prompt(Player p)
        {
            if (leaving || gone) return null;
            if (Threat) return persona == Persona.Hirsiz ? "[F] Hırsızı yakala!" : "[F] Tokatla ve kov!";
            if (!helped && !purchased && S.counter.IndexOf(this) < 0 && !body.sitting) return "[E] Tavsiye ver";
            return null;
        }

        public void Interact(Player p)
        {
            if (helped || Threat || leaving) return;
            helped = true;
            patience = Mathf.Min(maxPatience, patience + 25f);
            Say(Pick(HelpLines));
            Hud.I.Float(transform.position + Vector3.up * 2.2f, "+İkna", Hud.Green);
            Sfx.Play(Sfx.Click, transform.position, 1f, 1.5f);
            p.body.cheer = 0.4f;
        }

        public void TakeHit(Vector3 fromPos)
        {
            if (gone || (leaving && Bad)) return; // kovulan/kaçan kötüye vurmak ödül veya ceza tekrarlatmasın
            hits++;
            Sfx.Play(Sfx.Punch, transform.position, 1f, Random.Range(0.9f, 1.1f));
            Hud.I.Float(transform.position + Vector3.up * 2f, hits >= 3 ? "KAPOW!" : "POW!", Hud.Yellow, 1.2f);
            body.hurt = 1f;
            var dir = Flat(transform.position - fromPos).normalized;
            StopAllCoroutines();
            StandUp();

            if (!Bad || (persona == Persona.Ters && !revealed))
            {
                DropGuitar();
                AtCounter = false;
                S.counter.Leave(this);
                Game.I.Rep(-0.4f, "Masum bir müşteriyi dövdün!");
                Game.I.Day.innocent++;
                Say("Polisi arıyorum!!", 3f);
                marker.Icon("X", Hud.Red);
                agent.speed = 3.5f;
                StartCoroutine(KnockThen(dir, Leave()));
                return;
            }
            bool thief = persona == Persona.Hirsiz;
            if (hits >= (thief ? Game.I.tuning.thiefHits : Game.I.tuning.rudeHits)) { StartCoroutine(KickOut(dir)); return; }
            if (!thief) DropGuitar(); // ters müşteri elindeki gitarı bırakır; hırsız kaçmaya devam eder
            Say(thief ? "Bırak beni!" : Pick(HurtLines), 1.5f);
            StartCoroutine(KnockThen(dir, thief ? Flee() : RudeLoop()));
        }

        IEnumerator KnockThen(Vector3 dir, IEnumerator then)
        {
            if (agent.enabled && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                for (float t = 0; t < 0.25f; t += Time.deltaTime)
                {
                    agent.Move(dir * (5f * (1f - t / 0.25f)) * Time.deltaTime);
                    yield return null;
                }
            }
            yield return new WaitForSeconds(0.5f);
            if (agent.enabled) agent.isStopped = false;
            yield return then;
        }

        IEnumerator KickOut(Vector3 dir)
        {
            leaving = true;
            bool thief = persona == Persona.Hirsiz;
            if (thief && from)
            {
                from.ReturnGuitar(body.Release());
                from = null;
                Game.I.Day.caught++;
                Game.I.Rep(0.15f, "Hırsız yakalandı, gitar geri alındı!");
            }
            else
            {
                DropGuitar();
                Game.I.Day.kicked++;
                Game.I.Rep(0.1f, "Ters müşteri kapı dışarı edildi!");
            }
            Game.I.Data.kicked++;
            S.counter.Leave(this);
            marker.Icon("", Color.clear);
            Say(thief ? "Tamam! Geri verdim!" : "Bir daha gelmeyeceğim!", 2.5f);
            Sfx.Play(Sfx.Whoosh, transform.position, 1f);
            Game.I.Cheer(transform.position);
            agent.enabled = false;

            var land = S.Current.transform.TransformPoint(new Vector3(Random.Range(-1.5f, 1.5f), 0, Random.Range(-3f, -2.4f)));
            var waypoints = new List<Vector3>();
            if (S.Inside(transform.position)) waypoints.Add(S.DoorIn);
            waypoints.Add(land);
            foreach (var w in waypoints)
            {
                var a = transform.position;
                float dur = Mathf.Clamp(Vector3.Distance(a, w) * 0.12f, 0.35f, 0.9f);
                for (float t = 0; t < dur; t += Time.deltaTime)
                {
                    float k = t / dur;
                    transform.position = Vector3.Lerp(a, w, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * 2.2f;
                    body.transform.localRotation = Quaternion.Euler(k * 720f, 0, 0);
                    yield return null;
                }
            }
            body.transform.localRotation = Quaternion.identity;
            transform.position = land;
            Sfx.Play(Sfx.Punch, land, 0.8f, 0.6f);
            Hud.I.Float(land + Vector3.up * 2f, "KOVULDU!", Hud.Green, 1.5f);
            agent.enabled = true;
            agent.Warp(Store.OnNav(land));
            agent.speed = 3.5f;
            yield return new WaitForSeconds(0.5f);
            yield return GoTo(S.Spawn(side), 40f);
            gone = true;
            Destroy(gameObject);
        }
    }
}

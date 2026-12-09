using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Random = UnityEngine.Random;

namespace Riff
{
    public enum GameState { Title, Playing, Closing, Summary, Shop, Paused }

    [Serializable]
    public class StandData
    {
        public int kind = 1;
        public bool stocked = true;
        public int color = -1;
    }

    [Serializable]
    public class SaveData
    {
        public int day = 1, money = 400, level, booths = 1, amp, decor, goal, kicked, totalSales;
        public float rep = 1.5f;
        public bool cashier, guard, stage, coffee, autostock, ads, won, soldElectric, soldVintage;
        public bool[] unlocked = { true, true, false, false, false };
        public List<StandData> stands = new();
    }

    public class DayStats
    {
        public int sales, revenue, stockCost, angry, stolen, innocent, kicked, caught;
    }

    // Oyunun kalbi: önyükleme, gün döngüsü, ekonomi, itibar, hedefler, yükseltmeler, kayıt.
    public class Game : MonoBehaviour
    {
        public static Game I;
        const string SaveKey = "pena_muzik_save";
        const float HourSeconds = 20f;
        static readonly int[] Rent = { 100, 260, 520, 900 };
        static readonly int[] ExpandCost = { 1500, 5000, 14000 };

        struct Goal { public string text; public Func<SaveData, bool> done; public int reward; }

        static readonly Goal[] Goals =
        {
            new() { text = "İlk gitarını sat: müşteri kasaya gelince E", done = d => d.totalSales >= 1, reward = 100 },
            new() { text = "Bir ters müşteriyi F ile kapı dışarı et", done = d => d.kicked >= 1, reward = 150 },
            new() { text = "Mağazayı büyüt: Mahalle Mağazası", done = d => d.level >= 1, reward = 300 },
            new() { text = "Bir elektro gitar sat", done = d => d.soldElectric, reward = 300 },
            new() { text = "İtibarı 3 yıldıza çıkar", done = d => d.rep >= 3f, reward = 500 },
            new() { text = "Müzik Merkezi'ne büyü", done = d => d.level >= 2, reward = 800 },
            new() { text = "Bir vintage gitar sat", done = d => d.soldVintage, reward = 1500 },
            new() { text = "Mega Mağaza'ya ulaş", done = d => d.level >= 3, reward = 2000 },
            new() { text = "5 yıldız: şehrin efsane müzik mağazası ol!", done = d => d.rep >= 4.95f, reward = 0 },
        };

        public SaveData Data;
        public DayStats Day = new();
        public Store store;
        public Player player;
        public TopDownCam cam;
        public readonly List<Customer> customers = new();
        readonly List<Staff> staff = new();
        public GameState State { get; private set; }
        public float clock = 9f;
        public float Mood { get; private set; }
        float spawnTimer, repStart, goalCheck;
        bool warned;
        GameState beforePause;
        Light sun;
        ColorAdjustments grade;
        Camera camera3d;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (FindAnyObjectByType<Game>() == null) new GameObject("Game").AddComponent<Game>();
        }

        void Awake()
        {
            I = this;
            foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.gameObject.SetActive(false);
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) v.gameObject.SetActive(false);
            SetupWorld();
            Sfx.Init(transform);
            Hud.Create();
            Data = Load() ?? NewData();
            store = new GameObject("Store").AddComponent<Store>();
            store.Rebuild();
            player = Player.Create(store.PlayerStart);
            player.Teleport(store.PlayerStart);
            cam.target = player.transform;
            cam.Snap();
            ShowTitle();
        }

        void SetupWorld()
        {
            var cg = new GameObject("Main Camera") { tag = "MainCamera" };
            camera3d = cg.AddComponent<Camera>();
            camera3d.fieldOfView = 38f;
            camera3d.nearClipPlane = 0.3f;
            camera3d.farClipPlane = 160f;
            camera3d.clearFlags = CameraClearFlags.SolidColor;
            cg.AddComponent<AudioListener>();
            var cd = camera3d.GetUniversalAdditionalCameraData();
            cd.renderPostProcessing = true;
            cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            cam = cg.AddComponent<TopDownCam>();

            sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.7f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 45f;
            RenderSettings.fogEndDistance = 110f;

            var vol = new GameObject("PostFX").AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 5;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            var bloom = prof.Add<Bloom>(true);
            bloom.intensity.Override(0.9f);
            bloom.threshold.Override(0.95f);
            bloom.scatter.Override(0.6f);
            prof.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
            var vg = prof.Add<Vignette>(true);
            vg.intensity.Override(0.25f);
            vg.smoothness.Override(0.4f);
            grade = prof.Add<ColorAdjustments>(true);
            grade.saturation.Override(15f);
            grade.contrast.Override(10f);
            grade.postExposure.Override(0.3f);
            grade.colorFilter.Override(Color.white);
            vol.sharedProfile = prof;
        }

        // ---------- Kayıt ----------
        static SaveData NewData()
        {
            var d = new SaveData();
            for (int i = 0; i < 4; i++) d.stands.Add(new StandData { kind = i < 2 ? 0 : 1 });
            return d;
        }

        void Save()
        {
            PlayerPrefs.SetString(SaveKey, JsonUtility.ToJson(Data));
            PlayerPrefs.Save();
        }

        static SaveData Load()
        {
            if (!PlayerPrefs.HasKey(SaveKey)) return null;
            try
            {
                var d = JsonUtility.FromJson<SaveData>(PlayerPrefs.GetString(SaveKey));
                if (d.unlocked == null || d.unlocked.Length < 5) d.unlocked = new[] { true, true, false, false, false };
                return d;
            }
            catch { return null; }
        }

        // ---------- Akış ----------
        void ShowTitle()
        {
            State = GameState.Title;
            Time.timeScale = 1f;
            clock = 9f;
            Hud.I.ShowHud(false);
            cam.dist = 21f;
            var saved = Load();
            Hud.I.ShowTitle(saved != null, saved?.day ?? 1,
                () => { Data = NewData(); Save(); StartDay(); },
                () => { Data = Load() ?? NewData(); StartDay(); });
        }

        void StartDay()
        {
            Hud.I.CloseModal();
            Hud.I.ShowHud(true);
            ClearCustomers();
            Day = new DayStats();
            repStart = Data.rep;
            if (Data.autostock)
            {
                int n = 0;
                foreach (var s in Data.stands)
                {
                    int cost = Guitars.Get((GuitarKind)s.kind).cost;
                    if (s.stocked || Data.money < cost) continue;
                    Data.money -= cost;
                    Day.stockCost += cost;
                    s.stocked = true;
                    n++;
                }
                if (n > 0) Hud.I.Toast($"Otomatik tedarik: {n} stand dolduruldu.", Hud.Teal);
            }
            store.Rebuild();
            SpawnStaff();
            player.Teleport(store.PlayerStart);
            cam.dist = 15f;
            cam.Snap();
            clock = 9f;
            spawnTimer = 2.5f;
            warned = false;
            Mood = 0f;
            store.openSign.text = "AÇIK";
            store.openSign.color = Hud.Green;
            State = GameState.Playing;
            Time.timeScale = 1f;
            Hud.I.Toast($"{Data.day}. gün başladı! PENA MÜZİK açık.", Hud.Pink);
            if (Data.ads) Hud.I.Toast("Reklam kampanyası bugün aktif: kalabalık geliyor!", Hud.Yellow);
            if (Data.day == 1) StartCoroutine(Tutorial());
        }

        IEnumerator Tutorial()
        {
            string[] tips =
            {
                "Hoş geldin! Dükkânın sahibi sensin. WASD ile yürü, Shift ile koş.",
                "Müşteriler gitarlara bakar, beğenirse deneme köşesinde çalıp dener.",
                "Gezinen müşteriye yaklaşıp E ile tavsiye ver: satın alma şansı artar.",
                "Müşteri kasaya gelince kasanın yanına gidip E ile satışı yap.",
                "Satılan gitarın standı boşalır: standın yanında E ile yeniden stokla.",
                "Kırmızı !! ters müşteri, sarı ! hırsız demek. F ile tokatla! Masumlara dokunma.",
            };
            yield return new WaitForSeconds(1.5f);
            foreach (var t in tips)
            {
                if (State != GameState.Playing) yield break;
                Hud.I.Toast(t, Hud.Teal);
                yield return new WaitForSeconds(7f);
            }
        }

        void SpawnStaff()
        {
            foreach (var s in staff) if (s) Destroy(s.gameObject);
            staff.Clear();
            if (Data.cashier) staff.Add(Staff.Create(StaffRole.Kasiyer));
            if (Data.guard) staff.Add(Staff.Create(StaffRole.Guvenlik));
            if (Data.stage && Data.level >= 2) staff.Add(Staff.Create(StaffRole.Muzisyen));
        }

        void ClearCustomers()
        {
            foreach (var c in customers.ToArray()) if (c) Destroy(c.gameObject);
            customers.Clear();
        }

        void Update()
        {
            if (GameInput.Pause)
            {
                if (State == GameState.Playing || State == GameState.Closing) Pause();
                else if (State == GameState.Paused) Resume();
            }
            if (State == GameState.Playing || State == GameState.Closing) Tick(Time.deltaTime);
            Lighting();
            Hud.I.Refresh(Data, clock, GoalText);
        }

        void Tick(float dt)
        {
            clock += dt / HourSeconds;
            Mood = Mathf.MoveTowards(Mood, 0f, dt * 0.004f);
            foreach (var c in customers) if (c && c.Threat) Data.rep = Mathf.Max(0f, Data.rep - 0.004f * dt);
            foreach (var s in store.stands) if (s.fallen) Data.rep = Mathf.Max(0f, Data.rep - 0.0015f * dt);

            if (State == GameState.Playing)
            {
                if (clock >= 20f && !warned)
                {
                    warned = true;
                    Hud.I.Toast("Saat 20:00: kapanışa 1 saat! Yeni müşteri gelmeyecek.", Hud.Yellow);
                }
                spawnTimer -= dt;
                if (clock < 20f && spawnTimer <= 0f)
                {
                    spawnTimer = SpawnInterval() * Random.Range(0.6f, 1.4f);
                    if (customers.Count < 5 + Data.level * 3) SpawnCustomer();
                }
                if (clock >= 21f)
                {
                    State = GameState.Closing;
                    store.openSign.text = "KAPALI";
                    store.openSign.color = Hud.Red;
                    foreach (var c in customers.ToArray())
                        if (c && store.counter.IndexOf(c) < 0) c.ForceLeave();
                    Hud.I.Toast("Dükkân kapandı. Kasadaki sırayı bitir!", Hud.Pink);
                }
            }
            else
            {
                if (clock >= 22.5f) foreach (var c in customers.ToArray()) if (c) c.ForceLeave();
                if (customers.Count == 0) EndDay();
            }

            goalCheck -= dt;
            if (goalCheck <= 0f) { goalCheck = 0.5f; CheckGoals(); }
        }

        float SpawnInterval() => Mathf.Lerp(14f, 5f, Data.rep / 5f) * (Data.ads ? 0.6f : 1f) * (1f - Data.level * 0.07f);

        void SpawnCustomer()
        {
            bool grace = Data.day == 1 && clock < 11.5f;
            float ters = grace ? 0f : 0.11f + Data.level * 0.02f;
            float thief = grace ? 0f : 0.06f + Data.level * 0.01f;
            float rich = 0.06f + Data.level * 0.03f + (Data.unlocked[4] ? 0.06f : 0f);
            float r = Random.value;
            var p = Persona.Normal;
            if (r < ters) p = Persona.Ters;
            else if ((r -= ters) < thief) p = Persona.Hirsiz;
            else if ((r -= thief) < rich) p = Persona.Zengin;
            else if (r - rich < 0.2f) p = Persona.Merakli;
            customers.Add(Customer.Spawn(p));
        }

        void EndDay()
        {
            State = GameState.Summary;
            int rent = Rent[Data.level];
            int wages = (Data.cashier ? 80 : 0) + (Data.guard ? 120 : 0) + (Data.stage ? 150 : 0);
            Data.money -= rent + wages;
            Data.ads = false;
            int finished = Data.day++;
            Save();
            Hud.I.Prompt(null);
            Sfx.Play(Sfx.Bell, null, 0.5f);
            Hud.I.ShowSummary(finished, Day, rent, wages, repStart, Data.rep, Data.money, () =>
            {
                if (Data.money < -500)
                {
                    PlayerPrefs.DeleteKey(SaveKey);
                    Hud.I.ShowMessage("İFLAS!", $"Kasa {Hud.Money(Data.money)}. Borçlar yüzünden PENA MÜZİK kapandı.\n\nAma müzik asla susmaz. Baştan başla ve bu sefer daha akıllı yönet!",
                        Hud.Red, "Yeniden Başla", () => { Data = NewData(); Save(); StartDay(); });
                    return;
                }
                ShowShop();
            });
        }

        void ShowShop()
        {
            State = GameState.Shop;
            CheckGoals();
            if (State != GameState.Shop) return;
            Hud.I.ShowShop(Data.day, Data.money, BuildUpgrades(), u =>
            {
                if (!Spend(u.cost, null)) return;
                u.buy();
                Sfx.Play(Sfx.Ching, null, 0.8f);
                Hud.I.Toast($"{u.name} satın alındı!", Hud.Green);
                Save();
                store.Rebuild();
                SpawnStaff();
                player.Teleport(store.PlayerStart);
                cam.Snap();
                ShowShop();
            }, StartDay);
        }

        void Pause()
        {
            beforePause = State;
            State = GameState.Paused;
            Time.timeScale = 0f;
            Hud.I.ShowPause(Resume, () =>
            {
                Time.timeScale = 1f;
                ClearCustomers();
                Hud.I.CloseModal();
                ShowTitle();
            });
        }

        void Resume()
        {
            Hud.I.CloseModal();
            State = beforePause;
            Time.timeScale = 1f;
        }

        // ---------- Ekonomi ve itibar ----------
        public bool Spend(int cost, string reason)
        {
            if (Data.money < cost)
            {
                Hud.I.Toast($"Yetersiz bakiye! {Hud.Money(cost)} gerekli.", Hud.Red);
                Sfx.Play(Sfx.Boo, null, 0.4f);
                return false;
            }
            Data.money -= cost;
            if (reason == "Stok") Day.stockCost += cost;
            return true;
        }

        public void Earn(int amount, bool sale)
        {
            Data.money += amount;
            if (!sale) Day.stockCost -= amount;
        }

        public void Sale(Customer c)
        {
            int price = c.Price;
            Earn(price, true);
            Data.totalSales++;
            Day.sales++;
            Day.revenue += price;
            if (c.Spec.kind == GuitarKind.Elektro) Data.soldElectric = true;
            if (c.Spec.kind == GuitarKind.Vintage) Data.soldVintage = true;
            Rep(c.persona == Persona.Zengin ? 0.09f : 0.05f, null);
            Sfx.Play(Sfx.Ching, null, 0.8f);
            Hud.I.Float(c.transform.position + Vector3.up * 2.4f, "+" + Hud.Money(price), Hud.Green, 1.3f);
        }

        public void Rep(float delta, string reason)
        {
            if (delta > 0) delta *= 1f + Data.decor * 0.1f;
            Data.rep = Mathf.Clamp(Data.rep + delta, 0f, 5f);
            if (reason != null) Hud.I.Toast(reason, delta >= 0 ? Hud.Green : Hud.Red);
        }

        public int UnlockedCount
        {
            get { int n = 0; foreach (var u in Data.unlocked) if (u) n++; return n; }
        }

        public GuitarKind NextUnlocked(GuitarKind k)
        {
            for (int i = 1; i <= 5; i++)
            {
                int n = ((int)k + i) % 5;
                if (Data.unlocked[n]) return (GuitarKind)n;
            }
            return k;
        }

        // ---------- Müşteri etkileşimleri ----------
        public void Annoy(Vector3 pos, float radius)
        {
            foreach (var c in customers)
                if (c && !c.Bad && (c.transform.position - pos).sqrMagnitude < radius * radius) c.Annoy(0.9f);
        }

        public void Inspire(Vector3 pos)
        {
            foreach (var c in customers)
                if (c && (c.transform.position - pos).sqrMagnitude < 81f) c.Inspired();
            Mood = Mathf.Min(0.12f, Mood + 0.02f);
            Rep(0.015f, null);
        }

        public void Cheer(Vector3 pos)
        {
            foreach (var c in customers)
                if (c && (c.transform.position - pos).sqrMagnitude < 100f) c.Inspired();
        }

        public Customer RandomShopper(Customer except)
        {
            var list = customers.FindAll(c => c && c != except && c.Shopping);
            return list.Count > 0 ? list[Random.Range(0, list.Count)] : null;
        }

        public Customer FindThreat() => customers.Find(c => c && c.Threat);

        public void Shake(float a) => cam.shake = Mathf.Max(cam.shake, a);

        // ---------- Hedefler ----------
        string GoalText => Data.goal < Goals.Length
            ? Goals[Data.goal].text + (Goals[Data.goal].reward > 0 ? $"  (+{Hud.Money(Goals[Data.goal].reward)})" : "")
            : "Sonsuz mod: efsaneni büyütmeye devam et!";

        void CheckGoals()
        {
            while (Data.goal < Goals.Length && Goals[Data.goal].done(Data))
            {
                var g = Goals[Data.goal++];
                Data.money += g.reward;
                Hud.I.Toast("Hedef tamamlandı: " + g.text + (g.reward > 0 ? $"  +{Hud.Money(g.reward)}" : ""), Hud.Yellow);
                Sfx.Play(Sfx.Fanfare, null, 0.7f);
                if (Data.goal >= Goals.Length && !Data.won) Victory();
            }
        }

        void Victory()
        {
            Data.won = true;
            Save();
            bool inShop = State == GameState.Shop;
            if (!inShop)
            {
                beforePause = State;
                State = GameState.Paused;
                Time.timeScale = 0f;
            }
            Hud.I.ShowMessage("EFSANE DÜKKÂN!",
                $"PENA MÜZİK artık şehrin en ünlü müzik mağazası!\n{Data.day}. günde 5 yıldıza ulaştın, {Data.totalSales} gitar sattın\nve {Data.kicked} baş belasını kapı dışarı ettin.\n\nOyunu bitirdin. İstersen sonsuz modda devam et!",
                Hud.Yellow, "Devam Et", () => { if (inShop) ShowShop(); else Resume(); });
        }

        // ---------- Yükseltmeler ----------
        List<Upgrade> BuildUpgrades()
        {
            var d = Data;
            int L = d.level;
            var list = new List<Upgrade>();
            string full = L < 3 ? "Dolu: mağazayı büyüt" : "Kapasite dolu";

            list.Add(new Upgrade
            {
                name = "Mağazayı Büyüt",
                desc = L < 3 ? $"{Store.LevelNames[L + 1]}: daha geniş alan, {Store.StandCap[L + 1]} stand kapasitesi. Kira {Rent[L + 1]} TL/gün." : "Dükkân en büyük hâlinde!",
                status = $"Seviye {L + 1}/4",
                cost = L < 3 ? ExpandCost[L] : 0,
                done = L >= 3,
                buy = () => d.level++
            });
            int cap = Mathf.Min(Store.StandCap[L], store.StandSlots().Count);
            list.Add(new Upgrade
            {
                name = "Yeni Gitar Standı",
                desc = "Daha fazla gitar sergile. Boş gelir: yanına gidip E ile stokla, Q ile türünü seç.",
                status = $"{d.stands.Count}/{cap} stand",
                cost = 150 + 40 * d.stands.Count,
                locked = d.stands.Count >= cap ? full : null,
                buy = () => d.stands.Add(new StandData { kind = 1, stocked = false })
            });
            list.Add(new Upgrade
            {
                name = "Deneme Köşesi",
                desc = "Tabure + amfi. Gitarı deneyen müşteri çok daha kolay ikna olur.",
                status = $"{d.booths}/{Store.BoothCap[L]} köşe",
                cost = 700,
                done = d.booths >= Store.BoothCap[3],
                locked = d.booths >= Store.BoothCap[L] ? full : null,
                buy = () => d.booths++
            });
            list.Add(new Upgrade
            {
                name = "Amfi Kalitesi",
                desc = "Daha gür, daha etkileyici denemeler: satış şansı artar.",
                status = $"Seviye {d.amp + 1}/3",
                cost = d.amp == 0 ? 500 : 1500,
                done = d.amp >= 2,
                buy = () => d.amp++
            });
            Dealer(list, 2, "Elektro Gitar Bayiliği", "Elektro gitar sat (620 TL). Standda Q ile türü değiştir.", 800, 0);
            Dealer(list, 3, "Bas Gitar Bayiliği", "Bas gitar sat (720 TL). Derin tonlar, iyi kâr.", 1200, 1);
            Dealer(list, 4, "Vintage Koleksiyonu", "2.400 TL'lik efsane gitarlar. Zengin müşteriler artar.", 4000, 2);
            string[] decor = { "Bitkiler ve posterler", "Neon ışıklar ve plak duvarı", "Disko topu ve renkli spotlar" };
            list.Add(new Upgrade
            {
                name = "Dekorasyon",
                desc = (d.decor < 3 ? decor[d.decor] : "Dükkân göz kamaştırıyor") + ". Sabır ve itibar kazancı artar.",
                status = $"Seviye {d.decor}/3",
                cost = d.decor == 0 ? 300 : d.decor == 1 ? 1000 : 2600,
                done = d.decor >= 3,
                buy = () => d.decor++
            });
            list.Add(new Upgrade { name = "Kahve Köşesi", desc = "Bedava kahve! Müşterilerin sabrı %30 artar.", cost = 450, done = d.coffee, buy = () => d.coffee = true });
            list.Add(new Upgrade { name = "Kasiyer", desc = "Kasada satışları kendisi yapar. Maaş: 80 TL/gün.", cost = 500, done = d.cashier, buy = () => d.cashier = true });
            list.Add(new Upgrade
            {
                name = "Güvenlik Görevlisi", desc = "Ters müşterileri ve hırsızları kendisi kovar. Maaş: 120 TL/gün.", cost = 900, done = d.guard,
                locked = L < 1 ? "Mahalle Mağazası gerekli" : null, buy = () => d.guard = true
            });
            list.Add(new Upgrade
            {
                name = "Sahne ve Müzisyen", desc = "Canlı müzik! Satış şansı ve itibar artar. Maaş: 150 TL/gün.", cost = 3000, done = d.stage,
                locked = L < 2 ? "Müzik Merkezi gerekli" : null, buy = () => d.stage = true
            });
            list.Add(new Upgrade { name = "Otomatik Tedarik", desc = "Her sabah boş standlar toptan fiyata kendiliğinden dolar.", cost = 1000, done = d.autostock, buy = () => d.autostock = true });
            list.Add(new Upgrade
            {
                name = "Reklam Kampanyası", desc = "Bir sonraki gün %60 daha fazla müşteri gelir. Tek kullanımlık.", cost = 250,
                status = d.ads ? "Yarın aktif" : "Tek gün", locked = d.ads ? "Zaten aktif" : null, buy = () => d.ads = true
            });
            return list;
        }

        void Dealer(List<Upgrade> list, int k, string name, string desc, int cost, int needLevel)
        {
            list.Add(new Upgrade
            {
                name = name, desc = desc, cost = cost, done = Data.unlocked[k],
                locked = Data.level < needLevel ? $"{Store.LevelNames[needLevel]} gerekli" : null,
                buy = () => Data.unlocked[k] = true
            });
        }

        // ---------- Işık: gün batımı ve gece ----------
        void Lighting()
        {
            float k = Mathf.InverseLerp(16.5f, 21f, clock);
            sun.intensity = Mathf.Lerp(1.25f, 0.1f, k);
            sun.color = Color.Lerp(new Color(1f, 0.96f, 0.88f), new Color(1f, 0.5f, 0.3f), Mathf.Clamp01(k * 1.5f));
            sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(55f, 10f, k), Mathf.Lerp(-35f, 25f, k), 0);
            RenderSettings.ambientSkyColor = Color.Lerp(Art.Hex("#b9cdf5"), Art.Hex("#3a4078"), k);
            RenderSettings.ambientEquatorColor = Color.Lerp(Art.Hex("#c9b8a6"), Art.Hex("#4a3a5e"), k);
            RenderSettings.ambientGroundColor = Color.Lerp(Art.Hex("#5a4a3a"), Art.Hex("#140f1a"), k);
            var sky = Color.Lerp(Art.Hex("#8fb8de"), Art.Hex("#0d1026"), k);
            camera3d.backgroundColor = sky;
            RenderSettings.fogColor = sky;
            grade.colorFilter.Override(Color.Lerp(Color.white, new Color(0.82f, 0.84f, 1f), k));
            bool night = clock > 18.3f;
            foreach (var l in store.nightLights) if (l && l.enabled != night) l.enabled = night;
        }
    }
}

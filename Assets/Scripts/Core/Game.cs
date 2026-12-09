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

    [Serializable]
    public class CustomerTuning
    {
        [Tooltip("Yürüme hızı aralığı")] public Vector2 walkSpeed = new(1.5f, 1.9f);
        [Tooltip("Sabır aralığı (sn)")] public Vector2 patience = new(75f, 115f);
        public float thiefSpeed = 3.3f;
        public Vector2Int budgetNormal = new(160, 900), budgetCurious = new(100, 450), budgetRich = new(1500, 4200);
        [Header("Gelme olasılıkları (her mağaza seviyesinde biraz artar)")]
        [Range(0, 1)] public float rudeChance = 0.11f;
        [Range(0, 1)] public float thiefChance = 0.06f, richChance = 0.06f, curiousChance = 0.2f;
        [Header("Kaç tokatta kovulur")]
        public int rudeHits = 3;
        public int thiefHits = 2;
        [Header("Müşteri gelme aralığı (sn): itibar 0 → 5")]
        public Vector2 spawnInterval = new(14f, 5f);
        public int maxCustomersBase = 5, maxCustomersPerLevel = 3;
    }

    [Serializable]
    public class Prices
    {
        [Tooltip("Seviye 2, 3, 4'e büyütme")] public int[] expand = { 1500, 5000, 14000 };
        [Tooltip("Seviye başına günlük kira")] public int[] rent = { 100, 260, 520, 900 };
        public int standBase = 150, standStep = 40, booth = 700;
        public int[] amp = { 500, 1500 };
        public int electric = 800, bass = 1200, vintage = 4000;
        public int[] decor = { 300, 1000, 2600 };
        public int coffee = 450, cashier = 500, guard = 900, stage = 3000, autostock = 1000, ads = 250;
        [Header("Günlük maaşlar")]
        public int cashierWage = 80;
        public int guardWage = 120, musicianWage = 150;
    }

    // Oyunun kalbi: gün döngüsü, ekonomi, itibar, hedefler, yükseltmeler, kayıt.
    // Sahnedeki objeleri (Dükkân, Oyuncu, HUD, Kamera...) kullanır; ayarlar Inspector'dan değiştirilebilir.
    public class Game : MonoBehaviour
    {
        public static Game I;
        const string SaveKey = "pena_muzik_save";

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

        [Header("Sahne referansları")]
        public Store store;
        public Player player;
        public TopDownCam cam;
        public Camera camera3d;
        public Light sun;
        public Volume volume;
        public Transform customersRoot;
        public Staff[] staff;

        [Header("Zaman")]
        [Tooltip("Oyun içi 1 saatin gerçek süresi (sn)")] public float hourSeconds = 20f;
        public float openHour = 9f, lastCallHour = 20f, closeHour = 21f;

        [Header("Başlangıç")]
        public int startMoney = 400;
        [Range(0, 5)] public float startRep = 1.5f;

        [Header("Ayarlar")]
        public Prices prices = new();
        public CustomerTuning tuning = new();
        [Tooltip("Gitar kataloğu: ad, fiyat, ses, renkler ve model prefab'ı")] public GuitarSpec[] catalog;

        [Header("Canlı kayıt (yalnızca izleme)")]
        public SaveData Data;
        [NonSerialized] public DayStats Day = new();
        public readonly List<Customer> customers = new();
        public GameState State { get; private set; }
        [NonSerialized] public float clock = 9f;
        public float Mood { get; private set; }
        float spawnTimer, repStart, goalCheck;
        bool warned;
        GameState beforePause;
        ColorAdjustments grade;
        Coroutine tutorial;

        void Awake()
        {
            I = this;
            if (catalog != null && catalog.Length > 0) Guitars.Use(catalog);
        }

        void Start()
        {
            if (!store || !player || !cam || !Hud.I)
            {
                Debug.LogError("PENA MÜZİK: sahne eksik. Menüden 'PENA MÜZİK > Sahneyi Yeniden Oluştur' komutunu çalıştır.");
                enabled = false;
                return;
            }
            Sfx.Init(transform);
            if (volume) volume.profile.TryGet(out grade);
            Data = Load() ?? NewData();
            store.Apply(Data);
            ApplyStaff();
            player.Teleport(store.PlayerStart);
            cam.target = player.transform;
            cam.Snap();
            ShowTitle();
        }

        // ---------- Kayıt ----------
        SaveData NewData()
        {
            var d = new SaveData { money = startMoney, rep = startRep };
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
            if (tutorial != null) StopCoroutine(tutorial);
            tutorial = null;
            State = GameState.Title;
            Time.timeScale = 1f;
            clock = openHour;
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
            int cap = store.StandCap(Data.level);
            if (Data.stands.Count > cap) Data.stands.RemoveRange(cap, Data.stands.Count - cap);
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
            store.Apply(Data);
            ApplyStaff();
            player.Teleport(store.PlayerStart);
            cam.dist = 15f;
            cam.Snap();
            clock = openHour;
            spawnTimer = 2.5f;
            warned = false;
            Mood = 0f;
            if (store.openSign)
            {
                store.openSign.text = "AÇIK";
                store.openSign.color = Hud.Green;
            }
            State = GameState.Playing;
            Time.timeScale = 1f;
            Hud.I.Toast($"{Data.day}. gün başladı! PENA MÜZİK açık.", Hud.Pink);
            if (Data.ads) Hud.I.Toast("Reklam kampanyası bugün aktif: kalabalık geliyor!", Hud.Yellow);
            if (tutorial != null) StopCoroutine(tutorial);
            tutorial = Data.day == 1 ? StartCoroutine(Tutorial()) : null;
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

        void ApplyStaff()
        {
            if (staff == null) return;
            foreach (var s in staff)
            {
                if (!s) continue;
                bool on = s.role switch
                {
                    StaffRole.Kasiyer => Data.cashier,
                    StaffRole.Guvenlik => Data.guard,
                    _ => Data.stage && store.stagePoint != null
                };
                s.gameObject.SetActive(on);
                if (on) s.Place();
            }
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
            Hud.I.Refresh(Data, clock, GoalText, store.LevelName(Data.level));
        }

        void Tick(float dt)
        {
            clock += dt / hourSeconds;
            Mood = Mathf.MoveTowards(Mood, 0f, dt * 0.004f);
            foreach (var c in customers) if (c && c.Threat) Data.rep = Mathf.Max(0f, Data.rep - 0.004f * dt);
            foreach (var s in store.stands) if (s.fallen) Data.rep = Mathf.Max(0f, Data.rep - 0.0015f * dt);

            if (State == GameState.Playing)
            {
                if (clock >= lastCallHour && !warned)
                {
                    warned = true;
                    Hud.I.Toast($"Saat {lastCallHour:00}:00: kapanışa az kaldı! Yeni müşteri gelmeyecek.", Hud.Yellow);
                }
                spawnTimer -= dt;
                if (clock < lastCallHour && spawnTimer <= 0f)
                {
                    spawnTimer = SpawnInterval() * Random.Range(0.6f, 1.4f);
                    if (customers.Count < tuning.maxCustomersBase + Data.level * tuning.maxCustomersPerLevel) SpawnCustomer();
                }
                if (clock >= closeHour)
                {
                    State = GameState.Closing;
                    if (store.openSign)
                    {
                        store.openSign.text = "KAPALI";
                        store.openSign.color = Hud.Red;
                    }
                    foreach (var c in customers.ToArray())
                        if (c && store.counter.IndexOf(c) < 0) c.ForceLeave();
                    Hud.I.Toast("Dükkân kapandı. Kasadaki sırayı bitir!", Hud.Pink);
                }
            }
            else
            {
                if (clock >= closeHour + 1.5f) foreach (var c in customers.ToArray()) if (c) c.ForceLeave();
                if (customers.Count == 0)
                {
                    EndDay();
                    return; // Gün sonu ekranının üstüne hedef/zafer penceresi açılmasın.
                }
            }

            goalCheck -= dt;
            if (goalCheck <= 0f) { goalCheck = 0.5f; CheckGoals(); }
        }

        float SpawnInterval() => Mathf.Lerp(tuning.spawnInterval.x, tuning.spawnInterval.y, Data.rep / 5f)
                                 * (Data.ads ? 0.6f : 1f) * (1f - Data.level * 0.07f);

        void SpawnCustomer()
        {
            bool grace = Data.day == 1 && clock < openHour + 2.5f;
            float ters = grace ? 0f : tuning.rudeChance + Data.level * 0.02f;
            float thief = grace ? 0f : tuning.thiefChance + Data.level * 0.01f;
            float rich = tuning.richChance + Data.level * 0.03f + (Data.unlocked[4] ? 0.06f : 0f);
            float r = Random.value;
            var p = Persona.Normal;
            if (r < ters) p = Persona.Ters;
            else if ((r -= ters) < thief) p = Persona.Hirsiz;
            else if ((r -= thief) < rich) p = Persona.Zengin;
            else if (r - rich < tuning.curiousChance) p = Persona.Merakli;
            customers.Add(Customer.Spawn(p));
        }

        static int At(int[] a, int i) => a == null || a.Length == 0 ? 0 : a[Mathf.Clamp(i, 0, a.Length - 1)];
        int Rent(int level) => At(prices.rent, level);

        void EndDay()
        {
            State = GameState.Summary;
            int rent = Rent(Data.level);
            int wages = (Data.cashier ? prices.cashierWage : 0) + (Data.guard ? prices.guardWage : 0) + (Data.stage ? prices.musicianWage : 0);
            Data.money -= rent + wages;
            Data.ads = false;
            int finished = Data.day++;
            // İflas kararı burada verilir: özet ekranında oyundan çıkmak iflastan kurtarmaz.
            bool bankrupt = Data.money < -500;
            if (bankrupt)
            {
                PlayerPrefs.DeleteKey(SaveKey);
                PlayerPrefs.Save();
            }
            else Save();
            Hud.I.Prompt(null);
            Sfx.Play(Sfx.Bell, null, 0.5f);
            Hud.I.ShowSummary(finished, Day, rent, wages, repStart, Data.rep, Data.money, () =>
            {
                if (bankrupt)
                {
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
                store.Apply(Data);
                ApplyStaff();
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
            if (inShop) State = GameState.Paused; // ShowShop'un devamı paneli açmasın; "Devam Et" mağazayı yeniden açar.
            else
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
            var p = prices;
            int L = d.level, maxL = store.LevelCount - 1;
            var list = new List<Upgrade>();
            string full = L < maxL ? "Dolu: mağazayı büyüt" : "Kapasite dolu";

            list.Add(new Upgrade
            {
                name = "Mağazayı Büyüt",
                desc = L < maxL ? $"{store.LevelName(L + 1)}: daha geniş alan, {store.StandCap(L + 1)} stand kapasitesi. Kira {Rent(L + 1)} TL/gün." : "Dükkân en büyük hâlinde!",
                status = $"Seviye {L + 1}/{maxL + 1}",
                cost = L < maxL ? At(p.expand, L) : 0,
                done = L >= maxL,
                buy = () => d.level++
            });
            int cap = store.StandCap(L);
            list.Add(new Upgrade
            {
                name = "Yeni Gitar Standı",
                desc = "Daha fazla gitar sergile. Boş gelir: yanına gidip E ile stokla, Q ile türünü seç.",
                status = $"{d.stands.Count}/{cap} stand",
                cost = p.standBase + p.standStep * d.stands.Count,
                locked = d.stands.Count >= cap ? full : null,
                buy = () => d.stands.Add(new StandData { kind = 1, stocked = false })
            });
            list.Add(new Upgrade
            {
                name = "Deneme Köşesi",
                desc = "Tabure + amfi. Gitarı deneyen müşteri çok daha kolay ikna olur.",
                status = $"{d.booths}/{store.BoothCap(L)} köşe",
                cost = p.booth,
                done = d.booths >= store.BoothCap(maxL),
                locked = d.booths >= store.BoothCap(L) ? full : null,
                buy = () => d.booths++
            });
            list.Add(new Upgrade
            {
                name = "Amfi Kalitesi",
                desc = "Daha gür, daha etkileyici denemeler: satış şansı artar.",
                status = $"Seviye {d.amp + 1}/3",
                cost = At(p.amp, d.amp),
                done = d.amp >= 2,
                buy = () => d.amp++
            });
            Dealer(list, 2, "Elektro Gitar Bayiliği", $"Elektro gitar sat ({Guitars.Get(GuitarKind.Elektro).price} TL). Standda Q ile türü değiştir.", p.electric, 0);
            Dealer(list, 3, "Bas Gitar Bayiliği", $"Bas gitar sat ({Guitars.Get(GuitarKind.Bas).price} TL). Derin tonlar, iyi kâr.", p.bass, 1);
            Dealer(list, 4, "Vintage Koleksiyonu", $"{Hud.Money(Guitars.Get(GuitarKind.Vintage).price)}'lik efsane gitarlar. Zengin müşteriler artar.", p.vintage, 2);
            string[] decor = { "Bitkiler ve posterler", "Neon ışıklar ve plak duvarı", "Disko topu ve renkli spotlar" };
            list.Add(new Upgrade
            {
                name = "Dekorasyon",
                desc = (d.decor < 3 ? decor[d.decor] : "Dükkân göz kamaştırıyor") + ". Sabır ve itibar kazancı artar.",
                status = $"Seviye {d.decor}/3",
                cost = At(p.decor, d.decor),
                done = d.decor >= 3,
                buy = () => d.decor++
            });
            list.Add(new Upgrade { name = "Kahve Köşesi", desc = "Bedava kahve! Müşterilerin sabrı %30 artar.", cost = p.coffee, done = d.coffee, buy = () => d.coffee = true });
            list.Add(new Upgrade { name = "Kasiyer", desc = $"Kasada satışları kendisi yapar. Maaş: {p.cashierWage} TL/gün.", cost = p.cashier, done = d.cashier, buy = () => d.cashier = true });
            list.Add(new Upgrade
            {
                name = "Güvenlik Görevlisi", desc = $"Ters müşterileri ve hırsızları kendisi kovar. Maaş: {p.guardWage} TL/gün.", cost = p.guard, done = d.guard,
                locked = L < 1 ? $"{store.LevelName(1)} gerekli" : null, buy = () => d.guard = true
            });
            list.Add(new Upgrade
            {
                name = "Sahne ve Müzisyen", desc = $"Canlı müzik! Satış şansı ve itibar artar. Maaş: {p.musicianWage} TL/gün.", cost = p.stage, done = d.stage,
                locked = L < 2 ? $"{store.LevelName(2)} gerekli" : null, buy = () => d.stage = true
            });
            list.Add(new Upgrade { name = "Otomatik Tedarik", desc = "Her sabah boş standlar toptan fiyata kendiliğinden dolar.", cost = p.autostock, done = d.autostock, buy = () => d.autostock = true });
            list.Add(new Upgrade
            {
                name = "Reklam Kampanyası", desc = "Bir sonraki gün %60 daha fazla müşteri gelir. Tek kullanımlık.", cost = p.ads,
                status = d.ads ? "Yarın aktif" : "Tek gün", locked = d.ads ? "Zaten aktif" : null, buy = () => d.ads = true
            });
            return list;
        }

        void Dealer(List<Upgrade> list, int k, string name, string desc, int cost, int needLevel)
        {
            list.Add(new Upgrade
            {
                name = name, desc = desc, cost = cost, done = Data.unlocked[k],
                locked = Data.level < needLevel ? $"{store.LevelName(needLevel)} gerekli" : null,
                buy = () => Data.unlocked[k] = true
            });
        }

        // ---------- Işık: gün batımı ve gece ----------
        void Lighting()
        {
            float k = Mathf.InverseLerp(closeHour - 4.5f, closeHour, clock);
            if (sun)
            {
                sun.intensity = Mathf.Lerp(1.25f, 0.1f, k);
                sun.color = Color.Lerp(new Color(1f, 0.96f, 0.88f), new Color(1f, 0.5f, 0.3f), Mathf.Clamp01(k * 1.5f));
                sun.transform.rotation = Quaternion.Euler(Mathf.Lerp(55f, 10f, k), Mathf.Lerp(-35f, 25f, k), 0);
            }
            RenderSettings.ambientSkyColor = Color.Lerp(Art.Hex("#b9cdf5"), Art.Hex("#3a4078"), k);
            RenderSettings.ambientEquatorColor = Color.Lerp(Art.Hex("#c9b8a6"), Art.Hex("#4a3a5e"), k);
            RenderSettings.ambientGroundColor = Color.Lerp(Art.Hex("#5a4a3a"), Art.Hex("#140f1a"), k);
            var sky = Color.Lerp(Art.Hex("#8fb8de"), Art.Hex("#0d1026"), k);
            if (camera3d) camera3d.backgroundColor = sky;
            RenderSettings.fogColor = sky;
            if (grade != null) grade.colorFilter.Override(Color.Lerp(Color.white, new Color(0.82f, 0.84f, 1f), k));
            bool night = clock > closeHour - 2.7f;
            foreach (var l in store.nightLights) if (l && l.enabled != night) l.enabled = night;
        }
    }
}

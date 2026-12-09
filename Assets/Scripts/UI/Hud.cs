using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Riff
{
    // Bir dünyadaki nesnenin üstünde duran konuşma balonu + sabır çubuğu + ikon.
    public class Marker
    {
        public Transform target;
        public float height, sayUntil;
        public RectTransform root;
        public Image bubbleBg, barFill;
        public Text bubble, icon;
        public GameObject bar;

        public void Say(string s, float d)
        {
            bubble.text = s;
            sayUntil = Time.time + d;
            bubbleBg.rectTransform.sizeDelta = new Vector2(Mathf.Min(bubble.preferredWidth + 30f, 420f), 44f);
        }

        public void Bar(float v)
        {
            bar.SetActive(v >= 0);
            if (v < 0) return;
            barFill.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(v), 1f);
            barFill.color = Color.Lerp(Hud.Red, Hud.Green, v);
        }

        public void Icon(string s, Color c)
        {
            icon.text = s;
            icon.color = c;
        }

        public void Remove()
        {
            if (root) UnityEngine.Object.Destroy(root.gameObject);
            if (Hud.I) Hud.I.markers.Remove(this);
        }
    }

    public class Upgrade
    {
        public string name, desc, status, locked;
        public int cost;
        public bool done;
        public Action buy;
    }

    // Tüm arayüz koddan kurulur (UGUI + yerleşik font).
    public class Hud : MonoBehaviour
    {
        public static Hud I;
        public static readonly Color Red = Art.Hex("#ff5d5d"), Green = Art.Hex("#7CFC9A"), Yellow = Art.Hex("#ffd166"),
            Note = Art.Hex("#d0bfff"), Teal = Art.Hex("#38e1c6"), Pink = Art.Hex("#ff4fa3"),
            PanelCol = new(0.07f, 0.06f, 0.1f, 0.9f), CardCol = new(0.13f, 0.11f, 0.18f, 1f);
        public static readonly CultureInfo TR = new("tr-TR");

        public readonly List<Marker> markers = new();
        RectTransform root, world, hud, toastLayer, modalLayer;
        Text money, dayText, levelText, goalText, promptText;
        Image promptBg;
        readonly Image[] stars = new Image[5];
        GameObject modal;

        class Floater { public RectTransform rt; public Text tx; public Vector3 pos; public float t, life; public Color c; }
        class ToastItem { public RectTransform rt; public CanvasGroup cg; public float t; }
        readonly List<Floater> floats = new();
        readonly List<ToastItem> toasts = new();

        public static string Money(int v) => v.ToString("N0", TR) + " TL";
        static string Neg(int v) => v == 0 ? Money(0) : "-" + Money(v);

        public static void Create()
        {
            var go = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var cv = go.GetComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 10;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            I = go.AddComponent<Hud>();
            I.root = (RectTransform)go.transform;
            I.Build();
            if (FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem));
                es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();
            }
        }

        // ---------- UI yardımcıları ----------
        public static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var r = (RectTransform)go.transform;
            r.SetParent(parent, false);
            r.anchorMin = r.anchorMax = anchor;
            r.pivot = pivot;
            r.anchoredPosition = pos;
            r.sizeDelta = size;
            return r;
        }

        public static RectTransform Stretch(Transform parent, string name)
        {
            var r = Rect(parent, name, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            return r;
        }

        public static Image Img(RectTransform r, Color c, Sprite s = null)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = s ?? Art.Rounded;
            i.type = s == null || s == Art.Rounded ? Image.Type.Sliced : Image.Type.Simple;
            i.color = c;
            return i;
        }

        public static Text Txt(Transform parent, string s, int size, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false)
        {
            var r = Rect(parent, "Text", anchor, pivot, pos, box);
            var t = r.gameObject.AddComponent<Text>();
            t.font = Art.Font;
            t.text = s;
            t.fontSize = size;
            t.color = c;
            t.alignment = align;
            t.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            var sh = r.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0, 0, 0, 0.6f);
            sh.effectDistance = new Vector2(1.5f, -1.5f);
            return t;
        }

        public static Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, Action onClick, int fs = 26, bool on = true, Vector2? anchor = null)
        {
            var a = anchor ?? new Vector2(0.5f, 0.5f);
            var r = Rect(parent, "Btn", a, new Vector2(0.5f, 0.5f), pos, size);
            var img = Img(r, bg);
            var b = r.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            var cb = b.colors;
            cb.normalColor = new Color(0.88f, 0.88f, 0.88f);
            cb.highlightedColor = Color.white;
            cb.selectedColor = new Color(0.88f, 0.88f, 0.88f);
            cb.pressedColor = new Color(0.65f, 0.65f, 0.65f);
            cb.disabledColor = new Color(0.35f, 0.35f, 0.35f, 0.8f);
            b.colors = cb;
            b.interactable = on;
            b.onClick.AddListener(() => { Sfx.Play(Sfx.Click); onClick?.Invoke(); });
            Txt(r, label, fs, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size - new Vector2(16, 4), TextAnchor.MiddleCenter, true);
            return b;
        }

        // ---------- Kurulum ----------
        void Build()
        {
            world = Stretch(root, "World");
            hud = Stretch(root, "Hud");
            toastLayer = Stretch(root, "Toasts");
            modalLayer = Stretch(root, "Modal");

            var tl = Rect(hud, "Stats", new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -24), new Vector2(440, 158));
            Img(tl, PanelCol);
            money = Txt(tl, "", 46, Yellow, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -12), new Vector2(400, 60), TextAnchor.MiddleLeft, true);
            for (int i = 0; i < 5; i++)
            {
                var sr = Rect(tl, "Star", new Vector2(0, 1), new Vector2(0, 1), new Vector2(22 + i * 36, -76), new Vector2(32, 32));
                Img(sr, new Color(1, 1, 1, 0.15f), Art.Star);
                var fr = Stretch(sr, "Fill");
                stars[i] = Img(fr, Yellow, Art.Star);
                stars[i].type = Image.Type.Filled;
                stars[i].fillMethod = Image.FillMethod.Horizontal;
            }
            dayText = Txt(tl, "", 24, Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(214, -74), new Vector2(210, 36), TextAnchor.MiddleRight, true);
            levelText = Txt(tl, "", 19, Teal, new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, -116), new Vector2(400, 30), TextAnchor.MiddleLeft);

            var gp = Rect(hud, "Goal", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -24), new Vector2(470, 100));
            Img(gp, PanelCol);
            Txt(gp, "HEDEF", 18, Pink, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -10), new Vector2(200, 24), TextAnchor.MiddleLeft, true);
            goalText = Txt(gp, "", 22, Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -36), new Vector2(430, 56), TextAnchor.UpperLeft);

            var pr = Rect(hud, "Prompt", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 46), new Vector2(400, 58));
            promptBg = Img(pr, new Color(0.07f, 0.06f, 0.1f, 0.92f));
            promptText = Txt(pr, "", 26, Color.white, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1200, 50), TextAnchor.MiddleCenter, true);
            promptText.horizontalOverflow = HorizontalWrapMode.Overflow;
            pr.gameObject.SetActive(false);

            Txt(hud, "WASD: Yürü  ·  Shift: Koş  ·  E: Etkileşim  ·  F / Boşluk: Tokat  ·  Q: Gitar türü  ·  Tekerlek: Zoom  ·  Esc: Duraklat",
                18, new Color(1, 1, 1, 0.55f), Vector2.zero, Vector2.zero, new Vector2(24, 14), new Vector2(1300, 30), TextAnchor.MiddleLeft);
        }

        public void ShowHud(bool on) => hud.gameObject.SetActive(on);

        public void Refresh(SaveData d, float clock, string goal)
        {
            money.text = Money(d.money);
            money.color = d.money < 0 ? Red : Yellow;
            for (int i = 0; i < 5; i++) stars[i].fillAmount = Mathf.Clamp01(d.rep - i);
            int h = Mathf.FloorToInt(clock), m = Mathf.FloorToInt((clock - h) * 6f) * 10;
            dayText.text = $"Gün {d.day}  ·  {Mathf.Min(h, 23):00}:{m:00}";
            levelText.text = $"{Store.LevelNames[d.level]}  ·  İtibar {d.rep.ToString("0.0", TR)}";
            goalText.text = goal;
        }

        public void Prompt(string s)
        {
            bool on = !string.IsNullOrEmpty(s);
            if (promptBg.gameObject.activeSelf != on) promptBg.gameObject.SetActive(on);
            if (!on || promptText.text == s) return;
            promptText.text = s;
            promptBg.rectTransform.sizeDelta = new Vector2(promptText.preferredWidth + 60f, 58f);
        }

        // ---------- Dünya üstü öğeler ----------
        public Marker Track(Transform t, float height)
        {
            var m = new Marker { target = t, height = height };
            m.root = Rect(world, "Marker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(10, 10));
            var bb = Rect(m.root, "Bubble", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 26), new Vector2(200, 44));
            m.bubbleBg = Img(bb, new Color(1f, 0.98f, 0.94f, 0.95f));
            m.bubble = Txt(bb, "", 21, Art.Hex("#1b1b1b"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 40), TextAnchor.MiddleCenter, true);
            m.bubble.horizontalOverflow = HorizontalWrapMode.Overflow;
            m.bubble.GetComponent<Shadow>().enabled = false;
            bb.gameObject.SetActive(false);
            var bar = Rect(m.root, "Bar", new Vector2(0.5f, 0f), new Vector2(0.5f, 0.5f), new Vector2(0, 8), new Vector2(70, 10));
            Img(bar, new Color(0, 0, 0, 0.7f));
            var fill = Stretch(bar, "Fill");
            fill.offsetMin = new Vector2(2, 2);
            fill.offsetMax = new Vector2(-2, -2);
            m.barFill = Img(fill, Green);
            m.barFill.sprite = null;
            m.bar = bar.gameObject;
            bar.gameObject.SetActive(false);
            m.icon = Txt(m.root, "", 34, Red, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0, 74), new Vector2(200, 44), TextAnchor.MiddleCenter, true);
            m.icon.gameObject.AddComponent<Outline>().effectColor = Color.black;
            markers.Add(m);
            return m;
        }

        public void Float(Vector3 pos, string s, Color c, float scale = 1f)
        {
            var t = Txt(world, s, Mathf.RoundToInt(30 * scale), c, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(400, 60), TextAnchor.MiddleCenter, true);
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            floats.Add(new Floater { rt = t.rectTransform, tx = t, pos = pos, life = 1.3f, c = c });
        }

        public void Toast(string s, Color c)
        {
            var r = Rect(toastLayer, "Toast", new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -140), new Vector2(560, 46));
            Img(r, new Color(0.07f, 0.06f, 0.1f, 0.92f));
            var bar = Rect(r, "Accent", new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(8, 0), new Vector2(6, 30));
            Img(bar, c);
            var t = Txt(r, s, 21, Color.white, new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(520, 40), TextAnchor.MiddleLeft);
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            r.sizeDelta = new Vector2(Mathf.Clamp(t.preferredWidth + 48f, 260f, 900f), 46f);
            toasts.Insert(0, new ToastItem { rt = r, cg = r.gameObject.AddComponent<CanvasGroup>() });
            while (toasts.Count > 6)
            {
                Destroy(toasts[^1].rt.gameObject);
                toasts.RemoveAt(toasts.Count - 1);
            }
        }

        bool ToCanvas(Vector3 worldPos, out Vector2 lp)
        {
            lp = default;
            var cam = Camera.main;
            if (!cam) return false;
            var sp = cam.WorldToScreenPoint(worldPos);
            if (sp.z < 0) return false;
            return RectTransformUtility.ScreenPointToLocalPointInRectangle(root, sp, null, out lp);
        }

        void LateUpdate()
        {
            float dt = Time.unscaledDeltaTime;
            for (int i = markers.Count - 1; i >= 0; i--)
            {
                var m = markers[i];
                if (!m.target || !m.root) { markers.RemoveAt(i); if (m.root) Destroy(m.root.gameObject); continue; }
                bool vis = ToCanvas(m.target.position + Vector3.up * m.height, out var lp);
                m.root.gameObject.SetActive(vis);
                if (!vis) continue;
                m.root.anchoredPosition = lp;
                bool say = Time.time < m.sayUntil;
                if (m.bubbleBg.gameObject.activeSelf != say) m.bubbleBg.gameObject.SetActive(say);
            }
            for (int i = floats.Count - 1; i >= 0; i--)
            {
                var f = floats[i];
                f.t += dt;
                if (f.t >= f.life) { Destroy(f.rt.gameObject); floats.RemoveAt(i); continue; }
                f.pos += Vector3.up * dt * 0.9f;
                if (ToCanvas(f.pos, out var lp)) f.rt.anchoredPosition = lp;
                float k = f.t / f.life;
                f.tx.color = new Color(f.c.r, f.c.g, f.c.b, 1f - k * k);
                f.rt.localScale = Vector3.one * (k < 0.12f ? Mathf.Lerp(0.4f, 1.15f, k / 0.12f) : Mathf.Lerp(1.15f, 1f, (k - 0.12f) * 3f));
            }
            float y = -140f;
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var t = toasts[i];
                t.t += dt;
                if (t.t > 4.5f) { Destroy(t.rt.gameObject); toasts.RemoveAt(i); }
            }
            foreach (var t in toasts)
            {
                t.cg.alpha = Mathf.Clamp01(Mathf.Min(t.t * 5f, (4.5f - t.t) * 2f));
                var p = t.rt.anchoredPosition;
                t.rt.anchoredPosition = new Vector2(Mathf.Lerp(p.x, -24f + (1f - Mathf.Clamp01(t.t * 4f)) * 80f, 0.5f), Mathf.Lerp(p.y, y, dt * 12f));
                y -= 54f;
            }
        }

        // ---------- Pencereler ----------
        public void CloseModal()
        {
            if (modal) Destroy(modal);
            modal = null;
        }

        RectTransform Modal(Vector2 size, float dim = 0.6f)
        {
            CloseModal();
            var bg = Stretch(modalLayer, "Modal");
            Img(bg, new Color(0, 0, 0, dim)).sprite = null;
            modal = bg.gameObject;
            var card = Rect(bg, "Card", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
            Img(card, PanelCol);
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 0.31f, 0.64f, 0.5f);
            outline.effectDistance = new Vector2(2, -2);
            return card;
        }

        static readonly Vector2 Top = new(0.5f, 1f);

        public void ShowTitle(bool canContinue, int day, Action onNew, Action onContinue)
        {
            var c = Modal(new Vector2(980, 700), 0.25f);
            Txt(c, "PENA MÜZİK", 104, Pink, Top, Top, new Vector2(0, -40), new Vector2(940, 130), TextAnchor.MiddleCenter, true)
                .gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0, 0.1f, 1f);
            Txt(c, "Müzik Mağazası İşletme Oyunu", 32, Teal, Top, Top, new Vector2(0, -168), new Vector2(900, 44), TextAnchor.MiddleCenter, true);
            Txt(c, "Gitarları sergile, müşterilerin denemesini dinle, kasada satışı kapat.\nTers müşterileri tokatlayıp kapı dışarı et, hırsızları yakala\nve garaj dükkânını şehrin efsane müzik mağazasına dönüştür!",
                24, Color.white, Top, Top, new Vector2(0, -232), new Vector2(860, 120));
            float y = canContinue ? -40f : -70f;
            if (canContinue) Btn(c, $"Devam Et  ·  Gün {day}", new Vector2(0, y), new Vector2(420, 70), Art.Hex("#1f8f7e"), onContinue, 28);
            Btn(c, "Yeni Oyun", new Vector2(0, y - 90f), new Vector2(420, 70), Art.Hex("#c2185b"), onNew, 28);
            Txt(c, "WASD yürü · E satış / tavsiye / stok · F tokat · Q gitar türü · Esc duraklat",
                19, new Color(1, 1, 1, 0.6f), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(900, 30));
        }

        public void ShowSummary(int day, DayStats s, int rent, int wages, float repFrom, float repTo, int money, Action next)
        {
            var c = Modal(new Vector2(760, 760));
            Txt(c, $"{day}. GÜN KAPANDI", 52, Pink, Top, Top, new Vector2(0, -28), new Vector2(700, 70), TextAnchor.MiddleCenter, true);
            int net = s.revenue - s.stockCost - rent - wages;
            var rows = new List<(string, string, Color)>
            {
                ("Satılan gitar", s.sales.ToString(), Color.white),
                ("Ciro", "+" + Money(s.revenue), Green),
                ("Stok gideri", Neg(s.stockCost), Red),
                ("Kira", Neg(rent), Red),
                ("Maaşlar", Neg(wages), Red),
                ("Net kâr", (net >= 0 ? "+" : "") + Money(net), net >= 0 ? Green : Red),
                ("Kovulan ters müşteri", s.kicked.ToString(), Yellow),
                ("Yakalanan / kaçan hırsız", $"{s.caught} / {s.stolen}", Yellow),
                ("Sinirlenip giden müşteri", s.angry.ToString(), s.angry > 0 ? Red : Color.white),
                ("Dövülen masum müşteri", s.innocent.ToString(), s.innocent > 0 ? Red : Color.white),
                ("İtibar", $"{repFrom.ToString("0.0", TR)}  →  {repTo.ToString("0.0", TR)}", repTo >= repFrom ? Green : Red),
                ("Kasa", Money(money), money >= 0 ? Yellow : Red),
            };
            for (int i = 0; i < rows.Count; i++)
            {
                float y = -120 - i * 44;
                Txt(c, rows[i].Item1, 24, new Color(1, 1, 1, 0.85f), Top, Top, new Vector2(-150, y), new Vector2(380, 40), TextAnchor.MiddleLeft);
                Txt(c, rows[i].Item2, 24, rows[i].Item3, Top, Top, new Vector2(170, y), new Vector2(260, 40), TextAnchor.MiddleRight, true);
            }
            if (money < 0)
                Txt(c, "Kasa ekside! -500 TL'nin altına düşersen iflas edersin.", 20, Red, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 104), new Vector2(700, 30));
            Btn(c, "Mağaza Yönetimi  »", new Vector2(0, 50), new Vector2(420, 66), Art.Hex("#c2185b"), next, 28, true, new Vector2(0.5f, 0));
        }

        public void ShowShop(int day, int money, List<Upgrade> ups, Action<Upgrade> buy, Action open)
        {
            var c = Modal(new Vector2(1760, 960), 0.7f);
            Txt(c, "MAĞAZA YÖNETİMİ", 46, Pink, new Vector2(0, 1), new Vector2(0, 1), new Vector2(40, -24), new Vector2(800, 60), TextAnchor.MiddleLeft, true);
            Txt(c, $"Kasa: {Money(money)}", 36, Yellow, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -24), new Vector2(600, 60), TextAnchor.MiddleRight, true);
            const int cols = 4;
            Vector2 cs = new(410, 172);
            for (int i = 0; i < ups.Count; i++)
            {
                var u = ups[i];
                int cx = i % cols, cy = i / cols;
                var card = Rect(c, "Card", new Vector2(0, 1), new Vector2(0, 1), new Vector2(40 + cx * (cs.x + 14), -104 - cy * (cs.y + 12)), cs);
                Img(card, u.done ? new Color(0.1f, 0.2f, 0.17f, 1f) : CardCol);
                Txt(card, u.name, 24, u.done ? Teal : Color.white, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(380, 32), TextAnchor.MiddleLeft, true);
                Txt(card, u.desc, 17, new Color(1, 1, 1, 0.75f), new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -44), new Vector2(380, 70), TextAnchor.UpperLeft);
                Txt(card, u.locked ?? u.status ?? "", 17, u.locked != null ? Red : Teal, new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 12), new Vector2(220, 40), TextAnchor.MiddleLeft);
                if (u.done) Txt(card, "TAMAM", 20, Teal, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 12), new Vector2(160, 40), TextAnchor.MiddleRight, true);
                else
                {
                    bool can = u.locked == null && money >= u.cost;
                    Btn(card, Money(u.cost), new Vector2(-96, 32), new Vector2(170, 46), can ? Art.Hex("#1f8f7e") : Art.Hex("#444444"), () => buy(u), 22, can, new Vector2(1, 0));
                }
            }
            Btn(c, $"Dükkânı Aç  ·  {day}. Gün  »", new Vector2(0, 54), new Vector2(520, 72), Art.Hex("#c2185b"), open, 30, true, new Vector2(0.5f, 0));
        }

        public void ShowPause(Action resume, Action menu)
        {
            var c = Modal(new Vector2(640, 520));
            Txt(c, "DURAKLATILDI", 52, Pink, Top, Top, new Vector2(0, -36), new Vector2(600, 70), TextAnchor.MiddleCenter, true);
            Txt(c, "Müşterilere E ile tavsiye ver, kasada E ile satış yap.\nBoş standları E ile stokla, Q ile gitar türünü değiştir.\nBoş deneme köşesinde E ile demo solo çal!\nKırmızı !! ters müşteri, sarı ! hırsız: F ile tokatla.\nMasumlara dokunma!",
                21, Color.white, Top, Top, new Vector2(0, -120), new Vector2(580, 150));
            Btn(c, "Devam", new Vector2(0, -320), new Vector2(360, 64), Art.Hex("#1f8f7e"), resume, 28, true, Top);
            Btn(c, "Ana Menü", new Vector2(0, -400), new Vector2(360, 64), Art.Hex("#444444"), menu, 24, true, Top);
        }

        public void ShowMessage(string title, string body, Color tc, string button, Action onClick)
        {
            var c = Modal(new Vector2(860, 520));
            Txt(c, title, 60, tc, Top, Top, new Vector2(0, -40), new Vector2(820, 80), TextAnchor.MiddleCenter, true)
                .gameObject.AddComponent<Outline>().effectColor = Color.black;
            Txt(c, body, 24, Color.white, Top, Top, new Vector2(0, -150), new Vector2(760, 220));
            Btn(c, button, new Vector2(0, 60), new Vector2(420, 70), Art.Hex("#c2185b"), onClick, 28, true, new Vector2(0.5f, 0));
        }
    }
}

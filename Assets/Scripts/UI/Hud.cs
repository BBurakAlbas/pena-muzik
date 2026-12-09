using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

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
            if (root) Object.Destroy(root.gameObject);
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

    // Arayüz sahnede durur (HUD objesi): üst bilgi, başlık, gün sonu, mağaza, duraklatma ve mesaj pencereleri.
    // Oyun sırasında yalnızca içerikleri doldurulur; balon/bildirim gibi geçici öğeler koddan üretilir.
    public class Hud : MonoBehaviour
    {
        public static Hud I;
        public static readonly Color Red = Art.Hex("#ff5d5d"), Green = Art.Hex("#7CFC9A"), Yellow = Art.Hex("#ffd166"),
            Note = Art.Hex("#d0bfff"), Teal = Art.Hex("#38e1c6"), Pink = Art.Hex("#ff4fa3"),
            PanelCol = new(0.07f, 0.06f, 0.1f, 0.9f), CardCol = new(0.13f, 0.11f, 0.18f, 1f);
        static readonly Color DoneCol = new(0.1f, 0.2f, 0.17f, 1f), OffCol = Art.Hex("#444444");
        public static readonly CultureInfo TR = new("tr-TR");
        static readonly Vector2 C = new(0.5f, 0.5f), Top = new(0.5f, 1f), TL = new(0, 1), TRt = new(1, 1), BL = Vector2.zero, BR = new(1, 0), Bottom = new(0.5f, 0);

        [Header("Sprite'lar")]
        [SerializeField] Sprite rounded;
        [SerializeField] Sprite circle;
        [SerializeField] Sprite star;
        [Header("Katmanlar")]
        [SerializeField] RectTransform world;
        [SerializeField] RectTransform hud;
        [SerializeField] RectTransform toastLayer;
        [Header("Üst bilgi")]
        [SerializeField] Text money;
        [SerializeField] Text dayText, levelText, goalText, promptText;
        [SerializeField] Image promptBg;
        [SerializeField] Image[] stars = new Image[5];
        [Header("Pencereler")]
        [SerializeField] GameObject titlePanel;
        [SerializeField] GameObject summaryPanel, shopPanel, pausePanel, messagePanel;
        [SerializeField] Button titleContinue, titleNew, summaryNext, shopOpen, pauseResume, pauseMenu, messageButton;
        [SerializeField] Text summaryTitle, summaryWarning, shopMoney, messageTitle, messageBody;
        [SerializeField] RectTransform summaryRows, shopGrid;
        [SerializeField] GameObject rowTemplate, cardTemplate;

        public readonly List<Marker> markers = new();
        RectTransform root;

        class Floater { public RectTransform rt; public Text tx; public Vector3 pos; public float t, life; public Color c; }
        class ToastItem { public RectTransform rt; public CanvasGroup cg; public float t; }
        readonly List<Floater> floats = new();
        readonly List<ToastItem> toasts = new();

        public static string Money(int v) => v.ToString("N0", TR) + " TL";
        static string Neg(int v) => v == 0 ? Money(0) : v > 0 ? "-" + Money(v) : "+" + Money(-v);

        void Awake()
        {
            I = this;
            root = (RectTransform)transform;
            Art.SetSprites(rounded, circle, star);
            if (rowTemplate) rowTemplate.SetActive(false);
            if (cardTemplate) cardTemplate.SetActive(false);
            CloseModal();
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
            var r = Rect(parent, name, Vector2.zero, C, Vector2.zero, Vector2.zero);
            r.anchorMin = Vector2.zero;
            r.anchorMax = Vector2.one;
            return r;
        }

        public static Image Img(RectTransform r, Color c, Sprite s = null)
        {
            var i = r.gameObject.AddComponent<Image>();
            i.sprite = s ? s : Art.Rounded;
            i.type = s ? Image.Type.Simple : Image.Type.Sliced;
            i.color = c;
            return i;
        }

        public static Text Txt(Transform parent, string s, int size, Color c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 box, TextAnchor align = TextAnchor.MiddleCenter, bool bold = false, string name = "Text")
        {
            var r = Rect(parent, name, anchor, pivot, pos, box);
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

        public static Button Btn(Transform parent, string label, Vector2 pos, Vector2 size, Color bg, int fs = 26, Vector2? anchor = null, string name = "Button")
        {
            var a = anchor ?? C;
            var r = Rect(parent, name, a, C, pos, size);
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
            Txt(r, label, fs, Color.white, C, C, Vector2.zero, size - new Vector2(16, 4), TextAnchor.MiddleCenter, true, "Label");
            return b;
        }

        static void Hook(Button b, Action a)
        {
            b.onClick.RemoveAllListeners();
            b.onClick.AddListener(() => { Sfx.Play(Sfx.Click); a?.Invoke(); });
        }

        static Text Label(Button b) => b.GetComponentInChildren<Text>(true);
        static Text T(GameObject g, string child) => g.transform.Find(child).GetComponent<Text>();

        static void ClearClones(Transform parent, GameObject template)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var c = parent.GetChild(i).gameObject;
                if (c == template) continue;
                c.SetActive(false);
                Destroy(c);
            }
        }

        // ---------- Editör: sahnedeki arayüzü kur ----------
        public static Hud Create()
        {
            var go = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var cv = go.GetComponent<Canvas>();
            cv.renderMode = RenderMode.ScreenSpaceOverlay;
            cv.sortingOrder = 10;
            var sc = go.GetComponent<CanvasScaler>();
            sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sc.referenceResolution = new Vector2(1920, 1080);
            sc.matchWidthOrHeight = 0.5f;
            var h = go.AddComponent<Hud>();
            h.Build();
            return h;
        }

        void Build()
        {
            root = (RectTransform)transform;
            rounded = Art.Rounded;
            circle = Art.Circle;
            star = Art.Star;
            world = Stretch(root, "Dünya Üstü");
            hud = Stretch(root, "Üst Bilgi");
            toastLayer = Stretch(root, "Bildirimler");
            var modal = Stretch(root, "Pencereler");

            var tl = Rect(hud, "Durum Paneli", TL, TL, new Vector2(24, -24), new Vector2(440, 158));
            Img(tl, PanelCol);
            money = Txt(tl, "400 TL", 46, Yellow, TL, TL, new Vector2(24, -12), new Vector2(400, 60), TextAnchor.MiddleLeft, true, "Para");
            for (int i = 0; i < 5; i++)
            {
                var sr = Rect(tl, "Yıldız " + (i + 1), TL, TL, new Vector2(22 + i * 36, -76), new Vector2(32, 32));
                Img(sr, new Color(1, 1, 1, 0.15f), star);
                stars[i] = Img(Stretch(sr, "Dolgu"), Yellow, star);
                stars[i].type = Image.Type.Filled;
                stars[i].fillMethod = Image.FillMethod.Horizontal;
                stars[i].fillAmount = i < 1 ? 1f : i == 1 ? 0.5f : 0f;
            }
            dayText = Txt(tl, "Gün 1  ·  09:00", 24, Color.white, TL, TL, new Vector2(214, -74), new Vector2(210, 36), TextAnchor.MiddleRight, true, "Gün");
            levelText = Txt(tl, "Garaj Dükkânı  ·  İtibar 1,5", 19, Teal, TL, TL, new Vector2(24, -116), new Vector2(400, 30), TextAnchor.MiddleLeft, false, "Seviye");

            var gp = Rect(hud, "Hedef Paneli", TRt, TRt, new Vector2(-24, -24), new Vector2(470, 100));
            Img(gp, PanelCol);
            Txt(gp, "HEDEF", 18, Pink, TL, TL, new Vector2(20, -10), new Vector2(200, 24), TextAnchor.MiddleLeft, true, "Başlık");
            goalText = Txt(gp, "İlk gitarını sat", 22, Color.white, TL, TL, new Vector2(20, -36), new Vector2(430, 56), TextAnchor.UpperLeft, false, "Hedef");

            var pr = Rect(hud, "Etkileşim", Bottom, Bottom, new Vector2(0, 46), new Vector2(400, 58));
            promptBg = Img(pr, new Color(0.07f, 0.06f, 0.1f, 0.92f));
            promptText = Txt(pr, "[E] Satış yap", 26, Color.white, C, C, Vector2.zero, new Vector2(1200, 50), TextAnchor.MiddleCenter, true, "Metin");
            promptText.horizontalOverflow = HorizontalWrapMode.Overflow;
            pr.gameObject.SetActive(false);

            Txt(hud, "WASD: Yürü  ·  Shift: Koş  ·  E: Etkileşim  ·  F / Boşluk: Tokat  ·  Q: Gitar türü  ·  Tekerlek: Zoom  ·  Esc: Duraklat",
                18, new Color(1, 1, 1, 0.55f), BL, BL, new Vector2(24, 14), new Vector2(1300, 30), TextAnchor.MiddleLeft, false, "Kontroller");

            BuildTitle(modal);
            BuildSummary(modal);
            BuildShop(modal);
            BuildPause(modal);
            BuildMessage(modal);
        }

        static RectTransform Panel(Transform parent, string name, Vector2 size, float dim, out GameObject panel)
        {
            var bg = Stretch(parent, name);
            var dimImg = Img(bg, new Color(0, 0, 0, dim));
            dimImg.sprite = null;
            panel = bg.gameObject;
            var card = Rect(bg, "Kart", C, C, Vector2.zero, size);
            Img(card, PanelCol);
            var outline = card.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(1f, 0.31f, 0.64f, 0.5f);
            outline.effectDistance = new Vector2(2, -2);
            panel.SetActive(false);
            return card;
        }

        void BuildTitle(Transform layer)
        {
            var c = Panel(layer, "Başlık Ekranı", new Vector2(980, 700), 0.25f, out titlePanel);
            Txt(c, "PENA MÜZİK", 104, Pink, Top, Top, new Vector2(0, -40), new Vector2(940, 130), TextAnchor.MiddleCenter, true, "Oyun Adı")
                .gameObject.AddComponent<Outline>().effectColor = new Color(0.2f, 0, 0.1f, 1f);
            Txt(c, "Müzik Mağazası İşletme Oyunu", 32, Teal, Top, Top, new Vector2(0, -168), new Vector2(900, 44), TextAnchor.MiddleCenter, true, "Alt Başlık");
            Txt(c, "Gitarları sergile, müşterilerin denemesini dinle, kasada satışı kapat.\nTers müşterileri tokatlayıp kapı dışarı et, hırsızları yakala\nve garaj dükkânını şehrin efsane müzik mağazasına dönüştür!",
                24, Color.white, Top, Top, new Vector2(0, -232), new Vector2(860, 120), TextAnchor.MiddleCenter, false, "Tanıtım");
            titleContinue = Btn(c, "Devam Et", new Vector2(0, -40), new Vector2(420, 70), Art.Hex("#1f8f7e"), 28, null, "Devam Et");
            titleNew = Btn(c, "Yeni Oyun", new Vector2(0, -130), new Vector2(420, 70), Art.Hex("#c2185b"), 28, null, "Yeni Oyun");
            Txt(c, "WASD yürü · E satış / tavsiye / stok / demo · F tokat · Q gitar türü · Esc duraklat",
                19, new Color(1, 1, 1, 0.6f), Bottom, Bottom, new Vector2(0, 26), new Vector2(900, 30), TextAnchor.MiddleCenter, false, "Kontroller");
        }

        void BuildSummary(Transform layer)
        {
            var c = Panel(layer, "Gün Sonu", new Vector2(760, 760), 0.6f, out summaryPanel);
            summaryTitle = Txt(c, "1. GÜN KAPANDI", 52, Pink, Top, Top, new Vector2(0, -28), new Vector2(700, 70), TextAnchor.MiddleCenter, true, "Başlık");
            summaryRows = Rect(c, "Satırlar", Top, Top, new Vector2(0, -100), new Vector2(640, 540));
            var vl = summaryRows.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = 4;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            vl.childForceExpandWidth = true;
            vl.childForceExpandHeight = false;
            var row = Rect(summaryRows, "Satır Şablonu", Top, Top, Vector2.zero, new Vector2(640, 40));
            Txt(row, "Etiket", 24, new Color(1, 1, 1, 0.85f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(400, 40), TextAnchor.MiddleLeft, false, "Etiket");
            Txt(row, "Değer", 24, Color.white, new Vector2(1, 0.5f), new Vector2(1, 0.5f), Vector2.zero, new Vector2(300, 40), TextAnchor.MiddleRight, true, "Değer");
            row.gameObject.SetActive(false);
            rowTemplate = row.gameObject;
            summaryWarning = Txt(c, "Kasa ekside! -500 TL'nin altına düşersen iflas edersin.", 20, Red, Bottom, Bottom, new Vector2(0, 104), new Vector2(700, 30), TextAnchor.MiddleCenter, false, "Uyarı");
            summaryNext = Btn(c, "Mağaza Yönetimi  »", new Vector2(0, 50), new Vector2(420, 66), Art.Hex("#c2185b"), 28, Bottom, "Mağaza Yönetimi");
        }

        void BuildShop(Transform layer)
        {
            var c = Panel(layer, "Mağaza Yönetimi", new Vector2(1760, 960), 0.7f, out shopPanel);
            Txt(c, "MAĞAZA YÖNETİMİ", 46, Pink, TL, TL, new Vector2(40, -24), new Vector2(800, 60), TextAnchor.MiddleLeft, true, "Başlık");
            shopMoney = Txt(c, "Kasa: 0 TL", 36, Yellow, TRt, TRt, new Vector2(-40, -24), new Vector2(600, 60), TextAnchor.MiddleRight, true, "Kasa");
            shopGrid = Rect(c, "Kartlar", TL, TL, new Vector2(40, -104), new Vector2(1680, 740));
            var grid = shopGrid.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(410, 172);
            grid.spacing = new Vector2(14, 12);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 4;
            var card = Rect(shopGrid, "Kart Şablonu", TL, TL, Vector2.zero, new Vector2(410, 172));
            Img(card, CardCol);
            Txt(card, "Yükseltme", 24, Color.white, TL, TL, new Vector2(16, -10), new Vector2(380, 32), TextAnchor.MiddleLeft, true, "Ad");
            Txt(card, "Açıklama", 17, new Color(1, 1, 1, 0.75f), TL, TL, new Vector2(16, -44), new Vector2(380, 70), TextAnchor.UpperLeft, false, "Açıklama");
            Txt(card, "Durum", 17, Teal, BL, BL, new Vector2(16, 12), new Vector2(220, 40), TextAnchor.MiddleLeft, false, "Durum");
            Txt(card, "TAMAM", 20, Teal, BR, BR, new Vector2(-16, 12), new Vector2(160, 40), TextAnchor.MiddleRight, true, "Tamam");
            Btn(card, "0 TL", new Vector2(-96, 32), new Vector2(170, 46), Art.Hex("#1f8f7e"), 22, BR, "Satın Al");
            card.gameObject.SetActive(false);
            cardTemplate = card.gameObject;
            shopOpen = Btn(c, "Dükkânı Aç  »", new Vector2(0, 54), new Vector2(520, 72), Art.Hex("#c2185b"), 30, Bottom, "Dükkânı Aç");
        }

        void BuildPause(Transform layer)
        {
            var c = Panel(layer, "Duraklatma", new Vector2(640, 520), 0.6f, out pausePanel);
            Txt(c, "DURAKLATILDI", 52, Pink, Top, Top, new Vector2(0, -36), new Vector2(600, 70), TextAnchor.MiddleCenter, true, "Başlık");
            Txt(c, "Müşterilere E ile tavsiye ver, kasada E ile satış yap.\nBoş standları E ile stokla, Q ile gitar türünü değiştir.\nBoş deneme köşesinde E ile demo solo çal!\nKırmızı !! ters müşteri, sarı ! hırsız: F ile tokatla.\nMasumlara dokunma!",
                21, Color.white, Top, Top, new Vector2(0, -120), new Vector2(580, 150), TextAnchor.MiddleCenter, false, "Yardım");
            pauseResume = Btn(c, "Devam", new Vector2(0, -320), new Vector2(360, 64), Art.Hex("#1f8f7e"), 28, Top, "Devam");
            pauseMenu = Btn(c, "Ana Menü", new Vector2(0, -400), new Vector2(360, 64), OffCol, 24, Top, "Ana Menü");
        }

        void BuildMessage(Transform layer)
        {
            var c = Panel(layer, "Mesaj", new Vector2(860, 520), 0.6f, out messagePanel);
            messageTitle = Txt(c, "BAŞLIK", 60, Yellow, Top, Top, new Vector2(0, -40), new Vector2(820, 80), TextAnchor.MiddleCenter, true, "Başlık");
            messageTitle.gameObject.AddComponent<Outline>().effectColor = Color.black;
            messageBody = Txt(c, "", 24, Color.white, Top, Top, new Vector2(0, -150), new Vector2(760, 220), TextAnchor.MiddleCenter, false, "Metin");
            messageButton = Btn(c, "Tamam", new Vector2(0, 60), new Vector2(420, 70), Art.Hex("#c2185b"), 28, Bottom, "Düğme");
        }

        // ---------- Oyun sırası ----------
        public void ShowHud(bool on) => hud.gameObject.SetActive(on);

        public void Refresh(SaveData d, float clock, string goal, string levelName)
        {
            money.text = Money(d.money);
            money.color = d.money < 0 ? Red : Yellow;
            for (int i = 0; i < stars.Length; i++) stars[i].fillAmount = Mathf.Clamp01(d.rep - i);
            int h = Mathf.FloorToInt(clock), m = Mathf.FloorToInt((clock - h) * 6f) * 10;
            dayText.text = $"Gün {d.day}  ·  {Mathf.Min(h, 23):00}:{m:00}";
            levelText.text = $"{levelName}  ·  İtibar {d.rep.ToString("0.0", TR)}";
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

        public Marker Track(Transform t, float height)
        {
            var m = new Marker { target = t, height = height };
            m.root = Rect(world, "Marker", C, Bottom, Vector2.zero, new Vector2(10, 10));
            var bb = Rect(m.root, "Bubble", Bottom, Bottom, new Vector2(0, 26), new Vector2(200, 44));
            m.bubbleBg = Img(bb, new Color(1f, 0.98f, 0.94f, 0.95f));
            m.bubble = Txt(bb, "", 21, Art.Hex("#1b1b1b"), C, C, Vector2.zero, new Vector2(400, 40), TextAnchor.MiddleCenter, true);
            m.bubble.horizontalOverflow = HorizontalWrapMode.Overflow;
            m.bubble.GetComponent<Shadow>().enabled = false;
            bb.gameObject.SetActive(false);
            var bar = Rect(m.root, "Bar", Bottom, C, new Vector2(0, 8), new Vector2(70, 10));
            Img(bar, new Color(0, 0, 0, 0.7f));
            var fill = Stretch(bar, "Fill");
            fill.offsetMin = new Vector2(2, 2);
            fill.offsetMax = new Vector2(-2, -2);
            m.barFill = Img(fill, Green);
            m.barFill.sprite = null;
            m.bar = bar.gameObject;
            bar.gameObject.SetActive(false);
            m.icon = Txt(m.root, "", 34, Red, Bottom, Bottom, new Vector2(0, 74), new Vector2(200, 44), TextAnchor.MiddleCenter, true);
            m.icon.gameObject.AddComponent<Outline>().effectColor = Color.black;
            markers.Add(m);
            return m;
        }

        public void Float(Vector3 pos, string s, Color c, float scale = 1f)
        {
            var t = Txt(world, s, Mathf.RoundToInt(30 * scale), c, C, C, Vector2.zero, new Vector2(400, 60), TextAnchor.MiddleCenter, true);
            t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.8f);
            floats.Add(new Floater { rt = t.rectTransform, tx = t, pos = pos, life = 1.3f, c = c });
        }

        public void Toast(string s, Color c)
        {
            var r = Rect(toastLayer, "Toast", TRt, TRt, new Vector2(-24, -140), new Vector2(560, 46));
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
                bool vis = ToCanvas(m.target.position + Vector3.up * m.height, out var lp) && m.target.gameObject.activeInHierarchy;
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
            for (int i = toasts.Count - 1; i >= 0; i--)
            {
                var t = toasts[i];
                t.t += dt;
                if (t.t > 4.5f) { Destroy(t.rt.gameObject); toasts.RemoveAt(i); }
            }
            float y = -140f;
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
            foreach (var p in new[] { titlePanel, summaryPanel, shopPanel, pausePanel, messagePanel })
                if (p) p.SetActive(false);
        }

        public void ShowTitle(bool canContinue, int day, Action onNew, Action onContinue)
        {
            CloseModal();
            titleContinue.gameObject.SetActive(canContinue);
            Label(titleContinue).text = $"Devam Et  ·  Gün {day}";
            Hook(titleContinue, onContinue);
            Hook(titleNew, onNew);
            titlePanel.SetActive(true);
        }

        public void ShowSummary(int day, DayStats s, int rent, int wages, float repFrom, float repTo, int money, Action next)
        {
            CloseModal();
            summaryTitle.text = $"{day}. GÜN KAPANDI";
            int net = s.revenue - s.stockCost - rent - wages;
            var rows = new List<(string, string, Color)>
            {
                ("Satılan gitar", s.sales.ToString(), Color.white),
                ("Ciro", "+" + Money(s.revenue), Green),
                ("Stok gideri", Neg(s.stockCost), s.stockCost > 0 ? Red : s.stockCost < 0 ? Green : Color.white),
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
            ClearClones(summaryRows, rowTemplate);
            foreach (var (label, value, color) in rows)
            {
                var r = Instantiate(rowTemplate, summaryRows);
                r.name = label;
                r.SetActive(true);
                T(r, "Etiket").text = label;
                var v = T(r, "Değer");
                v.text = value;
                v.color = color;
            }
            summaryWarning.gameObject.SetActive(money < 0);
            Hook(summaryNext, next);
            summaryPanel.SetActive(true);
        }

        public void ShowShop(int day, int money, List<Upgrade> ups, Action<Upgrade> buy, Action open)
        {
            CloseModal();
            shopMoney.text = $"Kasa: {Money(money)}";
            ClearClones(shopGrid, cardTemplate);
            var cardCol = cardTemplate.GetComponent<Image>().color;
            var buyTemplate = cardTemplate.transform.Find("Satın Al").GetComponent<Button>();
            var buyCol = buyTemplate.targetGraphic.color;
            foreach (var u in ups)
            {
                var c = Instantiate(cardTemplate, shopGrid);
                c.name = u.name;
                c.SetActive(true);
                c.GetComponent<Image>().color = u.done ? DoneCol : cardCol;
                var nm = T(c, "Ad");
                nm.text = u.name;
                nm.color = u.done ? Teal : Color.white;
                T(c, "Açıklama").text = u.desc;
                var st = T(c, "Durum");
                st.text = u.locked ?? u.status ?? "";
                st.color = u.locked != null ? Red : Teal;
                c.transform.Find("Tamam").gameObject.SetActive(u.done);
                var b = c.transform.Find("Satın Al").GetComponent<Button>();
                b.gameObject.SetActive(!u.done);
                bool can = u.locked == null && money >= u.cost;
                b.interactable = can;
                b.targetGraphic.color = can ? buyCol : OffCol;
                Label(b).text = Money(u.cost);
                var up = u;
                Hook(b, () => buy(up));
            }
            Label(shopOpen).text = $"Dükkânı Aç  ·  {day}. Gün  »";
            Hook(shopOpen, open);
            shopPanel.SetActive(true);
        }

        public void ShowPause(Action resume, Action menu)
        {
            CloseModal();
            Hook(pauseResume, resume);
            Hook(pauseMenu, menu);
            pausePanel.SetActive(true);
        }

        public void ShowMessage(string title, string body, Color tc, string button, Action onClick)
        {
            CloseModal();
            messageTitle.text = title;
            messageTitle.color = tc;
            messageBody.text = body;
            Label(messageButton).text = button;
            Hook(messageButton, onClick);
            messagePanel.SetActive(true);
        }
    }
}

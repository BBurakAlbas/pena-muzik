using System.Collections.Generic;
using Riff;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// PENA MÜZİK sahnesini, prefab'ları ve malzemeleri kurar. Sonuç tamamen düzenlenebilir sahne objeleridir:
// kamera, ışık, arayüz, 4 mağaza seviyesi, oyuncu ve çalışanlar Hierarchy'de durur.
public static class SceneBuilder
{
    const string ScenePath = "Assets/Scenes/MusicStore.unity";
    const string PrefabDir = "Assets/Prefabs";
    const string ProfilePath = "Assets/Settings/PenaPostFX.asset";
    static readonly Vector2[] Sizes = { new(12, 9), new(16, 11), new(20, 13), new(24, 15) };
    static readonly int[] StandCap = { 4, 8, 12, 18 };
    static readonly int[] BoothCap = { 1, 2, 2, 3 };
    static readonly string[] Names = { "Garaj Dükkânı", "Mahalle Mağazası", "Müzik Merkezi", "Mega Mağaza" };
    static readonly string[] Accents = { "#ff4fa3", "#38e1c6", "#ffbe0b" };
    static readonly Dictionary<string, GameObject> prefabs = new();

    [MenuItem("PENA MÜZİK/Sahneyi Yeniden Oluştur")]
    static void Menu()
    {
        if (!EditorUtility.DisplayDialog("PENA MÜZİK",
                "MusicStore sahnesi, prefab'lar ve malzemeler baştan oluşturulacak.\nSahnede elle yaptığın değişiklikler kaybolur.", "Oluştur", "Vazgeç"))
            return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Debug.Log(Build());
    }

    public static string Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return "Play modundayken sahne kurulamaz.";
        var scene = System.IO.File.Exists(ScenePath)
            ? EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single)
            : EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        foreach (var go in scene.GetRootGameObjects()) Object.DestroyImmediate(go);
        prefabs.Clear();
        Art.ClearCache();
        try
        {
            var catalog = Guitars.Defaults();
            Guitars.Use(catalog);
            Guitars.EditorInstantiate = (p, parent) => (GameObject)PrefabUtility.InstantiatePrefab(p, parent);
            MakePrefabs(catalog);
            BuildScene(catalog);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.SaveAssets();
            return "PENA MÜZİK sahnesi kuruldu: " + ScenePath;
        }
        finally
        {
            Guitars.EditorInstantiate = null;
        }
    }

    // ---------- Prefab'lar ----------
    static void MakePrefabs(GuitarSpec[] catalog)
    {
        foreach (var spec in catalog)
        {
            var s = spec;
            s.prefab = MakePrefab("Gitar_" + s.kind, t => Guitars.BuildMesh(s.kind, t, s.colors[0]));
        }
        MakePrefab("Stand", t => Stand.Build(t).gameObject);
        MakePrefab("DenemeKosesi", t => Booth.Build(t).gameObject);
        MakePrefab("Kasa", t => Counter.Build(t).gameObject);
        MakePrefab("SokakLambasi", Lamp);
        MakePrefab("Agac", Tree);
        MakePrefab("Araba", t => Car(t, Art.Hex("#3a86ff")));
        MakePrefab("Saksi", Plant);
        MakePrefab("KahveKosesi", Coffee);
        MakePrefab("Sahne", Stage);
    }

    static GameObject MakePrefab(string name, System.Func<Transform, GameObject> build)
    {
        var temp = new GameObject("__temp").transform;
        var go = build(temp);
        go.transform.SetParent(null, false);
        go.name = name;
        Art.EnsureFolder(PrefabDir);
        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{PrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        Object.DestroyImmediate(temp.gameObject);
        return prefabs[name] = prefab;
    }

    static GameObject Place(string prefab, Transform parent, Vector3 pos, string name = null)
    {
        var g = (GameObject)PrefabUtility.InstantiatePrefab(prefabs[prefab], parent);
        g.transform.localPosition = pos;
        if (name != null) g.name = name;
        return g;
    }

    // ---------- Sahne ----------
    static void BuildScene(GuitarSpec[] catalog)
    {
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Art.Hex("#b9cdf5");
        RenderSettings.ambientEquatorColor = Art.Hex("#c9b8a6");
        RenderSettings.ambientGroundColor = Art.Hex("#5a4a3a");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 45f;
        RenderSettings.fogEndDistance = 110f;
        RenderSettings.fogColor = Art.Hex("#8fb8de");

        var game = new GameObject("Game").AddComponent<Game>();

        var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
        var camera = camGo.AddComponent<Camera>();
        camera.fieldOfView = 38f;
        camera.nearClipPlane = 0.3f;
        camera.farClipPlane = 160f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Art.Hex("#8fb8de");
        camGo.AddComponent<AudioListener>();
        var cd = camGo.AddComponent<UniversalAdditionalCameraData>();
        cd.renderPostProcessing = true;
        cd.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        var tdc = camGo.AddComponent<TopDownCam>();

        var sun = new GameObject("Güneş").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.7f;
        sun.intensity = 1.25f;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.transform.rotation = Quaternion.Euler(55f, -35f, 0);

        var vol = new GameObject("PostFX").AddComponent<Volume>();
        vol.isGlobal = true;
        vol.priority = 5;
        vol.sharedProfile = Profile();

        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

        Hud.Create();

        var storeGo = new GameObject("Dükkân");
        var surface = storeGo.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        var store = storeGo.AddComponent<Store>();
        store.levels = new StoreLevel[Sizes.Length];
        for (int i = 0; i < Sizes.Length; i++)
        {
            store.levels[i] = BuildLevel(storeGo.transform, i);
            store.levels[i].gameObject.SetActive(i == 0);
        }

        var chars = new GameObject("Karakterler").transform;
        var L0 = store.levels[0];
        var player = Player.Build(chars, L0.playerStart.position);
        var staffRoot = Art.Node(chars, "Çalışanlar", Vector3.zero);
        var staff = new[]
        {
            Staff.Build(StaffRole.Kasiyer, staffRoot),
            Staff.Build(StaffRole.Guvenlik, staffRoot),
            Staff.Build(StaffRole.Muzisyen, staffRoot),
        };
        staff[0].transform.SetPositionAndRotation(L0.counter.StaffPoint, Quaternion.Euler(0, 180f, 0));
        staff[1].transform.position = L0.guardHome.position;
        staff[2].transform.SetPositionAndRotation(new Vector3(0.6f, 0, Sizes[0].y - 1.6f), Quaternion.Euler(0, 180f, 0));
        foreach (var s in staff) s.gameObject.SetActive(false);
        var customers = Art.Node(chars, "Müşteriler", Vector3.zero);

        game.store = store;
        game.player = player;
        game.cam = tdc;
        game.camera3d = camera;
        game.sun = sun;
        game.volume = vol;
        game.customersRoot = customers;
        game.staff = staff;
        game.catalog = catalog;

        tdc.target = player.transform;
        tdc.dist = 21f;
        tdc.Snap();

        // Scene görünümünü dükkâna çevir (yalnızca editör görünümü; sahneye kaydedilmez).
        var sv = SceneView.lastActiveSceneView;
        if (sv)
        {
            sv.LookAt(new Vector3(0, 0, Sizes[0].y * 0.45f), Quaternion.Euler(50f, 0, 0), 14f);
            sv.Repaint();
        }
    }

    static VolumeProfile Profile()
    {
        AssetDatabase.DeleteAsset(ProfilePath);
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, ProfilePath);
        var bloom = Add<Bloom>(p);
        bloom.intensity.Override(0.9f);
        bloom.threshold.Override(0.95f);
        bloom.scatter.Override(0.6f);
        var tm = Add<Tonemapping>(p);
        tm.mode.Override(TonemappingMode.ACES);
        var vg = Add<Vignette>(p);
        vg.intensity.Override(0.25f);
        vg.smoothness.Override(0.4f);
        var ca = Add<ColorAdjustments>(p);
        ca.saturation.Override(15f);
        ca.contrast.Override(10f);
        ca.postExposure.Override(0.3f);
        ca.colorFilter.Override(Color.white);
        foreach (var c in p.components) EditorUtility.SetDirty(c);
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    static T Add<T>(VolumeProfile p) where T : VolumeComponent
    {
        var c = p.Add<T>(false);
        c.name = typeof(T).Name;
        c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
        AssetDatabase.AddObjectToAsset(c, p);
        return c;
    }

    // ---------- Mağaza seviyesi ----------
    static List<Vector3> StandSlots(float W, float D)
    {
        var list = new List<Vector3>();
        for (float z = 2.7f; z <= D - 4f + 0.01f; z += 2.3f)
            for (float x = -W / 2f + 1.3f; x <= W / 2f - 3.8f; x += 1.5f)
                if (Mathf.Abs(x) > 0.95f) list.Add(new Vector3(x, 0, z));
        // Merkezden dışa doğru: az stand varken bile dükkânın ortası dolu görünür.
        var c = new Vector3((-W / 2f + 1.3f + W / 2f - 3.8f) / 2f, 0, (2.7f + D - 4f) / 2f);
        float Score(Vector3 p) => Mathf.Abs(p.x - c.x) + Mathf.Abs(p.z - c.z) * 1.3f + p.z * 0.01f + p.x * 0.001f;
        list.Sort((a, b) => Score(a).CompareTo(Score(b)));
        return list;
    }

    static StoreLevel BuildLevel(Transform store, int lv)
    {
        float W = Sizes[lv].x, D = Sizes[lv].y;
        var root = Art.Node(store, $"Seviye {lv + 1} - {Names[lv]}", Vector3.zero);
        var L = root.gameObject.AddComponent<StoreLevel>();
        L.displayName = Names[lv];
        L.size = Sizes[lv];

        Street(Art.Node(root, "Sokak", Vector3.zero), W, D);
        Shell(Art.Node(root, "Bina", Vector3.zero), W, D, lv, L);
        Place("Kasa", root, new Vector3(W / 2f - 2.2f, 0, D - 2.5f), "Kasa");

        var booths = Art.Node(root, "Deneme Köşeleri", Vector3.zero);
        for (int i = 0; i < BoothCap[lv]; i++)
        {
            var b = Place("DenemeKosesi", booths, new Vector3(-W / 2f + 1.7f + i * 2.6f, 0, D - 1.6f), $"Deneme Köşesi {i + 1}").GetComponent<Booth>();
            b.SetAccent(Art.Hex(Accents[i % Accents.Length]));
            PrefabUtility.RecordPrefabInstancePropertyModifications(b);
        }

        var stands = Art.Node(root, "Standlar", Vector3.zero);
        var slots = StandSlots(W, D);
        for (int i = 0; i < StandCap[lv] && i < slots.Count; i++)
        {
            var s = Place("Stand", stands, slots[i], $"Stand {i + 1}").GetComponent<Stand>();
            s.Preview((GuitarKind)(i % 5), i);
            // Preview sırasında malzeme asset'i oluşunca Unity override'ları erken kaydedebiliyor; alanı açıkça kaydet.
            PrefabUtility.RecordPrefabInstancePropertyModifications(s);
        }

        if (lv >= 2)
        {
            L.stage = Place("Sahne", root, new Vector3(0.6f, 0, D - 1.45f), "Sahne");
            L.stagePoint = L.stage.transform.Find("MusicianSpot");
        }
        L.coffee = Place("KahveKosesi", root, new Vector3(-W / 2f + 0.8f, 0, 1.5f), "Kahve Köşesi");
        for (int i = 0; i < 3; i++) L.decor[i] = Decor(root, W, D, i).gameObject;

        var pts = Art.Node(root, "Noktalar", Vector3.zero);
        L.playerStart = Art.Node(pts, "Oyuncu Başlangıç", new Vector3(W / 2f - 2.2f, 0, D - 1.3f));
        L.doorIn = Art.Node(pts, "Kapı İçi", new Vector3(0, 0, 1.4f));
        L.doorOut = Art.Node(pts, "Kapı Dışı", new Vector3(0, 0, -1.5f));
        L.spawnLeft = Art.Node(pts, "Müşteri Girişi Sol", new Vector3(-(W / 2f + 10f), 0, -1.9f));
        L.spawnRight = Art.Node(pts, "Müşteri Girişi Sağ", new Vector3(W / 2f + 10f, 0, -1.9f));
        L.guardHome = Art.Node(pts, "Güvenlik Noktası", new Vector3(-1.8f, 0, 1.7f));
        L.Collect();
        return L;
    }

    static void Street(Transform r, float W, float D)
    {
        float ext = W / 2f + 22f;
        Art.Box(r, new Vector3(0, -0.25f, (D - 12f) / 2f), new Vector3(ext * 2f, 0.5f, D + 14f), Art.Hex("#55624f"), true, "Zemin");
        Art.Box(r, new Vector3(0, 0.005f, -2f), new Vector3(ext * 2f, 0.01f, 4f), Art.Hex("#b9b2a6"), false, "Kaldırım");
        var tiles = Art.Node(r, "Kaldırım Derzleri", Vector3.zero);
        for (float x = -ext; x < ext; x += 1.2f)
            Art.Box(tiles, new Vector3(x, 0.011f, -2f), new Vector3(0.03f, 0.01f, 4f), Art.Hex("#a39c90"), false, "Derz");
        Art.Box(r, new Vector3(0, 0.06f, -4.05f), new Vector3(ext * 2f, 0.12f, 0.18f), Art.Hex("#8f8a82"), false, "Bordür");
        Art.Box(r, new Vector3(0, 0.004f, -8f), new Vector3(ext * 2f, 0.01f, 7.9f), Art.Hex("#2f3136"), false, "Yol");
        var dashes = Art.Node(r, "Yol Çizgileri", Vector3.zero);
        for (float x = -ext; x < ext; x += 3f)
            Art.Box(dashes, new Vector3(x, 0.012f, -8f), new Vector3(1.5f, 0.01f, 0.15f), Art.Hex("#e9d985"), false, "Çizgi");

        string[] facades = { "#c97b63", "#7d9d9c", "#d4a373", "#6d6875" };
        for (int s = -1; s <= 1; s += 2)
        {
            var side = Art.Node(r, s < 0 ? "Sol Komşu" : "Sağ Komşu", Vector3.zero);
            float bx = s * (W / 2f + 0.3f + 4.5f);
            var c = Art.Hex(facades[(s + 1 + (int)W) % facades.Length]);
            // Alçak tutuldu ki üstten kamera dükkânı görsün; çatıda klima ve baca.
            Art.Box(side, new Vector3(bx, 1.7f, D / 2f + 0.2f), new Vector3(9f, 3.4f, D), c, true, "Bina");
            Art.Box(side, new Vector3(bx, 3.45f, D / 2f + 0.2f), new Vector3(9.2f, 0.12f, D + 0.2f), Color.Lerp(c, Color.white, 0.35f), false, "Çatı Kenarı");
            Art.Box(side, new Vector3(bx, 3.42f, D / 2f + 0.2f), new Vector3(8.6f, 0.12f, D - 0.4f), Art.Hex("#4a4e57"), false, "Çatı");
            Art.Box(side, new Vector3(bx - s * 1.5f, 3.8f, D * 0.6f), new Vector3(1.4f, 0.7f, 1f), Art.Hex("#b8bcc4"), false, "Klima");
            Art.Box(side, new Vector3(bx + s * 2f, 3.7f, D * 0.3f), new Vector3(0.9f, 0.5f, 0.9f), Art.Hex("#9aa0a8"), false, "Baca");
            Art.Box(side, new Vector3(bx, 2.75f, 0.1f), new Vector3(8.4f, 0.35f, 0.25f), Art.Hex(s < 0 ? "#2a9d8f" : "#e76f51"), false, "Tente");
            for (int i = 0; i < 3; i++)
                Art.Prim(PrimitiveType.Cube, side, new Vector3(bx - 2.8f + i * 2.8f, 1.35f, 0.17f), new Vector3(1.8f, 1.8f, 0.05f), Art.Glow(Art.Hex("#ffe8b0"), 0.6f), false, "Vitrin");
            Place("SokakLambasi", side, new Vector3(s * (W / 2f + 2.5f), 0, -3.6f), "Sokak Lambası");
            Place("SokakLambasi", side, new Vector3(s * (W / 2f + 12f), 0, -3.6f), "Sokak Lambası");
            Place("Agac", side, new Vector3(s * (W / 2f + 7f), 0, -3.3f), "Ağaç");
            var car = Place("Araba", side, new Vector3(s * (W / 2f + 5f + s * 2f), 0, -5.2f), "Araba");
            Guitars.Recolor(car, Art.Hex(s < 0 ? "#3a86ff" : "#e63946"));
        }
    }

    static void Shell(Transform r, float W, float D, int lv, StoreLevel L)
    {
        var floor = Art.Node(r, "Zemin", Vector3.zero);
        Art.Box(floor, new Vector3(0, 0.01f, D / 2f), new Vector3(W, 0.02f, D), Art.Hex("#8a5a3b"), false, "Parke Altı");
        int n = 0;
        for (float x = -W / 2f + 0.3f; x < W / 2f; x += 0.6f, n++)
            Art.Box(floor, new Vector3(x, 0.021f, D / 2f), new Vector3(0.57f, 0.004f, D), Art.Hex(n % 3 == 0 ? "#9b6a48" : n % 3 == 1 ? "#8f603f" : "#a77552"), false, "Parke");

        var walls = Art.Node(r, "Duvarlar", Vector3.zero);
        var wall = Art.Hex(lv >= 2 ? "#283845" : "#2f4858");
        var trim = Art.Hex("#1b1b1b");
        Art.Box(walls, new Vector3(0, 1.6f, D + 0.1f), new Vector3(W + 0.4f, 3.2f, 0.2f), wall, true, "Arka Duvar");
        Art.Box(walls, new Vector3(0, 0.45f, D - 0.01f), new Vector3(W, 0.9f, 0.02f), Art.Hex("#5c3d2e"), false, "Lambri");
        for (int s = -1; s <= 1; s += 2)
        {
            Art.Box(walls, new Vector3(s * (W / 2f + 0.1f), 1.4f, D / 2f), new Vector3(0.2f, 2.8f, D + 0.2f), wall, true, "Yan Duvar");
            Art.Box(walls, new Vector3(s * (W / 2f - 0.01f), 0.45f, D / 2f), new Vector3(0.02f, 0.9f, D), Art.Hex("#5c3d2e"), false, "Lambri");
            float half = W / 2f - 1.2f;
            float cx = s * (1.2f + half / 2f);
            Art.Box(walls, new Vector3(cx, 0.45f, -0.1f), new Vector3(half, 0.9f, 0.2f), wall, true, "Ön Duvar");
            Art.Prim(PrimitiveType.Cube, walls, new Vector3(cx, 1.75f, -0.1f), new Vector3(half, 1.7f, 0.06f), Art.Glass(new Color(0.75f, 0.9f, 1f, 0.12f)), false, "Vitrin Camı");
            Art.Box(walls, new Vector3(s * 1.25f, 1.4f, -0.1f), new Vector3(0.18f, 2.8f, 0.3f), trim, true, "Kapı Kasası");
            Art.Box(walls, new Vector3(s * (W / 2f + 0.1f), 1.4f, -0.1f), new Vector3(0.3f, 2.8f, 0.3f), trim, false, "Köşe");
            for (int k = 1; k < 3; k++)
                Art.Box(walls, new Vector3(s * (1.2f + half * k / 3f), 1.75f, -0.1f), new Vector3(0.06f, 1.7f, 0.1f), trim, false, "Kayıt");
        }
        Art.Box(walls, new Vector3(0, 2.7f, -0.1f), new Vector3(W + 0.4f, 0.2f, 0.3f), trim, false, "Üst Kiriş");

        var sign = Art.Node(r, "Tabela", new Vector3(0, 3.35f, -0.25f));
        Art.Box(sign, Vector3.zero, new Vector3(4.6f, 0.95f, 0.15f), Art.Hex("#141414"), false, "Pano");
        Art.Prim(PrimitiveType.Cube, sign, new Vector3(0, 0.44f, -0.08f), new Vector3(4.5f, 0.04f, 0.02f), Art.Glow(Art.Hex("#38e1c6"), 4f), false, "Neon Üst");
        Art.Prim(PrimitiveType.Cube, sign, new Vector3(0, -0.44f, -0.08f), new Vector3(4.5f, 0.04f, 0.02f), Art.Glow(Art.Hex("#38e1c6"), 4f), false, "Neon Alt");
        Art.Label3D(sign, "PENA MÜZİK", new Vector3(0, 0.05f, -0.09f), 0.11f, Art.Hex("#ff7ac0"), "Dükkân Adı");
        Art.Label3D(sign, Names[lv].ToUpperInvariant(), new Vector3(0, -0.3f, -0.09f), 0.035f, Art.Hex("#bff7ee"), "Seviye Adı");
        var sl = Art.Node(sign, "NightLight Tabela", new Vector3(0, 0, -1f)).gameObject.AddComponent<Light>();
        sl.type = LightType.Point;
        sl.color = Art.Hex("#ff7ac0");
        sl.range = 5f;
        sl.intensity = 2f;

        L.openSign = Art.Label3D(r, "AÇIK", new Vector3(-2.3f, 1.9f, -0.15f), 0.05f, Art.Hex("#7CFC9A"), "Açık-Kapalı Yazısı");

        Art.Box(r, new Vector3(0, 0.03f, 0.7f), new Vector3(2.2f, 0.02f, 1f), Art.Hex("#7a1e2c"), false, "Paspas");
        var mat = Art.Label3D(r, "HOŞ GELDİN", new Vector3(0, 0.045f, 0.7f), 0.03f, Art.Hex("#f6d6a8"), "Paspas Yazısı");
        mat.transform.localRotation = Quaternion.Euler(90f, 0, 0);

        var lights = Art.Node(r, "Tavan Işıkları", Vector3.zero);
        for (float x = -W / 2f + 2.5f; x < W / 2f; x += 5f)
            for (float z = 2f; z < D; z += 4.5f)
            {
                var l = Art.Node(lights, "Tavan Lambası", new Vector3(x, 3.1f, z)).gameObject.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = Art.Hex("#ffd9a8");
                l.range = 9f;
                l.intensity = 4.5f;
            }

        var wallDecor = Art.Node(r, "Arka Duvar Süsleri", Vector3.zero);
        string[] posters = { "#e63946", "#3a86ff", "#ffbe0b", "#8338ec", "#2a9d8f", "#fb5607" };
        int pi = 0;
        for (float x = -W / 2f + 1.5f; x < W / 2f - 1f; x += 2.2f, pi++)
        {
            if (pi % 2 == 0)
            {
                var poster = Art.Node(wallDecor, "Poster", new Vector3(x, 1.95f, D - 0.02f));
                Art.Box(poster, Vector3.zero, new Vector3(0.95f, 1.25f, 0.02f), Art.Hex("#f1f1f1"), false, "Çerçeve");
                Art.Box(poster, new Vector3(0, 0, -0.015f), new Vector3(0.82f, 1.1f, 0.02f), Art.Hex(posters[pi % posters.Length]), false, "Baskı");
                Art.Ball(poster, new Vector3(0, 0.1f, -0.03f), new Vector3(0.45f, 0.45f, 0.02f), Art.Hex("#141414"), "Plak");
            }
            else
            {
                var gt = Guitars.Build((GuitarKind)(pi % 5), wallDecor, pi);
                gt.name = "Duvar Gitarı";
                gt.transform.localPosition = new Vector3(x, 1.25f, D - 0.12f);
            }
        }
    }

    static Transform Decor(Transform root, float W, float D, int tier)
    {
        var t = Art.Node(root, $"Dekor {tier + 1}", Vector3.zero);
        if (tier == 0)
        {
            Place("Saksi", t, new Vector3(-W / 2f + 0.55f, 0, 0.6f), "Saksı");
            Place("Saksi", t, new Vector3(W / 2f - 0.55f, 0, 0.6f), "Saksı");
            Place("Saksi", t, new Vector3(-W / 2f + 0.55f, 0, D * 0.5f), "Saksı");
        }
        else if (tier == 1)
        {
            string[] neon = { "#ff4fa3", "#38e1c6" };
            for (int s = -1; s <= 1; s += 2)
                Art.Prim(PrimitiveType.Cube, t, new Vector3(s * (W / 2f - 0.02f), 2.6f, D / 2f), new Vector3(0.03f, 0.05f, D), Art.Glow(Art.Hex(neon[(s + 1) / 2]), 4f), false, "Neon Şerit");
            Art.Prim(PrimitiveType.Cube, t, new Vector3(0, 2.95f, D - 0.03f), new Vector3(W, 0.05f, 0.03f), Art.Glow(Art.Hex("#ffbe0b"), 4f), false, "Neon Şerit");
            Art.Box(t, new Vector3(0, 0.025f, 2.6f), new Vector3(1.6f, 0.01f, 3.4f), Art.Hex("#7a1e2c"), false, "Kırmızı Halı");
            for (int i = 0; i < 5; i++)
                Art.Cyl(t, new Vector3(-W / 2f + 0.03f, 1.4f + (i % 2) * 0.5f, 2f + i * 0.9f), new Vector3(0.45f, 0.01f, 0.45f), Art.Hex("#111111"), false, "Plak")
                    .transform.localRotation = Quaternion.Euler(0, 0, 90f);
        }
        else
        {
            var ball = Art.Prim(PrimitiveType.Sphere, t, new Vector3(0, 3.4f, D / 2f), Vector3.one * 0.7f, Art.Mat(Art.Hex("#dcdcdc"), 0.95f, 1f), false, "Disko Topu");
            ball.AddComponent<Spin>();
            Art.Cyl(t, new Vector3(0, 3.9f, D / 2f), new Vector3(0.02f, 0.6f, 0.02f), Art.Hex("#444444"), false, "Askı");
            string[] cols = { "#ff4fa3", "#38e1c6", "#ffbe0b", "#8338ec" };
            var rig = Art.Node(t, "Disko Işıkları", new Vector3(0, 3.3f, D / 2f));
            rig.gameObject.AddComponent<Spin>().speed = new Vector3(0, 35f, 0);
            for (int i = 0; i < 4; i++)
            {
                var l = Art.Node(rig, "Spot", Vector3.zero, Quaternion.Euler(55f, i * 90f, 0)).gameObject.AddComponent<Light>();
                l.type = LightType.Spot;
                l.spotAngle = 35f;
                l.range = 9f;
                l.intensity = 5f;
                l.color = Art.Hex(cols[i]);
            }
        }
        return t;
    }

    // ---------- Prefab içerikleri ----------
    static GameObject Lamp(Transform parent)
    {
        var t = Art.Node(parent, "Lamba", Vector3.zero);
        Art.Cyl(t, new Vector3(0, 1.75f, 0), new Vector3(0.1f, 3.5f, 0.1f), Art.Hex("#2b2b2b"), true, "Direk");
        Art.Prim(PrimitiveType.Sphere, t, new Vector3(0, 3.6f, 0), Vector3.one * 0.38f, Art.Glow(Art.Hex("#ffe2a8"), 2.5f), false, "Ampul");
        var l = Art.Node(t, "NightLight", new Vector3(0, 3.3f, 0)).gameObject.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = Art.Hex("#ffcf8a");
        l.range = 9f;
        l.intensity = 2.5f;
        return t.gameObject;
    }

    static GameObject Tree(Transform parent)
    {
        var t = Art.Node(parent, "Ağaç", Vector3.zero);
        Art.Cyl(t, new Vector3(0, 0.03f, 0), new Vector3(1.2f, 0.06f, 1.2f), Art.Hex("#5b4636"), false, "Toprak");
        Art.Cyl(t, new Vector3(0, 1.1f, 0), new Vector3(0.22f, 2.2f, 0.22f), Art.Hex("#6b4f3a"), true, "Gövde");
        Art.Ball(t, new Vector3(0, 2.6f, 0), new Vector3(2f, 1.7f, 2f), Art.Hex("#4f772d"), "Yaprak");
        Art.Ball(t, new Vector3(0.4f, 3.2f, 0.2f), new Vector3(1.3f, 1.1f, 1.3f), Art.Hex("#6a994e"), "Yaprak");
        return t.gameObject;
    }

    static GameObject Car(Transform parent, Color c)
    {
        var t = Art.Node(parent, "Araba", Vector3.zero);
        var col = t.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.7f, 0);
        col.size = new Vector3(3.8f, 1.4f, 1.7f);
        Art.Box(t, new Vector3(0, 0.6f, 0), new Vector3(3.8f, 0.7f, 1.7f), c, false, "Body");
        Art.Box(t, new Vector3(-0.2f, 1.2f, 0), new Vector3(2f, 0.55f, 1.5f), Color.Lerp(Color.white, c, 0.15f), false, "BodyLight");
        Art.Prim(PrimitiveType.Cube, t, new Vector3(-0.2f, 1.2f, 0), new Vector3(2.02f, 0.4f, 1.52f), Art.Glass(new Color(0.2f, 0.3f, 0.4f, 0.8f)), false, "Cam");
        for (int i = 0; i < 4; i++)
            Art.Cyl(t, new Vector3(i < 2 ? -1.2f : 1.2f, 0.35f, i % 2 == 0 ? -0.8f : 0.8f), new Vector3(0.7f, 0.25f, 0.7f), Art.Hex("#111111"), false, "Teker")
                .transform.localRotation = Quaternion.Euler(90f, 0, 0);
        Art.Prim(PrimitiveType.Cube, t, new Vector3(1.91f, 0.7f, 0.55f), new Vector3(0.02f, 0.15f, 0.3f), Art.Glow(Color.white, 2f), false, "Far");
        Art.Prim(PrimitiveType.Cube, t, new Vector3(1.91f, 0.7f, -0.55f), new Vector3(0.02f, 0.15f, 0.3f), Art.Glow(Color.white, 2f), false, "Far");
        return t.gameObject;
    }

    static GameObject Plant(Transform parent)
    {
        var t = Art.Node(parent, "Saksı", Vector3.zero);
        var col = t.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.4f, 0);
        col.size = new Vector3(0.5f, 0.8f, 0.5f);
        Art.Cyl(t, new Vector3(0, 0.22f, 0), new Vector3(0.45f, 0.44f, 0.45f), Art.Hex("#c2703d"), false, "Saksı");
        Art.Ball(t, new Vector3(0, 0.75f, 0), new Vector3(0.6f, 0.7f, 0.6f), Art.Hex("#2d6a4f"), "Yaprak");
        Art.Ball(t, new Vector3(0.12f, 1.05f, 0.05f), new Vector3(0.4f, 0.5f, 0.4f), Art.Hex("#40916c"), "Yaprak");
        return t.gameObject;
    }

    static GameObject Coffee(Transform parent)
    {
        var t = Art.Node(parent, "Kahve Köşesi", Vector3.zero);
        var col = t.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.5f, 0);
        col.size = new Vector3(0.9f, 1f, 1.4f);
        Art.Box(t, new Vector3(0, 0.45f, 0), new Vector3(0.8f, 0.9f, 1.3f), Art.Hex("#efe6dd"), false, "Tezgâh");
        Art.Box(t, new Vector3(0, 1.15f, 0.2f), new Vector3(0.45f, 0.5f, 0.4f), Art.Hex("#2b2b2b"), false, "Makine");
        Art.Prim(PrimitiveType.Cube, t, new Vector3(0.23f, 1.2f, 0.2f), new Vector3(0.01f, 0.15f, 0.25f), Art.Glow(Art.Hex("#ff9f1c"), 2f), false, "Ekran");
        for (int i = 0; i < 3; i++) Art.Cyl(t, new Vector3(0.1f, 0.96f, -0.2f - i * 0.15f), new Vector3(0.08f, 0.1f, 0.08f), Color.white, false, "Fincan");
        Art.Node(t, "CoffeeSpot", new Vector3(0.9f, 0, 0));
        return t.gameObject;
    }

    static GameObject Stage(Transform parent)
    {
        var t = Art.Node(parent, "Sahne", Vector3.zero);
        var col = t.gameObject.AddComponent<BoxCollider>();
        col.center = new Vector3(0, 0.2f, 0);
        col.size = new Vector3(3.8f, 0.4f, 2.4f);
        Art.Box(t, new Vector3(0, 0.15f, 0), new Vector3(3.8f, 0.3f, 2.4f), Art.Hex("#1d1d1d"), false, "Platform");
        Art.Prim(PrimitiveType.Cube, t, new Vector3(0, 0.28f, -1.21f), new Vector3(3.8f, 0.04f, 0.02f), Art.Glow(Art.Hex("#ffbe0b"), 3f), false, "Neon");
        var dr = Art.Node(t, "Davul Seti", new Vector3(-1f, 0.3f, 0.4f));
        Art.Cyl(dr, new Vector3(0, 0.3f, 0), new Vector3(0.6f, 0.4f, 0.6f), Art.Hex("#b5179e"), false, "Bas Davul").transform.localRotation = Quaternion.Euler(90f, 0, 0);
        Art.Cyl(dr, new Vector3(0.45f, 0.5f, -0.2f), new Vector3(0.35f, 0.18f, 0.35f), Art.Hex("#eeeeee"), false, "Trampet");
        Art.Cyl(dr, new Vector3(-0.4f, 0.55f, -0.1f), new Vector3(0.3f, 0.2f, 0.3f), Art.Hex("#b5179e"), false, "Tom");
        Art.Prim(PrimitiveType.Cylinder, dr, new Vector3(0.6f, 0.95f, 0.1f), new Vector3(0.45f, 0.005f, 0.45f), Art.Mat(Art.Hex("#d4af37"), 0.8f, 0.9f), false, "Zil");
        Art.Prim(PrimitiveType.Cylinder, dr, new Vector3(-0.6f, 1.05f, 0.2f), new Vector3(0.5f, 0.005f, 0.5f), Art.Mat(Art.Hex("#d4af37"), 0.8f, 0.9f), false, "Zil");
        Art.Cyl(t, new Vector3(0.6f, 0.95f, -0.55f), new Vector3(0.03f, 1.3f, 0.03f), Art.Hex("#222222"), false, "Mikrofon Ayağı");
        Art.Ball(t, new Vector3(0.6f, 1.62f, -0.55f), Vector3.one * 0.08f, Art.Hex("#888888"), "Mikrofon");
        for (int s = -1; s <= 1; s += 2)
            Art.Box(t, new Vector3(s * 2.3f, 0.7f, 0.3f), new Vector3(0.6f, 1.4f, 0.5f), Art.Hex("#151515"), true, "Hoparlör");
        Art.Node(t, "MusicianSpot", new Vector3(0.6f, 0.3f, 0f), Quaternion.Euler(0, 180f, 0));
        var l = Art.Node(t, "Sahne Işığı", new Vector3(0, 2.8f, -0.5f), Quaternion.Euler(80f, 0, 0)).gameObject.AddComponent<Light>();
        l.type = LightType.Spot;
        l.spotAngle = 70f;
        l.range = 6f;
        l.intensity = 6f;
        l.color = Art.Hex("#ff9de2");
        return t.gameObject;
    }
}

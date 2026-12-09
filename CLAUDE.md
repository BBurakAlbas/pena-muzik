# CLAUDE.md

Bu dosya, Claude Code'un bu projede çalışırken izleyeceği bağlamı ve kuralları tanımlar.

## Proje

- Unity 6 projesi, Universal Render Pipeline (URP 17.2) şablonundan oluşturuldu.
- Henüz oyun kodu yok; şablon içeriği duruyor (`Assets/Scenes/SampleScene.unity`, `Assets/TutorialInfo/`).
- Git deposu değil.

## Klasör yapısı

- `Assets/` — tüm proje içeriği. Yeni kod `Assets/Scripts/` altına, sahneler `Assets/Scenes/` altına.
- `Assets/Settings/` — URP ayarları. PC ve Mobile için ayrı Renderer/RP Asset var (`PC_RPAsset`, `Mobile_RPAsset`).
- `Assets/InputSystem_Actions.inputactions` — Input System eylem haritası.
- `Assets/Editor/HubForceResolve.cs` — Unity Hub'ın geçici scripti; paketleri çözdükten sonra kendini siler. Dokunma.
- `Packages/manifest.json` — paket bağımlılıkları.
- `ProjectSettings/` — proje ayarları.
- `Library/`, `Temp/`, `Logs/`, `UserSettings/` — Unity'nin ürettiği klasörler. Okuma, düzenleme, commit etme.

## Önemli paketler

- `com.unity.render-pipelines.universal` 17.2.0 — URP. Built-in shader'lar yerine URP shader'ları kullan.
- `com.unity.inputsystem` 1.14.2 — yeni Input System. Eski `Input.GetKey` API'si yerine `InputSystem_Actions` kullan.
- `com.unity.ai.navigation` 2.0.8 — NavMesh.
- `com.unity.test-framework` 1.5.1 — EditMode/PlayMode testleri.

## Kod kuralları

- C#, Unity sürümünün desteklediği dil seviyesi.
- Sınıf ve dosya adı aynı olmalı (`PlayerController.cs` → `PlayerController`).
- Inspector'a açılacak alanlar için `public` yerine `[SerializeField] private` kullan.
- `Update` içinde `GetComponent`, `Find` veya bellek ayıran işlemler yapma; referansları `Awake`/`Start` içinde önbelleğe al.
- Editor'e özel kod `Editor` adlı bir klasörde ya da `#if UNITY_EDITOR` içinde olmalı.

## Dikkat

- `.meta` dosyalarını silme veya elle değiştirme; GUID referansları bozulur.
- Asset taşıma/yeniden adlandırma işini mümkünse Unity Editor içinde yap. Dosya sisteminden taşıyorsan `.meta` dosyasını da birlikte taşı.
- `.unity`, `.asset`, `.prefab` dosyaları YAML'dır; elle düzenleme riskli, gerekirse küçük ve dikkatli değişiklik yap.

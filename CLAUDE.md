# CLAUDE.md

Bu dosya, Claude Code'un bu projede çalışırken izleyeceği bağlamı ve kuralları tanımlar.

## Proje: PENA MÜZİK

3D top-down müzik mağazası işletme oyunu. Unity 6000.2.2f1, URP 17.2 (Forward+), yeni Input System (`activeInputHandler: 1`).
Oyuncu dükkân sahibidir: gitar stoklar, müşterilere tavsiye verir, kasada satış yapar, ters müşterileri ve hırsızları tokatlayıp kovar, gece yükseltme alıp dükkânı büyütür.

## Mimari

- Harici asset yok. Dünya, karakterler, arayüz ve sesler **runtime'da koddan** üretilir.
- Giriş noktası `Assets/Scripts/Core/Game.cs`. `Assets/Scenes/MusicStore.unity` sahnesinde yalnızca `Game` bileşenli bir obje var. Başka sahnede `RuntimeInitializeOnLoadMethod` ile kendini kurar.
- Namespace: `Riff`.
- `Core/`: `Game` (durum makinesi, gün döngüsü, ekonomi, itibar, hedefler, yükseltmeler, kayıt), `Art` (URP Lit malzeme önbelleği, primitive ve sprite üretimi), `Sfx` (Karplus-Strong gitar ve sentez efektleri), `GameInput`, `TopDownCam`.
- `World/`: `Store` (dükkânı, sokağı ve dekoru `SaveData`'ya göre sıfırdan kurar, `NavMeshSurface` pişirir), `Stand`, `Booth`, `Counter`, `Guitars`, `Spin`.
- `Actors/`: `Customer` (korutin tabanlı yapay zekâ; personalar: Normal, Merakli, Zengin, Ters, Hirsiz), `Player`, `Staff` (kasiyer, güvenlik, müzisyen), `Humanoid` (primitive gövde ve prosedürel animasyon), `Songs` (prosedürel şarkı).
- `UI/Hud.cs`: UGUI arayüzü koddan kurulur. Font: `LegacyRuntime.ttf`. TMP kullanılmaz, çünkü essentials import gerektirir.
- Kayıt: `PlayerPrefs` anahtarı `pena_muzik_save`, `JsonUtility` ile `SaveData`.
- Dükkân değişikliği (yükseltme) sonrası `store.Rebuild()` çağrılır. Bu çağrı yalnızca gece yapılır, müşteri yokken.

## Kurallar

- Yeni görsel öğeyi `Art.Box`/`Art.Cyl`/`Art.Prim` ile kur. Collider yalnızca NavMesh engeli olacak kök objede olsun.
- Glyph güvenliği: yerleşik fontta olmayabilecek semboller (✓, ▶, ★, emoji) kullanma. Yıldızlar `Art.Star` sprite'ı ile çizilir.
- Unity 6 API: `FindAnyObjectByType` ve `FindObjectsByType` kullan, eski `FindObjectOfType` kullanma.
- Türkçe yerel ayar tuzağı: `ToLower()`/`ToUpper()` yerine `ToLowerInvariant()`/`ToUpperInvariant()` kullan ("i" → "ı" hatası). `com.unity.ai.assistant` ve `com.unity.ai.inference` paketleri bu yüzden derlenmediği için kaldırıldı.
- `.meta` dosyalarını silme. `Library/`, `Temp/`, `Logs/`, `UserSettings/` klasörlerine dokunma.

## MCP (Unity)

- Paket: `com.coplaydev.unity-mcp` (MCP for Unity v10). Editor açılınca `Assets/Editor/McpStdioSetup.cs` stdio köprüsünü port 6400'de başlatır.
- Claude Code kaydı (local scope): `claude mcp add UnityMCP -s local -- uvx --from mcpforunityserver mcp-for-unity --transport stdio`.
- İş akışı: kod değişikliği → `refresh_unity` (compile: request) → `read_console` (hata kontrolü) → `manage_editor` play → `execute_code` ile test → `manage_editor` stop.

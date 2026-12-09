# CLAUDE.md

Bu dosya, Claude Code'un bu projede çalışırken izleyeceği bağlamı ve kuralları tanımlar.

## Proje: PENA MÜZİK

3D top-down müzik mağazası işletme oyunu. Unity 6000.2.2f1, URP 17.2 (Forward+), yeni Input System (`activeInputHandler: 1`).
Oyuncu dükkân sahibidir: gitar stoklar, müşterilere tavsiye verir, kasada satış yapar, ters müşterileri ve hırsızları tokatlayıp kovar, gece yükseltme alıp dükkânı büyütür.
GitHub: https://github.com/BBurakAlbas/pena-muzik (private, `main`).

## Mimari: sahne tabanlı

- Oyundaki her kalıcı obje `Assets/Scenes/MusicStore.unity` sahnesinde durur ve Inspector'dan düzenlenebilir: Game, Main Camera, Güneş, PostFX, EventSystem, HUD, Dükkân (4 seviye), Karakterler.
- Sahneyi, prefab'ları ve malzemeleri `Assets/Editor/SceneBuilder.cs` kurar (menü: **PENA MÜZİK > Sahneyi Yeniden Oluştur**). Yeniden kurmak sahnedeki elle yapılmış değişiklikleri siler. Küçük değişiklikleri doğrudan sahnede veya prefab'da yap.
- Prefab'lar `Assets/Prefabs`: Stand, DenemeKosesi, Kasa, Gitar_*, SokakLambasi, Agac, Araba, Saksi, KahveKosesi, Sahne. Malzemeler `Assets/Art/Materials`, UI sprite'ları `Assets/Art/UI`, post-process profili `Assets/Settings/PenaPostFX.asset`.
- Runtime yalnızca **geçici** objeleri üretir: müşteriler, konuşma balonları, bildirimler, satılınca yeniden stoklanan gitarlar.
- Namespace: `Riff`.

### Önemli bileşenler

- `Core/Game.cs`: durum makinesi, gün döngüsü, ekonomi, itibar, hedefler, yükseltmeler, kayıt. Ayarlar Inspector'da: `prices` (yükseltme fiyatları, kira, maaş), `tuning` (müşteri hızı, sabır, bütçe, gelme olasılıkları, tokat sayısı), `catalog` (gitar ad/fiyat/renk/prefab), zaman ayarları.
- `World/Store.cs`: `Apply(SaveData)` aktif seviyeyi açar, standları kayda bağlar (`Stand.Bind`), köşe, dekor, sahne ve kahve gruplarını açıp kapatır, NavMesh'i yeniden pişirir.
- `World/StoreLevel.cs`: seviye düzeni. Standlar, köşeler, kasa ve adı `NightLight` ile başlayan ışıklar hiyerarşiden otomatik toplanır. Sahneye stand eklemek kapasiteyi artırır.
- `Core/Art.cs`: malzeme, primitive ve sprite üretimi. Edit modunda asset kaydeder, Play modunda bellekte üretir.
- `UI/Hud.cs`: sahnede önceden kurulu paneller (Başlık, Gün Sonu, Mağaza Yönetimi, Duraklatma, Mesaj) ve şablonlar (Satır Şablonu, Kart Şablonu).
- `Actors/`: `Customer` (korutin tabanlı yapay zekâ; personalar: Normal, Merakli, Zengin, Ters, Hirsiz), `Player`, `Staff`, `Humanoid` (primitive gövde ve prosedürel animasyon), `Songs` (Karplus-Strong ile prosedürel şarkı).
- Kayıt: `PlayerPrefs` anahtarı `pena_muzik_save`, `JsonUtility` ile `SaveData`.

## Kurallar

- Edit modunda kurulan ve oyunda okunan her alan serileştirilmeli: `public` veya `[SerializeField]`. Özel, serileştirilmemiş alanlar sahne yüklenince sıfırlanır.
- Glyph güvenliği: yerleşik fontta olmayabilecek semboller (✓, ▶, ★, emoji) kullanma.
- Unity 6 API: `FindAnyObjectByType` ve `FindObjectsByType` kullan.
- Türkçe yerel ayar tuzağı: `ToLower()`/`ToUpper()` yerine `ToLowerInvariant()`/`ToUpperInvariant()` kullan. `com.unity.ai.assistant` ve `com.unity.ai.inference` bu yüzden kaldırıldı.
- `.meta` dosyalarını silme. `Library/`, `Temp/`, `Logs/`, `UserSettings/` klasörlerine dokunma.

## MCP (Unity)

- Paket: `com.coplaydev.unity-mcp` (MCP for Unity v10). `Assets/Editor/McpStdioSetup.cs` stdio köprüsünü port 6400'de başlatır.
- Claude Code kaydı (local scope): `claude mcp add UnityMCP -s local -- uvx --from mcpforunityserver mcp-for-unity --transport stdio`.
- İş akışı: kod değişikliği → `refresh_unity` (compile: request) → `read_console` → gerekirse `execute_code` ile `SceneBuilder.Build()` → `manage_editor` play → `execute_code` ile test → `manage_editor` stop.

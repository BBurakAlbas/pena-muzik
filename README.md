# PENA MÜZİK

Unity 6 ile yapılmış, 3D top-down bir müzik mağazası işletme oyunu.

Küçük bir garaj dükkânıyla başlarsın. Gitarları sergiler, müşterilerin deneme köşesinde çalmasını dinler, kasada satışı kapatırsın. Ters müşterileri tokatlayıp kapı dışarı eder, hırsızları yakalarsın. Kazancınla dükkânı adım adım şehrin efsane müzik mağazasına dönüştürürsün.

**Tasarım notu** · [Kasada sıra varken solo çalınır mı?](docs/solo.md) Beş saniyelik gitar solosunun müşteri sabrını nasıl etkilediğini incele (İngilizce).

## Özellikler

- **Prosedürel dünya:** Dükkân, sokak, karakterler ve gitarlar koddan üretilir. Harici model veya doku kullanılmaz.
- **Gerçek gitar sesi:** Müşteriler denedikleri gitarı Karplus-Strong sentezi ile gerçekten çalar. Acemi, akorcu, virtüöz ve "troll" çalış tarzları var.
- **5 müşteri tipi:** Normal, meraklı, zengin, ters ve hırsız.
- **Demo solo:** Boş deneme köşesinde E ile elektro gitar solosu at, etraftaki müşterileri coştur.
- **Tokatla ve kov:** Ters müşteri 3 tokatta, hırsız 2 tokatta havada takla atarak kapı dışarı uçar. Masum müşteriye vurmak itibarını yerle bir eder.
- **Gün döngüsü:** Dükkân 09:00'da açılır, 21:00'de kapanır. Gün batımında ışıklar değişir, gün sonunda kâr/zarar özeti gelir.
- **4 mağaza seviyesi:** Garaj Dükkânı, Mahalle Mağazası, Müzik Merkezi ve Mega Mağaza.
- **14 yükseltme:** Stand, deneme köşesi, amfi, bayilikler (elektro, bas, vintage), dekor, kahve köşesi, kasiyer, güvenlik, sahne ve müzisyen, otomatik tedarik, reklam.
- **Hedef zinciri:** Son hedef 5 yıldız itibarla "Efsane Dükkân" olmak. Sonrasında sonsuz mod açılır.
- **Otomatik kayıt:** İlerleme her gün sonunda kaydedilir.

## Kontroller

| Tuş | İşlev |
| --- | --- |
| WASD / Oklar | Yürü |
| Shift | Koş |
| E | Satış yap, tavsiye ver, standı stokla, devrilen gitarı düzelt, deneme köşesinde demo solo çal |
| Q | Standın gitar türünü değiştir |
| F / Boşluk | Tokat |
| Fare tekerleği | Zoom |
| Esc | Duraklat |

Gamepad de desteklenir: sol çubuk ile yürü, A etkileşim, X tokat, Y tür değiştir.

## Çalıştırma

1. Projeyi Unity **6000.2.2f1** ile aç.
2. `Assets/Scenes/MusicStore.unity` sahnesini aç.
3. Play'e bas.

## Geliştirici notları

- Oyundaki her şey sahnede durur. Hierarchy'de **Dükkân** altında 4 mağaza seviyesi (Seviye 1–4) var. Oyunda yalnızca kayıttaki seviye açılır; bir seviyeyi düzenlemek için onu aktif yap.
- Standları, deneme köşelerini, lambaları ve arabaları taşıyabilir, kopyalayabilir veya silebilirsin. Stand ve köşe kapasitesi sahnedeki sayıdan otomatik hesaplanır.
- Ortak objeler `Assets/Prefabs` altında prefab: Stand, DenemeKosesi, Kasa, Gitar_*, SokakLambasi, Agac, Araba, Saksi, KahveKosesi, Sahne. Prefab'ı düzenlersen bütün seviyeler güncellenir.
- Oyun ayarları **Game** objesinin Inspector'ında: fiyatlar, kira, maaşlar, müşteri davranışı, gitar kataloğu ve gün süresi.
- Arayüz **HUD** objesinde: başlık ekranı, gün sonu, mağaza yönetimi, duraklatma ve mesaj pencereleri. Mağaza kartları ve özet satırları şablondan üretilir (Kart Şablonu, Satır Şablonu).
- Sahneyi sıfırdan kurmak için menüden **PENA MÜZİK > Sahneyi Yeniden Oluştur** seç. Bu işlem sahnedeki elle yapılmış değişiklikleri siler.

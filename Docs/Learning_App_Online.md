# Arkadaşlar ve çevrimiçi yarış

Uygulamada **Arkadaşlar** sekmesi ve Oyunlar ekranında **Arkadaşınla yarış** girişi var. Sekiz kısa oyunun çocuk ve yetişkin sürümleri iki oyunculu çevrimiçi yarış destekler. 3D hikâye/maceralar mevcut tek oyunculu akışlarını kullanır.

## Oyuncu akışı

1. Doğrulanmış veli, panelinden **Arkadaş yarışlarına izin ver** seçeneğini onaylar. İzin bu cihazdaki profile uygulanabilir. Başka bir cihaz için 10 karakterli kod Arkadaşlar ekranında girilir.
2. Arkadaş kodunu paylaş veya arkadaşının koduyla istek gönder. Karşı taraf isteği kabul eder.
3. Arkadaşındaki **Yarışa davet et** düğmesiyle bir oyun seç. Alternatif olarak **Yarış** ekranından oda aç ve oda kodunu paylaş.
4. İkiniz de **Hazırım** düğmesine basın. Aynı sunucu turu ve beş saniyelik geri sayımla oyun başlar.
5. Oynarken rakibin puanı ve ilerlemesi güncellenir. Önce puan, eşit puanda sunucunun kaydettiği bitirme süresi sonucu belirler; 0,1 saniye içindeki eşit sonuçlar beraberliktir.
6. **Sıralama** ekranında herkesi veya arkadaşlarını; tüm zamanları veya son yedi günü; bütün oyunları veya tek oyunu seçebilirsin. Çocuk/yetişkin sonuçları ayrıdır. Her oyun için en iyi tamamlanmış yarış puanı toplanır; aynı oyunu tekrar oynamak toplam puanı şişirmez.

**Profilim → Ses ve profil ayarları → Yarış hesabımı sil** oyuncunun sunucu hesabını ve ilişkili kayıtlarını kaldırır. Dersi ve yerel hazırlık planını etkilemez. Yarış hizmetine profil adı gitmez. Sunucu rastgele bir takma ad verir.

## Yerel ve canlı sunucu

Proje kökünde `python -m Services.Mobile.server --dev --database .codex_tmp/mobile-local.sqlite3` komutu iki API’yi `127.0.0.1:8787` üzerinden açar. Mobil üretim ayarı Unity’de **Tools → Deprem App → Family → Service Configuration** menüsünden kaydedilir. Mağaza sürümünde oyuncu sunucu adresi değiştiremez. [Kurulum ve işletim](../Services/Mobile/README.md)

## Yarış ve bağlantı kuralları

- Odalar iki kişiliktir; arkadaş daveti belirli kişiye ayrılır. Oda erişimi her istekte doğrulanır.
- Bekleyen oda beş dakikada, oyun beş dakikada sona erer. Bağlantı kopmasında 60 saniye yeniden bağlanma aralığı vardır. Oynayan kişi ayrılırsa tamamlamış rakibin sonucu korunur.
- Ortak tur sunucuda mevcut içerik kataloğundan hazırlanır. Hafıza dizisi, soru seçenekleri ve yakalama eşyalarının akışı aynı turda aynıdır.
- Sunucu çanta, ayırma, eşleştirme, soru, tehlike, sıralama ve hafıza hamlelerini tur içeriğine göre doğrular. Puanı istemci göndermez; sunucu `max(100, 1000 - hata * 75)` ile tamamlanmış oyun puanını hesaplar.
- Yakalamada ortak akış, eşya kimliği, tekrar ve doğuş zamanı sunucuda doğrulanır; çanta ile eşyanın kesişimi istemcide hesaplanır. Tam fizik doğrulaması yapılmaz. Tur içeriği istemciye gönderildiğinden bu sürüm turnuva seviyesinde hile koruması sunmaz.
- Hamleler sıralı numarayla ve idempotent biçimde aktarılır. Kesilen bağlantı aynı hamleyi ikinci kez puanlandırmaz. İlerleme, kabul edilmiş eşyalar ve oda üyeliği tekrar bağlanmada sunucudan okunur.
- Hesap anahtarı 256 bit rastgele değerdir, API'de bearer başlığıyla gönderilir ve veritabanında yalnız SHA-256 özeti tutulur. Arkadaş kodu giriş anahtarı değildir. Bu sürüm e-posta/şifre ve cihazlar arası hesap kurtarma arayüzü içermez.

## Doğrulama

Sunucu testleri:

```powershell
python -m unittest discover -s Tools/LearningApp/Online -p test_online.py -v
```

Testler sekiz oyunun iki yaş modunu, gerçek iki HTTP istemcisini, arkadaş onayını, özel davet erişimini, yeniden denemeyi, sunucuda puan hesaplamayı, veritabanından tekrar açmayı, sıralama filtrelerini ve zaman aşımını kapsar.

Unity EditMode filtreleri: `Deprem.Learning.Tests.LearningOnlineTests` ve mevcut `Deprem.Learning.Tests.LearningAppTests`.

Unity çalışma zamanı kontrolü için önce ayrı test sunucusunu başlat:

```powershell
python -m Services.Mobile.server --dev --database .codex_tmp/learning-online/runtime.sqlite3
```

Otomasyon için `python Tools/LearningApp/verify-family.py` komutu kendi sunucusu ve sentetik velisini hazırlar. Ayrı uzun yarış denetimi için Editor’ı yerel test sunucusunun `DEPREM_FAMILY_TEST_URL`, doğrulanmış test velisinin `DEPREM_TEST_PARENT` ve `DEPREM_TEST_PASSWORD` değerleriyle başlatın. Play modunda **Tools → Deprem App → Review → Run Online Verification** menüsünü açın.

### 5 Ekim 2026 sonucu

- Sunucu: **12/12 test geçti**; 16 oyun/mod kombinasyonu ve iki gerçek HTTP istemcisi dahil.
- Unity EditMode: **23/23 test geçti**; 12 mevcut uygulama testi ve 11 çevrimiçi sistem testi. XML: `ClientExports/DepremApp/Reports/online-editmode-results.xml`.
- Çalışma zamanı: iki Unity istemcisiyle arkadaş isteği/onayı, canlı puan, sahne yeniden açıldıktan sonra yarışa devam, 16 oyun/mod kombinasyonunun UI düğmeleriyle tamamlanması, ortak sonuç, arkadaş sıralaması ve arkadaş çıkarma doğrulandı. Hata veya istisna oluşmadı. Rapor: `ClientExports/DepremApp/Reports/online-runtime-verification.txt`.
- Portre ekran görüntüleri: `ClientExports/DepremApp/Preview/Online/`. Arkadaş ekranındaki aile kartı sonrasında listenin altına taşındı; canlı yarış, lobi ve sonuç düzenleri doğrulanan sürümle aynıdır.
- Çalışma zamanı kontrolü, aynı bilgisayardaki farklı işlerin Unity editörünü kullanması nedeniyle eğitim uygulamasının geçici Unity kopyasında yapıldı. 3D sahneler bu yarış kontrolünde açılmadı. Android/iOS oyuncu derlemesi, Docker konteyneri ve internetteki bir HTTPS dağıtımı bu çalışmada doğrulanmadı.

Teknik başvurular: [UnityWebRequest](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Networking.UnityWebRequest.html), [SQLite](https://docs.python.org/3/library/sqlite3.html), [Gunicorn](https://gunicorn.org/).

# Mobil veli bağlantısı

Çocuk ve veli aynı uygulamayı kullanır. Doğrulanmış veli hangi özellik için izin vereceğini kendi panelinde seçer.

## Uygulama akışı

1. Velinin cihazında **Arkadaşlar → Veli panelini aç** yoluyla hesap açın veya oturum açın.
2. **Yeni veli hesabı oluştur** ekranında görünen adınızı, kendi e-posta adresinizi ve parolanızı girin.
3. İlerleme paylaşımı veya arkadaş yarışı için açıklamayı okuyup **E-postama kod gönder** düğmesine dokunun. Sekiz karakterli e-posta kodunu girip **Velisi olarak izin ver** seçeneğini kullanın.
4. İzni bu cihazdaki profile uygulayın veya 10 karakterli izin kodunu çocuğun **Veli bağlantısı** ya da **Arkadaşlar → Yarış** ekranına girin. Yeni ilerleme izni özeti yalnızca veren veliye açar. Etkin izin, panelden veya ertesi gün gönderilen bağlantıdan geri alınabilir.
5. Çocuk kartından 63 derslik yolda tamamlanan dersleri, kalınan adımı, sekiz kısa oyunun puan ve yıldızlarını, çocuk etkinliklerinden kazanılan XP'yi ve tekrar önerilerini görün.

Veli paneli açıkken 30 saniyede bir yenilenir; elle yenileme de vardır. Her çocuk için en son eşitlenen zaman gösterilir. İnternet olmadığında son alınan rapor açıkça belirtilir. Cihazdaki mevcut seri ve son etkinlik kaydı profil genelindedir; ders, oyun ve tekrar konuları çocuk içeriğine göre filtrelenir. Tekrar önerileri geçmiş yanlış cevapların toplamına dayanır.

Çocuk uygulamasında bağlı velilerin adları ve bağlantıyı kaldırma düğmeleri görünür. **İlerleme paylaşımını kapat** tüm veli erişimini kaldırır. Veli de kendi çocuk bağlantısını veya veli hesabını silebilir. Öğrenme ilerlemesi cihazda korunur.

## Çevrimdışı çalışma ve mobil kayıt

- İnternet ve veli hesabı, ders ve kısa oyunları çalıştırmak için gerekmez.
- Paylaşım varsayılan olarak kapalıdır; eski kayıtlar otomatik olarak paylaşılmaz.
- Paylaşım açıkken yerel ilerlemenin özeti arka planda eşitlenir. Sayfa değişiklikleri ağ işlemini iptal etmez. Veri değişmediğinde tekrar gönderilmez; bağlantı hataları 10–120 saniyelik aralarla yeniden denenir.
- Çevrimdışı paylaşımı kapatma isteği cihazda saklanır. Yeni yüklemeler hemen durur; bağlı velilerin sunucu erişimi bağlantı geri geldiğinde kaldırılır. Ekran bekleyen işlemi belirtir.
- Çocuk cihazının yalnızca kendi ilerlemesine yetkili anahtarı, uygulamanın özel kayıt dizininde `learning-progress-v1.json.family.json` içinde saklanır. Ayrı profiller ayrı anahtar kullanır. Hizmet adresi değişirse eski anahtarlar yeni hizmete gönderilmez.
- Veli parolası ve oturum anahtarı dosyaya yazılmaz. Veli oturumu uygulama arka plana geçtiğinde kilitlenir; rapor belleği temizlenir.
- Sunucuya hazırlık planı, adres, telefon, verilen cevaplar veya yetişkin dersleri gönderilmez. `FamilySnapshot.FromProfile` izin verilen alanları çıkarır; API bunun dışındaki alanları reddeder.
- 3D hikâye ve Yan Yana kayıtları mevcut ortak sistemlerinde kaldığından bu rapor şu anda yerel eğitim dersleri ve sekiz kısa oyunla sınırlıdır.

## Sunucu bulunmayan geliştirme ortamı

`Services/Family/server.py` çalışan bir Python/SQLite API'dir. Geliştirmede ek Python paketi gerektirmez:

```powershell
python -m Services.Mobile.server --dev --database .codex_tmp/mobile-local.sqlite3
```

İki mobil istemcinin adresi `https://deprem.lootbagstudios.net`. Yerel geliştirme için araç penceresinde geçici yerel ayarı kullanabilir veya izole doğrulama betiğini çalıştırabilirsiniz. Yayın adresi boşsa Editor varsayılan olarak `http://127.0.0.1:8787` kullanır. Mobil sürüm HTTPS üzerinden bağlanır.

Yukarıdaki komut iki API için ortak bir geliştirme veritabanı kullanır. Oyun parolaları rastgele salt ve 600.000 PBKDF2-HMAC-SHA256 turuyla, oturum/cihaz anahtarları ve kodlar özet olarak saklanır. Oturumlar 12 saat geçerlidir.

## Mobil yayın için kurulum

Veli ve yarış hizmetleri tek alan adı ve ortak veritabanı kullanır. [Canlı kurulum, fiyat ve saklama](../Services/Mobile/README.md)


Konteyner dışı bir kurulumda Waitress bağımlılığı `Services/Family/requirements.txt` dosyasındadır. Birleşik üretim başlatıcısı yalnız güvenilir ters vekile açık bir ağda çalıştırılmalıdır. Geliştirme için `--dev` yalnız loopback adresinde dinler.

E-posta bu sürümde giriş kimliğidir. E-posta doğrulaması, unutulan parola için e-posta hizmeti ve push bildirim hizmeti henüz bağlı değildir. Bir çocuk profili tek cihaz kaynağı olarak bağlanır; yeni bir telefona tam oyun kaydı taşımak ayrı bir bulut yedekleme özelliğidir.

## Doğrulama

Sunucu testleri:

```powershell
python -m unittest discover -s Services/Family -p test_server.py -v
```

Gerçek Unity UI ve iki bağımsız cihaz istemcisiyle, geçici API/veritabanı ve açık projeye dokunmayan ayrı test projesinde doğrulama:

```powershell
python Tools/LearningApp/verify-family.py
```

Unity yolu farklıysa `--unity` argümanı kullanılabilir. Test projesi `.codex_tmp/family-isolated-*` altında tutulur. Sonuçlar ve gerçek portre ekran görüntüleri `ClientExports/DepremApp/Family/` klasörüne kopyalanır. Raporlar Editor doğrulamasıdır; fiziksel Android/iOS cihaz testi olarak sunulmaz.

5 Ekim 2026 doğrulaması: 12 sunucu testi ve 14 Unity testi geçti. Gerçek UI ile paylaşım izni, tek kullanımlık kod, iki bağımsız istemci, veli girişi ve rapor, arka planda ilerleme eşitleme, çevrimdışı kayıt ve bekleyen erişim kaldırma kontrol edildi. 1080×1920, 750×1334 ve 1080×2340 portre boyutlarında ekran görüntüleri alındı. Unity sonuçları `ClientExports/DepremApp/Family/EditMode.results.xml`, akış raporu `runtime-verification.txt` içindedir. Docker yayını ve fiziksel telefon doğrulaması henüz yapılmadı.

Aile veri modeli ve arayüzü `LearningFamilyModels.cs`, `LearningFamilyService.cs` ve `LearningFamilyViews.cs` dosyalarındadır. İki API aynı SQLite veritabanında kapsamlı izin kullanır. [Ortak hizmet](../Services/Mobile/README.md)

Uygulama kararları için birincil kaynaklar: [OWASP parola saklama](https://cheatsheetseries.owasp.org/cheatsheets/Password_Storage_Cheat_Sheet.html), [Waitress ve ters vekil](https://docs.pylonsproject.org/projects/waitress/en/stable/reverse-proxy.html), [UnityWebRequest](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/Networking.UnityWebRequest.html).

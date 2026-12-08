# Deprem Kahramanları mobil sunucusu

Veli bağlantısı, arkadaş yarışları ve mağaza belgeleri aynı HTTPS adresini kullanır. Veli ve yarış hizmetleri aynı Waitress sürecinde çalışır. İzin geri alındığında veriler aynı SQLite işlemi içinde silinir.

## Kodlu bilgi yarışması

**Oyunlar → Arkadaşınla yarış** üzerinden oda açılır veya sekiz karakterli kodla odaya katılınır. Odada 24 oyuncuya kadar aynı kategoriden altı soru oynanır. En az iki oyuncu gerekir. Başlama eşiği 2 oyuncuda 2, 3 oyuncuda 2, 4 oyuncuda 3 hazır oyudur. Otomatik odada eşik dolunca geri sayım başlar. Yönetilen odada yönetici eşik dolduktan sonra başlatır ve her sorunun sonuç ekranından sonraki soruya geçer. Yönetici oyuncu sayısına dahil değildir.

Odanın durumu tek sunucu sürecinin belleğindedir. Birden fazla sunucu kopyası aynı oda kodlarını paylaşmaz. Sağlık yanıtında `quizRooms: true` görünür. Bir dağıtım yeniden başlatıldığında açık odalar kapanır. Sistemde kişisel isim veya profil bağlantısı yoktur. Oda anahtarları, oylar, yanıtlar ve maç sonuçları açık oda süresi boyunca bellekte tutulur. Oda en geç 30 dakikada, aktif kullanılmadığında 5 dakikada kapanır. IP’den türetilen kısa ömürlü sayaç oda isteklerini sınırlar.

## Test sunucusu kurulumu

Deplexo Free, Almanya’da çalışan bir uygulama, 128 MB bellek ve 250 MB disk sunar. Kalıcı veri alanı `/data` yolundadır. Ücretsiz planda özel alan adı ve TLS dahildir. Bu kapasite ilk iki cihazlık deneme için seçildi. Mağaza trafiği için kapasite henüz ölçülmedi. [Ücretsiz plan](https://deplexo.com/free-hosting) · [Sunucu konumu](https://deplexo.com/) · [Kalıcı disk](https://docs.deplexo.com/operations/storage/)

1. LootBAG hesabıyla Deplexo’da **Deploy → Upload ZIP** seçin. `Builds/MagazaKontrol/deprem-sunucu-test.zip` dosyasını yükleyin ve Free planını kullanın. ZIP’in kökündeki `deplexo.yaml` Dockerfile’ı, 8787 portunu ve `/data/mobile-test.sqlite3` veritabanını seçer. Sağlayıcının verdiği HTTPS adresinde `/health` ve `/belgeler/gizlilik.html` açılabilir. SMTP tanımlandığında sağlık yanıtında `consentMailConfigured` değeri `true` görünür. [Deplexo dağıtımı](https://docs.deplexo.com/getting-started/quickstart/)
2. Deplexo **Domains** bölümünde uygulamaya `deprem.lootbagstudios.net` adını ekleyin. Wix’te **Domains → lootbagstudios.net → Manage DNS Records** altında panelin verdiği doğrulama TXT kaydıyla trafik CNAME kaydını ekleyin. Wix alan adını kendisi ekliyorsa yalnızca ana bilgisayar kısmını yazın. Deplexo’da **Verify** seçin. Sertifika hazır olduğunda `https://deprem.lootbagstudios.net/health` adresini ve gizlilik sayfasını açın. [Deplexo alan adı](https://docs.deplexo.com/guides/domains/) · [Wix DNS](https://support.wix.com/en/article/adding-or-updating-cname-records-in-your-wix-account)
3. Deplexo’da **Env** bölümüne kurumsal SMTP ayarlarını özel ortam değişkenleri olarak girin. Gönderim sunucusu için `PARENT_SMTP_HOST`, port için `PARENT_SMTP_PORT`, kimlik bilgileri için `PARENT_SMTP_USER` ve `PARENT_SMTP_PASSWORD`, yetkili gönderen adresi için `PARENT_MAIL_FROM` kullanılır. Port 465 doğrudan TLS, 587 STARTTLS kullanır. `PARENT_PUBLIC_ORIGIN` geri alma bağlantılarının HTTPS kök adresidir. Varsayılan adres `https://deprem.lootbagstudios.net`.
4. Test paketini kalıcı test veri birimiyle çalıştırın. `/health` içindeki `consentMailConfigured`, gönderim ayarlarının varlığını gösterir. Gerçek bir posta kutusuna ulaşması ayrıca sınanır.

## Veli hesabı ve özel oda denemesi

1. Veli panelinden kayıt olup ilgili özelliği seçin. E-postaya gelen sekiz karakterli kodu aynı özelliğin ekranına girin.
2. İlerleme iznini bir test profiline uygulayın. Çocukta bir ders tamamlayıp izin veren velinin panelini yenileyin.
3. Yarış için iki test profiline ayrı ayrı izin verin. Bir cihazda oyun seçip oda oluşturun, geçici oda kodunu diğer cihazda girin. Her iki cihazda yarış sonucunu ve kişisel sıralamayı kontrol edin.
4. İzni panelden geri alın veya etkin izin için 24 saat sonra gönderilen e-postadaki bağlantıyı kullanın. Test sonrasında test profillerini ve hesaplarını kendi ekranlarından silebilirsiniz.

İkinci telefon yoksa komutu proje kökünde çalıştırabilirsiniz. Veli panelinde sırayla bir ilerleme ve iki yarış izni üretin, her kodu kendi bilgisayarınızdaki isteme girin. Program test sunucusuna iki bağımsız oyuncu olarak bağlanır, özel yarışı oynar, iki sonuç ekranını ve kişisel sıralamayı karşılaştırır. Çıkarken kendi oluşturduğu ilerleme paylaşımını ve yarış hesaplarını kaldırır. Veli hesabı bir sonraki oturumda kullanılabilir.

```powershell
python -B Tools/LearningApp/check_mobile_pilot.py https://deprem.lootbagstudios.net
```

```powershell
python -B Services/Mobile/package.py --deplexo test Builds/MagazaKontrol/deprem-sunucu-test.zip
```

## Kendi Linux sunucusunda kurulum

Docker Engine ve Compose kurulu Linux sunucusunda `deprem-sunucu.tar.gz` arşivini açın. HTTPS adresinin A kaydını sunucuya yönlendirin ve TCP 80/443 portlarını açın. Yalnızca işletmecinin okuyabildiği `/etc/deprem-mobile.env` dosyasına (izin 600) `SERVICE_DOMAIN` ve yukarıdaki kurumsal SMTP ayarlarını yazın. Test için dosyaya `DEPREM_STAGE=test` ekleyin ve ayrı bir Compose projesi (`-p deprem-mobile-test`) kullanın. Canlı projenin varsayılan veri birimi `deprem-mobile_data` adını taşır. Caddy TLS sertifikasını ve genel belge sayfalarını sunar.

```sh
docker compose --env-file /etc/deprem-mobile.env -f Services/Mobile/compose.yaml up --build -d
```

## Saklama ve kurtarma

SQLite, kalıcı birimde WAL kipinde çalışır. E-posta kodu 15 dakika, çocuk profiline uygulanan izin kodu 10 dakika, veli oturumu 12 saat geçerlidir. Etkin izinlerin ikinci bildirimi 24 saat sonra işlenir. Teslim başarısız olursa gönderim yeniden denenir. Saatlik temizlik süresi dolmuş kayıtları, 24 saati dolduran güvenlik sayaçlarını ve kapanan paylaşımın teknik kaydını kaldırır. Yarış hesabı 365 gün hareketsiz kalırsa silinir. Veli 365 gün panele girmemiş ve bağlı çocukların ilerleme aktarımı veya yarış etkinliği de bu süreyi aşmışsa veli hesabı ve onun izinleri de silinir. Kullanıcı silmesi ve izin iptali bu süreyi beklemez. Uygulama erişim isteklerini kaydetmez. Kendi sunucusunda Caddy erişim günlüğü kapalıdır ve konteyner günlükleri boyutla döner. Deplexo’nun altyapı günlükleri sağlayıcının ayrı saklama koşullarına tabidir.

LootBAG uygulaması kullanıcı veritabanının zamanlanmış yedeğini oluşturmaz. Sağlayıcının yedekleme ve günlük sürelerini mağaza sürümünden önce sözleşmeyle teyit edin. Konteyner güncellemesinde veri birimini koruyun. Sunucu diski kaybolursa çevrimiçi kayıtlar geri getirilemez. Yedekleme etkinleştirilirse önce ülkeyi ve saklama süresini belirleyip silme işlemlerinin geri yüklemede de korunmasını sağlayın ve politikayı güncelleyin. Destek posta kutusunun barındırma ve saklama ayarlarını yayıncı kendi posta sağlayıcısından teyit eder.

## Yerel çalışma

```powershell
python -B -m Services.Mobile.server --dev --database .codex_tmp/mobile-local.sqlite3
python -B -m unittest discover -s Services/Family
python -B -m unittest discover -s Tools/LearningApp/Online
python -B -m unittest discover -s Services/Mobile
python -B Tools/LearningApp/verify-family.py
python -B Tools/LearningApp/sync-store-docs.py --check
```

Yerel hizmet `127.0.0.1:8787` üzerinde dinler. Unity doğrulaması yalıtılmış veritabanını ve yalnızca testte etkin bir posta kutusunu kullanır.

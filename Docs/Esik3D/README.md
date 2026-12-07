# EŞİK — tam 3D uyarlama

Eşik, Deprem uygulamasının **Oyunlar** sayfasındaki **3D Maceralar** listesinden açılır. Yeni Oyun ekranında Deprem veya Sel seçilir. Sağ üstteki ev düğmesi eğitim uygulamasına döner.

Mobil derlemede Eşik’in beş sahnesi bulunur. Ana menüden depremde eve, selde okul çıkışına gidilir. Selin akşam bölümü ve ortak final de pakete dahildir. Entegrasyon yerel Eşik 3D projesindeki dikey mobil sahneleri, özgün oynanış yöneticilerini ve dokunmatik kontrolleri kullanır. Kaynak oyun ve sanatçı bilgileri [varlık künyesinde](ASSET-SOURCES.md) yer alır.

## 13 Kasım tarihli kaynak alım kaydı

Aşağıdaki teknik durum, sürüm ve üretim planı Eşik uyarlamasının başlangıcına aittir.

## Kaynak ve çalışma alanı

- Orijinal depo: https://github.com/MahmutErenCiftci/Gamejam
- Yerel proje: `C:/Users/Gokturk/Documents/GitHub/Esik-3D`
- Çalışma dalı: `codex/esik-3d`
- Kaynak remote: `upstream`
- Başlangıç dalı: `dev`
- Başlangıç commit'i: `477297422ccc054bcedc99821da03655202c4a9d`
- Son yayımlanmış referans: `v0.9.1`, commit `51072af8b83b0e2666df443cd453838b87fc8774`
- Başlangıç ile v0.9.1 arasında `Assets`, `Packages` ve `ProjectSettings` farkı yok.
- Tam Git geçmişi, yedi sürüm etiketi ve 3.576 takip edilen dosya indirildi. `.gitattributes` içinde LFS filtresi yok.
- Orijinal Windows arşivi: `C:/Users/Gokturk/Documents/GitHub/Esik-3D-Reference/ESIK_v0.9.1_Windows.zip`
- Açılmış referans oyun: `C:/Users/Gokturk/Documents/GitHub/Esik-3D-Reference/v0.9.1/ESIK.exe`
- Arşiv boyutu: `59.372.595` bayt.
- Arşiv SHA256: `57364a80ea2c0cd3a34503d865d2648efa686e1d2dabd2a1b703d2cc99edea84`; GitHub release digest'i ile eşleşti.

## Tam paket kapsamı

| Kaynak sahne / sistem | 3D uyarlamada karşılığı |
|---|---|
| `MainMenu` | Açılış, bölüm seçimi, ayarlar, Türkçe arayüz ve oyun giriş akışı |
| `EarthquakeHome` | Evde dolaşma, hazırlık etkileşimleri, afet çantası, kitaplık sabitleme, depremde korunma, deprem sonrası tehlikeler, tahliye ve toplanma alanı |
| `FloodSchool` | Okul çıkışı ve köprü başlangıcının 3D mekân ve sahnelemesi |
| `FloodEvening` | Yağmurlu mahalle, kapalı yol ve alternatif rota, çevresel tehlikeler, olaylar, haber/söylenti etkileşimleri, ritim/itme etkileşimi, ipuçları ve apartman/PIN finali |
| `GameEnd` | İki bölümün sonuçları ve ortak kapanış |
| Ortak sistemler | Diyaloglar, görev yönlendirmesi, geri bildirimler, sonuç raporları, ses/müzik, duraklatma, tekrar ve menüye dönüş |
| Deprem uygulaması | Oyunlar menüsünden açılma, uygulamaya geri dönüş, mevcut profil ve kayıt davranışlarıyla uyum |

Kaynak `GameFlow` iki sırayı destekliyor: Deprem → Sel → final ve Sel → Deprem → final. İki sıra da korunacak ve doğrulanacak. Başarısızlık, tekrar ve bölümü geçme yolları ayrıca envantere alınacak.

Kaynakta Orman Yangını ve Heyelan kilitli “Yakında” seçenekleridir; oynanabilir kaynak bölümleri sayılmaz. Tam uyarlamanın mevcut içerik tabanı deprem ve seldir.

3D teslim; gerçek 3D çevre, karakter, nesne, çarpışma, animasyon, kamera ve ışık düzenini kapsar. Mevcut 2D görseller; hikâye, kompozisyon ve sanat referansı olarak korunur. Kamera açısı ve son görsel stil ilk 3D sahne incelemesinde netleştirilecek.

## Üretim kuralları

- Kullanıcının doğrudan talimatı: zorunlu olup başka çözüm kalmadıkça yeni runtime C# yazılmayacak.
- Öncelik sahnede hazırlanmış nesne ve bileşenler, prefab'lar, mevcut manager'lar, Animator, Timeline, UnityEvent ve uygun yerlerde mevcut Visual Scripting altyapısıdır.
- Toplu kurulum gerekiyorsa Editor araçlarıyla kalıcı sahne/asset üretimi tercih edilecek. Oyun açılırken çevre ve arayüz üreten yeni sistem kurulmayacak.
- Kaynaktaki her runtime scripti otomatik olarak yeniden yazılmayacak. Oyun akışı ile 2D fizik/görselleştirme bağımlılıkları ayrı değerlendirilecek; yalnız gerekli uyarlamalar yapılacak.
- `GameFlow`, `GameSession`, `GameSceneRouter`, diyalog verileri ve mevcut görev/bölüm yöneticilerinin yeniden kullanımı incelenecek.
- Kaynak geliştiricilerin isimleri, kaynak beyanları ve üçüncü taraf varlık kayıtları korunacak. Uyarlama/yayın hakları ve eksik varlık kaynakları yayın hazırlığında netleştirilecek.

## Teknik başlangıç

| Konu | EŞİK kaynağı | Deprem uygulaması |
|---|---|---|
| Unity | `6000.6.6f1` | `6000.0.58f2` |
| URP | `17.6.0` | `17.0.4` |
| Input System | `1.20.0` | `1.14.2` |
| Sunum / kontrol | İzometrik 2D, klavye/fare ağırlıklı | Mobil arayüz ve mevcut 3D oyunlar |

EŞİK'in istediği Editor sürümü bu makinede kurulu değil; mevcut kurulumlar `2022.3.62f3` ve `6000.0.58f2`. Bu alım sırasında proje eski Editor ile açılmadı ve paket/sürüm yükseltmesi yapılmadı. Entegrasyon yolu sürüm ve paket uyumluluğu incelendikten sonra seçilecek.

Özellikle incelenecek bağımlılıklar: `Rigidbody2D`/`Collider2D`, sprite sıralama ve kamera, klavyeye bağlı `GameInput`, çalışma anında kurulan UI ve bölüm statik durumları. Örneğin `PreparationQuestHUD.Awake` arayüzü oluşturuyor; görsel düzenlemeler için kalıcı sahne/prefab karşılığı değerlendirilecek.

## Üretim sırası ve kabul

1. Referans oyunu her iki bölüm sırasıyla oyna; sahne, etkileşim, sonuç, başarısızlık ve tekrar envanterini tamamla. İncelenen build ile kaynak eşleşmesini koru.
2. Ortak 3D karakter, dolaşma/etkileşim, kamera ve sahne ölçüsünü kur. PC ve dokunmatik kullanım için kontrolleri değerlendir.
3. Deprem bölümünün tüm akışını ve mini oyunlarını 3D sahnelere taşı.
4. Okul/köprü ve akşam seli akışını, bütün olay ve final etkileşimleriyle taşı.
5. Menü, ayarlar, diyalog, ses, yönlendirme, rapor ve kapanışı tamamla; Deprem uygulamasına oyun girişi ve dönüşünü bağla.
6. İki bölüm sırası, yanlış karar/tekrar, duraklatma, uygulamaya dönüş, görüntü oranları ve gerçek hedef cihaz davranışlarını doğrula. Tam paket teslimi iki bölümün de sonuna ulaşılmasını gerektirir.

## Bu alımın doğrulaması

- Git clone başarıyla tamamlandı; başlangıç çalışma ağacı temiz.
- `git fsck --full --no-reflogs` hatasız tamamlandı.
- `git diff v0.9.1 HEAD -- Assets Packages ProjectSettings` boş.
- Referans Windows ZIP'i release boyutu ve SHA256 ile doğrulandı.
- 3D dönüşüm, Unity derlemesi ve referans oyunun oynanış testi henüz yapılmadı.

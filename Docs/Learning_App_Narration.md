# Türkçe anlatım ve kişisel tekrar

Çocuk yolunda 21 bölüm ve 63 kısa ders var. Kişisel tekrarda Nisa önce ekrandaki senaryoyu, sonra soruyu, ardından şıkları gösterildikleri sırayla okur. **Dinle** aynı diziyi baştan oynatır. Ses dosyaları uygulamayla birlikte gelir ve çevrimdışı çalışır.

**Doğru Davranışı Seç** quizinde 25 konuda 86 soru vardır. Her tur altı sorudur. Tek kişilik quiz, çocuğun henüz görmediği sorulara öncelik verir. Yanlış yanıttan sonra iki başka soru tamamlandığında Nisa aynı konuyu başka bir senaryoyla sorar. Tur sona erdiğinde veya uygulama kapandığında bekleyen tekrar o profilde saklanır. Çevrimiçi yarışta iki oyuncu sunucunun seçtiği ortak soruları görür.

**Günlük kişisel tekrar**, 63 çocuk dersindeki 189 soru ile quizdeki 86 soruda yapılan yanlışları birlikte değerlendirir. Her ders iki veya üç sorudan oluşur. Genel havuzda 45 konu için 158 sesli senaryo bulunur. Aynı konu hem derste hem quizde kaçırılmışsa birlikte çalışılır.

Aile planı, haberleşme ve acil çantayla ilgili 74 ders sorusu ve 29 quiz sorusunda çocuğun seçtiği yanlış şık ayrıca kaydedilir. Bu 182 yanlış seçenek için katalogda 59 takip sorusu ve 312 farklı senaryo vardır. Örneğin telefon hatları yoğunken herkesi aramayı seçen çocuk kısa mesaj göndermeyi çalışır. Aynı soruda buluşma yerini olaydan sonra seçen çocuk, ailesiyle bu kararı ne zaman vermesi gerektiğini çalışır. Çanta sorularında çocuk karıştırdığı iki eşyayı belirli bir iş için karşılaştırır.

Şıkların ekrandaki sırası değişse de takip sorusu seçilen cevaba bağlı kalır. Çocuk günlük derste tekrar yanılırsa aynı kararı ertesi gün başka bir durumda dener. Doğru hatırladığı kararlar aralıklı tekrar takvimine girer. Nisa her takip sorusunda ekrandaki senaryoyu, soruyu ve iki seçeneği sırayla okur. Eşlemeler ve senaryolar `Tools/LearningApp/choice-practice.mjs` dosyasındadır.

Çocuk günlük tekrarda yanlış yanıtladığı konuları ertesi gün başka senaryolarla yeniden çalışır. Bu konular önce seçilir. Kalan sorularda hem ders hem quiz yanlışlarına yer ayrılır. Aynı gün bir konuda verilen yanıtlar tek tekrar sayılır. O konuda bir yanlış varsa aralık bir güne döner. Verilen yanıtların hepsi doğruysa sonraki tekrar için sırasıyla 2, 4, 7, 14 ve 30 gün beklenir. Yeni bir ders veya quiz yanlışı o konuyu daha erken geri getirir. Çocuk günlük dersi yarıda bıraksa da verdiği yanıtlar hesaba katılır. Tekrar günü geçtiyse konu, çocuk döndüğünde çalışılabilir. Henüz zamanı gelen konu yoksa ders haritası sıradaki tekrara kaç gün kaldığını gösterir.

Ders haritasından, ders listesinden ve ders ya da quiz sonuç ekranından tekrara girilebilir. Çocuk günlük dersi açana kadar yeni bir kaynaktan gelen yanlış da plana katılabilir. Başladıktan sonra sorular ve şık sırası o gün için korunur. Uygulama yeniden açıldığında sıradaki sorudan devam edilir. Yeni günlük ders, önceki günlük derste kullanılan senaryoları atlar. Nisa önce senaryoyu, sonra soruyu ve şıkları ekrandaki sırayla okur. Bitirilen günlük ders seriye bir etkinlik ekler. Derse özgü tekrar metinleri `Tools/LearningApp/daily-lesson-practice.json` dosyasındadır.

Günlük dersin sonunda çocuk doğru sayısını, iyi hatırladığı konuları ve yarın başka bir senaryoyla çalışacağı konuları görür. Aynı konuda bir yanlış varsa o konu yalnızca yarının listesinde görünür. Nisa her dolu grubun başlığını ve her konunun ekrandaki kısa hatırlatma cümlesini okur. Çocuk **Dinle** ile özeti yeniden dinleyebilir. Tamamladığı derse aynı gün **Özeti gör** ile dönebilir.

42 yeni dersin her birinde bir okuma kartı, bir durum sorusu, bir doğru-yanlış sorusu ve önceki bir beceriyi yoklayan bir soru bulunur. `Tools/LearningApp/practice-courses.json` ders metinlerini içerir. `node Tools/LearningApp/study-content.mjs` yüklü Unity kataloğunu günceller. `python Tools/LearningApp/import-nisa-excerpts.py` FFmpeg ile mevcut Nisa kayıtlarından cümleleri ve çanta senaryolarında geçen eşya adlarını birleştirir. FFmpeg yolu `--ffmpeg` ile verilebilir.

## Stüdyo kayıtları

### Nisa seslendirmesi · elevenlabs.io

Bu depodaki Nisa deneme kayıtları arasında ElevenLabs Free planında üretilen sesler bulunur. Bu kayıtlar ticari kullanım lisansı taşımaz. Çocuklara yönelik mağaza dağıtımı öncesinde kullanılan kayıtların lisansı ve ElevenLabs’in çocuklara yönelik uygulamalar için yazılı onay koşulu doğrulanmalıdır. [ElevenLabs yayın koşulları](https://elevenlabs.io/docs/help-center/legal/can-i-publish-the-content-i-generate-on-the-platform) · [ElevenLabs kullanım politikası](https://elevenlabs.io/use-policy)

İlk stüdyo üretiminde Nisa – Encouraging, Friendly and Soft sesi, Eleven v4 modeli ve `[gently]` yönlendirmesi kullanıldı. Aşağıdaki üretim geçmişi 1 Ekim 2026 tarihli arşivi anlatır.

ElevenLabs kuyruğu ve üretim kanıtları `ClientExports/DepremApp/Narration/ElevenLabs` klasöründedir. `queue.json` 668 benzersiz klibi içerir; her kayıt metin ve ses ayarına göre sabit bir kaynak kimliği taşır. `checkpoint.json` üretimin tamamlanma durumunu, `Receipts` özgün dosya adlarını ve SHA-256 özetlerini, `Originals` indirilen sesleri saklar. Hesap değiştirilince tamamlanmış klipler yeniden üretilmez. API anahtarı projeye eklenmemiştir.

1 Ekim 2026 itibarıyla üretim ve içe alma **668/668 klip ile tamamlandı**. Son hesapta kalan 54 klip üretildi; sırada veya indirmesi bekleyen kayıt yoktur. İlk dört hesaptaki kullanılabilir krediler tüketildi; son 4.463 karakter beşinci hesapla tamamlandı. Yeni hesap veya API anahtarı değişimi gerekmiyor. Anahtar proje dışında kalır; uygulama yalnızca yerel ses dosyalarını kullanır.

Tamamlanan **668 MP3** çözümlendi, ses özetlerinin birbirinden farklı olduğu ve mono 44,1 kHz olduğu doğrulandı. Toplam yeni ses süresi **3083.3 saniye** (yaklaşık 51 dakika 23 saniye). Son içe alma sonrası Unity EditMode **12/12**, uygulama içi anlatım akışı **31/31** kontrol geçti. Güncel kanıtlar `ElevenLabs/audio-audit.json`, `runtime-report.txt`, `lesson.png` ve `settings.png` dosyalarındadır. `checkpoint.json` tamamlanmış durumu taşır.

## Kullanıcı deneyimi

- Çocuk modunda ders kartı, soru ve seçenekler otomatik okunur. Seçeneklerin okuma sırası ekrandaki sıradır; mini oyundaki rastgele sıralama da korunur.
- Yanıt verince eski ses kesilir ve açıklamaya geçilir. Yanlış yanıtın önünde “Birlikte bir daha düşünelim” duyulur. Ses bitmeden devam edilebilir.
- Sekiz mini oyunun yönergeleri seslendirilir. Hafıza oyunu ilk yönerge bitmeden örnek sırayı göstermez. Ses kapalıysa ses için beklemez.
- Derslerde ve oyunlarda **Dinle / Baştan dinle** ve **Durdur** bulunur. Rehber kartları ve yetişkin dersleri isteğe bağlı dinlenir.
- Konuşma sırasında arka plan müziği yumuşakça kısılır; konuşma bitince geri gelir. Genel ses ve anlatıcı ses düzeyi birlikte uygulanır.
- Sayfa değişimi, modal açılması ve 3D sahneye geçiş mevcut anlatımı durdurur. Uygulamanın arka plana alınması konuşmayı duraklatır.
- Profil → Ayarlar → Sesli anlatım bölümünde anlatıcıyı kapatma, çocuk modunda otomatik okumayı kapatma, ses düzeyi ve ses örneği bulunur. Tercihler kişi başına saklanır.
- Ayarlarda sesin yapay zekâyla üretildiği açıkça belirtilir.

## Metin ve ses üretimi

`Tools/LearningApp/narration-copy.json` çocuklar için yazılmış 21 ders girişini, sekiz oyun yönergesini ve hedefli metin düzeltmelerini içerir. Kısa cümleler, çocuğa doğrudan hitap, yetişkinden yardım isteme ve yargılamayan geri bildirim tercih edilir. Çocuğa araç kullanma veya ağır mobilya sabitleme görevi verilmez. Korkmanın normal olduğu belirtilir; korunma hareketi nefes egzersizinden önce gelir. Kısa mesajın mutlaka ulaşacağı veya sabitlenen eşyanın asla devrilmeyeceği söylenmez.

Bu metinler içerik yeniden içe alındığında da `import-content.mjs` tarafından uygulanır. Anlamlı içerik değişikliğinden sonra ses manifesti ve dosyaları yeniden üretilmelidir; eski ses metniyle eşleştirme yapılmaz.

```powershell
python -X utf8 Tools/LearningApp/import-elevenlabs.py status
# ElevenLabs web arayüzünde queue.json içindeki prompt ile aynı sesi üretip MP3 indir.
python -X utf8 Tools/LearningApp/import-elevenlabs.py import --index 0 --audio "C:/path/to/elevenlabs-export.mp3"
# Doğrulanmış web indirme kayıtlarını toplu içe almak için:
python -X utf8 Tools/LearningApp/import-elevenlabs.py import-web
```

`ffmpeg` ve `ffprobe` PATH üzerinde bulunmalıdır. `plan` ağ erişimi olmadan sıralı kuyruğu oluşturur. `import` ses dosyasını doğrular, ses yüksekliğini dengeler ve ancak bundan sonra manifesti atomik olarak günceller. İndirmesi eksik veya belirsiz olan kayıtlar tamamlanmış sayılmaz. Önceki manifest yedeklenir. Eski `generate-narration.py` ElevenLabs geçişi başladıktan sonra çalışmayı reddeder; yeni sesleri yanlışlıkla eski sağlayıcıyla değiştirmez. Hizmete yalnızca uygulamanın eğitim metinleri gönderilir; profil verileri gönderilmez.

API ile toplu devam etmek için `generate-elevenlabs.py` hazırlanmıştır. `--prepare` anahtar veya ağ bağlantısı istemez; `--preflight` yalnızca Nisa sesi ve kalan kotayı okur. Bu kontrol üretim yetkisini doğrulamaz: mevcut ücretsiz hesap Nisa ile API üretimine `402 payment_required` döndürmüştür. [ElevenLabs, ücretsiz planda Voice Library seslerinin API üretimini desteklemez](https://elevenlabs.io/docs/overview/capabilities/text-to-speech). Web üzerinden üretim ve API üzerinden geçmişteki hazır kaydı indirme doğrulanmıştır; `--recover-only` yeni üretim başlatmadan ilk eksik kayda kadar bu dosyaları içe alır. Diyalog geçmişindeki ses ve metin, üst seviye alanlar yerine `dialogue` dizisinden eşleştirilir. Uzun metinlerle yapılan geçmiş araması `400 invalid_parameters` döndürebildiğinden aramada ilk 100 karakter kullanılır; indirilecek kayıtta tam metin, ses ve model yine birebir doğrulanır. Aynı başlangıca sahip yanlış metin, farklı ses ve farklı modelin seçilmediği çevrimdışı kontrolle doğrulandı.

Üretim yetkisi olan bir hesapta API üretimi için açık bir `--max-characters` bütçesi gerekir. Anahtar `ELEVENLABS_API_KEY` ortam değişkeninden veya proje dışındaki `~/.codex/elevenlabs-api-key.txt` dosyasından okunur. Araç aynı ses/model/metinle eşleşen geçmiş kaydını önce kontrol eder. Sonucu belirsiz bir ücretli isteği otomatik tekrarlamaz. Hesabın bu sesi API üzerinden kullanma yetkisi yoksa başka sese geçmeden durur. Bütçe sınırı, ücretsiz geçmiş kaydı kullanımı ve belirsiz istek koruması çevrimdışı kontrollerle doğrulanmıştır; canlı API üretimi bu hesapta kullanılamamıştır.

```powershell
python -X utf8 Tools/LearningApp/generate-elevenlabs.py --preflight
python -X utf8 Tools/LearningApp/generate-elevenlabs.py --recover-only
```

- Katalog: `Assets/LearningApp/Resources/LearningApp/Narration/manifest.json`.
- Güncel katalog 1.206 metni 1.205 ayrı ses dosyasına bağlar. Özgün Nisa kayıtlarından alınan 117 kısa kesit, iki parçalı 313 okuma, eşya adlarıyla oluşturulan 105 çanta senaryosu ve yarının senaryolarını tanıtan bir sesli özet başlığı içerir.
- ElevenLabs: mono, 44,1 kHz, 128 kbps MP3; ses yüksekliği dengelenmiştir. Etkin manifestte tüm dosyalar ElevenLabs Nisa kaydıdır.
- Unity içe alma: Vorbis, bellekte sıkıştırılmış ses, ön yükleme kapalı. Oynatıcı bir klibin ses verisi hazır olduktan sonra çalar; aktif klip tamamlanınca bırakılır.
- ElevenLabs ses örneği: `ClientExports/DepremApp/Narration/elevenlabs-nisa-ornek.mp3`. Önceki `kadin-anlatici-ornek.mp3` eski sağlayıcıya aittir.

## Doğrulama

1. Unity'de `Assets > Refresh`.
2. `Tools > Deprem App > Narration > Configure Audio Imports`.
3. EditMode testi: `Deprem.Learning.Tests.LearningAppTests`.
4. `Tools > Deprem App > Review > Play App`.
5. `Tools > Deprem App > Narration > Verify Runtime`.

Ses kapsamı testi derslerde, quizde ve kişisel tekrarda kullanılan senaryoları, soruları, seçenekleri, açıklamaları ve rehber metinlerini denetler. Unity her benzersiz klibi yükler, süresini ve kanal sayısını doğrular. Quiz ve kişisel tekrar kontrolleri ayrıca AudioSource üzerinde çalan klipleri ekrandaki metinlerin sırasıyla karşılaştırır.

Tüm ElevenLabs kayıtları tamamlandıktan sonra EditMode **12/12**, çalışma zamanı **31/31** kontrol geçti. Güncel ses çözümleme denetimi `ElevenLabs/audio-audit.json`, çalışma zamanı sonucu `runtime-report.txt` içindedir. Birden fazla klibin sırayla bitmesi, otomatik ses temizliği, bekleyen başlangıcın sayfa değişiminde iptali ve ses sıfırdayken hafıza oyununu bekletmeme kontrolleri korunur.

Kontroller Unity Editor içindir. Fiziksel Android/iOS cihazındaki hoparlör, kulaklık ve işletim sistemi ses kesintileri ayrıca cihazda denenmelidir.

## Kaynaklar

- [ElevenLabs: Üretilen kayıtların geçmişini listeleme](https://elevenlabs.io/docs/api-reference/history/list).
- [ElevenLabs: Eleven v4 ve model bilgisi](https://elevenlabs.io/docs/overview/models).
- [ElevenLabs ses üretim arayüzü](https://elevenlabs.io/app/speech-synthesis/text-to-speech).
- [Microsoft: Türkçe kadın sesi tanımı](https://learn.microsoft.com/en-us/azure/ai-services/speech-service/language-support).
- [edge-tts üretim istemcisi](https://github.com/rany2/edge-tts).
- [AFAD: Deprem anında korunma davranışları](https://www.afad.gov.tr/deprem-aninda-neler-yapmalisiniz).


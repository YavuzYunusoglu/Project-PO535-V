# Sessiz Felç • paralel test

Windows’ta **Baslat.cmd** dosyasını aç. Bu proje için Python 3.13 ve PyYAML ile denendi. Başka bir bilgisayarda Python 3.10+ ve `python -m pip install -r requirements.txt` gerekir. Unity açık olmak zorunda değil. Komut örnekleri Simulasyon klasöründe çalışır.

## Hangi modu seçmeliyim?

**1 · Ayrı sohbetlerde oynayan ajanlar**  
`python sim.py serve -n 3` üç benzersiz kod verir. Her ajan için önceki konuşmayı devralmayan yeni bir sohbet ve ayrı bir boş çalışma klasörü aç. Yalnız **Ajan** klasöründeki iki dosyayı kopyala ve o ajanın kodunu ver. Ajanın aynı bilgisayarda Python ve yerel bağlantı izni olmalı. Sunucu 127.0.0.1 üzerinde rastgele bir port kullanır. Tüm turlar bitene kadar terminali açık tut. İstemci bağlantısı kesilirse aynı kod ile durum tekrar okunur. Sunucu kapanırsa bitmemiş oturumlar silinir. Bitmiş raporlar kalır.

**2 · Hızlı deneme**  
`python sim.py demo -n 8 --seed 57` sekiz ayrı Python süreci çalıştırır. Botlar rastgele konuşma ve test seçer. Kararları gördükleri bulgulara göre basit eşiklerle verirler. Bu mod bağlantı ve akış testidir. Oyuncu başarı oranı veya zorluk tahmini için kullanma.

**3 · Yerel dil modeli**  
Önce kendi bilgisayarında çalışan, /v1/chat/completions yolunu sunan bir model sunucusu aç. Başlatıcıya model kimliğini ve portunu gir. Araç model kurmaz, internet servisi çağırmaz. Her ajan ayrı bir Python sürecinde çalışır. Model her istekte yalnız o turun görünür verilerini alır. Ajanlar aynı modeli kullanıyorsa davranışları benzer olabilir. GPU kapasitesine göre sunucu istekleri sıraya koyabilir. Model sunucusunun kayıt ve veri paylaşımı ayarlarını ayrıca kontrol et.

```powershell
$env:SF_MODEL = "yerel-model-kimligi"
$env:SF_PORT = "1234"
python sim.py run -n 3 --worker local_worker.py --timeout 7200
```

Hazır model istemcisi mevcut yayınları otomatik olarak dinler, tek seçenek varsa ilerler ve diğer seçimleri modele bırakır. Üç geçersiz JSON yanıtından sonra o tur hata verir. Başka seçim uydurulmaz. Zaman sınırı saniye olarak tüm tur içindir.

**4 · Raporlar**  
Her çalıştırma için sonuclar altında yeni bir klasör oluşur. rapor.html tarayıcıda çevrimdışı açılır. Ajan başlıklarından bulguları, notları ve anonsları incele. kararlar.csv tüm tamamlanan kararları içerir. ajan-XX.json dosyalarında konuşma yolu, test sırası, oyuncu notları, yayınlar ve doğru cevaplar vardır. Bunları oyuncu ajanlarla paylaşma. Bunlar simülasyon çıktısıdır, Unity PlaytestData dosyalarının üzerine yazılmaz.

## Kendi ajanını bağlamak

`python sim.py run -n 4 --worker ajan_a.py --worker ajan_b.py` dosyaları sırayla dağıtır. Her süreç boş bir geçici klasörde açılır. Standart girdiden her adımda UTF-8 tek satır JSON okur. Çıktıya tek satır `{"action": 2, "note": "Kısa not"}` yazıp tamponu boşaltır. Radyo eylemleri "tara", "başla" veya MHz cinsinden sayıdır. Vakalarda action, choices listesindeki id değeridir. Örnek için demo_bot.py dosyasına bak. Terminal günlüklerini stderr üzerine yaz.

Ağ istemcileri için `POST /play` yolunda `Authorization: Bearer <anahtar>` başlığı kullanılır. Kodun noktadan önceki kısmı porttur. Boş JSON nesnesi durumu okur. Eylemde son step sayısını da ver. Eski adım 409, geçersiz eylem 400 döner. Sonuç dosyaları HTTP ile sunulmaz. Cevap anahtarı, gelecek vakalar ve seçilmemiş dallar oyuncu görünümünde yer almaz.

**Sınır** • Kodlar oyun oturumlarını birbirinden ayırır. Dosya sistemi, aynı Windows hesabındaki diğer süreçler ve önceki sohbetler için güvenlik sınırı oluşturmaz. Yalnız güvendiğin Python ajanlarını çalıştır. Katı kör test için projeye ve raporlara erişimi olmayan istemciler veya araç erişimi olmayan yerel model kullan. Yeni oyun bir sohbetin geçmişini temizlemez.

## Simülasyonun kapsamı

- Açılışta CoreScene sırası, Unity GUID bağlantıları, karakter, test, kural, radyo, öğretici, diyalog ve Türkçe metin varlıkları yeniden okunur. Değişiklikleri almak için sunucuyu yeniden başlat. C# akışının Python karşılığı kullanılır. C# davranışı veya veri şeması değişince testleri tekrar çalıştır.
- Test hakları `maxPicks` ile hesaplanır. Test yapmadan karar ekranından geri dönmek hak tüketmez. O gün kullanılamayan testler simülasyonda seçilemez. 14. karantina kabulüyle doğrudan final sabahına geçilir. Benjamin’in tutuklanması yatak tüketmez. İlaç ve madde bilgileri testler yapılana kadar görünmez. Konuşma tepkileri ve seçimlere bağlı yayınlar korunur. İyi son eşiği tüm hastaların yarısından fazlasının karantinaya alınmasıdır.
- Öğretici varsayılan olarak açık. Kapatmak için --skip-tutorial ekle. --seed 57 gibi bir değer temel tohumu sabitler. Her ajan sırayla farklı tohum alır. Model yanıtlarının birebir tekrarlanması garanti edilmez.
- Metin modunda dosya ve defter otomatik görünür. Öğreticinin belge tıklamaları, süreler, fiziksel radyo düğmesi, parazit animasyonu, çizimler, ses, imleç ve pencere davranışı simüle edilmez. Tara komutu sıradaki yayını tek adımda okur. Korsan radyo frekansları sahnedeki aralıklara göre üretilir. Unity’nin rastgele sayı dizisi kopyalanmaz.
- Her oturum 1–64 ajan destekleyen bir gruba aittir. Bu sınır donanım performansı garantisi değildir. Önce 3 ajanla dene.

## Doğrulama

`python -m unittest -v` diyalog dalları, gizli alanlar, haklar, final sınırı, örnek model yanıtları ve üç paralel istemciyi sınar. `python verify.py ..\PlaytestData\DOSYA_complete.json` bir veya daha çok bitmiş Unity kaydını yalnız doğrulama amacıyla oynatır. Seçilen düğüm ve seçenekleri, testleri, kararları, yayın satır sayılarını ve finali karşılaştırır. Bu araç normal oturumlarda içe aktarılmaz. Eski oyun sürümleri ve zorlanmış finaller farklı sonuç verebilir.

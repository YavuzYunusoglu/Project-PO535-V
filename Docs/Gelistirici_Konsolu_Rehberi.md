# Geliştirici Konsolu Rehberi

Sessiz Felç'in geliştirici konsolu, oyunu baştan oynamadan günleri, kararları, testleri, radyoyu ve sonları denemek için var. Editörde ve build'de çalışır. Hoca da build üzerinden kullanabilir.

Kod: `Assets/Scripts/Dev/DevConsole.cs`. Sahneye bir şey eklemek gerekmez, oyun açılınca kendiliğinden kurulur.

---

## 1. Açma ve kullanma

| Tuş | Ne yapar |
|---|---|
| **F1** veya **`** (1'in solundaki tuş, Türkçe klavyede **"**) | Konsolu açar / kapatır |
| **Esc** | Açık konsolu kapatır (oyuna Esc gitmez) |
| **Enter** | Komutu çalıştırır |
| **↑ / ↓** | Önceki komutlar |
| **Tab** | Komut adını, karakter anahtarını veya alt komutu tamamlar. Birden çok eşleşme varsa hepsini listeler |
| **PageUp / PageDown** | Konsol geçmişini kaydırır |

- Konsol açıkken diyalog ilerlemez, kısayollar (R, C, ok tuşları) çalışmaz. Yazarken oyunu bozmazsınız.
- Komutlar büyük/küçük harf ayırmaz. `Decide Walter R` ile `decide walter r` aynıdır.
- **Çift tırnak yazılamaz** (konsolu açan tuş Türkçe klavyede `"`). Metin gereken yerde tek tırnak kullanın: `'released'`.
- Her komut playtest kaydına da yazılır (`PlaytestRecorder.DevCommand`). Konsol kullanılmış bir playtest raporu bunu gösterir.
- Renkler: yeşil = başarılı, kırmızı = hata / hasta, sarı = uyarı veya yanlış karar, gri = ek bilgi.

**Karakter anahtarları** (`walter`, `sophia`, `benjamin`...) her yerde kullanılır. Hepsini görmek için `chars` yazın.

---

## 2. Komutların listesi

`help` hepsini listeler, `help <komut>` örnekleriyle ayrıntı verir.

### Genel

| Komut | Kısa | Açıklama |
|---|---|---|
| `help [komut]` | `?` | Komut listesi veya bir komutun ayrıntısı |
| `clear` | `cls` | Konsolu temizler |
| `hud` | | Sağ üstte küçük bir durum paneli açar/kapatır: gün, kapıdaki kişi, sıra, yatak, kabul edilen hasta, son, hız, dil |
| `speed <x>` | | Oyun hızı (0.1 – 10). Yürüme animasyonları, bekleme süreleri ve radyo hızlanır. Ekran geçişleri ve menüler etkilenmez. **Gerçek playtest öncesi `speed 1` yapın** |

### Durum

| Komut | Kısa | Açıklama |
|---|---|---|
| `status` | `st` | Gün, ev ekranı mı vardiya mı, kapıdaki kişi, sıradakiler, o gün kapalı testler, yatak, son, açık diyalog, dil, kayıt |
| `stats` | | Kabul edilen hasta / toplam hasta, iyi son için gereken sayı, şu anki son |
| `story` | | Şimdiye kadarki her karar, karakter anahtarı, hasta mı, yanlış karar mı |
| `chars [gün\|diseased]` | `list` | Karakterler: gün, anahtar, ad, hasta/sağlıklı, karar. `chars 3` sadece 3. gün, `chars diseased` sadece 12 hasta |
| `char [anahtar]` | `who` | Bir kişinin tüm kaydı: vaka dosyası alanları, gizli ilaç/madde satırları, tasarım notları ve **bütün test sonuçları** (görsel adıyla, görseli eksikse `[no image]`). Anahtar yazılmazsa kapıdaki kişi |

> `char` vakayı tamamen açık eder. Veri kontrolü içindir, oynarken kullanmayın.

### Gün akışı

| Komut | Kısa | Açıklama |
|---|---|---|
| `day <n>` | | n. günün ev ekranına gider. O günün ve sonraki günlerin kararları, diyalog seçimleri ve test hakları geri alınır, radyo baştan kurulur |
| `next` | | Bir sonraki günün ev ekranı (`day <şimdiki+1>` ile aynı) |
| `quarantine` | `q` | Kapıdaki kişiyi hemen içeri alır. Açık diyalog kapatılır, tepki diyaloğu oynatılmaz |
| `release` | `r` | Kapıdaki kişiyi hemen gönderir |
| `arrest` | | Kapıdaki kişiyi tutuklar. Sadece Benjamin'de var |
| `finish [q\|r\|correct\|wrong\|random]` | `fin` | Bugünkü vardiyada kalan herkese karar verir ve günü bitirir. Varsayılan `correct`. Vardiya sonu yazısı ve sonraki günün ev ekranı normal şekilde gelir |

`finish` stratejileri (aşağıdaki `decide` için de geçerli):

- `correct` → hasta içeri, sağlıklı dışarı
- `wrong` → tam tersi
- `random` → yazı-tura
- `q` / `r` → herkes içeri / herkes dışarı

`finish` 14 yatağa saygı duyar. Tek yatak kaldığında durur ve uyarır; kalanlar normal sırayla gelir, son yatağı oyunun kendi akışı doldurur (kapı kapanır, final sabahı açılır).

### Kararlar (oynamadan)

```
decide <anahtar | day n | all | queue> <q | r | a | none | correct | wrong | random>
```
Kısa: `d`

| Örnek | Ne yapar |
|---|---|
| `decide walter r` | Walter gönderildi |
| `decide sophia q` | Sophia içeri alındı |
| `decide benjamin a` | Benjamin tutuklandı (sadece onda var) |
| `decide owen none` | Owen'ın kararı silinir (karar verilmemiş) |
| `decide day 2 correct` | 2. gündeki herkese doğru karar |
| `decide all wrong` | Bütün günlere yanlış karar |
| `decide queue none` | Bugün sırada bekleyenlerin kararlarını siler |

- Gün değişmez. Ama sonraki günlerin radyosu ve diyalog koşulları yeni değerleri **hemen** okur. Açık radyo da yeni yayına geçer.
- Yatak doluysa yeni `q` kararları atlanır ve hangi kişilerin atlandığı yazılır.
- Benjamin dışında birine `a` verilirse atlanır.

### Son

| Komut | Açıklama |
|---|---|
| `ending good\|bad\|auto` | Sonu zorlar. `auto` = oyuncunun kararlarına göre. Final günündeki radyo da değişir |
| `end` | Son ekranını hemen gösterir (kapı onayı olmadan) |

### Vaka / test

| Komut | Kısa | Açıklama |
|---|---|---|
| `test list` | `t` | Kapıdaki kişinin testleri |
| `test <ad>` | | Test sonucunu açar ve vaka dosyasına yazar. Adın başı yeter: `test blood`, `test eye`, `test hand`, `test pulse`, `test skin`, `test urine`. **Diyalogdaki test hakkı harcanmaz.** O gün kapalı bir test (2. gün nabız) yine açılır ama sarı uyarı verir |
| `test all` | | Bütün sonuçları panel açmadan konsola yazar |
| `dialogue` | `dlg` | Açık diyalog: graf, durum, düğüm kimliği, ekrandaki seçenekler (seçenek indeksiyle) |
| `dialogue stop` | | Diyaloğu bitirir. Diyaloğun beklediği bir karar varsa o uygulanır |
| `dialogue restart` | | Kapıdaki kişinin sorgu diyaloğunu baştan başlatır |

### Diyalog değişkenleri

| Komut | Kısa | Açıklama |
|---|---|---|
| `vars [filtre]` | | Bütün değişkenler, ya da adında filtre geçenler (`vars owen`) |
| `var <ad>` | `set` | Bir değişkeni okur |
| `var <ad> <değer>` | | Yazar. `true`, `false`, sayı veya metin |
| `eval <ifade>` | `if` | Diyalog/radyo koşulunu şimdiki değerlerle hesaplar |

Örnekler:

```
vars sophia
var owen_told_tank true
eval walter == 'released' && sophia == 'quarantined'
eval benjamin == 'arrested'
```

> Karakter anahtarlarını (`walter`, `sophia`...) `var` ile değiştirmeyin. Bu sadece değişkeni değiştirir; son hesabı ve `story` eski kararı kullanmaya devam eder. Konsol bunu sarı uyarıyla söyler. Karar için `decide` kullanın.

### Radyo

| Komut | Açıklama |
|---|---|
| `radio` / `radio info` | Günün kanalları: numara, tür (devlet/korsan), frekans, satır sayısı, hangi koşullu dalların çaldığı, bulunmuş mu |
| `radio open` / `radio close` | Radyoyu açar / kapatır (radyo ev ekranında) |
| `radio tune <n>` | Kadranı n. kanala çevirir. Oyuncu ayarlamış gibi ~0,4 sn sonra kilitlenir. Kapalıysa açar. Sadece ev ekranında |
| `radio reload` | Kanallar baştan: bulunmamış sayılır, korsan frekansı yeniden rastgele |

### Ayarlar ve kayıt

| Komut | Açıklama |
|---|---|
| `lang en\|tr` | Dili değiştirir. Diyalog, radyo ve arayüz yenilenir |
| `tutorial on\|off` | Walter öğreticisinin gösterilip gösterilmeyeceği (ayarlardaki seçenekle aynı). Walter'ın günü başladığında okunur |
| `save` / `save info` | Otomatik kayıt: gün, yazılma zamanı, kayıttaki kararlar |
| `save delete` | Kaydı siler. Ana menüde CONTINUE kalkar (bir sonraki ev ekranı tekrar yazar) |

---

## 3. Hazır test senaryoları

### İyi sonu görmek (en hızlısı)

```
decide all correct
stats
day 5
```
Ev ekranında radyo iyi son yayınını çalar. `radio tune 1` ile dinleyin, kapıyı açınca son ekranı gelir.

`decide all correct` 12 hastanın hepsini içeri alır (12 yatak), sağlıklıları gönderir. `stats` 12 / 12 ve iyi son gösterir.

### Kötü sonu görmek

```
decide all r
day 5
```
veya sadece `ending bad` + `end`.

### Eşiği sınamak (6/12 ve 7/12)

```
decide all r
decide elisha q
decide sophia q
decide davis q
decide chengo q
decide ava q
decide thomas q
stats            -> 6 / 12, kötü
decide hana q
stats            -> 7 / 12, iyi
```

### 14 yatak sınırı

```
decide all q
stats
```
14 kişi içeri alınır, kalanlar "Skipped" olarak listelenir. Oynarken denemek için bir gün başlatıp `finish q` yazın; tek yatak kalınca durur, son kabul edilen kişiden sonra kapı kapanır ve final sabahı açılır.

### Radyo dalları

Önce `Docs/Radyo_Secim_Listesi.md`'deki koşula bakın, sonra:

```
decide benjamin a
day 3
radio            -> korsan kanalında "branch 1: benjamin == "arrested"" görünmeli
radio tune 2
```

Walter–Sophia, Owen–Maya örneği:

```
decide walter r
decide sophia q
eval walter == 'released' && sophia == 'quarantined'
day 2
radio
```

`decide` ile değiştirilen kararlar açık radyoyu hemen yeni yayına geçirir; günü değiştirmeye gerek yoktur.

### Bir vakayı hızlıca kontrol etmek

```
day 2
(kapıyı açın)
status
char
test all
test pulse       -> 2. gün kapalı olduğu için sarı uyarı
q
```

### Diyalog hafızası

```
day 3
(kapıyı açın, Owen'la konuşun)
vars owen
dialogue
dialogue restart
```

### Bir günü hızla geçmek

```
finish correct   (vardiyada)
speed 3          (animasyonları hızlandırmak için)
speed 1          (bitince)
```

### Türkçe/İngilizce metin kontrolü

```
lang tr
radio tune 1
lang en
```
Editörde Türkçe oynarken eksik çeviriler Unity konsoluna `[Loc] Missing Turkish text` uyarısı düşer.

---

## 4. Dikkat edilecekler

- **Komutlar oyunun durumunu gerçekten değiştirir.** Otomatik kayıt her günün ev ekranında yazılır. `day`, `next` ve `finish` sonrası kayıt da değişir. Gerçek kaydınızı korumak istiyorsanız `save info` ile bakın.
- **Playtest kaydı:** Konsolla yapılan test oturumları da `PlaytestData/` klasörüne JSON/CSV yazar. Gerçek playtest verisiyle karışmasın diye bu dosyaları ayırın. Komutlar raporda görünür.
- `speed` 1'de bırakılmazsa sonraki oyun da hızlı oynar. `hud` hızı gösterir.
- `quarantine` / `release` / `finish` tepki diyaloglarını atlar. Diyaloğun kendisini test ediyorsanız kararı seçenekle verin.
- `day <n>` geri giderken o günün diyalog değişkenlerini, **bu oturumda o güne ulaşıldıysa**, eski haline getirir. Hiç oynanmamış bir güne atlarken değişkenler olduğu gibi kalır.
- Walter öğreticisi açıkken `day 2` ile atlanırsa öğretici karartması ev düğmelerini engelleyebilir (bilinen açık konu). Önce öğreticideki Atla düğmesini kullanın veya `tutorial off` yazıp yeni oyun açın.
- Konsol ana menüde de açılır ama sadece `help`, `clear`, `hud`, `speed`, `lang`, `tutorial`, `save` çalışır. Diğerleri "Only works in the game scene" der.

---

## 5. Yeni komut eklemek (geliştirici için)

`DevConsole.RegisterCommands()` içinde bir satır:

```csharp
Add("isim", "isim <arg>", "tek satırlık açıklama", MyCommand, true, new[] { "kısa" },
    "help isim ile görünen ayrıntı satırı", "ikinci örnek");
```

- 5. parametre `needsGame`: `true` ise sadece CoreScene'de çalışır.
- Komut metodu `Args` alır: `a[1]` küçük harfli kelime, `a.raw[1]` yazıldığı gibi, `a.RawFrom(1)` satırın geri kalanı.
- Tab tamamlaması için `CompletionsFor` içine bir `case` ekleyin.
- Komut kararları değiştiriyorsa sonunda `RefreshRadio()` çağırın.
- Konsol metinleri İngilizcedir ve çevrilmez (geliştirici aracı, oyuncuya görünen metin değil).

# Geliştirici Konsolu

Oyunu baştan oynamadan günleri, kararları, testleri, radyoyu ve sonları denemek için bir geliştirici konsolu bulunur. Konsol editörde ve build'de çalışır. **F1** veya **`** tuşuyla açılır, **Esc** ile kapanır. `help` tüm komutları listeler. Tab tuşu komutları ve karakter adlarını tamamlar.

| Komut | Ne yapar |
|---|---|
| `status` | Gün, kapıdaki kişi, dolu yatak sayısı, son durumu |
| `chars` / `char <ad>` | Karakter listesi / bir karakterin tüm bilgileri ve test sonuçları |
| `day <n>` | n. günün başına gider |
| `q` / `r` | Kapıdaki kişiyi içeri alır / gönderir |
| `finish correct` | Günün kalanına doğru kararı verip vardiyayı bitirir |
| `decide <ad> q\|r` | Bir karakterin kararını oynamadan belirler (`decide all correct` herkese) |
| `test <ad>` | Kapıdaki kişiye test uygular (test hakkı harcanmaz) |
| `radio` / `radio tune <n>` | Günün radyo kanalları / n. kanala ayarlar |
| `ending good\|bad` / `end` | Sonu zorlar / son ekranını açar |
| `lang tr\|en` | Dili değiştirir |

**Örnek:** İyi sonu görmek için `decide all correct` yazıp `day 5` ile son güne geçin. Evde radyo iyi son yayınını çalar, kapı oyunu bitirir.

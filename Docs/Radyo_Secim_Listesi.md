# Radyo Seçim Listesi

Oyuncunun içeri aldığı (karantina) ve serbest bıraktığı kişilere göre çalan radyo yayınları.
Koşullu kısım korsan yayınının **sonuna** eklenir. Hiçbir koşul tutmazsa sadece ana yayın çalar.

Konsolda test: `decide <isim> q|r|none` ile kararı ver, `radio` ile hangi dalın çaldığını gör.

---

## Gün 1

| Kanal | İçerik |
|---|---|
| Devlet | Sınır Karantina Tesisi tam kapasiteyle açıldı, panik yapmayın. |
| Korsan | **Yok** |

Koşullu yayın yok.

**Kural kitabı:** Göz, Cilt, El, Nabız

---

## Gün 2

| Kanal | İçerik |
|---|---|
| Devlet | Tanı kriterleri güncellendi: cilt kızarıklığı ve göz yanması yüksek risk, el titremesi tarama dışı. |
| Korsan | İşçi aileleri kapıdan çevrildi, bürokratlar "alerji" bahanesiyle içeri alındı. |

**Koşullu korsan kapanışı (1. gün kararları: Walter, Sophia):**

| Walter | Sophia | Ne çalar |
|---|---|---|
| Serbest | Karantina | Walter konuk: Sophia içeride öldü, ailesinden kimse kalmadı. |
| Karantina | Serbest | Sophia konuk: babası sağlıklıyken içeride öldü. |
| Karantina | Karantina | Kapanış yok |
| Serbest | Serbest | Kapanış yok |

**Kural kitabı:** Göz, Cilt, Nabız (El kuralı yok)

---

## Gün 3

| Kanal | İçerik |
|---|---|
| Devlet | Disiplin en üst seviyede, test kotaları düşürüldü, **el titremesi yeniden taramaya alındı**, kayıt dışı vakalara vatana ihanet soruşturması. |
| Korsan | Antiviral yetersiz, laboratuvar verileri güvenilmez. Alkolü, ilacı ve korkuyu virüsten ayır. |

**Test kotası:** Kişi başı en fazla 2 test (diğer günler 3).

**Koşullu korsan kapanışı (1. gün kararları: Davis, Elisha):**

| Davis | Elisha | Ne çalar |
|---|---|---|
| Serbest | Karantina | Davis'in kokpit kaydı: Elisha'dan kapmış, uçakla havalanmış. |
| Karantina | Serbest | Elisha'nın canlı yayını: "Parti iptal değil!", iki saat sonra ambulans sesleri. |
| Serbest | Serbest | Felaket: kasabada onlarca yeni vaka, hastalık ülke dışına çıktı. |
| Karantina | Karantina | Kapanış yok |

**Kural kitabı:** Göz, Cilt, El, Nabız

---

## Gün 4

| Kanal | İçerik |
|---|---|
| Devlet | Standart prosedürler, test kotaları eski sınırına döndü. |
| Korsan | Sağlık ocakları ve eczaneler boşaltıldı, koğuşlara yine sağlıklı yandaşlar yerleştirildi. |

**Koşullu korsan kapanışı (3. gün kararları: Owen, Maya):**

| Owen | Maya | Ne çalar |
|---|---|---|
| Serbest | Karantina | Owen konuk: hasta olan kendisiydi, sağlıklı kız kardeşi içeride ateşlendi. |
| Serbest | Serbest | Komşuların kaydı: Owen arıtma tesisinde bayıldı, Maya da hastalandı, alt mahallelerde aynı belirtiler. |
| Karantina | Karantina | Owen'ın sızdırılan notu: kendisini almak doğruydu ama Maya'nın hiçbir şeyi yoktu. |
| Karantina | Serbest | Kapanış yok |

**Kural kitabı:** Göz, Cilt, El, Nabız

---

## Gün 5 (Son gün)

Karakter gelmez, sadece kazanılan sonun yayını çalar.

| Son | Devlet | Korsan | İçerik |
|---|---|---|---|
| İyi son | Var | **Yok** | Kapılar mühürlendi, içeri alınan gerçek hastalar sayesinde salgın sınır içinde tutuldu. |
| Kötü son | **Yok** | Var | Kapılar kapandı, bakanlık vaka sayısını sıfır açıkladı, gerçeği sadece dışarıda kalanlar biliyor. |

**İyi son şartı:** Tüm hastaların yarısından fazlasını (12 hastadan en az 7'sini) içeri almak.
Konsolda test: `ending good` / `ending bad` / `ending auto`.

**Kural kitabı:** Göz, Cilt, El, Nabız

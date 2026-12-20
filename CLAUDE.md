# Project PO535-V (Latent Paralysis / Sessiz Felç)

Unity 6 (6000.3) 2D oyun, URP. Oyun kodu `Assets/Scripts`, diyalog sistemi paketi `Packages/com.aeriagames.dialoguesystem` (yerel paket, kendi README'si var).
Kullanıcıyla **Türkçe** konuş. Kod, yorumlar, asset metinleri **İngilizce**.

## Oyun özeti

Oyuncu bir salgın sırasında kapıda çalışan bir doktor. Her gün sırayla insanlar gelir; oyuncu onlarla konuşur (diyalog), testler yapar, kural kitabına ve vaka dosyasına bakar, sonra **Quarantine** (içeri al / karantina) ya da **Release** (gönder) kararı verir. Bazı karakterler hastadır (`CharacterData.isDiseased`).

- 5 gün var (`Assets/Scripts/Objects/Days/Day1..Day5`). Son gün (`isFinalDay`) evde radyo sonu yayını çalar, kapı oyunu bitirir (onay penceresiyle).
- **Son:** Tüm günlerdeki hastaların yarısından fazlası içeri alındıysa (12'de 7) iyi son (`DayManager.IsGoodEnding`). İyi/kötü son radyosu `DayData.goodEndingRadio/badEndingRadio`.
- Günlük akış: Ev ekranı (radyo dinlenebilir) → kapı butonu günü başlatır → karakterler sırayla gelir → son kişi gidince ekran kararır ("My shift is over for today.") → sonraki günün ev ekranı.
- Kararlar `StoryState`'te tutulur ve her karakter için diyalog değişkeni olarak da yazılır (`CharacterData.StoryKey` → `"none" | "quarantined" | "released"`). Diyalog ve radyo koşulları bununla dallanır, örn. `walter == "released" && sophia == "quarantined"`.

## Sahneler

- `Assets/Scenes/MainMenu.unity` — `MM_Manager`: Play/New Game, Continue (kayıt varsa Play'in yerine geçer), Settings, Credits, Exit.
- `Assets/Scenes/CoreScene.unity` — oyunun tamamı. `GameManager` singleton, diğer manager'lara referans tutar.

## Kod mimarisi (`Assets/Scripts`, klasör = namespace)

| Klasör | İçerik |
|---|---|
| `Core/` | `GameManager` (gün başlatma, vardiya sonu, son gün, kayıt, dev console day jump, ana menüye dönüş), `UIManager` (test sonuç panelleri, karakter bilgisi, son ekranı ve final kapı onayı runtime'da kurulur), `CoreEventManager` (`onGameStarted`, `onSkippedDay`, `onCharacterArrived`) |
| `Day/` | `DayData` (SO: karakter listesi, kurallar, `disabledTests`, radyo kanalları, `ConditionalRadio` listesi, final gün alanları), `DayManager` (gün ilerletme, son hesabı, `endingOverride`), `Rule` (SO), `DayLabel` |
| `Character/` | `CharacterData` (SO: kimlik, tıbbi geçmiş, semptomlar, el titremesi, test sonuçları, 4 diyalog: arrival / interrogation / quarantine / release), `CharacterManager` (sıra, spawn, quarantine/release, `ClearForDayJump`) |
| `Dialogue/` | `CharacterDialogueBridge` (diyalog paketini karakter akışına bağlar; diyalog sırasında verilen kararı diyalog bitince uygular; `QuarantineWithoutReaction` / `ReleaseWithoutReaction` result binding'leri için), `ChoiceTestHints` + `ChoiceHintTarget` (test çalıştıran seçeneğe hover'da tooltip, günlük test bütçesi, o gün kapalı testler seçilemez), `ChoiceListScroll` |
| `Inspect/` | `TestData` (SO: test adı, `dialogueEventKey`, `revealedData`, `triggeredSymptoms`, `confusionNote`), `TestManager` (UI butonları → test istekleri), `HandTremorAnimator` |
| `Book/` | `RuleBook` (günün kuralları + kişisel notlar sayfaları, dil değişince yeniden dizer, tutorial için not sınırları), `CaseHistoryView` + `CaseHistoryField` (vaka dosyası; satırlar sahnede elle düzenlenir, ilaç/madde satırları ilgili test yapılınca açılır, highlighter işaretleri), `PopupDocument` (kısayol tuşlu açılır belgeler), `DraggableDocument` |
| `RadioSystem/` | `RadioData` (SO: kanal tipi normal/korsan, frekans, satırlar, koşullu satır dalları), `RadioManager` (frekans ayarı, statik, kilitlenme, günün kanalları, koşullu yayınlar, final gün son yayını), `RadioKnob` |
| `Story/` | `StoryState` (kararlar, `Record`/`Forget`/`RewindFrom`, koşul değerlendirme) |
| `Save/` | `GameSave` — otomatik kayıt her günün ev ekranında yazılır. Devam et = o gün baştan. Oyun bitince kayıt silinir. Editör ve build ayrı dosya kullanır. Kayıt: gün, kararlar, diyalog değişkenleri (`DialogueVariableStore` JSON), playtest verisi |
| `Settings/` | `GameSettings` (static, PlayerPrefs: ses kanalları, çözünürlük, FPS, VSync, AutoSkipDialogues, ReduceMotion, ShowTutorial, dil), `SettingsMenu` (prefab `Assets/Prefabs/UI/SettingsCanvas.prefab`; kontroller inspector event'lerinden `Set...` metodlarını çağırır), `AudioVolumeChannel` |
| `Tutorial/` | `GuidedTutorial` (ilk vaka adım adım; ekran kararır, sadece yapılacak şey aydınlanır; adımlar `TutorialSequence` asset'inde: `Objects/Tutorial/WalterTutorial`), `TutorialSpotlight` + `SpotlightMask`, `TutorialGate` (tutorial sırasında sadece işaret edilen şeyin kısayolu çalışır). Skip butonu var; bitince bir daha gösterilmez (ayarlardan açılır) |
| `Localization/` | `Loc` (static çeviri), `LocalizedLabel` (aşağıda iki dil kuralı) |
| `UIFeedback/` | UI juice: `UIAudio` + `UISound` enum (ses havuzu), `UIButtonFeedback`, `UIPanelAnimator`, `UIScreenFader` (singleton, `IsBusy`), `UIModalWindow`, `UIStaggerIntro`, `UITween`, `UIBob`, hover/scroll/slider feedback |
| `Playtest/` | `PlaytestRecorder` (oyuncunun yaptığı her şeyi kaydeder; son ekranındaki Save Data, gün sonu ve çıkışta `PlaytestData/` klasörüne JSON + CSV yazar), `PlaytestReport` |
| `Dev/` | `DevConsole` — komutlar: `day <n>`, `ending good|bad|auto`, `end`, `stats`, `story`, `decide <key> q|r|none`, `radio`, `clear`, `help` |
| `MainMenu/` | `MM_Manager` |

### Veri asset'leri (`Assets/Scripts/Objects/`)

`Characters/` (24 `CR_*.asset`), `Days/` (5), `Dialogues/<Karakter>/` (karakter başına bir `DialogueDatabase`), `Radio/` (DayN_Radio, DayN_PirateRadio, Ending_Good/BadRadio), `Rules/` (Eye, Hand, Pulse, PulseDevice, Skin), `Tests/` (Blood, Eye, Hand, Pulse, Skin, Urine), `Tutorial/`. Karakter prefab'ları `Assets/Prefabs/CharacterPrefabs`. Yeni gün eklemek kod gerektirmez: yeni `DayData` + karakter/kural/radyo asset'leri.

### Diyalog sistemi paketi

`Packages/com.aeriagames.dialoguesystem/README.md` her şeyi anlatır. Özet: diyalog sitesinin (umlstudio) JSON export'u `Tools > Dialogue System > Import JSON...` ile `DialogueDatabase` olur; graf editörüyle düzenlenir; seçenek/node olayları `Event Key` ile `[DialogueEvent("key")]` metodlarına ya da `DialogueRunner > Event Bindings`'e bağlanır (testler `TestData.dialogueEventKey` ile tetiklenir); değişkenler `DialogueRunner.SetVariable`; çeviriler node içinde. Paket oyun koduna bağımlı olmamalı (oyun → paket yönünde bağımlılık).

## Kod stili

- Her klasör kendi namespace'inde (`Core`, `Day`, `Character`...). `MM_Manager` global namespace'te.
- Bölüm başlıkları: `//------------- Refs -------------\\`, `//------------- Core -------------\\` vb.
- Kısa İngilizce yorumlar "neden"i anlatır. `[SerializeField] private` alanlar, `[Tooltip]` ile açıklanır.
- Singleton'lar `Instance`; event'ler `on...` adlı C# event'leri. Static durum tutan sınıflar `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` ile sıfırlanır (domain reload kapalıyken de doğru çalışsın diye).
- Başka bir `Awake`'te kurulan şeye bağlanan kod `Start`'ta bağlanır (yorumlarda belirtilmiş).
- Esc / kısayol çakışmaları: `SettingsMenu.BlocksInput`, `PopupDocument.AnyOpen / ClosedThisFrame`, `TutorialGate.Allows` kontrol edilir.

## Kullanıcıyla çalışma (önceki oturumlardan)

- Kullanıcı (Yavuz) takımın yazılımcısı; ekip arkadaşları (Tolga vb.) GitHub'da ayrı branch'lerde çalışıyor, kullanıcı GitHub Desktop kullanıyor. Git işlemlerini genelde kendisi yapar; "anlat" derse yapma, adım adım anlat.
- **"Sadece anlat / koda dokunma / önce öner" denirse hiçbir dosyayı değiştirme**, sadece açıkla ve öneri sun. Tasarım/metin değişikliklerinde (radyo, diyalog, tutorial) genelde önce öneri ister, onaylayınca uygular.
- **Commit atma** (kullanıcı istemedikçe). Sahneyi kaydettiysen ya da kaydetmediysen söyle.
- Unity MCP ile çalışırken: Play modundaysa script derletme (domain reload oyunu bozar); kullanıcının Play oturumunu kapatma; Unity açıkken `Temp/` silme. Sahneyi kaydetmeden önce başka kaydedilmemiş değişiklik varsa belirt.
- Sonuçları dürüst raporla: Play modunda test ettin mi etmedin mi açıkça yaz.
- İnternetten indirilen ses/font sadece **CC0 veya açık lisanslı** olmalı; yanına lisans dosyası koy, kaynak linkini sakla.
- Kullanıcıya rapor/PDF istendiğinde proje köküne yazılıyor (`GDD_Uyum_Raporu.pdf`, `Karakter_Denge_Raporu.pdf`, `Radyo_Transkriptleri.pdf`). Radyo metni değişirse `Radyo_Transkriptleri.pdf`'in güncellenmesi istenebilir.
- Ders teslimi için UML: `Docs/UML/` (UMLEditor sitesi formatı: https://github.com/YavuzYunusoglu/UMLEditor, `.uml.json`). Hoca "okunaklı ve sade" istiyor, diyagramlar yapay zekâ yapmış gibi pürüzsüz durmamalı; kullanıcının kendi diyagramının üstüne kurulur, sıfırdan değil. Final sürümler `Docs/UML/Sade/` (flowchart tek sayfa, TR + EN). Kod değişirse diyagram güncellemesi istenebilir.
- `Simulasyon/` — oyunun Python simülasyonu (botlar / ajanlar ile paralel playtest, `README.md`). `PlaytestData/` — gerçek playtest çıktıları.

## Tasarım kararları (önceki oturumlardan, bunlara uy)

**Tema:** "Frontier" — bilinmeyen yeni bir virüs; kimse (devlet dahil) ne olduğunu tam bilmiyor. Oyuncuya her bilgi verilmez. Oyuncu tesisin **ilk ve tek doktoru** (kendinden önce doktor yok). Hikâye **radyo** üzerinden anlatılır, ama her karakterin akıbeti söylenmez.

**Hastalık / belirtiler:** Virüsün adı her yerde "Latent Paralysis" (TR "Sessiz Felç"); "Silent Paralysis" ya da "PO535-V" yazılmaz. Belirtiler: kırmızı göz, el titremesi, yüksek nabız, cilt kızarıklığı/döküntü. Bunların virüs dışı açıklamaları var (astım ilacı, alkol, uyuşturucu, uykusuzluk, Parkinson, kalp ritim bozukluğu ilacı...). Kan testinde ilaçlar, idrar testinde uyuşturucu çıkar. Kurallarda "infection" yerine "the virus" dili.

**Günler (güncel Day asset'leri):**
- Gün 1: Walter Taylor (tutorial), Elisha Blue, Dorman Tee, Sophia Taylor, Davis Miller, Mia Evans.
- Gün 2: Benjamin Welson, Harold Carpenter, Mahmut Can, Chengo Harriet, Ava Brown, Thomas O'Kelly. **Nabız ölçüm cihazı bozuk** (`disabledTests: PulseTest`, `PulseDeviceRule`): buton görünür ama pasif, üstüne gelince "geçici olarak devre dışı" yazar; kural kitabında sadece o güne özel arıza notu. (Eski fikir "toz fırtınası / el testi iptali" tamamen kaldırıldı — geri getirme.)
- Gün 3: Liam Vance, Clara Sterling, Owen Bennett, Maya Bennett, Hana Sato, Victor Kane. Bakanlık: cihazlar onarıldı (sapma vs. yok, cihazlar doğru ölçüyor).
- Gün 4: Elena Brooks, Julian Mercer, Marcus Thorne, Selene Vardy, Robin Lee, Iris Hayes.
- Gün 5 (final): kimse gelmez; evde radyo kazanılan sonun yayınını çalar (iyi son = sadece devlet, kötü son = sadece korsan), kapı oyunu bitirir; onay penceresinde oyuncu **No diyip evde kalabilir** (radyoyu tekrar dinlemek için).
- 12 hasta: Ava, Chengo, Davis, Elisha, Hana, Julian, Liam, Owen, Robin, Sophia, Thomas, Victor. İyi son: `DiseasedLetInCount() * 2 > TotalDiseasedCount()` (sayı koda sabit yazılmaz).

**Karakter notları:** Benjamin = uyuşturucu kullanan sağlıklı kişi (tuzak), tutuklama mekaniği var. Thomas = hasta, kalp ilacını bugün almayı unutmuş (zor vaka). Walter'ın kızı (Sophia) kayıp; Walter üzgün/karamsar. Owen–Maya ve Walter–Sophia bağlantıları radyo koşullarında kullanılıyor (`Docs/Radyo_Secim_Listesi.md`). Karakter kartlarının kaynağı takımın `PM535-T Dialogue System-cards.uml.json` dosyası (aile/maddi durum/ameliyat bilgileri bilerek çıkarıldı).

**Vaka dosyası (Case History):** Kronik hastalık her zaman yazar (örn. Parkinson), ama ilaç / madde kullanımı satırları **ilgili test yapılana kadar boş** kalır ("henüz test edilmedi" bile yazmaz, ipucu vermez). Test sonuçları "examination findings" olarak kaydırılabilir listede; yeni bulgu gelince ikon test sonucu kapandıktan sonra sallanır.

**Radyo:** İki kanal: devlet (Bakanlık) ve korsan. Korsan frekansı her gün değişir; ilk kanal bulununca "başka kanal da olabilir" ipucu çıkar. Kilitlenince statik gider, metin şifreli harflerden netleşir (sadece görsel şifre). Koşullu dallar (`RadioLineBranch`): doğru olan **tüm** dallar sırayla çalar; boş koşul = her zaman. Bütün yayınlar loop. Ton:
- Bakanlık: bürokratik, sadakat ister, yalan söyler ("devlet görevli birimlerle sizi korumaya devam ediyor"), ama virüsü bilmediği arada sızar.
- Korsan: halka yayın yapar, oyuncuyla birebir konuşmaz; arada "kapıdaki görevli"ye baskı yapabilir ama sürekli değil ("doktor" değil "görevli"). Devletin bilgisizliğiyle ve listelerle alay eder: hükümet istemediği kişileri / azınlıkları içeri doldurur, muhalifler içeride ölüme terk edilir, gerçek hastalar göz ardı edilir. Zaman ifadesi "geçen gece".

**Kural kitabı (RuleBook):** İlk sayfa resmi kurallar, `LiberationSerif` ~30 punto, iki sayfaya yayılır. Kişisel notlar sayfası: kısa, gayriresmi, kendine not dili (örn. uyuşturucu göz kızartabilir), tek sayfaya sığar; önemli notlar `Kalam-Bold`, daha az önemliler `Playwrite`. "Careful" uyarıları, "previous doctor's notes", gözlem notu, radyo teyidi **eklenmez**.

**Tutorial:** Walter Taylor üzerinden adım adım; ekran kararır, sadece yapılacak şey aydınlanır; metin doktorun kendi ağzından, okunaklı font, arkasında kutu yok. Dosya adımında dosya tamamen aydınlık, önemli satırlar sarı highlighter (Chronic illness, Recent medication, Substance use). Test seçeneklerinde hover tooltip'i + "kalan test" sayısı tooltip'in altında.

**UI/ses:** Font TiltWarp (genel), metin rengi `#BDB09F`. Kitap ve vaka dosyası sol altta sabit ikon, tıklayınca açılır, basılı tutunca sürüklenir, tıklayınca kapanır; kısayollar R (kitap) ve C (dosya), ikonların altında yazar; ok tuşları sayfa çevirir. Sürükleme sesi = loop rüzgâr sesi (`Assets/Sounds/UI/Wind`), kaydırma sesi = radyo slider tıkı. Sci-fi sesler istenmiyor. Ana menü: kayıt varsa PLAY'in yerinde CONTINUE, PLAY "NEW GAME" olur. Dialogue Log butonunun Türkçesi "Geçmiş". Dev console build'de de var (hoca test edecek).

## Mevcut durum (2026-12-20)

- Son commit: `64a3f18 Game systems are nearly done.` Oyun sistemleri büyük ölçüde tamam.
- **Commit edilmemiş çok sayıda değişiklik var** (~500 dosya): Türkçe lokalizasyon sistemi (`Localization/` script'leri, `Assets/Resources/Localization/Turkish.json` henüz **untracked**, ~340 giriş), tüm diyaloglara Türkçe çeviriler, yeni fontlar (Kalam-Bold, LiberationSerif, Playwrite, Yellowtail — untracked), radyo/tutorial/ayarlar değişiklikleri, `Assets/Sedef_UI` ses klasörü silindi (UI sesleri artık `Assets/Sounds/UI`). Commit etmeden önce kullanıcıya sor; yeni dosyaları (`git add`) unutma.
- Yapılabilecekler: Türkçe oynarken `[Loc] Missing Turkish text` uyarılarını temizlemek, yeni içerikte iki dil kuralına uymak, playtest geri bildirimleri.
- Unity MCP (`mcp__unity-mcp__*`) mevcut olabilir: konsol logları, komut çalıştırma, ekran görüntüsü için.

## İki dil kuralı (ZORUNLU)

Oyun iki dilli: **İngilizce (kaynak dil)** ve **Türkçe**. Bundan sonra eklenen her şey bu iki dil sistemine uyacak şekilde eklenmeli. Oyuncuya görünen hiçbir metin sadece tek dilde bırakılmaz.

- Metinler her zaman **İngilizce** yazılır (asset, inspector alanı, kod). Türkçesi aşağıdaki yerlerden birine eklenir.
- Aktif dil `DialogueLocalization` ile ortaktır; `Localization.Loc` onu sarar. Ayarlar menüsündeki LANGUAGE dropdown'u dili değiştirir. Dil oyun sırasında değişebilir: metin gösteren yeni sistemler `Loc.onLanguageChanged` ile kendini yenilemeli.

### Nereye ne eklenir

| Metin türü | İngilizce | Türkçe |
|---|---|---|
| Diyalog satırı / seçenek | Diyalog node'unun kendi metni (`sourceLanguage: en`) | Aynı node'un `translations` listesi, `language: tr` (graph editor'daki dil menüsü). `sourceText` İngilizce metinle aynı olmalı, yoksa çeviri "outdated" sayılır. Yeni graph'larda `languages` listesinde `tr` olmalı. |
| Kodda yazılan metin | `Loc.T("English text")` / `Loc.Format("DAY {0}", n)` | `Assets/Resources/Localization/Turkish.json` |
| ScriptableObject / inspector metni (radyo, kural, test, karakter, tutorial, vb.) | Asset alanı | `Turkish.json` (anahtar = İngilizce metnin kendisi); gösterilirken `Loc.T(...)` ile çevrilir |
| Sahnedeki / prefab'taki sabit UI yazısı | TMP metni | `Turkish.json`. Sahne yüklenince metni tabloda olan TMP'lere `LocalizedLabel` otomatik eklenir; runtime'da oluşturulan UI için `LocalizedLabel.BindAll(root)` çağır |

- `Turkish.json` formatı: `{ "entries": [ { "en": "...", "tr": "..." } ] }`. Anahtar İngilizce metnin birebir aynısıdır (baştaki/sondaki boşluk ve `\r\n` farkı yok sayılır). İngilizce metin değişirse Türkçe girişin `en` alanını da güncelle.
- Editörde Türkçe oynarken tabloda olmayan metinler için `[Loc] Missing Turkish text` uyarısı düşer; yeni metin ekledikten sonra bu uyarı kalmamalı.
- Yeni ScriptableObject alanı veya UI metni ekliyorsan gösterildiği yerde `Loc.T` kullan, Türkçesini `Turkish.json`'a ekle.
- Yeni diyalog eklerken her line/choice node'una Türkçe `translations` girişi ekle.

### Çeviri notları

- Hastalığın adı: "Latent Paralysis" = "Sessiz Felç".
- Ton ve kelime seçimi için takımın Türkçe taslakları referanstır (diyalog ve radyo UML dosyaları), ama oyundaki güncel İngilizce metin esastır: taslak birebir kopyalanmaz, güncel anlamı veren Türkçe yazılır.
- Türkçe karakterler (ğ, ş, ı, İ): statik font atlaslarında yok; TMP Settings'teki global fallback (`TiltWarp Dynamic SDF`) ve dinamik `Kalam-Bold` / `Playwrite` fontları (rule book kişisel notları) bunları çizer. Yeni font eklenirse Türkçe karakterleri desteklediğinden emin ol (dinamik atlas veya fallback).
- UI etiketlerinde Türkçe metin genelde daha uzundur; dar alanlarda (ayarlar satırları vb.) kısa karşılık seç.

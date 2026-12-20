# Project PO535-V (Latent Paralysis / Sessiz Felç)

Unity 6 (6000.3) 2D oyun, URP. Oyun kodu `Assets/Scripts`, diyalog sistemi paketi `Packages/com.aeriagames.dialoguesystem` (yerel paket, kendi README'si var).
Kullanıcıyla **Türkçe** konuş. Kod, yorumlar ve asset kaynak alanları **İngilizce**. Diyaloglarda ve radyoda anlam ve üslup için **oyundaki Türkçe metin** esas alınır.

## Oyun özeti

Oyuncu bir salgın sırasında kapıda çalışan bir doktor. Her gün sırayla insanlar gelir; oyuncu onlarla konuşur (diyalog), testler yapar, kural kitabına ve vaka dosyasına bakar, sonra **Quarantine** (içeri al / karantina) ya da **Release** (gönder) kararı verir. Bazı karakterler hastadır (`CharacterData.isDiseased`).

- 5 gün var (`Assets/Scripts/Objects/Days/Day1..Day5`). Son gün (`isFinalDay`) evde radyo sonu yayını çalar, kapı oyunu bitirir (onay penceresiyle).
- **Son:** Tüm günlerdeki hastaların yarısından fazlası içeri alındıysa (12'de 7) iyi son (`DayManager.IsGoodEnding`). İyi/kötü son radyosu `DayData.goodEndingRadio/badEndingRadio`.
- Tesisin oyun boyunca toplam 14 yatağı var (`StoryState.Capacity`). 14. karantina kararında kalan vakalar atlanır, kuyruk boşalır ve vardiya sonundan sonra doğrudan final sabahı açılır. Hastaların toplamı yine 12'dir. İlk 14 vakanın 7'si hasta olduğu için tümünü almak iyi son getirir. Yavuz bu sonucu bilerek 7/12 eşiğini korudu.
- Günlük akış: Ev ekranı (radyo dinlenebilir) → kapı butonu günü başlatır → karakterler sırayla gelir → son kişi gidince ekran kararır ("My shift is over for today.") → sonraki günün ev ekranı.
- Kararlar `StoryState`'te tutulur ve her karakter için diyalog değişkeni olarak da yazılır (`CharacterData.StoryKey` → `"none" | "quarantined" | "released" | "arrested"`). Diyalog ve radyo koşulları bununla dallanır, örn. `walter == "released" && sophia == "quarantined"`.

## Sahneler

- `Assets/Scenes/MainMenu.unity` — `MM_Manager`: Play/New Game, Continue (kayıt varsa Play'in yerine geçer), Settings, Credits, Exit.
- `Assets/Scenes/CoreScene.unity` — oyunun tamamı. `GameManager` singleton, diğer manager'lara referans tutar.

## Kod mimarisi (`Assets/Scripts`, klasör = namespace)

| Klasör | İçerik |
|---|---|
| `Core/` | `GameManager` (gün başlatma, vardiya sonu, son gün, kayıt, dev console day jump, ana menüye dönüş), `UIManager` (test sonuç panelleri ve karakter bilgisi), `GameMenus` (ESC, dönüş ve final kapısı onayları, iki son ekranı, prefab `Assets/Prefabs/UI/GameMenus.prefab`), `CoreEventManager` (`onGameStarted`, `onSkippedDay`, `onCharacterArrived`) |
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
| `Dev/` | `DevConsole` — komut tablosu `RegisterCommands()` içinde, rehber `Docs/Gelistirici_Konsolu_Rehberi.md`. Durum (`status`, `stats`, `story`, `chars`, `char`, `hud`), akış (`day`, `next`, `q`, `r`, `arrest`, `finish`), toplu karar (`decide <key|day n|all|queue> <q|r|a|none|correct|wrong|random>`), son (`ending`, `end`), vaka (`test`, `dialogue`), değişken (`var`, `vars`, `eval`), radyo (`radio info|open|close|reload|tune <n>`), ayar (`lang`, `tutorial`, `save`, `speed`). Tab tamamlama var |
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
- CoreScene'de ESC önce açık konsol, belge veya ayar penceresini kapatır. `SettingsMenu.onEscape` üzerinden `GameMenus` devreye girer. Ana menüde ESC doğrudan ayarları açar. CoreScene'deki GameMenus örneğinin `settings` ve `gameplay` alanları sahnedeki SettingsCanvas ile Canvas üzerindeki CanvasGroup'a bağlıdır.

## Kullanıcıyla çalışma (önceki oturumlardan)

- Kullanıcı (Yavuz) takımın yazılımcısı; ekip arkadaşları (Tolga vb.) GitHub'da ayrı branch'lerde çalışıyor, kullanıcı GitHub Desktop kullanıyor. Git işlemlerini genelde kendisi yapar; "anlat" derse yapma, adım adım anlat.
- **"Sadece anlat / koda dokunma / önce öner" denirse hiçbir dosyayı değiştirme**, sadece açıkla ve öneri sun. Tasarım/metin değişikliklerinde (radyo, diyalog, tutorial) genelde önce öneri ister, onaylayınca uygular.
- **Commit atma** (kullanıcı istemedikçe). Sahneyi kaydettiysen ya da kaydetmediysen söyle.
- Unity MCP ile çalışırken: Play modundaysa script derletme (domain reload oyunu bozar); kullanıcının Play oturumunu kapatma; Unity açıkken `Temp/` silme. Sahneyi kaydetmeden önce başka kaydedilmemiş değişiklik varsa belirt.
- Sonuçları dürüst raporla: Play modunda test ettin mi etmedin mi açıkça yaz.
- İnternetten indirilen ses/font sadece **CC0 veya açık lisanslı** olmalı; yanına lisans dosyası koy, kaynak linkini sakla.
- Kullanıcıya rapor/PDF istendiğinde proje köküne yazılıyor (`GDD_Uyum_Raporu.pdf`, `Karakter_Denge_Raporu.pdf`, `Radyo_Transkriptleri.pdf`). Radyo metni değişirse `Radyo_Transkriptleri.pdf`'in güncellenmesi istenebilir.
- Ders teslimi için UML: `Docs/UML/` (UMLEditor sitesi formatı: https://github.com/YavuzYunusoglu/UMLEditor, `.uml.json`). Hoca "okunaklı ve sade" istiyor, diyagramlar yapay zekâ yapmış gibi pürüzsüz durmamalı; kullanıcının kendi diyagramının üstüne kurulur, sıfırdan değil. Final sürümler `Docs/UML/Sade/` (flowchart tek sayfa, TR + EN). Kod değişirse diyagram güncellemesi istenebilir.
- Türkçe diyalog ve yayın incelemesi için güncel iki düzenlenebilir belge `Docs/UML/Guncel/` altında. Kaynak oyundur. UML Studio önizlemesinde Unity seçenek olayları eylem düğümleriyle temsil edilir. Belgeler değişken paylaşmaz. Radyo belgesinde `diseased_in` kabul edilen hasta sayısı, `day` kitap günüdür. Eski eklerle farklar kökteki `UML_Degisiklik_Listesi.pdf` içinde.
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

**Karakter notları:** Benjamin = uyuşturucu kullanan sağlıklı kişi (tuzak), tutuklama ayrı bir karar (`arrest_character`, `arrested`). Yatak tüketmez, doğru tıbbi karar sayılmaz ve 3. gün korsan duyurusunu açar. Konsolda `decide benjamin a` kullanılır. Thomas = hasta, kalp ilacını bugün almayı unutmuş (zor vaka). Walter'ın kızı (Sophia) kayıp; Walter üzgün/karamsar. Owen–Maya ve Walter–Sophia bağlantıları radyo koşullarında kullanılıyor (`Docs/Radyo_Secim_Listesi.md`). Karakter kartlarının kaynağı takımın `PM535-T Dialogue System-cards.uml.json` dosyası (aile/maddi durum/ameliyat bilgileri bilerek çıkarıldı).

**Diyalog hafızası** — 24 sorguda test yapmadan karar ekranına geçip geri dönmek hak tüketmez (`after_skip`). Sophia ve Maya, Walter ve Owen'ın kararlarına göre cevap verir. `ActionNode` ile öğrenilen bilgiler oturum değişkenlerindedir. Aile hikâyesi sorulmadıysa Sophia'ya babasının anlattıkları hatırlatılamaz. Hana'nın kesiği ve Julian'ın özel doktoru için de konuşma koşulları bulunur. Editör gün atlamasında ilgili konuşmanın işaretleri yeniden başlatılır.

**Vaka dosyası (Case History):** Kronik hastalık her zaman yazar (örn. Parkinson), ama ilaç / madde kullanımı satırları **ilgili test yapılana kadar boş** kalır ("henüz test edilmedi" bile yazmaz, ipucu vermez). Test sonuçları "examination findings" olarak kaydırılabilir listede; yeni bulgu gelince ikon test sonucu kapandıktan sonra sallanır.

**Radyo:** İyi sonda Bakanlık spikeri resmî metni okumayı reddeder. Davis serbestse her iki son da yurt dışındaki şüpheli vakayı hesaba katar. Owen yalnız serbestken canlı konuşur. İki kardeş de karantinadaysa sunucu mektubu okur. 9 yayında tüm alternatifler dahil 101 satır vardır. Güncel akış `Docs/Radyo_Secim_Listesi.md` ve `Radyo_Transkriptleri.pdf` içindedir.

İlk kullanımda ayar düğmesi 3,1 saniyelik bir döngüde 16° döner ve geri gelir. Sadece görsel açı değişir. Hareketi azalt açıkken oynatılmaz. İlk gerçek ayar değişikliği ipucunu kalıcı olarak bitirir (PlayerPrefs `radio.knobUsed`, editörde `radio.knobUsed.editor`). Yeni gövdede ibre ilk ve son çizgi arasında gider. Yavuz'un tercihiyle MHz yazısı mevcut konumunda kalır.

İki kanal türü var, devlet (Bakanlık) ve korsan. Korsan frekansı her gün değişir. Başka kanal kaldıysa ilk kanal bulununca "başka kanal da olabilir" ipucu çıkar. Kilitlenince statik gider, metin şifreli harflerden netleşir (sadece görsel şifre). Koşullu dallar (`RadioLineBranch`): doğru olan **tüm** dallar sırayla çalar; boş koşul = her zaman. Bütün yayınlar loop. Ton:
- Bakanlık: bürokratik, sadakat ister, yalan söyler ("devlet görevli birimlerle sizi korumaya devam ediyor"), ama virüsü bilmediği arada sızar.
- Korsan: halka yayın yapar, oyuncuyla birebir konuşmaz; arada "kapıdaki görevli"ye baskı yapabilir ama sürekli değil ("doktor" değil "görevli"). Devletin bilgisizliğiyle ve listelerle alay eder: hükümet istemediği kişileri / azınlıkları içeri doldurur, muhalifler içeride ölüme terk edilir, gerçek hastalar göz ardı edilir. Zaman ifadesi "geçen gece".

**Kural kitabı (RuleBook):** İlk sayfa resmi kurallar, `LiberationSerif` ~30 punto, iki sayfaya yayılır. Kişisel notlar sayfası: kısa, gayriresmi, kendine not dili (örn. uyuşturucu göz kızartabilir), tek sayfaya sığar; önemli notlar `Kalam-Bold`, daha az önemliler `Playwrite`. "Careful" uyarıları, "previous doctor's notes", gözlem notu, radyo teyidi **eklenmez**.

**Tutorial:** Walter Taylor üzerinden adım adım; ekran kararır, sadece yapılacak şey aydınlanır; metin doktorun kendi ağzından, okunaklı font, arkasında kutu yok. Dosya adımında dosya tamamen aydınlık, önemli satırlar sarı highlighter (Chronic illness, Recent medication, Substance use). Test seçeneklerinde hover tooltip'i + "kalan test" sayısı tooltip'in altında.

**UI/ses:** Font TiltWarp (genel), metin rengi `#BDB09F`. Kitap ve vaka dosyası sol altta sabit ikon, tıklayınca açılır, basılı tutunca sürüklenir, tıklayınca kapanır; kısayollar R (kitap) ve C (dosya), ikonların altında yazar; ok tuşları sayfa çevirir. Sürükleme sesi = loop rüzgâr sesi (`Assets/Sounds/UI/Wind`), kaydırma sesi = radyo slider tıkı. Sci-fi sesler istenmiyor. Ana menü: kayıt varsa PLAY'in yerinde CONTINUE, PLAY "NEW GAME" olur. Dialogue Log butonunun Türkçesi "Geçmiş". Dev console build'de de var (hoca test edecek).

## Mevcut durum (2026-12-20)

- Kalan yatak sayısı yalnızca vardiya açılışındaki siyah ekranda gösterilir. Ekran açıldıktan 2 saniye sonra ilk kişi gelir. Son kişi çıktıktan 3 saniye sonra vardiya kapanışı başlar.

- MainMenu ve CoreScene uGUI tasarım alanı 1920×1080. CanvasScaler Expand ile kadrajın tamamı görünür. Farklı oranlarda kenarları sahne çiziminden doldurmak Yavuz'un tercihi. `UIFeedback/BackgroundEdges.cs` ana menü, yatak odası veya muayene odasının kenarlarını koyulaştırarak yansıtır, tıklama almaz. `ScreenTextScale.cs` çözünürlük değiştiğinde açık TMP yazılarını yeniden çizdirir. Ayarlar ve yapımcılar 1760×950 ortalı panellerdir. Kenardaki boşluğu doldurmak için bu içerik panellerini germeyin.
- Oyun sistemleri büyük ölçüde tamam. `main` dalındaki `6f6c8e8 Too much changes` commit'i, `64a3f18` sonrasında bekleyen 529 dosyalık değişikliği içeriyor. Her oturumda güncel durumu `git status` ve `git log -1` ile kontrol et.
- Türkçe lokalizasyon kodu, `Assets/Resources/Localization/Turkish.json` (356 giriş) ve yeni fontlar (Kalam-Bold, LiberationSerif, Playwrite, Yellowtail) Git takibinde. 24 diyalog veritabanının her birinde Türkçe çeviri var. UI sesleri artık `Assets/Sounds/UI` altında.
- Yapılabilecekler: Türkçe oynarken `[Loc] Missing Turkish text` uyarılarını temizlemek, yeni içerikte iki dil kuralına uymak, playtest geri bildirimleri.
- Unity MCP (`mcp__unity-mcp__*`) mevcut olabilir: konsol logları, komut çalıştırma, ekran görüntüsü için.

## İki dil kuralı (ZORUNLU)

Oyun iki dillidir. Unity ve diyalog paketi **İngilizceyi teknik kaynak dil** olarak kullanır. Diyalog ve radyo yazımında **Türkçe metin anlam ve üslup kaynağıdır**. Oyuncuya görünen her metin iki dilde de bulunmalıdır.

- Asset, Inspector ve kodun kaynak alanlarına İngilizce yazılır. Türkçe metin aşağıdaki tabloda belirtilen yerde saklanır.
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
- Diyaloglarda, seçeneklerde ve radyo yayınlarında iki dil çelişirse İngilizceyi oyundaki güncel Türkçeye göre düzelt. İngilizce düzenlemesi sırasında Türkçeyi koru. UML taslaklarını yalnızca ek bağlam için kullan.
- İngilizcede karakterin hitabını, yaşını, mesleğini ve duygusunu yansıt. Bakanlığın resmî diliyle korsan yayının konuşma dilini ayır. Olay sırası, belirtiler, kimin neyi bildiği ve haberin kesinlik derecesi iki dilde aynı kalsın.
- İngilizce düzenlemesinde diyalogdaki `sourceText` alanlarını ve radyodaki `Turkish.json` anahtarlarını eşleştir. Ortak anahtarları kullanan tüm dalları kontrol et. Yayın değiştiğinde iki dilli `Radyo_Transkriptleri.pdf` dosyasını oyun verilerinden yenile.
- Türkçe karakterler (ğ, ş, ı, İ): statik font atlaslarında yok; TMP Settings'teki global fallback (`TiltWarp Dynamic SDF`) ve dinamik `Kalam-Bold` / `Playwrite` fontları (rule book kişisel notları) bunları çizer. Yeni font eklenirse Türkçe karakterleri desteklediğinden emin ol (dinamik atlas veya fallback).
- UI etiketlerinde Türkçe metin genelde daha uzundur; dar alanlarda (ayarlar satırları vb.) kısa karşılık seç.

## Çalışma günlüğü

Yeni oturumda önce bu dosyayı oku. En yeni kaydı üste ekle. Tarihi, yapılan işi, etkilenen dosyaları, kararları, denenen çözümleri, test sonuçlarını ve varsa açık soruları yaz. Aynı işi tekrar etmemek için başarısız denemeleri de kısaca belirt. Değişen bilgiyi ilgili bölümde güncelle. Yalnızca açıklama veya öneri istenen oturumlarda dosya değiştirme.

### 2026-12-20 — Ana menü düğmeleri mavi banda ortalandı

- `Bedroom_Mainmenu.png`'de duvarın mavi bandı üstten 598–1053. pikseller (kanvas y -58…-513, merkez -285,5). Kayıt yokken sahnedeki dört düğme eski boyutta (yazı 60, yükseklik 80, aralık 85) bu merkeze dizili (-158…-413). Yavuz'un isteğiyle kayıt varsa (Devam Et eklenince) `MM_Manager.SetupContinue` düğmeleri küçültür (`compactFontSize` 48, `compactHeight` 64) ve beş satırı `continueSpacing` 70 aralıkla aynı merkeze dizer (-145,5…-425,5). Kaydırma, intro animasyonunun yazdığı her konuma düğme başına sabit fark olarak ekleniyor. Başlığa dokunulmadı.
- MainMenu kaydedildi (öncesinde kaydedilmemiş değişiklik yoktu). Play Mode'da kayıtlı durumda intro sırasında ve sonrasında konumlar, 48 punto ve taşma olmaması ölçüldü, konsol temiz. Kayıtsız durum Play Mode'da açılmadı (kod çalışmıyor, sahne değerleri geçerli). Ekran görüntüsü alınmadı. Commit atılmadı.

### 2026-12-20 — Geliştirici konsoluna test komutları ve rehber

- `Dev/DevConsole.cs` komut tablosuna dönüştürüldü (`help <komut>` ayrıntı ve örnek verir). Yeni komutlar: `status`, `chars`, `char`, `hud`, `speed`, `next`, `quarantine/q`, `release/r`, `arrest`, `finish <strateji>`, `decide` için `day n / all / queue` ve `correct / wrong / random`, `test`, `dialogue info|stop|restart`, `var`, `vars`, `eval`, `radio open|close|reload|tune <n>`, `lang`, `tutorial`, `save info|delete`. Tab tamamlama, PageUp/PageDown, log sınırı 400. Eski komutların davranışı korundu. `RadioManager`'a `DevTune(int)` ve `ChannelCount` eklendi, `radio` çıktısı kanal numarası gösteriyor.
- Rehber `Docs/Gelistirici_Konsolu_Rehberi.md` (komutlar, hazır senaryolar, dikkat edilecekler, yeni komut ekleme).
- Unity 6000.3.8f1'de derleme temiz. Play Mode'da (CoreScene, editör kaydı yedeklenip geri yüklendi) ev ekranında help, status, chars, char, decide day/all/benjamin a, story, stats, eval, vars, var, radio, radio tune (kilitlendi), lang, speed, save, hud; 2. günde status, dialogue, test list/pulse (kapalı test uyarısı)/eye/all, diyalog sırasında arrest, `finish correct` (gün sonu normal akışla 3. güne geçti), 3. gün korsan dalının `benjamin == "arrested"` ile açılması, `decide all q` ile 14 yatak sınırı, `var benjamin` uyarısı, `next` denendi. Konsolda hata/uyarı yok. Dil Türkçeye, hız 1'e döndürüldü. Test playtest raporları `Library/DevConsoleTest/PlaytestReports/` altına taşındı. Fiziksel klavye ile Tab/PageUp ve bağımsız build denenmedi. Sahne kaydedilmedi, commit atılmadı.
- Konsolda görülen veri notları (değiştirilmedi): Benjamin'in göz testi görseli boş, Thomas'ın göz testi Walter'ın görselini kullanıyor.

### 2026-12-20 — Ekran oranları ve iki dilde arayüz testi

- Unity 6000.3.8f1'de mevcut uGUI ve MCP kullanıldı. İlk turda dört çözünürlükte 23 ekran kontrol edildi. 900×800'de ana menü, ayarların sağ sütunu ve yapımcılar kırpılıyordu. Geniş ekranlarda belge kısayolları, diyalog ve sonuçlar kadrajdan taşıyordu. Ana menü düğmeleri sabit boyutlu Image altında. Düğme yüksekliğini ekran oranı değiştirmiyordu, satırların tıklama alanları 15 birim örtüşüyordu.
- MainMenu ve CoreScene kaydedildi. İlk derleme sonunda değişmiş görünen CoreScene'in test kopyası diskteki sahneyle aynı SHA-256 değerindeydi. GameMenus kökü başlangıçta açıktı, durumu korundu. Yeni BackgroundEdges ve ScreenTextScale, SettingsCanvas, CreditsCanvas ve GameMenus prefabları, UIScreenFader ve TutorialSpotlight güncellendi. Kapı alt kenardan ölçekleniyor. Radyo frekans yazısının yeri korunarak kutusu büyütüldü. Kitap sayfa düğmeleri, uzun laboratuvar sonucu, öğretici açıklama konumu ve vardiya yazısı düzeltildi. Son ekranındaki Tiled panel Sliced oldu.
- İkinci turda hızlı boyut değişimi sırasında geçici sınır uyarıları, uzun kan testi sonucunda taşma ve 4K'dan küçük pencereye geçince bulanık yazılar görüldü. Tekrar ölçümde yerleşimin oturması beklendi. Maskeli ve kaydırılan içerik için ekran sınırı uyarısı ayrı değerlendirildi. TMP ölçeği yeni çözünürlükte bir kez yenilenince bulanıklık giderildi.
- Son Play Mode turu 800×600, 900×800, 1024×768, 1280×1024, 1280×800, 1280×720, 1366×768, 1920×1080, 2560×1440, 2560×1080, 3440×1440, 3840×1080, 3840×2160 boyutlarında çalıştı. 45 durum Türkçe ve İngilizce, üç açılır liste, iki ipucu ve iki vardiya mesajı İngilizce ölçüldü. 52 durumda toplam 1.261 kontrol, sıfır sınır, TMP taşma, boyut veya EventSystem uyarısı. Ana menü kayıtlı ve kayıtsız, ayarlar, yapımcılar, ev, radyo, eğitim, sorgu, geçmiş, 2. gün kapalı nabız cihazı, kitap, notlar, vaka, altı test, ESC, dönüş onayı, vardiya, son kapı, iki son ve veri kaydı dahil. Doğrudan ekran açma ve gün atlama da kullanıldı.
- Ayrıca iki dilde 101 radyo satırı, 72 sonuç, 24 veritabanından 202 replik ve 461 seçenek ölçüldü. Ekran örnekleri, ölçümler ve geçici test kodu `Temp/UIReview/Resolution/` altında. Unity kapanınca silinebilir. Test raporları gerçek PlaytestData kayıtlarından ayrıldı. Editör kaydı başlangıçta ve sonda yoktu. Türkçe, eğitim tercihi ve Game View boyutu geri alındı. Paket eklenmedi, commit atılmadı.
- Bağımsız Windows build, fiziksel girişler ve tüm hikâye dallarının oynanışı sınanmadı. Dil açık bir seçenek listesinde değiştirilirse önceki replik eski dilde kalabiliyor. Bu ayrı dil yenileme konusu çözünürlük çalışmasında değiştirilmedi. Windows korumalı kabuk başlatılamadı ve ek yetki incelemesi kredi nedeniyle durduğundan son Git farkı ile dinamik font dosyalarının farkları tekrar doğrulanamadı.

- Geçici test betiği Assets dışına alındıktan sonra derleme başarılıydı. Diskteki iki sahnenin Expand ayarı ve arka plan referansları doğrulandı. Açık CoreScene'in ikinci kopyasını OpenPreviewScene ile denetlemek konsola bir çift Global Light hatası yazdı. Önizleme kapatıldı, açık oyun sahnesinde tek Global Light 2D var. Play Mode'da bu hata görülmedi. Yeniden derlemeden sonra Unity'nin açık CoreScene için tekrar gösterdiği değişiklik işareti son kez kaydedilmedi.

### 2026-12-20 — Ayarlarda Geri düğmesi

- `SettingsCanvas.prefab` içindeki CloseHint etiketi BACK oldu. Mevcut GERİ çevirisi kullanılıyor. MainMenu ve CoreScene aynı prefabı kullanıyor. Ana menü ve finaldeki çıkış etiketleri değişmedi.
- Unity editöründe Close bağlantısı ve çeviri anahtarı doğrulandı. Unity'nin kayıt sırasında değiştirdiği nesne sırası korunacak şekilde düzeltildi, prefab farkı tek satır. Sahne kaydedilmedi, Play Mode testi yapılmadı. Açık iş yok.

### 2026-12-20 — Düzenlenen menülerin Türkçe kontrolü

- Yavuz'un yeni ESC etiketi `MAIN MENU` için Turkish.json'a `ANA MENÜ` eklendi. Finaldeki `Main Menu` / `Ana Menü` ayrı kaldı. GameMenus.prefab ve GameMenus.cs içindeki 23 metnin tümü eşleşti, sayı ve dosya yolu yer tutucuları korundu.
- Yeni final tasarımında radyo ve oda görseli kaldırılmış. GameMenus.cs artık eksik oda görseline renk uygulamıyor. Editörde açık bırakılan paneller Awake sırasında gizleniyor. Yavuz GameMenus kökünü kendisi açacak. Kökü otomatik etkinleştiren kod eklenmedi. Prefab düzenlenmedi ve sahne kaydedilmedi.
- Play Mode'da GameMenus yalnızca test için açıldı. 1920×1080'de ESC, iki onay penceresi, iyi ve kötü son, İngilizce ve Türkçe arasında geçiş kontrol edildi. Türkçe metin taşması ve eksik çeviri uyarısı görülmedi. Editör kaydı geri yüklendi, dosya özeti eşleşti.
- Açık konu olarak `EndingScreen/Report/Panel` üzerindeki `Selection_Button` görseli Tiled ve Pixels Per Unit Multiplier 20 olduğundan Unity `Too many sprite tiles` hatası veriyor. Çeviri kontrolü sırasında görsel ayarlar değiştirilmedi.

### 2026-12-20 — ESC menüsü ve son ekranları

- Yavuz'un seçimiyle CoreScene'de Devam Et, Ayarlar ve Ana Menüye Dön var. Dönüş onayı kayıtlı günün baştan başlayacağını açıklar. Ayarlardan geri dönünce oyun duraklatılmış kalır. Final kapısında Hayır veya ESC evde bırakır. İyi ve kötü son metinleri, karar eşiği, Ana Menü, Çıkış ve Verileri Kaydet işlevleri korundu.
- CoreScene kaydedildi. GameManager, GameMenus prefabına bağlandı. UIManager'daki eski çalışma zamanı panelleri kaldırıldı. Mevcut Selection_Button, Box_2, box_3, RADIOHEAD ve Bedroom_Core sprite'ları, TiltWarp, UIButtonFeedback ve UIPanelAnimator kullanıldı. İyi son sıcak, kötü son soğuk ışıklı. Turkish.json'a beş anahtar eklendi.
- SettingsMenu ve DevConsole ortak giriş kilidini gözetiyor. PlaytestRecorder duraklatmada radyo süresini artırmıyor. İlk testte ayarlardan sahne düğmelerine odak kaçabildi. Oyun CanvasGroup'u menü boyunca etkileşime kapatıldı. Aynı kareyi bekleyen kilit açma işlemi geç çağrılarda atlanabildiği için ilk LateUpdate'e taşındı. İki düzeltme de tekrar sınandı.
- Unity 6000.3.8f1, uGUI 2.0 ve Input System ile Play Mode testleri yapıldı. Projede CLI Pipeline kurulu olmadığından Unity MCP kullanıldı. Evde ve vardiyada ESC, ayarlar, dil değişimi, devam, dönüş ve kayıt kontrol edildi. Son gün kapısından 0/12 ve 7/12 test kararlarıyla iki son, onay iptali, konsol sonucu, JSON/CSV ve editörde çıkış sınandı. 1920×1080, 1366×768 ve 900×800'de örnek pencereler incelendi. Son testte konsol hatası yok. Editör kaydı ve dinamik fontlar test öncesi kopyalardan geri alındı. Test raporları Temp/UIReview içine ayrıldı. Fiziksel klavye ve bağımsız build denenmedi.

### 2026-12-20 — Hikâye değişikliklerinin sade anlatımı

- Yavuz'un isteğiyle kökte `Sessiz_Felc_Hikaye_Degisiklikleri.pdf` hazırlandı. Dokuz sayfalık Türkçe liste, eski anlatıyla güncel karakter konuşmalarını, kural kitabındaki doktorun sesini, radyo haberlerini ve iki sonu karşılaştırıyor. Teknik açıklamalar ve tablolar kullanılmadı. Önceden var olan olaylarla yeni sonuçlar ayrıldı. Davis’in uçuşuyla yurt dışındaki vaka arasındaki bağ şüphe olarak korundu.
- Eski iki ek, güncel UML belgeleri ve oyun metinleri kontrol edildi. PDF'den çıkarılan metin dokuz sayfada da yazılan metinle eşleşti. Sayfalar görüntülenerek kontrol edildi. Önceki 43 sayfalık PDF, JSON'lar ve oyun dosyaları değişmedi. Sahne kaydedilmedi, Play Mode testi yapılmadı. Açık iş yok.

### 2026-12-20 — Diyalog, radyo ve kural kitabı UML karşılaştırması

- Downloads altındaki `PM535-T Dialogue System.uml(4).json` ve `Radio&Rule_Book.uml(4).json` düzenlenerek `Docs/UML/Guncel/PM535-T Dialogue System.uml.json` ve `Docs/UML/Guncel/Radio&Rule_Book.uml.json` oluşturuldu. İlk dosyada 469, ikincide 66 eski düğüm kimliği korundu. Kapalı muhafız örneği güncel kopyadan çıkarıldı. Gün ve sorgu bağlantıları dosya adı yerine GUID ve fileID üzerinden izlendi. Henüz commit edilmemiş güncel oyun verileri kullanıldı.
- 24 kart, 144 test sonucu, 202 replik, 461 seçenek, test sınırları, ücretsiz dönüş, hafıza, tutuklama ve kararlar eşleştirildi. İkinci gün nabız koşulu önizlemede kapalı. 9 yayın, 101 satır, 12 koşullu bölüm, final geçişleri, dört kural, ikinci gün arızası ve altı kişisel test notu işlendi. 4. gün günlük kabul kotası ifadesi değiştirilmedi. Gerçek kapasitenin oyun boyunca 14 olduğu ayrı notta belirtildi.
- Yerel UMLEditor ile izole Chromium oturumunda 33 sekme açılıp çizdirildi. İlk yerleşimde bazı oklar metinlerden geçti. Bağlantılar düzeltilip düğüm ve çizgi çakışmaları yeniden kontrol edildi. Son doğrulamada hata ve uyarı yoktu. Editör çıktısı ve oyun grafı karşılaştırıldı. 241 olay bağlantısı eşleşti. 455 seçenek erişilebilir, ikinci günün 6 nabız seçeneği kapalıydı. 114 radyo, final ve kitap önizlemesi beklenen metin ve sırayla eşleşti.
- 43 sayfalık sade değişiklik listesi `UML_Degisiklik_Listesi.pdf` olarak köke yazıldı. Metin çıkarımı ve sayfa görüntüleri kontrol edildi. Geçici betikler ve kontrol görselleri `Library/UmlDiff535/` altında. Orijinal dosyalar, UML editörü, oyun verileri ve kod değişmedi. Sahne kaydedilmedi. Unity içe aktarımı, Play Mode ve bağımsız oyun denenmedi.

### 2026-12-20 — İngilizce diyalog ve radyo düzenlemesi

- Yavuz'un kararıyla güncel Türkçe metin anlam ve üslup kaynağıdır. Unity kaynak dili `en` olarak kaldı. 24 karakterde 146 İngilizce replik, ortak test adları dahil 106 seçenek ve bunların `sourceText` alanları güncellendi. Owen'ın su deposu, Victor'un genzindeki yanma, Thomas'ın virüsü kapma riski ve Elisha'ya anlatılan tedavi süreci Türkçeyle eşleştirildi.
- Dokuz yayın dosyasındaki 68 İngilizce satır ve `Turkish.json` içinde 67 benzersiz İngilizce anahtar değişti. İki final bir anahtarı paylaşıyor. Davis'in uçuşuyla bağlantı şüphe olarak kalıyor. Bakanlığın yolcu listesini henüz vermediği aktarılıyor. İki dilli radyo PDF'si yenilendi. Tüm alternatifleriyle 101 satır iki dilde sayfa bazında karşılaştırıldı, yedi sayfa görsel olarak kontrol edildi.
- Önceki kopyayla karşılaştırmada 663 diyalog ve seçenek ile 101 radyo satırının Türkçesi, tablodaki 350 Türkçe değer, grafik bağlantıları ve yayın koşulları korundu. Unity editöründe iki dilde örnek dallar ve tüm metin bağlantıları kontrol edildi. İlk denetimde komut ortamı düzenli ifade ve özel üye erişimini desteklemedi. İçe aktarılan metin tablosunu doğrudan okuyarak doğruladık.
- Radyo panelinde en büyük puntoda 39 satır yüksekliği aştı. İlk önizlemede Canvas eksik olduğundan ölçüm geçersizdi. Ayrı Canvas üzerinde sahnedeki otomatik boyut ayarıyla 101 İngilizce satırın tamamı sığdı. En küçük yazı boyutu 21,6 oldu. On simülasyon testi geçti. Kontrol kopyaları ve çıktılar `Library/EnglishReview-01a29330` altında. Sahne kaydedilmedi. Bu metin çalışmasında Play Mode ve bağımsız build denenmedi.
- Açık konu olarak 4. gün Bakanlık yayınındaki günlük kabul kotası iki dilde de korundu. Oyunda 14 yatak tüm vardiyalar için ortaktır. Bu farkı gidermek Türkçe içerik kararı gerektirir.

### 2026-12-20 — Diyalog hafızası, 14 yatak ve radyo sonuçları

- Yavuz'un seçimleriyle 14. kabulde vardiya hemen sona erer ve ertesi sabah final açılır. 7/12 eşiği değişmedi. GameManager, CharacterManager, DayManager, StoryState, kayıt, geliştirici komutları, PlaytestRecorder ve raporlarda Benjamin'in tutuklanması karantinadan ayrıldı. Yeni bir kabul hakkı verilmeksizin eski dolu kayıtların kararları korunur.
- 24 diyalogda test yapmadan geri dönüş ücretsiz. ChoiceTestHints boş yatak sayısını gösterir. TestManager kapalı testlerin sonuç vermesini engeller. Walter, Sophia, Owen, Maya, Davis, Hana, Julian, Mia, Chengo, Benjamin, Marcus, Iris ve ilgili karakter dosyaları düzenlendi. Ava'nın kan testi sonrası ilaç satırı dolduruldu, Robin'in uyku düzeni düzeltildi. Çizimler değiştirilmedi.
- 3. gün Bakanlık ve korsan, 4. gün korsan ve iki son yayını ile Türkçe karşılıkları güncellendi. Davis ve Elisha'nın birlikte serbest kalması doğrulanmamış yurt dışı vakasına bağlandı. Radyo seçim listesi ve iki dilli PDF yenilendi. 7 sayfanın görsel önizlemesi ve 101 satırın iki dilde metin eşleşmesi kontrol edildi.
- Simulasyon motoru koşulları, eylemleri, kapalı testleri, değişken vardiya uzunluğunu ve ayrı tutuklama kararını takip eder. İlk testler eski sabit 24 vaka varsayımı, eksik test verisi ve otomatik tutuklama yüzünden başarısızdı. Düzeltilen 10 test geçti. İlk toplu yazma otomatik denetimde tekrarlı ekleme riskiyle engellendi. Özgün dosyalar Git ile karşılaştırılıp yedeklendi, tüm düğüm kimlikleri ve bağlantılar doğrulandı.
- Unity 6000.3.8f1 editörde 24 graf, iki dil ve radyo koşulları kontrol edildi. Play Mode'da ilk altı karar hazırlanıp 2. günden itibaren Benjamin tutuklandı. 3. gün duyurusu açıldı, Owen'ın kabulüyle 14 yatak doldu, 15 karar ve 8 hasta ile Maya gelmeden 5. güne geçilip iyi son doğrulandı. Play Mode kapatıldı, önceki editör kaydı bayt düzeyinde doğrulandı. Geçici test dosyaları ve çıktılar Library/StoryRevision-01a29330 altında. Sahne kaydedilmedi, önceki radyo değişiklikleri korundu. Bağımsız build ve fiziksel girdi denenmedi.
- Açık konular: 4. gün Bakanlık yayını hâlâ günlük kabul kotası diyor. 20 normal cilt sonucunda döküntülü görsel, Robin'de normal göz görseli ve Mia, Benjamin, Harold'da eksik göz bağlantısı var. Eski kayıtlarda karantina olarak saklanmış tutuklama geriye dönük ayrıştırılmadı.

### 2026-12-20 — Yeni radyo sprite'ları ve ilk kullanım

- `Assets/Scenes/CoreScene.unity` kaydedildi. Önce 88 MHz'de ibre metin alanına taşıyordu. İbre X sınırları gövde merkezine göre 131,5 ve 414,5 oldu. Düğmenin işaretçisini hesaba katarak pivot X'i 0,4382 yaptık ve dönüş merkezini tabanla eşledik. Sprite dosyaları ve antenle örtüşen MHz yazısı değiştirilmedi. İlk kayıtta konum diske geçmedi, ikinci kayıttan sonra sahne karşılaştırması eşleşti.
- `RadioSystem/RadioKnob.cs` ilk kullanım eğrisini uygular. Basılıyken görsel açı sıfırlanır, sürükleme veya tekerlek frekansı değiştirince ipucu biter. `RadioSystem/RadioManager.cs` kapanış sırasında sesi ve yayını tekrar başlatmaz. `Core/GameManager.cs` ev ekranı kapanırken panelin yarıda kalan animasyon nedeniyle açık kalmasını önlemek için radyoyu doğrudan kapatır.
- Unity 6000.3.8f1 Play Mode, 1920×1080, EventSystem ile denendi. Sekiz saniyede üç tam dönüş ve geri geliş, sıfır frekans/ibre sapması, sıfır girdi olayı ölçüldü. Hareket azaltma, merkez ölü bölgesi, 90° sürükleme, açı geçişi, tekerlek, 88–108 MHz, kilitlenme (~0,4 sn), yaylanma ve kilit kırma, kapanış, aynı yayına dönüş ve vardiyaya geçiş doğrulandı. İkinci gün ipucu tekrarlanmadı.
- Dokuz yayına kilitlenildi. 12 karar kombinasyonu, 6/12 ve 7/12 final eşiği, korsan frekansları, diğer kanal ipucu, 95 metnin EN/TR yerleşimi, açıkken dil değişimi, statik ve konuşma ses çıkışı, efektleri sessize alma ve ilk yayının altı satırdan sonra tekrarı kontrol edildi. Konsolda hata yoktu. Fiziksel fare ve bağımsız build denenmedi.
- Açık konu: Walter öğreticisi açıkken geliştirici komutuyla 2. güne atlanırsa `TutorialOverlay/Dim` ev butonlarını engelliyor. Atla düğmesiyle radyo açıldı. Öğretici akışı değiştirilmedi.
- Play Mode kapatıldı. Editör kaydı yedekten geri getirildi ve dosya özeti eşleşti. Testin ilk kullanım anahtarı temizlendi. Test raporları, karşılaştırma kopyası, yedekler ve görsel kontroller `Library/RadioCheck-01a29330/` altında. Dinamik font önbelleği geri alındı.

### 2026-12-20 — Proje devri

- Yavuz, sonraki konuşmalarda bu dosyadan devam edilmesini ve çelişkilerin kendisine bildirilmesini istedi. Kök dizindeki `AGENTS.md` yeni Codex oturumlarını buraya yönlendiriyor.
- Eski Git bilgisi düzeltildi. Çalışma başında `main` temizdi. Türkçe metin tablosu, diyaloglar ve fontların Git takibi kontrol edildi.
- Gün ve karakter verileri ile `DayManager.IsGoodEnding` karşılaştırıldı. İlk dört günde altışar karakter, toplam 12 hasta var. İyi son için en az 7 hasta karantinaya alınmalı. İkinci gün nabız testi kapalı. Beşinci gün karakter yok ve iki son yayını da bağlı.
- Radyo için iki kanal türü var. İlk gün yalnızca Bakanlık, 2–4. günlerde her iki kanal, finalde kazanılan sona bağlı tek yayın atanmış. Chengo Harriet ve Marcus Thorne'un dosya adları sırasıyla `CR_ChengpHarriet.asset` ve `CR_MarcusTho.asset`. Görünen adları doğru.
- Yalnızca proje belgeleri düzenlendi. Oyun kodu ve verileri değişmedi, sahne kaydedilmedi, Play Mode testi yapılmadı. Türkçe çevirilerin eksiksizliği oyun içinde henüz doğrulanmadı.

### 2026-12-20 — Vardiya geçişleri

- ChoiceTestHints içindeki yatak sayacı kaldırıldı. GameManager, kapıdan işe geçerken UIScreenFader ile güncel boş yatak sayısını gösteriyor. TR ve EN metinler eklendi. Hastasız final sabahı değişmedi.
- CharacterManager ilk gelişi geçiş tamamlanana kadar bekletiyor. CoreScene dosyasında shiftEndDelay 1,5 saniyeden 3 saniyeye çıktı.
- Unity Play Mode Türkçe testinde ilk gün 14 yatak gösterildi. Test kuyruğu tek kişiye indirilip Walter karantinaya alındı. Karardan 3,50 saniye sonra kapanış başladı. İkinci gün 13 yatak gösterildi. İki açılışta da ilk kişi geçişten 2,01 saniye sonra geldi. Editör kaydı geri yüklenip doğrulandı. İngilizce görünüm ve bağımsız sürüm denenmedi.

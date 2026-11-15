# Dialogue System

Node tabanlı diyalog sistemi. Diyalog sitesinin JSON export'uyla çift yönlü çalışır, görsel graf editörü, seçenek olayları ve çeviri desteği vardır. Hiçbir oyuna bağlı değildir.

## Kurulum
- **Başka bir projeye:** `com.aeriagames.dialoguesystem` klasörünü o projenin `Packages/` klasörüne kopyala. Ya da paketi bir git deposuna koyup `Window > Package Manager > + > Install package from git URL...` ile ekle.
- Gerekenler: Unity 6, uGUI + TextMeshPro (`com.unity.ugui`), Newtonsoft JSON (otomatik gelir). Input System varsa kullanılır, zorunlu değil.
- Örnekler: Package Manager'da paketi seç, **Samples > Basic Example > Import**.
- Ayarlar projede `Assets/Resources/DialogueSettings.asset` olarak oluşur (paket klasörü salt okunur olabilir). Varsayılan UI prefab'ları `Assets/DialogueUI/` klasörüne kaydedilir.

## Hızlı başlangıç
1. **Import:** `Tools > Dialogue System > Import JSON...` → `.json` dosyasını seç → bir `DialogueDatabase` asset'i oluşur.
   Project penceresinde bir `.json`'a sağ tık → `Dialogue System > Import JSON As Dialogue Database` da olur.
2. **Düzenle:** Database içindeki diyaloğa çift tıkla → graf editörü açılır.
3. **UI:** `Tools > Dialogue System > Create Default Dialogue UI` → Canvas'a diyalog kutusu + sahneye `DialogueRunner` ekler.
4. **Oynat:** `DialogueRunner.StartDialogue(graph)`, `DialogueTrigger` bileşeni ya da bir Button'dan `DialogueRunner.Play(graph)`.

## Graf editörü
- Sağ tık / Space: node oluştur. Bir porttan boşluğa sürükle: bağlı yeni node.
- Ctrl+C / Ctrl+V / Ctrl+D, Delete, F (seçime odaklan), A (hepsi).
- Sağ panel: **Node** (seçili node'un tüm alanları ve çevirileri), **Dialogue** (diller, import/export, test), **Variables**, **Issues** (kopuk bağlantı, hatalı ifade, eksik çeviri...).
- Play Mode'da aktif node yeşil çerçeveyle gösterilir; "Play This Dialogue" / "Play From Here" ile test edilir.

## Seçenek olayları (method bağlama)
Bir seçeneğe ya da node'a **olay adı** verilir; bu ad, Button'daki OnClick gibi methodlara bağlanır.

- **Nereye yazılır:** Choice node'da seçeneğin `Event Key` alanı (seçilince), herhangi bir node'un `On Enter Event Key` alanı (node'a girilince). Alanın yanındaki `▾` bilinen olay adlarını listeler. End node'un `result` değeri de aynı şekilde bağlanır.
- **Inspector'dan:** `DialogueRunner > Event Bindings` listesine olay adını yaz, altındaki UnityEvent'e sahnedeki objenin methodunu sürükle.
- **Koddan:**
  ```csharp
  [DialogueEvent("blood_test")]
  private IEnumerator RunBloodTest(DialogueEventContext context)
  {
      yield return PlayTestAnimation(); // "Wait For Event" açıksa diyalog bunun bitmesini bekler
  }
  ```
  Method sahnedeki aktif bir MonoBehaviour üzerinde ya da `static` olmalı. İmzalar: `void M()`, `void M(DialogueEventContext)`, `IEnumerator M()`, `IEnumerator M(DialogueEventContext)`. Alternatif: `DialogueEvents.Register("blood_test", context => ...)`.
- **Bekleme (`Wait For Event`):** Açıksa diyalog, olayın coroutine'leri bitene kadar durur ve kutu gizlenir (`Hide View While Waiting`). UnityEvent ile bağlanan bir method beklemek isterse `DialogueRunner.HoldDialogue()` çağırır, işi bitince `DialogueRunner.ResumeDialogue()` çağırır. Hiçbir şey beklemezse diyalog hemen devam eder.
- Sıra: seçenek seçilir → olay çalışır → (bekleme) → seçeneğin `next` node'una geçilir.

## Diller ve çeviri
- **Dil listesi:** `Project Settings > Dialogue System > Language`. Her dilin bir kodu (`tr`, `en`...) ve görünen adı vardır. `Default Language` oyuncu seçim yapmadan önceki dildir.
- **Diyaloğun dili:** Her diyaloğun bir **kaynak dili** vardır (JSON'dan gelen metinlerin dili, `Dialogue` sekmesi). Graf editöründeki **Language** menüsünden `Add Language` ile diyaloğa yeni dil eklenir.
- **Çeviri yazma:** Language menüsünden bir dil seçince node'lardaki metin kutuları o dili düzenler (kaynak metin silik ipucu olarak görünür). Seçili node'un tüm dillerdeki çevirileri sağ panelde de düzenlenebilir.
- **Eksik / eski çeviri:** Çevirisi olmayan metinde kaynak metin gösterilir. Kaynak metin sonradan değişirse çeviri "outdated" olarak işaretlenir (Issues sekmesi).
- **Oyunda dili değiştirme:** `DialogueLocalization.SetLanguage("en")`. Hazır bileşen: `DialogueLanguageSelector` (bir `TMP_Dropdown`'u dillerle doldurur; butonlar için `SetLanguage(code)` / `NextLanguage()`). Seçim kaydedilir (`Remember Language`), açık diyalog anında yeni dile geçer.
- Çeviriler re-import'ta korunur ve "Export Unity Data" açıkken JSON'a yazılır.

## JSON uyumu
- Desteklenen tipler: `line`, `choice` (`maxPicks`, `condition`), `action` (`set`, `= += -= *= /=`), `condition`, `end` (`result`), kök `variables`.
- Sitenin iki formatı da okunur ve aynı formatta geri yazılır: eski (`choices`) ve yeni v2 (`"format": "umlstudio-dialogue"`, `characters`, choice node'da `options`, line node'da `emotion`). Format, database'deki **JSON Version** alanında tutulur.
- v2'de `speaker` bir karakter id'sidir; isim ve isim rengi dosyadaki `characters` listesinden gelir. Aynı anahtarla bir `SpeakerProfile` varsa (portre, ses) o da kullanılır.
- Bilinmeyen alanlar ve node tipleri kaybolmaz, export'ta aynen geri yazılır.
- **Re-import** node id'lerine göre birleştirir: Unity'ye özel alanlar (pozisyon, ifade, ses, cevap limiti, olaylar, çeviriler) korunur.
- **Export** varsayılan olarak site formatını birebir yazar. "Export Unity Data" açıksa Unity alanları `"unity": {...}` bloğuna yazılır ve tekrar import edilebilir.
- JSON `Assets/` içindeyse ve **Auto Sync** açıksa dosya değişince otomatik re-import edilir.
- İfadeler büyük/küçük harfe duyarlıdır: `status == "Government"`.

## Diğer özellikler
| Özellik | Nerede |
|---|---|
| Cevap limiti (`Answer limit`) | Choice node. Exit işaretli seçenekler limiti harcamaz. Limit dolunca sadece exit seçenekleri kalır, exit yoksa `Limit / Empty` portu. |
| Portre / ifade | `SpeakerProfile` (speaker anahtarı JSON'daki `speaker` ile eşleşir), line node'da `emotion`. |
| Ses | Profil başına blip, line başına voice clip. |
| `{degisken}` | Line metninde değişken değeri yazılır. Oyun kodu `DialogueRunner.SetVariable` ile değişken verebilir. |
| Kayıt | Değişkenler oturum boyunca yaşar. `DialogueVariableStore.Session.SaveToJson()` / `LoadFromJson()` ile kayıt sistemine bağlanır. |

Tüm sunum özellikleri `Project Settings > Dialogue System` panelinden açılıp kapatılır.

## Oyuna bağlama
Paket oyun koduna dokunmaz. Oyuna özel akış (ör. karakter gelince diyalog başlatmak, karar butonları) oyunun kendi script'inde yazılır ve şu API'yi kullanır: `DialogueRunner.StartDialogue(graph, result => ...)`, `SetVariable`, `OnDialogueEnded`, `OnEvent`, `[DialogueEvent]`.

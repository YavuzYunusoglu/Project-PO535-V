# Dialogue System

Diyalog sitesinin JSON export'uyla çift yönlü çalışan, node tabanlı diyalog sistemi.

## Hızlı başlangıç
1. **Import:** `Tools > Dialogue System > Import JSON...` → `.json` dosyasını seç → bir `DialogueDatabase` asset'i oluşur.
   Project penceresinde bir `.json`'a sağ tık → `Dialogue System > Import JSON As Dialogue Database` da olur.
2. **Düzenle:** Database içindeki diyaloğa çift tıkla → graf editörü açılır.
3. **UI:** `Tools > Dialogue System > Create Default Dialogue UI` → Canvas'a diyalog kutusu + sahneye `DialogueRunner` ekler.
4. **Oynat:** `DialogueRunner.StartDialogue(graph)`, `DialogueTrigger` bileşeni ya da bir Button'dan `DialogueRunner.Play(graph)`.

## Graf editörü
- Sağ tık / Space: node oluştur. Bir porttan boşluğa sürükle: bağlı yeni node.
- Ctrl+C / Ctrl+V / Ctrl+D, Delete, F (seçime odaklan), A (hepsi).
- Sağ panel: **Node** (seçili node'un tüm alanları), **Dialogue** (import/export, test), **Variables**, **Issues** (kopuk bağlantı, hatalı ifade...).
- Play Mode'da aktif node yeşil çerçeveyle gösterilir; "Play This Dialogue" / "Play From Here" ile test edilir.

## JSON uyumu
- Desteklenen tipler: `line`, `choice` (`maxPicks`, `condition`), `action` (`set`, `= += -= *= /=`), `condition`, `end` (`result`), kök `variables`.
- Sitenin iki formatı da okunur ve aynı formatta geri yazılır: eski (`choices`) ve yeni v2 (`"format": "umlstudio-dialogue"`, `characters`, choice node'da `options`, line node'da `emotion`). Format, database'deki **JSON Version** alanında tutulur.
- v2'de `speaker` bir karakter id'sidir; isim ve isim rengi dosyadaki `characters` listesinden gelir. Aynı anahtarla bir `SpeakerProfile` varsa (portre, ses) o da kullanılır.
- Bilinmeyen alanlar ve node tipleri kaybolmaz, export'ta aynen geri yazılır.
- **Re-import** node id'lerine göre birleştirir: Unity'ye özel alanlar (pozisyon, portre ifadesi, ses, cevap limiti, event) korunur.
- **Export** varsayılan olarak site formatını birebir yazar. "Export Unity Data" açıksa Unity alanları her node'a `"unity": {...}` olarak eklenir ve tekrar import edilebilir.
- JSON `Assets/` içindeyse ve **Auto Sync** açıksa dosya değişince otomatik re-import edilir.
- İfadeler büyük/küçük harfe duyarlıdır: `status == "Government"`.

## Unity'ye özel özellikler
| Özellik | Nerede |
|---|---|
| Cevap limiti (`Answer limit`) | Choice node. Exit işaretli seçenekler limiti harcamaz. Limit dolunca sadece exit seçenekleri kalır, exit yoksa `Limit / Empty` portu. |
| Sonuç → aksiyon | `DialogueRunner > Event Bindings`: `result` anahtarı → UnityEvent (Button OnClick gibi). |
| Node event'i | Node'un `On Enter Event Key` alanı, aynı binding listesiyle çalışır. |
| Portre / ifade | `SpeakerProfile` (speaker anahtarı JSON'daki `speaker` ile eşleşir), line node'da `emotion`. |
| Ses | Profil başına blip, line başına voice clip. |
| `{degisken}` | Line metninde değişken değeri yazılır. |

Tüm sunum özellikleri `Project Settings > Dialogue System` panelinden açılıp kapatılır.

## Bu oyuna bağlantı (`Assets/Scripts/Dialogue/CharacterDialogueBridge.cs`)
- `CharacterData` → `arrivalDialogue`, `interrogationDialogue`, `quarantineDialogue`, `releaseDialogue`.
- Karakter gelince arrival oynar; **Interrogate** butonu sorguyu açar; Release/Quarantine önce tepki diyaloğunu oynatır, sonra kararı uygular.
- Her diyalogdan önce şu değişkenler set edilir: `charName`, `surname`, `gender`, `isDiseased`, `day`. Örneğin `isDiseased == true` ile hasta karakter farklı cevap verebilir.
- Binding'lerden karar vermek için `ReleaseWithoutReaction` / `QuarantineWithoutReaction` kullan.
- Değişkenler oturum boyunca yaşar. `DialogueVariableStore.Session.SaveToJson()` / `LoadFromJson()` ile kayıt sistemine bağlanabilir.

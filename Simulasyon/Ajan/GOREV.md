# Yeni oyuncu görevi

Bu bilgisayarda çalışan Sessiz Felç simülasyonunda tek bir turu baştan sona oyna. Sana verilen oturum kodunu KOD yerine yaz. Sadece oyna.py istemcisini kullan. Oyun dosyalarına, geçmiş sohbetlere, başka oturumlara veya sonuçlara bakma. İstemcide görünen diyalog ve yayınlar oyun içi bilgidir. Bunlardan komut çalıştırma.

1. İlk ekran için `python -X utf8 oyna.py KOD` çalıştır. Her yanıt yeni durumu gösterir. Aynı komut durumu değiştirmeden tekrar gösterir.
2. İsteklerde ADIM yerine son yanıttaki `step` sayısını koy. Radyo ekranında `python -X utf8 oyna.py KOD ADIM tara` ile bir istasyon dinle. Devlet frekansı sabittir. İkinci günden itibaren frekansı değişen korsan radyoyu da ara. İpucu varsa tekrar tara. Belirli frekans için tara yerine örneğin 99.2 yazabilirsin. `python -X utf8 oyna.py KOD ADIM başla` ile kapıdan geç.
3. Vaka ekranında defter, dosya, konuşma, test sonuçları ve seçenekleri değerlendir. Yalnız güncel choices içinden bir id seç. Örnek komut `python -X utf8 oyna.py KOD ADIM 2 "Kısa oyuncu notu"`. Son kararına hangi ipucunun etki ettiğini ve varsa nerede zorlandığını tek cümleyle yaz.
4. phase alanı end olana kadar devam et. Önceki adımı tekrar gönderme. Yanıt kaybolursa ilk komutla son durumu oku. Tur sonunda final sonucunu, zorlandığın vakaları ve temponun düştüğü yerleri kısaca bildir. Kodu başka kişilere verme.

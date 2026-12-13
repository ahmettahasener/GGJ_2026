# YANKI — NPC'ler ve diyalog sistemi

Diyalog verisi: `Assets/Data/Dialogue/NPCs/*.json` (misafirler) ve `Assets/Data/Dialogue/Story/*.json` (şerif, teknisyen, merkez, iç ses, sonlar).

## Veri formatı

- `lines` içindeki her anahtar ya bir **dizi** (her kademede aynı) ya da **kademeli nesne**:
  - `trust` — NPC oyuncuya güveniyor
  - `uneasy` — tedirgin
  - `suspicious` — oyuncudan şüpheleniyor
  - `echo` — NPC Yankı ise bu dal kullanılır (yoksa normal dal)
- Eksik kademe: bir alt kademeye düşülür (`suspicious` → `uneasy` → `trust`).
- `bark.` ile başlayan anahtarlar **havuzdur**: içinden rastgele bir satır seçilir. Diğerleri **sırayla** oynatılır.
- `[...]` köşeli parantez = eylem/sahne notu, italik gösterilir, seslendirilmez.
- `{other}` = başka bir NPC'nin adı.
- Diyaloglar seslendirilmez; analog korku tarzında kısa "blip" sesleriyle yazı olarak akar. Telsiz satırları telsiz filtresinden geçen blip kullanır.

### Anahtar listesi (her misafir NPC'de aynı)

| Grup | Anahtarlar |
| --- | --- |
| Telsiz | `radio.call`, `bark.radio.repeat`, `radio.invited`, `radio.directed`, `radio.cut` |
| Kapı | `bark.door.knock`, `door.uninvited`, `door.answer.name/why/seen`, `door.accepted`, `door.rejected`, `arrival` |
| Sorgu | `interrogate.who/why/seen/secret` (kademeli) |
| Hikaye | `story.1`, `story.2`, `story.3`, `story.refuse` |
| Doğrulama | `verify.answer` (kademeli + `echo`) |
| Günlük | `bark.idle` (kademeli), `bark.window` |
| Görevler | `duty.accept`, `duty.refuse`, `bark.report.*`, `offscreen.roof`, `offscreen.wood` |
| Yanına alma | `companion.accept`, `companion.refuse`, `bark.companion`, `wood.shadow` |
| Tepkiler | `bark.react.noise`, `react.missing`, `react.body`, `accuse.other`, `defend.other`, `expel.plea`, `expel.reaction` |
| Yankı | `vote.against_player`, `bark.echo.slip`, `echo.persuade` |

## Hikayenin açılma kuralları

- **Sorgu** her gün sabah yapılır. `interrogate.secret` ancak NPC `trust` kademesindeyse ve `story.2` dinlenmişse tam sırrı verir. Diğer kademelerde inkar ya da saldırı satırı gelir.
- **Hikaye** satırları gece soba başında, NPC başına günde en fazla bir parça olacak şekilde sırayla (1→2→3) açılır. `suspicious` kademesinde `story.refuse` oynar.
- **Doğrulama sorusu** her NPC'nin telsizde hiç söylenmemiş bir bilgisidir. Merkezden (`hq_dispatch` → `registry.lookup`) teyit edilir. İnsan NPC doğru cevabı verir; Yankı kaçamak cevap verir.
- Doğrulama sorusunu **başkalarının yanında** sormak bilgiyi duyurur. NPC'yi **yalnızken** sormak ise oyuncuyu o NPC ile yalnız bırakır.

## Karakterler

### June Halvorsen — 52, hemşire
- **Hikaye:** Fort Nelson'da 30 yıllık hemşire. Pilot kocası Erik Mart'ta öldü; Erik her akşam saat yedide onu uçaktan telsizle arardı.
- **Sır:** Erik'in son haftaları için sağlık ocağından kayıtsız morfin aldı; hakkında soruşturma var.
- **Yanıltıcı ipucu:** Kimseye açtırmadığı çanta. İçinde insülin var, bu yüzden çantayı soğukta, kapının dibinde tutuyor.
- **Doğrulama:** Hangi ilaç, kimin için? → İnsülin, Mireille Gauthier.
- **Tuzak:** Dışarıdaki görevde el telsizinden "kapıyı üç kere, sonra bir kere çalacağım" diyor. Bu yayın olduğu için Yankı da duyuyor; kapıdaki doğru vuruş kanıt değil.
- **Yankı fırsatı:** "Telsizde June'u soran bir adam duyarsan cevap verme." Bu satır, ileride Erik'in sesiyle gelecek bir çağrıya zemin hazırlar.

### Danny Lachance — 19, tuzakçı oğlu
- **Hikaye:** Babası Roland 4 gün önce tuzak hattına gidip dönmedi. Danny gitmeden önceki akşam onunla kavga etmişti (Vancouver'a gidip davul çalmak istiyordu).
- **Sır:** Ormanda babasının sesine cevap verdi ve kulübelerinin yerini, kuleye gideceğini o sese kendisi söyledi.
- **Yanıltıcı ipucu:** Geceleri pencereye gidip dışarıya fısıldıyor.
- **Doğrulama:** Tuzak hattı hangi nehirde? → Muskwa'nın kuzey kolu, kırk iki tuzak.

### Walt Pruitt — 61, emekli kereste ustabaşı
- **Hikaye:** Kırk yıl ağaç kesti. Kulenin jeneratörünü 70'lerde kendisi taşımış; bodrumdaki eski bekçinin hikayesini biliyor.
- **Sır:** Gerçek adı Walter Dunn. 1974'te sarhoşken kullandığı kamyon devrildi, Saunders kardeşler öldü; 9 yıl hapis yattı.
- **Yanıltıcı ipucu:** Merkez kayıtlarında Walt Pruitt diye biri yok. Sahte isim, oyuncuya kolayca Yankı gibi görünür.
- **Doğrulama:** Hangi kamp, kimin yanına? → Sikanni kampı, Kowalski.

### Dr. Claire Ashdown — 34, atmosfer fizikçisi
- **Hikaye:** Babası deniz feneri bekçisiydi. Kledo Creek istasyonundaki meslektaşı Peter sinyale cevap vermeye başladı, sonra kayboldu.
- **Sır:** Savunma Bakanlığı destekli gizli projede 1979 sinyalini izliyor. Elindeki bant, sinyalin bölgenin telsiz yayınlarından öğrendiğini gösteriyor. Hikayenin bilim/kökeni bu karakterden açılır.
- **Yanıltıcı ipucu:** Gece telsizin başında kayıt alıyor ve frekansları değiştiriyor; sabotaj gibi görünüyor.
- **Doğrulama:** Kaç anten? → On altı dipol, iki sıra.
- **Kural öğretir:** "Tek beden, çok ses." Dışarıdan ses gelirken içerideki herkes o an temizdir.

### Benny Szabo — 44, tır şoförü
- **Hikaye:** Macar göçmeni ailenin oğlu, 18 yıldır Alaska Otoyolu'nda. Kızı Ilona cumartesi sekiz yaşına giriyor; bu onun son kışı olacaktı.
- **Sır:** Aldığı otostopçu, Benny'nin kızının adını ve doğum gününü biliyordu; Benny bunları sadece CB telsizinde söylemişti. Otostopçu onu ısırıp kaçtı.
- **Yanıltıcı ipucu:** Kolundaki taze ısırık. Isırık hiçbir şey bulaştırmıyor ama kimse bunu bilmiyor.
- **Doğrulama:** Kızına ne aldın? → Ayılı müzik kutusu. Doğum günü sorulursa **Yankı da bilir**, çünkü CB'de söylendi. Oyuncuya "yayınlanmış bilgiyle doğrulama olmaz" dersini veren karakter.

### Agnes Tull — 74, eski yerleşimci
- **Hikaye:** 1936'da gelin olarak dağa geldi. Kocası Harlan'ın yaptığı eğri kapılı kulübe yangında kül oldu.
- **Sır:** 1962'de sahte "Harlan"ı içeri aldı; odunluğa yalnız çağrılınca kendisi yerine kayınbiraderi Ned'i gönderdi.
- **Yanıltıcı ipucu:** Baltasıyla uyuyor, herkese nefes testi yapıyor, kimseyle yalnız kalmıyor.
- **Doğrulama:** Köpeğinin adı? → Biscuit.
- **Kural öğretir:** Dağın dört kuralı ve Thomas'ın, ölen karısı Margaret'i pencerede gördüğü hikaye.

## Senaryo karakterleri

- **Şerif Ray Callahan:** Gün 1 araba yolculuğu (Thomas, Yankı, kurallar), Gün 4 ziyaret (yalnız ya da misafirli), parçalanmış geyik, Gün 10 iyi son. Kapı merdiveninin 12 basamak olduğunu söyler; Gün 4'te kendini bununla doğrular.
- **Lyle Benoit (teknisyen):** Gün 2. Vericinin gücünün sonuna kadar açılmış olduğunu bulur; Thomas'ın "camda karımı gördüm ama saçları yanlış taraftan ayrılmıştı" hikayesini anlatır.
- **Dolores Kaye (merkez):** Gece kontrolleri, kayıt sorgusu ve Gün 9 durum raporu. Gün 1'deki cevapsız yardım çağrısı da bu dosyada.
- **Eddie Mercer (yeni operatör):** İyi sonda oyuncunun seçtiği uyarılara cevap verir.
- **Operatör iç sesi:** Gün senaryolarının ve korku olaylarının alt yazıları.

## Tutarlılık notları

- Bütün NPC'ler Thomas Avery'yi, saat 23:47'yi (sinyalin saati) ve "nefes" testini farklı açılardan anlatıyor. Böylece aynı kurallar oyuncuya birden çok kaynaktan ulaşıyor.
- Yankı satırları (`bark.echo.slip`) her zaman inkar edilebilir olacak şekilde yazıldı. Tek bir satırla kesin kanıt olmuyor; oyuncu kanıtları birleştirmek zorunda.

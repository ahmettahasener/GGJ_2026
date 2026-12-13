# YANKI — Oyun tasarım belgesi (güncel)

Bu belge eski `game_design.md`'nin yerini alır. Maskeler, eski elektrik/minigame döngüsü ve eski 2D jumpscare'ler tamamen kaldırıldı. Kod ve mimari baştan yazılabilir. Korunan şeyler: mevcut art, prop'lar ve atmosfer (bkz. `Assets/Art`, `Holotna` dağ/gökyüzü asset'i, mevcut kule odası).

NPC hikayeleri ve diyalog formatı: `Documents/npc_karakterleri.md`. Diyalog verisi: `Assets/Data/Dialogue/`.

## Kurgu

- 1986, kuzey British Columbia (Kanada), kışın bir dağdaki telsiz **röle kulesi**.
- Oyuncu, kaybolan operatör **Thomas Avery**'nin yerine gelen isimsiz, **sessiz** bir operatör. Thomas'ın notları ve kayıtları ipucu verir.
- **Yankı:** insan kılığına girebilen, tek bedenli ama sesi her yerden gelebilen bir varlık. Telsizde söylenen her şeyi duyar ve öğrenir. Sadece telsizde söylenenleri ve kendi gördüklerini bilir. Tanık varken saldırmaz; yalnız kalanı alır. Nefesi soğukta buhar yapmaz. Kökeni 1979'da yakalanan bir derin uzay sinyali.
- 80'ler analog estetiği. Diyaloglar seslendirilmez: analog korku oyunlarındaki gibi kısa "blip" sesleri ve yazı. Telsiz konuşmaları telsiz efektli blip ile.

## Kazanma ve kaybetme

- **10 gün hayatta kal.** 10. gün sabahı operatör değişimi olur. Oyuncu sadece yatıp uyuyarak oyunu bitirememeli; ilerleme görevlere bağlı.
- **İyi son:** Bahçeye çık görevi. Şerif yeni operatörü (Eddie Mercer) getirmiştir. Oyuncu ona uyarılarını yapar (seçenekli), arabaya biner, oyun biter.
- **Kötü son:** Çok fazla NPC'yi kovduysa ya da reddedip ölümlerine sebep olduysa: şerif, 5. gündeki yalnızlık senaryosundaki gibi ölmüştür. Oyuncu siren sesleri ve kapı çalmasıyla uyanır, "kapıyı aç" görevi gelir, kapıda iki polis memuru vardır, oyun biter. Jenerik yazısı: kovduğun ve yardım etmediğin insanların ölümüne, en sonunda da şerifin ölümüne sebep oldun; yerli halk seni Yankı'dan daha kötü hatırlayacak. (Metinler `Story/endings.json`.)

## Değişmez kurallar (sistemler bunları asla bozmamalı)

1. **6. güne kadar** oyuncu yalnız değilse ölmez.
2. **7. günden itibaren**, kulede 2 günden fazla kalmış bir Yankı varsa ve oyuncu Yankı ile **tek başına** bir işe giderse (jeneratör, sigorta, odun toplama) ya da günü bitirirse **ölür**.
3. Kulede 2 NPC varsa ve biri Yankı ise, Yankı diğerinin aklını karıştırır ve sonunda oyuncuyu kuleden kovdururlar.
4. Bunların dışında olaylar farklı günlerde farklı NPC'lerle değişebilir. Gün şablonunda öngörülmemiş durumlarda da mantık ve döngü bozulmamalı, oyun takılmamalı (her durumda bir sonraki görev ya da "yatağa git" gelmeli).

## Zaman ve görev sistemi

- Gün, **görevlerle** ilerler. Görevler bitince geçen zamana göre saat ve gökyüzü ilerler.
- Günün görevleri bitince **"Yatağa git ve uyu"** görevi gelir. Bu görev aktifken zaman ilerlemez ama bulutlar, kar ve rüzgâr hareket etmeye devam eder.
- Gün başları görevle ya da olayla başlar (kapı çalması, jeneratör sesi, çığlık…).

## NPC davranışı

- Görev verilmediğinde soba başında durur, camdan dışarıyı izler, arada bir odada abartısızca dolaşıp durur, koltuklarda oturur.
- Kule içindeki görevlere (bodrumdaki jeneratör vb.) **NavMesh ile yürüyerek** gider; oyuncu bunu görebilir.
- Kule dışındaki görevlerde (çatı, odun, malzeme) NPC sadece **kapıdan çıkarken** görülür, sonra bilgiler el telsizinden gelir.
- **Nöbet tahtası:** NPC'leri görevlere atamak için duvarda diegetik bir tahta.
- **Yanına alma:** Bodrum, sigorta, odun gibi yerlere giderken "Kimi yanına alıyorsun?" seçimi. Seçilen NPC NavMesh ile takip eder. Şüphesi yüksek NPC reddedebilir.
- Şüphe: her NPC'nin oyuncuya ve diğer NPC'lere karşı şüphe değeri var. Diyaloglar 3 kademeye göre değişir (`trust / uneasy / suspicious`).
- Gerekli animasyonlar: yürüme, koşma, oturma, idle.

## Kule tasarımı (level design)

**Bodrum**
- Giriş katından bodruma **iki kez dönen**, iki parçalı (iki kat boyu) bir merdiven.
- Merdivenin bodrumla birleştiği yerde **uzun bir koridor**. Koridorun sonunda **jeneratör**.
- Koridorun yan duvarında kapısı olan **sigorta odası**: bir-iki eski koltuk, sandalye, dolap ve sigorta kutusu.

**Giriş katı**
- İnsanları içeri aldığımız **giriş kapısı**. Kapıdan bizim kaldığımız **telsiz odasına** uzanan bir **koridor**.
- **Koridorda pencere yok.** Dışarısı sadece kapı açılırken görülür.
- Koridora bağlanan iki oda:
  - **Misafirhane** (geniş): soba, masa, 2–3 koltuk, pencereler, duvar saati vb.
  - **Küçük oda**: tek kişilik yatak, koltuk, pencere.
- **Telsiz odası:** kapının solunda duvara yaslı bir yatak. Odanın 3 yanı pencere. Telsiz sisteminin olduğu masa ve sandalye. Yan duvarda çalışma masası ve yanında dolaplar; masada kâğıt, dosya gibi çalışıldığını belli eden prop'lar.
- Koridorda **çatıya çıkan düz (seyyar) merdiven**. Yukarı çıkan NPC ve oyuncu otomatik olarak çatıya ışınlanır.
- Aynı koridorda, **en az 10 basamaklı** bir merdivenle çıkılan **gözetleme kulesi**: kapıdan girince yaklaşık 2x2 m'lik alan, dört tarafı pencere; bir sandalye, küçük masa ve **dürbün**.

**Dış**
- Giriş kapısına **en az 10 basamaklı** bir merdivenle çıkılır, sağında ve solunda tutunma korkulukları var. (Şerif diyaloğunda 12 basamak geçiyor.)
- **Bahçe:** bir köşede küçük bir **tuvalet kulübesi**, düzensiz bahçe çitleri, **odun toplama bölgesi**, ağaçlar; ormana doğru sıklaşan ağaçlar ve geldiğimiz **yol**.
- Yoldan uzaklaşmayı ve ormanın içine fazla girmeyi **görünmez duvarlar** engeller.

## Atmosfer sistemleri (iyi araştırılıp kaliteli yapılmalı)

- **Gün döngüsü:** Görevlere bağlı geçen zamana göre ilerleyen güneş ve ay, güzel bir gökyüzü (projede OccaSoftware Super Simple Skybox var).
- **Hava sistemi:** Fırtına bazen şiddetlenip tipiye döner, bazen azalır. Rüzgâr, kar partikülleri, sis, ses ve ışık birlikte değişir. 9. gün en şiddetli tipi.
- **Kar:** Shader ile ağaçların, kulenin dışının, bahçenin ve dağların karla kaplanması.
- **Ağaçlar:** Rüzgârda sallanma, tipide daha sert.
- **Asset araştırması:** Gökyüzü, hava, kar, ağaç, çevre prop'ları ve yürüme/koşma/oturma/idle animasyonlu **NPC modelleri** iyi araştırılmalı (ücretsiz ya da düşük maliyetli, URP uyumlu, 80'ler kışına uygun).

## Gün gün senaryo

**1. gün**
- Şerifin arabasında sağ koltuktayız. Sadece etrafa bakabiliyoruz. Şerif, insanların kılığına girebilen ve onların bilgilerini bildiği söylenen bir yaratıktan bahseder, uyarılar yapar, kaybolan operatörü anlatır.
- Kuleye yaklaşırız. Bahçede araba durur, şerif son konuşmasını yapar, ekran kararır ve telsiz odasında açılır.
- Görevler: kuleyi ve odaları incele, telsiz sistemini kontrol et, bahçeye çıkıp etrafı incele (bahçede kaybolan operatörle ilgili birkaç ipucu), önceki operatörün notlarını oku.
- İçeri girince telsizden bir yardım isteği gelir. Telsize gidip konuşuruz, cevap gelmez.
- Yatağa git, gün biter.

**2. gün**
- Jeneratörün bozulma sesiyle uyanırız. Bodruma inip tamir etmemiz gerekir. **İlk korku anı:** tamir sırasında sigorta odasından ses gelir, ama odada kimse yoktur.
- Telsizden yardım isteyen bir NPC. Biz cevap verene kadar ister (görev olarak belirir). Kuleye davet etmek ya da etmemek bize bağlı.
- Konuşma bitince kapı çalar: telsiz sistemine bakmaya gelen **teknisyen** (Lyle Benoit). Reddedersek gider. Kabul edersek telsiz odasında çalışırken önceki operatörü anlatır (3. gününde camın dışında karısını gördüğünü ama onun olmadığını söylemiş), hikayelere "zırva" der, yalnız fazla kalmamamızı söyler. Diyalog bitince çıkar.
- Yatağa git.

**3. gün**
- Davet ettiysek kapı çalmasıyla uyanırız. Diyaloglar, içeri alıp almama kararı. Alırsak misafirhaneye geçer, orada diyaloglar olur.
- Bu sırada **sigorta atar**. Sigortayı düzeltmeye tek başımıza ya da NPC'yi takip komutuyla yanımıza alarak ineriz. Odada bazı **prop'ların yer değiştirdiğini** fark ederiz.
- Yukarı çıkınca telsizden yine bir yardım çağrısı gelir. Davet edip etmemek bize bağlı.
- Yatış.

**4. gün**
- Kalkınca bahçede şerifin arabasını görürüz, sonra kapı çalar. İçeri alınca durumumuzu sorar. Yanımızda kimse yoksa kimseyi almadın mı diye sorar. Ormanda 200 m ileride parçalanmış bir geyik olduğunu, ayı ya da kurt yapmış olabileceğini söyler. Yankı'dan tekrar bahsedip fazla yalnız kalmamamızı söyler ve gider.
- **Gözetleme kulesine çık, dürbünle geyiği bul** görevi. Geyik biraz uzakta ama dürbünle rahat görülecek bir yerde olmalı. Görünce iç ses yorumları gelir.
- Kapı çalar. Gelen, önceki gün davet ettiğimiz kişidir. Davet etmediysek kuleyi şans eseri bulduğunu söyleyen biri gelir. İçeri alma kararı.
- Yatağa git.

**5. gün**
- **Hiç kimseyi almadıysak:** Dışarıdan gelen bir çığlıkla uyanırız. Bahçeye çık görevi gelir. Bahçede şerifin arabası var; karda ağaçlara giden kan damlaları var. 40–50 m takip edince damlaların bittiği yerde şerifin cesedi. Gürültü shader'ı, boğuk ve ürpertici kısa bir ses ve gerilim müziği başlar. "Kuleye koş" görevi gelir. Oyuncu koşmazsa bir şey olmaz ama müzik ve gürültü sürer; kuleye girip kapıyı kapatınca azalıp biter.
  - İç ses: korku ve panik. Sonra "telsize ulaş ve yardım iste" görevi. İletişim kurulur. Adresi ve olanları anlatırken misafirhane camı yüksek sesle kırılır ve Yankı içeri girer.
  - **Kovalamaca:** Kuleden çıkılamaz, sonunda yakalanılır. Yankı kendi formuyla görülür. Yakalanınca ölüm, oyun biter.
- **1 ya da 2 insan yanımızdaysa:** Şerif ölmez. Gün sorguyla başlar. Bundan sonraki günler: kulede insan varsa sorgu, çatı temizletme, soba için dışarıdan malzeme toplatmaya NPC gönderme, ya da yanımıza birini alarak ya da yalnız odun toplamaya çıkma.
  - **Odun toplama görevi:** Belli bir bölgede belli sayıda odun. Toplarken ağaçların arasından ürpertici bir ses. Oyuncunun baktığı yönde, en az 30 m uzakta ağaçların arasından koşan bir **karaltı** bir ağacın arkasına geçer ve yok olur; oyuncu ne olduğunu anlayamamalı. Yalnızken de yanımızda biri varken de olur.
  - Sonra **sobayı yak** görevi. Sonra telsizden yardım çağrısı; davet et ya da başka bir adres tarif et. Sonra istersek NPC'lerden birini (ya da tek NPC'yi) kuleden kovarız ya da kimseyi kovmayız. Yatağa git.

**6. gün**
- Günün başında kulede 2 günden fazla kalmış **2 insan** varsa bizden ya da birbirlerinden şüphelenmeye başlarlar.
- **2'den fazla NPC** varsa ve aralarında Yankı varsa bugünden itibaren NPC'ler arası gerginlik ve şüphe başlar. Telsiz çağrıları ve kapıya gelenler artar.
- Misafirhane camından, **içerideki NPC'lerden birini bahçede** görürüz. Kapıya gelip içeri alınmak ister ve içerideki kişinin Yankı olduğunu söyler; kafamız karışır.
- Bugünden itibaren sorgu ve gün sonundan önce kimin gönderileceği önemli.

**7. gün**
- Yankı 2 günden fazladır kuledeyse ve toplamda 1'den fazla NPC varsa, Yankı diğer NPC'yi ya da NPC'lerden birini öldürür.
  - **2 NPC varsa:** Gün başında giriş katında kimse yok. Cesedi koridorda buluruz. Cesedi görünce gerilim müziği başlar. Yankı kendi formuyla giriş katından aşağı inerek bizi kovalamaya başlar. Kuleden çıkılamaz, yakalanır ve ölürüz.
  - **2'den fazla NPC varsa:** Kalan NPC'lerden birini göndermemiz gerekir. Yankı'yı seçersek kuleden kovulur ama daha güçlü geri gelir. Ne biz ne NPC'ler emin olabildiğimiz için şüpheler bitmez. 3'ten fazla NPC varsa yine birini göndermemiz gerekir ve kalanların şüphesi artar.
- Yatağa git.

**8. gün**
- **Kalan tek NPC Yankı ise:** Uyurken ekran bir anda açılır, Yankı'yı jumpscare ile son kez görürüz ve ölürüz.
- **Birden fazla NPC varsa ve Yankı aralarında değilse:** Telsiz çağrıları, kapıya gelenler ve şüpheler sürer.
- **2 NPC varsa ve biri Yankı ise:** Diğerinin şüphelerini artırmaya ve onu bizi kovmaya ikna etmeye devam eder; bunu kendi aralarındaki diyaloglardan görürüz.
- **Soba için odun toplama görevi.** Yalnız ya da yanımıza birini alarak gidebiliriz.
  - Yanımıza aldığımız kişi Yankı ise odun toplarken ortadan kaybolur, jumpscare ile ortaya çıkar ve bizi öldürür.
  - Yalnızsak ürpertici bir ses ve gerilim müziği başlar, "kuleye koş" görevi gelir. **Kaçılabilir bir kovalamaca:** koşmazsak yakalanır ve ölürüz. Yankı çok hızlı koşmamalı ama sahne ürpertici olmalı. Yakalanırsak aynı jumpscare ve ölüm.
  - Kuleye ulaşırsak sobayı yak, isteğe bağlı olarak kalan NPC'leri kov, uyu.

**9. gün**
- Şiddetli fırtına sesiyle uyanırız; dışarıda feci bir tipi var.
  - **1 NPC var ve Yankı ise:** Ortalıkta yoktur. Bodrumdan bizi kovalamaya başlar. Kuleden çıkış yok; kaçınılmaz ölüm.
  - **2 NPC var ve biri Yankı ise:** Diğerini ikna etmiştir ve bizi kuleden kovarlar. Kendimizi kapının dışında buluruz. İçeriden yardım çığlıkları ve kan sesleri gelir. Fırtınada dışarıda kaldığımız için donarak ölürüz.
  - **2 NPC var ve ikisi de Yankı değilse:** Biri diğerinden şüphelenir ve onu kuleden kovar. Bu bizim o NPC'den de şüphelenmemize yol açar.
  - **2'den fazla NPC varsa:** Birini çatıya anten temizlemeye göndeririz (görev). Yukarıdan çığlık gelir ve kesilir.
- Tam o sırada telsizden merkez son durum bilgisi ister. O andaki duruma göre bir rapor verilir. Yarın operatör değişikliği yapılacağı söylenir.
- Sonra kapı çalar. Çalan, kendini anten temizlemeye gönderdiğimiz NPC olarak tanıtır. İçeri almak bize bağlı. Kalan NPC'lere son bir sorgu yapılır; kimseyi kovmak zorunlu değil. Yatış.

**10. gün**
- Bugüne yanımızda sadece 1 NPC ile gelmişsek ve o da Yankı ise, öldürülerek başlarız ve oyun biter.
- Diğer bütün durumlarda oyun kazanılır: yukarıdaki iyi ya da kötü son.

## Korku olayları (ek havuz)

Mevcut eski 2D sprite'lar ve eski jumpscare olayları kullanılmayacak. Yankı'nın kendi formu **3D bir model** olacak.

- Telsiz odasındayken bakmadığımız bir cam cephesinden bize bakan, biz bakınca kafasını eğen bir gölge.
- 20–30 m uzakta ağaçların arasından bizi izleyen ve geri geri giderek ormanda kaybolan bir gölge.
- Gözetleme kulesinden dürbünle bakarken alakasız bir yerde kamp ateşi, ya da ağaçların arasında koşan bir gölge.
- Kulede NPC varsa: gezerken bir odanın kapısından birden karşımıza çıkar ve diyaloğa başlar. O anda NPC siyah bir gölge gibi görünür, kameraya yaklaşınca normal rengine döner.
- Benzer, mantığı bozmayan başka korku olayları da eklenebilir.

## Proje kuralları

`Documents/rules.md`: değişkenler camelCase, metotlar PascalCase, `[SerializeField] private`, veri için ScriptableObject, modüler script'ler, kod yorumları İngilizce. Yeni manager'lar ya da karmaşık algoritmalar için önce kullanıcıdan onay alınır.

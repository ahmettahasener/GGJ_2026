# YANKI — Mimari plan (12.12.2026'da onaylandı)

Kararlar: gün senaryoları her gün için bir C# sınıfı; telsiz odası zemine indirilecek; çalışma sahnesi `Assets/Scenes/Yanki_Main.unity` (build index 0, `Main_Scene` referans olarak duruyor ve build'de kapalı).

## İlerleme

- [x] `Yanki_Main` sahnesi; eski manager, maske, jumpscare objeleri ve eski UI silindi, art objelerindeki eski script'ler çıkarıldı.
- [x] Çekirdek: `Game` (servis kaydı), `WorldState`, `DeathPolicy` / `EndingPolicy`, `GameFlowManager`, `ProgressWatchdog`, `GameBalance`.
- [x] Görev ve zaman: `TaskManager`, `TaskLibrary` (`Assets/_Yanki/Data/TaskLibrary.asset`), `TaskTarget`, `TaskZone`, `TimeOfDayManager`.
- [x] Oyuncu: `PlayerMotor` (yürüme, koşma, kilitler), `InteractionSystem`. HUD: görev listesi, nişangâh ve ipucu, karartma ve "N. GÜN" yazısı.
- [x] Diyalog: `DialogueDatabase` (11 JSON, 13 konuşmacı, 351 anahtar), `DialogueRunner` (yüz yüze, telsiz, iç ses, bark, seçenekler), `DialogueView`, `BlipVoice` (çalışma anında üretilen blip ve telsiz cızırtısı).
- [x] `Day01Script` (ilk geçiş: keşif görevleri, iç ses, cevapsız telsiz çağrısı). Eksik: araba girişi, bahçe ipuçları.
- [x] EditMode testleri: 18/18 (`Assets/_Yanki/Tests/EditMode`).
- [x] Level (13.12.2026, eski level ve asset'ler kullanılmadan): `Yanki/Build Level` menüsü (`Assets/_Yanki/Editor/LevelBuilder`) her şeyi ProBuilder ve prosedürel mesh'lerle sıfırdan kurar. Çalıştırmak eski level kökünü silip yeniden üretir.
  - Arazi: 3,5 km arazi, tepeler ve ~520 m'lik dağlar, vadiden kuleye 1,7 km'lik yol, kayalar.
  - Kule: bodrum (jeneratör, sigorta, depo, yakıt, iki dönüşlü merdiven), zemin kat (misafir odası, küçük oda, koridor, merdiven holü), telsiz odası, çatı (ışınlamalı merdiven, baca, anten), 11 basamaklı gözetleme kulesi, 12 basamaklı giriş.
  - Bahçe: tuvalet kulübesi, odunluk, düzensiz çitler, 30 m röle direği, yakıt tankı, sokak lambası, görünmez sınır.
  - Orman: GPU instancing ile ~11.000 ağaç.
  - Şerif arabası ve şerif placeholder'ı.
- [x] Atmosfer:
  - `DayNightCycle`: 56°K enlemde gerçek güneş ve ay yolu; gün doğumu ~08:11, batımı ~15:49.
  - `Yanki/Sky`: gradient, yıldızlar, güneş ve ay diski, iki katman hareketli bulut, fırtınada kapanan gök.
  - `WeatherController` + `WeatherProfile`: tek fırtına şiddeti; günlük taban, rüzgâr ve sağanaklar; kar, savrulan kar ve tipi partikülleri, sis.
  - `StormAudio`: prosedürel tipi sesi, içeride boğuk.
  - Kar: `SnowLit` (kar kaplaması, rüzgârda sallanan ağaçlar), `SnowGround` ve `SnowTrailSystem` (ayak ve teker izi, fırtınada daha çabuk dolar).
  - `InteriorVolume`: içeride kar görünmez, ses boğuklaşır. Ayrıca buzlu cam ve post-processing.
- [x] `CarIntroSequence`: gün 1 şerifle arabada başlar, ~1,2 km sürüş + diyalog, varışta karartma, 09:00'da telsiz odasında uyanma. Play modunda baştan sona test edildi.
- [ ] NavMesh
- [ ] NPC sistemleri ve modelleri
- [ ] Gün 2–10, sonlar
- [ ] Yankı direktörü, kovalamacalar, korku olayları

Kaynaklar: `yanki_tasarim.md` (senaryo ve kurallar), `npc_karakterleri.md` (diyalog formatı), `rules.md` (kodlama kuralları).

## 1. Mevcut durum (MCP incelemesi, 12.12.2026)

- **Asıl sahne:** `Assets/Scenes/Main_Scene.unity`. Build ayarlarındaki tek sahne bu. Diğer 6 sahne GGJ sırasındaki kişisel test sahneleri.
- **Kule odası:** `===========ENVIRONMENT============/Radio Tower Room (2)`, ProBuilder duvar, zemin ve çatıdan oluşuyor. Ana oda (3 yanı pencereli) ve **penceresiz uzun bir koridor** var. Bu yapı tasarımdaki *telsiz odası + koridor* ile birebir örtüşüyor ve korunabilir.
- **Konum sorunu:** Oda tabanı y≈57.4, altındaki terrain y≈35.5. Oda zeminden yaklaşık 22 m yukarıda asılı duruyor.
- **Terrain:** 500×500 m, 1189 Holotna `Tree01A` ağacı, 3 zemin katmanı, URP Terrain/Lit.
- **Işık:** Directional light (güneş) yok. 13 nokta ve spot ışık var, hepsi *Baked* ve gölgesiz. Ambient = Skybox. Lineer sis açık (koyu mavi-gri).
- **Gökyüzü:** OccaSoftware Super Simple Skybox 5.0 (gömülü paket). İçinde `Sun`, `Moon`, `DirectionalLight` script'leri ve gün doğumu/batımı callback'leri var.
- **Post-process (Global Volume):** Vignette, Chromatic Aberration, Bloom, Tonemapping, Film Grain.
- **URP:** `PC_RPAsset`, HDR açık, 4 cascade, 50 m gölge mesafesi, en fazla 4 ek ışık.
- **Görsel dil:** Düşük çözünürlüklü, pikselli (PS1 tarzı) dokular, URP/Lit. Yeni asset'ler bu stile uymalı.
- **Rüzgâr:** Holotna'nın `VegetationMultiColor/SingleColor` Shader Graph'larında `_Bend_Strength/Speed/Direction` ve `_Wiggle_Strength/Speed` var. Rüzgâr asset'i gerekmiyor, bu parametreler runtime'da sürülür.
- **Paketler:** ProBuilder 6.0.8, AI Navigation 2.0.9, Input System, Timeline, TMP, DOTween (Plugins), Newtonsoft JSON 3.2.1 (dolaylı bağımlılık olarak).
- **Eski kod (atılacak):** `Assets/Scripts` altındaki 25 script (Mask, Paranormal, Jumpscare, Resource, Radar, Medicine, FuseBox minigame…). Sahnedeki `Managers` objesi ve `MaskSpawn` ile `JumpScare Points` objeleri bunlara bağlı.
- **Konsol:** Hata yok, sadece obsolete API uyarıları var.

## 2. Genel yaklaşım

- Yeni sahne: `Assets/Scenes/Yanki_Main.unity`, `Main_Scene`'in kopyası. Art, prop, terrain ve ışıklar korunur; eski manager, makine ve maske objeleri silinir. `Main_Scene` referans olarak dokunulmadan kalır.
- Yeni kod `Assets/_Yanki/Scripts/` altında, `Yanki.*` namespace'leriyle (Core, Tasks, Dialogue, Npc, Echo, Atmosphere, Horror, Player, UI). Eski `Assets/Scripts` yeni sistem çalışınca silinir.
- Veri: ScriptableObject (`NpcProfile`, `TaskDefinition`, `WeatherProfile`, `HorrorEventDefinition`) ve mevcut JSON diyaloglar (TextAsset).
- İletişim: ScriptableObject olay kanalları (`GameEventChannel<T>`). Sistemler birbirini doğrudan az tanır.
- Oyun döngüsü: enum tabanlı state machine (`rules.md` gereği).

## 3. Sistemler

### 3.1 Çekirdek — `Yanki.Core`
| Sınıf | Görev |
| --- | --- |
| `GameFlowManager` *(yeni manager)* | Faz enum'u: `Intro, Day, BedTime, Sleeping, Chase, Ending`. Gün sayacı, günler arası geçiş (karartma, uyanma). |
| `WorldState` (düz C# sınıfı) | Tek gerçek kaynak: gün, kuledeki NPC'ler ve kaçıncı günleri, kovulan/reddedilen/ölümüne sebep olunan sayıları, şerif yaşıyor mu, davet edilen NPC, Yankı kim, bayraklar. |
| `DeathPolicy` (statik, saf mantık) | Değişmez kurallar 1–3 burada **tek yerde**. Her ölüm tetikleyicisi önce buraya sorar. Unit test ile korunur. |
| `ProgressWatchdog` | Kural 4: aktif görev ya da çalışan senaryo adımı yoksa birkaç saniye içinde "Yatağa git" görevini verir. Oyun asla takılmaz. |

### 3.2 Zaman ve görevler — `Yanki.Tasks`
| Sınıf | Görev |
| --- | --- |
| `TaskManager` *(yeni manager)* | Aktif görev listesi. Görev bitince `timeCostMinutes` kadar saati ilerletir. Liste boşalınca senaryoya haber verir. |
| `TaskDefinition` (SO) | id, başlık, tamamlanma tipi (Interact, EnterZone, DialogueDone, Collect N, Custom), süre maliyeti, isteğe bağlı "yanına alma" sorusu. |
| `TaskTarget` (bileşen) | Sahnedeki hedef (jeneratör, sigorta, soba, dürbün, bahçe bölgesi…). id ile eşleşir. |
| `TimeOfDayManager` *(yeni manager)* | Saat (float). `AdvanceTime(dk)` yumuşak geçişle ilerler. BedTime fazında donar (bulut, kar ve rüzgâr akmaya devam eder). |

### 3.3 Gün senaryoları — `Yanki.Scenario`
- `DayScenarioDirector` *(yeni manager)*: O günün script'ini çalıştırır.
- **Öneri:** Her gün bir C# sınıfı (`Day01Script … Day10Script : DayScript`), coroutine tabanlı ve yardımcı adımlarla yazılır: `yield return Task("repair_generator")`, `yield return Dialogue("sheriff", "day4.visit.door")`, `yield return DoorVisit(npc)`, `if (World.NpcCount == 0) …`. Gün 5, 7, 8 ve 9'daki dallanmalar kodda okunaklı kalır. Metinler JSON'da, görevler SO'da durur.
- Alternatif (daha ağır): Tamamen veri tabanlı adım listesi (SerializeReference). Editörde düzenlenir ama dallanma ve hata ayıklama zorlaşır.

### 3.4 Diyalog — `Yanki.Dialogue`
| Sınıf | Görev |
| --- | --- |
| `DialogueDatabase` | `Assets/Data/Dialogue/**/*.json` TextAsset'lerini Newtonsoft ile okur. Bir anahtar ya dizi ya da kademeli nesne olabilir (`trust/uneasy/suspicious/echo`). |
| `DialogueResolver` | (konuşmacı, anahtar, kademe, Yankı mı) → satırlar. `suspicious→uneasy→trust` düşüşü, `bark.*` havuzundan rastgele seçim, `{other}` değişkeni, `[...]` sahne notları (italik). |
| `DialogueRunner` *(yeni manager)* | Sıra ve kuyruk, seçenekler (oyuncu sessiz: "Kapıyı aç", "Adını sor", "Gönder"…), telsiz ve yüz yüze modları. |
| `DialogueView` (UI) | Daktilo efekti + harf başına **blip** (konuşmacıya göre pitch). Telsiz modunda band-pass + cızırtı (AudioMixer snapshot). |

### 3.5 NPC'ler — `Yanki.Npc`
| Sınıf | Görev |
| --- | --- |
| `NpcProfile` (SO) | id, JSON, model prefab, blip sesi, doğrulama sorusu. |
| `NpcAgent` | NavMeshAgent + Animator. Durumlar: `Idle, Wander, Sit, WatchWindow, AtStove, GoToDuty, Follow, Offscreen, Leaving, Dead`. |
| `NpcSpot` | Soba, pencere, koltuk (oturma anchor'ı), doluluk takibi. NPC boşta abartısızca bunlar arasında dolaşır. |
| `NpcSuspicion` | Oyuncuya ve diğer NPC'lere şüphe değeri → `trust/uneasy/suspicious` kademesi. |
| `NpcRoster` *(yeni manager)* | Kuledekiler, kaçıncı günleri, kovma ve kabul, ölüm kayıtları (`WorldState`'e yazar). |
| `DutyBoard` | Duvardaki diegetic nöbet tahtası: NPC → görev (çatı, odun, malzeme). Kule dışı görevlerde NPC kapıdan çıkar, kaybolur, raporlar el telsizinden gelir. |
| `CompanionPrompt` | "Kimi yanına alıyorsun?" seçimi. Şüphesi yüksek olan reddedebilir. Seçilen NPC `Follow` durumuna geçer. |

### 3.6 Yankı — `Yanki.Echo`
- `EchoDirector` *(yeni manager)*: Yankı'nın hangi NPC olacağına karar verir (gelen misafirler arasından kurallı ve ağırlıklı seçim). Kuledeki gün sayısını, gün 6+ gerginliği, kural 3'teki ikna sayacını, gün 7 cinayetini, gün 8'de odunda kaybolmayı ve `bark.echo.slip` zamanlamasını yönetir.
- `EchoCreature`: 3D form. NavMesh ile kovalar. İki ayar profili var: **kaçınılmaz** (gün 5/7/9) ve **kaçılabilir** (gün 8, oyuncudan biraz yavaş). Yakalama → jumpscare kamerası → `Ending`.

### 3.7 Atmosfer — `Yanki.Atmosphere`
| Sınıf | Görev |
| --- | --- |
| `SkyController` | Saat → güneş/ay rotasyonu (SSS `Sun`/`Moon` + yeni directional light), ambient, sis rengi ve yoğunluğu gradient'leri. |
| `WeatherController` *(yeni manager)* | Tek parametre `intensity` (0 sakin → 1 tipi), `WeatherProfile` SO'ya göre günlük taban + rüzgâr kuvvetleri. Kar partikülleri, sis, rüzgâr sesi, ışık ve ağaç rüzgârı (Holotna `_Bend/_Wiggle` global olarak) birlikte değişir. Gün 9 = 1.0. |
| `SnowFall` | Kameraya bağlı, PS1 görünümlü Shuriken kar sistemi (yakın, orta ve uzak katman). Pencere dışı için ayrı ince kar. |
| Kar shader'ı | `Yanki/SnowLit` (Shader Graph): dünya normali Y ile kar maskesi, global `_SnowAmount`, pikselli kar dokusu. Kule dışı ve prop'lar için. Holotna vegetation graph'larının karlı kopyaları ağaçlar için. Terrain'e kar katmanı. |

### 3.8 Korku olayları — `Yanki.Horror`
- `HorrorEventDirector`: Koşullu havuz (gün aralığı, oyuncunun konumu, **bakıyor ya da bakmıyor** testi, bekleme süresi, tanık var mı).
- Olaylar: `WindowWatcher` (bakılmayan camda gölge, bakınca kafasını eğer), `TreelineWatcher` (20–30 m, geri geri ormana), `BinocularSighting` (kamp ateşi ya da koşan gölge), `DoorwayShade` (NPC kapıdan siyah gölge olarak çıkar, yaklaşınca normale döner), `WoodShadow` (odun toplarken ≥30 m koşan karaltı), `FuseRoomNoise`, `PropsMoved`.
- Ortak yardımcı: `ViewUtility.IsInView/IsLookingAt`.

### 3.9 Oyuncu — `Yanki.Player`
`PlayerMotor` (yürü/koş), `PlayerLook`, `InteractionSystem` (raycast + `IInteractable`), `PlayerControlLock` (araba sahnesi: sadece bakış), `Binoculars` (zoom + vignette), `LadderTeleport` (çatı).

### 3.10 UI ve ses
TaskHUD, DialogueView, ChoiceMenu, DutyBoardUI, Fade, EndingCredits (uGUI + TMP). `AudioMixer`: Ambience, Wind, Music, SFX, Blips, Radio.

## 4. Level blockout (ProBuilder)

- Mevcut oda **telsiz odası + koridor** olarak kalır. Kule bunun etrafına inşa edilir. İlk iş yükseklik sorununu çözmek: ya oda zemine indirilir ya da kulenin bodrumu ve kazıklarıyla 22 m'lik boşluk anlamlı hale getirilir. Öneri: odayı ve tüm prop'ları aynı ofsetle terrain'e yakın indirmek, sonra giriş için 12 basamak bırakmak.
- Eklenecekler: giriş kapısı ve 12 basamaklı korkuluklu merdiven, misafirhane (soba, masa, koltuklar, pencereler, saat), küçük oda, koridorda seyyar çatı merdiveni (ışınlama), en az 10 basamaklı gözetleme kulesi (2×2 m, 4 yanı cam, sandalye, masa, dürbün), iki dönüşlü bodrum merdiveni, bodrum koridoru, jeneratör, sigorta odası, çatı (anten), bahçe (tuvalet kulübesi, düzensiz çitler, odun bölgesi, yol, görünmez duvarlar), dürbünle görülecek geyik konumu.
- NavMesh: `NavMeshSurface` (kule içi + bahçe), merdivenler için NavMesh Link.

## 5. Uygulama sırası (her adımda konsol kontrolü + ekran görüntüsü)

1. `Yanki_Main` sahnesi, klasör yapısı, çekirdek (`GameFlowManager`, `WorldState`, `DeathPolicy` + testler), oyuncu, etkileşim, görev HUD'u, zaman.
2. Diyalog sistemi (JSON okuma, resolver, daktilo + blip, telsiz modu, seçenekler).
3. Level blockout + NavMesh.
4. NPC: agent, spot'lar, roster, şüphe, nöbet tahtası, yanına alma (önce kapsül placeholder).
5. Gün 1–4 senaryoları, sonra 5–10 ve sonlar, watchdog.
6. Atmosfer: gök ve zaman, hava, kar partikülleri, kar shader'ı, rüzgâr.
7. Yankı direktörü, kovalamacalar, korku olayları.
8. Onaylanan model ve asset'lerin entegrasyonu, eski script'lerin silinmesi.

## 6. Asset önerileri (indirme ve kurulum onaydan sonra)

| İhtiyaç | Öneri | Neden |
| --- | --- | --- |
| Gökyüzü / gün döngüsü | **Mevcut Super Simple Skybox 5.0** + yeni directional light | Güneş, ay ve callback'ler hazır. Yeni asset gerekmiyor. |
| Kar ve tipi partikülleri | **Kendimiz (Shuriken)** | Ücretsiz URP blizzard bulunamadı. PS1 stiline uygun kontrol bizde. Yedek: [Snow VFX](https://assetstore.unity.com/packages/vfx/particles/environment/snow-vfx-58508) ($6, URP, blizzard preset). |
| Kar shader'ı | **Kendimiz (Shader Graph)** | Basit dünya normali tekniği yeterli. Holotna graph'larına da eklenebilir. Ücretli alternatif: [Weatherade](https://marketplace.unity.com/packages/tools/utilities/weatherade-snow-and-rain-system-275622). |
| Ağaç rüzgârı | **Holotna shader'larının mevcut parametreleri** | Bend ve Wiggle zaten var. |
| Kış prop'ları | [Cabin in the Woods Pack PSX](https://crimsongcat.itch.io/psx-cabin-in-the-woods-pack) (istediğin kadar öde: çit, kütük, rustik prop), [Snowy Tree Pack PSX](https://retrothings.itch.io/snowy-tree-pack), [Sick Winter PS1](https://mcpato.itch.io/sick-winter-psx-environment). Tuvalet kulübesi ProBuilder ile. | PS1 stiline uygun. |
| Şerif arabası | [OpenGameArt PSX style cars](https://opengameart.org/content/psx-style-cars) (CC0, polis varyantı, ~450 tris) | Ücretsiz, lisans temiz, stil uyumlu. |
| NPC modelleri | PSX insan modelleri + **Mixamo** animasyonları (Humanoid retarget: walk, run, sit, sitting idle, idle, look around). Adaylar: [People Pack #1](https://mcsteeg.itch.io/people-pack-1) (8 model, Humanoid/Mixamo hazır), [PSX Humanoid Rigged](https://rbgr.itch.io/psx-assets-humanoid-rigged-models) ($6.99+), [Simple PSX Character](https://jashi-psx.itch.io/simple-character-psx-asset) (ücretsiz) | Yaklaşık 11 karakter lazım (6 misafir, şerif, teknisyen, 2 polis, Eddie). Doku varyantlarıyla çoğaltılabilir. |
| Yankı (3D form) | [PSX Horror Entity](https://puszke.itch.io/psx-horror-entity-free) (ücretsiz, CC BY, rigged) ya da [Monster PS1 Style Rigged](https://tlacoatl.itch.io/monster-ps1-stile) (istediğin kadar öde) | Rigged ve stil uyumlu. Kovalamaca için koşu animasyonu Mixamo'dan. |

Not: itch.io ve Mixamo indirmeleri hesap gerektirir. Bunları kullanıcının indirip `Assets/_Yanki/ThirdParty/` altına koyması gerekiyor. Lisanslar sayfalarda tekrar kontrol edilmeli.

## 7. Üçüncü parti asset'ler ve krediler

| Asset | Kaynak ve lisans | Projede |
|---|---|---|
| Toyota Tundra, Sheriff's Truck | David_Holiday, Sketchfab, **CC-BY 4.0: oyun kredilerinde isim zorunlu** | `Assets/_Yanki/ThirdParty/SheriffTundra` (GLB'den OBJ'ye çevrildi, metreye ölçeklendi) |
| Rocketbox avatarları (11) ve animasyonları (16) | Microsoft Rocketbox, MIT (`LICENSE.md` klasörde) | `Assets/_Yanki/ThirdParty/Rocketbox`, karakter prefab'ları `Assets/_Yanki/Prefabs/Characters` |
| Conifers [BOTD] | forst, Unity Asset Store, Standard EULA | `Assets/Forst` (URP prefab'ları terrain ağacı olarak kullanılıyor) |
| Spectral (Regular, Italic, SemiBold) | Production Type, Google Fonts, SIL OFL 1.1 (`OFL.txt` klasörde) | `Assets/_Yanki/ThirdParty/Fonts/Spectral`, TMP asset'leri `Generated/Fonts` (`Yanki/UI/Apply Dialogue Style`) |

Kredi satırı: "Toyota Tundra, Sheriff's Truck" by David_Holiday (sketchfab.com/David_Holiday), CC BY 4.0.

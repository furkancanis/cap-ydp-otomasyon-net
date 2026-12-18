# ÇAP / YDP Öğrenci Takip Otomasyonu — Tasarım Açıklaması

**Hazırlayan:** Furkan Caniş · Selçuk Üniversitesi Bilgisayar Mühendisliği 4. sınıf
**Ders:** Bilgisayar Mühendisliği Uygulamaları · **Sürüm:** 2.1 (final teslimi, Aralık 2026) · **Platform:** C# / ASP.NET Core 8

## 1. Amaç ve kapsam
Bölüme gelen ÇAP ve YDP öğrencilerinin form/kâğıt üzerinden yapılan takibini tek bir web uygulamasına taşır: alınacak dersler, hangi dersin hangi dönemde alındığı/geçildiği, belgeler, yazışmalar, yönerge kurallarına uygunluk ve mezuniyete/sertifikaya yakınlık.

Kapsam dışı (e-postadaki çerçeveye uygun olarak): başvuru değerlendirmesi ve öğrenci seçimi (dekanlık yapar, koordinatör kabul edilen öğrenciyi ekler; sistemde başvuru/seçim ekranı **yoktur**), öğrencinin ana dal dersleri, OBİS entegrasyonu (tasarım buna hazır). Bölüm başkanı yalnızca izler; öğrenci yalnızca kendi verisini görür (sunucu tarafında zorlanır, testlerle doğrulanır).

## 2. Teknoloji ve mimari

| Katman | Seçim | Gerekçe |
|---|---|---|
| Sunucu | C# · ASP.NET Core 8 MVC | Tipli, hızlı, Visual Studio ile kolay geliştirme |
| Veri erişimi | Npgsql + Dapper (parametreli SQL) | Şema üzerinde tam denetim (tetikleyiciler), SQL enjeksiyonuna karşı güvenli |
| Veritabanı | PostgreSQL 16 (Neon) | Canlı ortam, ücretsiz |
| Paketleme | Docker (iki aşamalı imaj) + docker compose (uygulama + PostgreSQL) | Tek komutla, her ortamda aynı kurulum; imaj ghcr.io'da herkese açık |
| Barındırma | Aynı Docker imajı → Render | Ücretsiz, HTTPS hazır |
| Arayüz | Razor görünümler + sade CSS/JS | Selçuk Ün. kurumsal sayfa düzenine yakın; satır içi betik yok (CSP uyumlu) |

```
Tarayıcı ──> Middleware (güvenlik başlıkları, veritabanı oturumu)
               └─> Filtreler (Roles: rol kontrolü, CsrfFilter: CSRF)
                     └─> Controllers
                           └─> Services  ← TEK veri giriş noktası (form, CSV, ileride OBİS)
                                 ├─> Rules / Progress (kural motoru, ilerleme hesabı)
                                 ├─> Audit (değiştirilemez işlem kaydı) · Notify (bildirim)
                                 └─> Db (Npgsql + Dapper, parametreli sorgular) ──> PostgreSQL
```

**OBİS'e hazırlık:** Öğrenci kaydı `StudentService.Upsert()` üzerinden yapılır; form, CSV içe aktarma ve ileride OBİS aynı fonksiyonu kullanacaktır. Benzersiz anahtar **öğrenci numarasıdır**; `students.data_source` (manuel/csv/obis) ve `external_ref` alanları dış kaynağı izler. Katalog da CSV ile içe aktarılabilir, öğrenci listesi CSV olarak dışa aktarılabilir.

## 3. Roller

| Rol | Yetki |
|---|---|
| **Koordinatör** | Öğrenci ekler (hesap otomatik açılır), onay/ret, ek belge ister, karta özel not, kural ve ayar yönetimi, düzeltme/iptal, mezuniyet-sertifika-kayıt silme kararı |
| **Öğrenci** | Yalnızca kendi kaydı: belge yükleme, katalogdan ders seçme, dönem dersi ve not girişi, transkript, mesajlaşma, durumunu görme |
| **Bölüm Başkanı** | Yalnızca izleme: tüm kayıtlar ve işlem geçmişi; hiçbir POST işlemine yetkisi yok (sunucu tarafında 403) |

Hesapları yalnızca koordinatör açar; öğrenci kaydı yoktur. Kullanıcı adı = öğrenci no; ilk girişte geçici şifre değiştirilmek zorundadır.

## 4. Veritabanı tasarımı ve veri modeli
PostgreSQL 16 üzerinde **28 tablo** vardır. Şema `Data/schema.sql` dosyasında, sonraki değişiklikler numaralı göçlerle (`Data/migrations/0002_…sql`) tanımlıdır; uygulama açılışta eksik göçleri bir kez, sırayla ve kilitli olarak uygular. Tüm birincil anahtarlar `BIGSERIAL id`'dir; ilişkiler yabancı anahtarlarla korunur.

![Veri modeli: öğrenci merkezli ana ilişkiler](veri-modeli.svg)

| Grup | Tablo | Ne tutar | Başlıca ilişkiler |
|---|---|---|---|
| Kimlik ve dönem | `terms` | Akademik dönemler (yıl + Güz/Bahar/Yaz, tekil) | — |
| | `students` | Öğrenci, program (ÇAP/YDP), kabul dönemi, ana dal, durum, bağlı protokol sürümü | `terms`, `protocols` |
| | `users` | Giriş hesabı, rol, şifre özeti; öğrenci hesabı öğrenciye bağlı | `students` |
| | `sessions`, `login_attempts` | Oturumlar; hatalı giriş sayımı (kilit ve oran sınırı) | — |
| Ders takibi | `courses` | Ders kataloğu (kod, ad, AKTS, yarıyıl, kategori, kapsam) | — |
| | `student_courses` | Öğrencinin alacağı ders listesi; protokol kalemine bağlantı | `students`, `courses`, `protocol_items` |
| | `enrollments` | **Her deneme ayrı satır**: dönem, durum, harf notu, onay durumu, geriye dönük işareti | `students`, `courses`, `terms` |
| | `grade_submissions` | Dönem sonu not bildirimi, bağlı transkript | `enrollments`, `documents`, `terms` |
| | `course_requests` | Katalog dışı ders talebi | `students`, `courses` |
| | `gano_records` | Dönemlik ana dal GANO, kaynağıyla | `students`, `terms` |
| Protokol | `protocols` | Sürümlü ders protokolü (taslak / yürürlükte / arşiv; kod + sürüm tekil) | — |
| | `protocol_items` | Protokol kalemi: belirli ders ya da teknik seçmeli yuvası | `protocols`, `courses` |
| | `protocol_footnotes` | Dipnot: ana dal dersi → muaf sayılan ders | `protocols`, `protocol_items`, `courses` |
| | `student_exemptions` | Öğrenciye uygulanan dipnot muafiyeti (iptal edilebilir) | `students`, `protocol_footnotes`, `enrollments`, `documents` |
| Belge ve iletişim | `documents` | Belge kaydı, tür, dönem, durum; önceki sürüme bağlantı | `students`, `terms`, `documents` |
| | `document_blobs` | Dosya içeriği ve SHA-256 özeti (değiştirilemez) | `documents` |
| | `document_requests` | Koordinatörün son tarihli ek belge isteği | `students`, `documents` |
| | `messages` | Kalıcı yazışma ve ekleri | `students`, `users`, `documents` |
| | `notifications` | Bildirim zili | `users` |
| | `coordinator_notes` | Öğrenci kartına tarihli notlar | `students`, `users` |
| Kural ve denetim | `rule_sets` | Sürümlü kural değerleri (JSON) ve her kuralın yönerge maddesi (program + sürüm tekil) | — |
| | `rule_checks` | Kural kontrolünün o anki sonucu (değiştirilemez) | `students`, `rule_sets` |
| | `decisions` | Mezuniyet, sertifika, kayıt silme kararları | `students`, `terms`, `documents` |
| | `audit_log` | İşlem kaydı: kim, ne zaman, ne, eski/yeni değer, gerekçe (değiştirilemez) | — |
| | `settings`, `schema_version` | Sistem ayarları; uygulanmış göçler | — |

**Bütünlük kuralları (veritabanı düzeyinde):** 24 iş tablosunda `DELETE` ve `TRUNCATE` tetikleyicilerle reddedilir; `audit_log`, `rule_checks` ve `document_blobs` tablolarında `UPDATE` de reddedilir. Kayıtlar silinmek yerine durum alanıyla (onay bekliyor, onaylandı, reddedildi, iptal) yönetilir.

Ders durumları: *planlandı, alındı, geçti, kaldı, muaf, çıkarıldı*. Onay durumları: *onay bekliyor, onaylandı, reddedildi, iptal*.

## 5. Onay mantığı
- Öğrencinin girdiği ders listesi kaydı, dönem dersi, not ve belge **"onay bekliyor"** ile başlar; onaylanana kadar kural hesaplarına girmez.
- Onaylanan kayıt **kilitlenir**; öğrenci yalnızca bekleyen kendi kaydını geri çekebilir.
- Hatalı onaylı kaydı yalnızca koordinatör **gerekçe yazarak** düzeltir; eski/yeni değer işlem kaydına yazılır, kayıttaki düzeltme sayacı artar.
- Reddedilen/iptal edilen kayıt **silinmez**, o durumuyla görünür kalır.
- **Mevcut öğrenciler:** koordinatör geçmiş dönem ders ve notlarını "geriye dönük kayıt" olarak girer; bu kayıtlar onay kilidine takılmaz.

## 6. Ders takibi
- Öğrencinin ders listesi; her ders için alındığı dönem, geçtiği dönem, not, durum ve deneme sayısı.
- Tamamlanan/kalan ders ve AKTS tek bakışta (ilerleme çubuğu, özet).
- Koordinatör listeye ders ekler/çıkarır — gerekçe ve tarih kaydedilir; **geçilmiş dersler ve notlar etkilenmez** (listeden çıkarılan ama geçilmiş dersler ayrıca gösterilir).
- Katalog: ekleme, güncelleme, pasife alma (değişiklik geçmişiyle), CSV içe aktarma.
- Geçmiş dönem ders ve notları tek tek ya da **CSV ile toplu** "geriye dönük kayıt" olarak girilir (`student_no;course_code;term;status;grade;note`); aynı satır ikinci kez yüklenirse atlanır, hatalı satır diğerlerini etkilemez.
- Öğrenci dersi yalnızca katalogdan seçer (kod/ad araması); katalog dışı ders için koordinatöre talep gönderir.

## 6a. Ders protokolü (EEM → BM, 135 AKTS)
- Resmi Kabul ve Ders Protokol Formundaki liste sisteme **sürümlü** olarak işlendi: 20 belirli ders + 8 **teknik seçmeli yuvası** (5. yy 3, 6. yy 3, 7. yy 2; her biri 4 AKTS) ve 8 **dipnot** (özel şartlı muafiyet).
- Her ÇAP öğrencisi kabul edildiği protokol sürümüne bağlıdır. Yürürlükteki sürüm değiştirilemez; değişiklik için koordinatör "Yeni sürüm oluştur" ile taslak açar, kalem ekler/çıkarır/düzenler ve yürürlüğe alır. Önceki sürüm arşive alınır, o sürüme bağlı öğrenciler kendi sürümlerinde kalır.
- Öğrencinin onaylı teknik seçmelileri yarıyılına göre yuvalara otomatik yerleşir; koordinatör gerekçeyle yuva değiştirebilir.
- Dipnot muafiyeti: öğrenci ana dalda ilgili dersi geçmişse koordinatör dipnotu uygular (dönem, not, gerekçe, isteğe bağlı Özel Şartlı Muafiyet Formu belgesi). Sistem karşılık dersi "muaf" olarak işler; muafiyet iptal edilebilir ama silinmez.
- Öğrenci kartında ve öğrencinin "Derslerim" sayfasında kalem bazında durum (geçti/muaf/devam/kaldı/boş yuva), not, geçtiği dönem, deneme sayısı ve tamamlanan/kalan AKTS gösterilir.
- Kural motoru ÇAP ders listesi kontrolünü bu protokolden yapar: boş yuva, yuvaya yerleşmeyen seçmeli, protokol toplamı ile kural değeri uyuşmazlığı ve tamamlama.

## 6b. Form çıktıları
Sistemdeki **onaylı** verilerden doldurulan, A4'e yazdırılabilir (tarayıcıdan PDF olarak da kaydedilebilir) resmi formlar:

| Form | Kim alır | Adres |
|---|---|---|
| Çift Anadal / Yandal Kabul ve Ders Protokol Formu | Koordinatör, bölüm başkanı, öğrencinin kendisi | `/koordinator/ogrenci/{id}/form/protokol`, `/ogrenci/form/protokol` |
| Ders Kayıt Formu (**FORM01**, ÇAP) / Yandal Ders Kayıt Formu — dönem seçilebilir | aynı | `.../form/ders-kayit?donem=` |
| Özel Şartlı Derslerin Muafiyeti Formu (dipnot seçilebilir) | aynı | `.../form/muafiyet?dipnot=` |
| Karar tutanağı (mezuniyet, sertifika, kayıt silme…) | Koordinatör, bölüm başkanı | `/koordinator/karar/{id}/tutanak` |

İmzalar ıslak imza ile alınır; imzalı form taranıp "Belgeler"e yüklenir. Sistem karar vermez, yalnızca uyarır; kararı koordinatör verir.

## 7. Belge yönetimi
- Her öğrencinin kartında tür ve durumlarıyla belge arşivi (imzalı formlar, transkript, YK kararı, muafiyet formu…).
- **Dönem sonu ÇAP/YDP transkripti yüklenmeden notlar onaya gönderilemez** (sunucu tarafında zorunlu).
- Ek belge isteği: bekliyor → yüklendi → onaylandı/reddedildi akışı izlenebilir.
- Yenilenen/reddedilen belgenin eski sürümü arşivde kalır; öğrenci belge silemez.
- Dosyalar veritabanında saklanır (bulut sunucularında disk kalıcılığı gerekmez), SHA-256 özeti kaydedilir.

## 8. Mesajlaşma ve bildirim
Her öğrenci için koordinatörle tek yazışma dizisi; mesaj silinemez/düzenlenemez, dosya eklenebilir (öğrencinin arşivine "mesaj eki" olarak girer). Yeni mesaj, onay/ret, belge isteği ve kural uyarılarında uygulama içi bildirim (zil sayacı) oluşur. Okundu bilgisi tutulur.

## 9. İşlem kaydı (denetim)
Giriş/çıkış, görüntülenen belgeler dahil her işlem: kim, ne zaman, hangi kayıt, **eski → yeni değer**, gerekçe, IP. `audit_log` tablosu veritabanı tetikleyicisiyle **UPDATE/DELETE/TRUNCATE'e kapalıdır**. Ayrıca tüm iş tablolarında DELETE tetikleyiciyle engellenmiştir — hiçbir veri tamamen silinemez, yanlış kayıt "iptal" olarak işaretlenir. Bölüm başkanı kaydı filtreleyerek görebilir.

## 10. Yönerge kuralları
Sayısal kurallar koda gömülü değildir; `rule_sets` tablosunda **sürümlü** tutulur ve koordinatör "Yönerge Kuralları" ekranından yeni sürüm oluşturur. Her kural değeri, o sürümde dayandığı **yönerge maddesiyle birlikte** saklanır (`rule_sets.refs`); uyarılarda gösterilen dayanak, kontrolün yapıldığı sürümdeki maddedir. Eski sürümler silinmez; her kontrol (`rule_checks`) kullandığı sürüm kimliği ve parametrelerle değiştirilemez şekilde saklanır, yani yönerge değişince geçmiş kontroller yeniden yazılmaz.

| Kontrol | ÇAP (varsayılan) | YDP (varsayılan) |
|---|---|---|
| Ana dal GANO | 2,50–2,72 arasına bir kez düşüş → uyarı (bir defalık hak); 2,50 altı veya 2,72 altına 2. düşüş → kritik (md. 9/e) | 2,30 altı → kritik (md. 7/5) |
| Program ortalaması | 2,00 / bir defalık hak (Yönetmelik 17/4) | Üst üste 2 dönem 2,00 altı → kritik (md. 7/6) |
| Üst üste ders almama | 2 dönem (md. 9/d), dondurulan dönem sayılmaz | 2 dönem (md. 7/4) |
| Ders yükü | Öğrencinin protokol sürümü (135 AKTS, boş seçmeli yuvaları) | En az 6 ders ve 30 AKTS (md. 5/g) |
| Azami süre | 14 yarıyıl (2547 s. K. 44/c) | parametrik (0 = kapalı) |
| Diğer | Eksik transkript, notu girilmemiş ders, koşullu geçer notlar | aynı |
| Tamamlama | Mezuniyet koşulları (md. 8/c) bilgisi | Sertifika koşulları (md. 7/8) bilgisi |

Yalnızca onaylı kayıtlar hesaba girer. Sonuçlar **uyarıdır**; koordinatör "Kararlar" sekmesinden mezuniyet/sertifika/kayıt silme/dondurma kararını gerekçe ve YK karar no ile verir. GANO yalnızca koordinatör tarafından, **kaynağıyla** girilir.

**Yönergeyle karşılaştırma ve tespit edilen çelişkiler** (hocaya e-postayla bildirildi):
- ÇAP Yönergesi md. 9/e: "bir defaya mahsus 2,50'nin altına düşebilir; ikinci kez 2,72'nin altına düşerse kaydı silinir" ifadesi çelişkilidir. Sistemde makul yorum uygulandı: bir defalık hak 2,50–2,72 aralığı içindir; 2,50 altı doğrudan kritik uyarıdır. Değerler kurallardan değiştirilebilir.
- Rehberde atıf yapılan YÖK Yönetmeliği md. 17/4, ÇAP not ortalamasını 100'lük sistemde (70, bir defaya mahsus 65) verir; 4'lük karşılığı kural ekranından girilir (varsayılan 2,00).
- Protokol toplamı (135 AKTS) ile kural sürümündeki "gerekli toplam AKTS" farklı girilirse sistem bunu ayrıca uyarı olarak gösterir.

## 11. Güvenlik önlemleri

| Tehdit | Önlem |
|---|---|
| SQL enjeksiyonu | Tüm sorgular Npgsql parametreli komutları (Dapper); tablo/kolon adları beyaz liste regex'i |
| XSS | Razor tüm çıktıları otomatik HTML kaçışından geçirir; CSP `script-src 'self'` (satır içi betik/stil yok) |
| CSRF | Oturuma bağlı rastgele belirteç, tüm POST'larda `hash_equals` ile doğrulama (aksi 419); SameSite=Lax çerez |
| Yetkisiz erişim / IDOR | Rol kontrolü rota düzeyinde; öğrenci kimliği her zaman oturumdan alınır; başkasının belgesi 404 döner |
| Kaba kuvvet | Hesap başına 5 hatalı denemede 15 dk kilit; IP başına 15 dk'da 20 deneme sınırı (oran sınırlama); kullanıcı yoksa da sabit süreli doğrulama |
| Oturum | Veritabanında oturum, girişte ID yenileme (session fixation), 30 dk hareketsizlik / 8 saat mutlak süre, HttpOnly + Secure (HTTPS) çerez |
| Parola | PBKDF2-SHA256, 210.000 tur, rastgele tuz. Politika: en az 10 karakter; küçük/büyük harf, rakam, işaretten en az üçü; yaygın şifre listesi (Türkçe olanlar dahil, sondaki rakam/işaret atılarak da) reddedilir; kullanıcı adı, ad veya soyad içeremez; 1234/abcd/qwer/aaaa gibi diziler içeremez; yenisi eskisiyle aynı olamaz. Geçici şifre ilk girişte zorunlu değişir. Test hesaplarının şifreleri de bu politikaya uygundur |
| Dosya yükleme | Uzantı beyaz listesi + gerçek içerik türü (finfo/magic byte) eşleşmesi, boyut sınırı, çift uzantı engeli, PDF'te JavaScript/Launch/EmbeddedFile/XFA taraması, bozuk PDF/görüntü kontrolü, görüntüde kod taraması; dosyalar web kökünde değil veritabanında; sunarken `nosniff`, görüntüler CSP sandbox ile |
| Clickjacking & başlıklar | `X-Frame-Options: DENY`, `frame-ancestors 'none'`, `Referrer-Policy`, `Permissions-Policy`, HSTS (HTTPS'te), sunucu sürüm bilgisi gizli |
| Açık yönlendirme | Yönlendirme yalnızca uygulama içi yollara |
| CSV/Excel enjeksiyonu | Dışa aktarımda `= + - @` ile başlayan hücreler etkisizleştirilir |
| Veri bütünlüğü | Silme/değiştirme tetikleyicileri; şema değişiklikleri numaralı, tek seferlik ve kilitli göçlerle (`Data/migrations`) uygulanır |
| Bilgi sızıntısı | Üretimde hata ayrıntısı/yığın izi gösterilmez (Türkçe hata sayfası); yetkisiz istek "erişim yok" (403) sayfası, bulunmayan kayıt 404; giriş hatası kullanıcı var/yok ayırt etmez; işlem kaydında teknik sütun adları yerine Türkçe alan adları |
| Kişisel veri | Yalnızca sentetik veri; arama motoru indekslemesi kapalı (`noindex`) |

## 12. Yapılan testler (yalnızca kendi uygulamam, kendi test ortamımda)
Testler `tests/` klasöründe, uygulamaya HTTP üzerinden istek atan Python betikleridir. **Her `git push` sonrasında GitHub Actions** (`ci/build-test.yml`) **sıfırdan açılan temiz bir Ubuntu makinesinde** (önceden .NET, veritabanı ya da proje imajı yok) şunları yapar; sonuçlar depodaki `ci-results` dalına yazılır:

1. `docker compose build` ile Docker imajını derler (11 Aralık 2026: başarılı, imaj boyutu 328 MB),
2. `docker compose up -d` ile uygulama + PostgreSQL 16 konteynerlerini başlatır; uygulama konteyneri yaklaşık 9 saniyede **healthy** olur,
3. aşağıdaki tüm testleri konteynerde çalışan uygulamaya karşı koşar,
4. `docker compose down -v` ile veritabanını silip sıfırdan kurulumu tekrarlar (yeniden healthy, duman testi 0 hata),
5. imajı `ghcr.io/furkancanis/cap-ydp-otomasyon-net` adresine yayınlar ve oturum açmadan indirilebildiğini doğrular.

| Betik | İçerik | Son sonuç (11 Aralık 2026, Docker) |
|---|---|---|
| `smoke.py` | 3 rolün eriştiği tüm sayfalar, öğrenci kartının tüm sekmeleri ve form çıktıları (~190 sayfa/rol kontrolü); hata/uyarı metni taraması; yetkisiz rollerin 403 alması | 0 hata |
| `security_and_flow.py` | Uçtan uca iş akışı + sızma testleri | 45/45 |
| `admin_flow.py` | Kural sürümü, katalog, ders talebi, dönem, karar, öğrenci ve **ders/not CSV** içe aktarma, kullanıcı, ayarlar | 17/17 |
| `protocol_flow.py` | Protokol sürümü/taslak/yuva, yürürlükteki sürümün değiştirilememesi, başkanın salt okunurluğu, form çıktıları, öğrencinin başkasının formuna erişememesi, kural dayanak alanları | 18/18 |

Derleme: 0 hata, 0 uyarı. **Toplam: 80 test geçti, 0 başarısız.** Docker ile kurulum ve çalıştırma adımları README'dedir.

**İş akışı:** öğrenci ekleme + geçici şifre → zorunlu şifre değişimi (zayıf/yaygın/kullanıcı adlı/ardışık şifre reddi) → belge yükleme → katalogdan ders → koordinatör onayı → kilit kontrolü → transkriptsiz not girişinin engellenmesi → not onayı → gerekçeli düzeltme ve işlem kaydı → mesaj + bildirim → GANO ile kural uyarısı.

**Sızma testleri:** CSRF'siz POST (419), SQLi ile giriş ve aramada SQLi, IDOR (başka öğrencinin belgesi ve formu), öğrencinin koordinatör sayfası/işlemleri (403), bölüm başkanının değişiklik denemesi (403, protokolü yürürlüğe alma dahil), girişsiz erişim, `.pdf` uzantılı sunucu betiği, çift uzantı, `.exe`, JavaScript gömülü PDF, yarım/bozuk PDF ve PNG, boyut aşımı, mesajda `<script>` (XSS), güvenlik başlıkları (CSP, X-Frame-Options, nosniff), çerez bayrakları, session fixation, kaba kuvvet kilidi, açık yönlendirme, silme uç noktası olmaması. Veritabanı düzeyinde `DELETE` ve `UPDATE audit_log` denemeleri tetikleyicilerce reddedilir.

## 13. Test hesapları ve senaryoları
Bu hesaplar yalnızca bu proje için oluşturulmuş **sentetik** test hesaplarıdır; canlı uygulamada ve Docker ile yerel kurulumda aynıdır (boş veritabanına ilk açılışta otomatik kurulur).

| Rol | Kullanıcı adı | Şifre | Kapsadığı senaryo |
|---|---|---|---|
| Koordinatör | `koordinator` | `Lacivert-Kd#4729` | Tüm yönetim: öğrenci ekleme/CSV, onay-ret-düzeltme-iptal, kurallar, protokol sürümleri, kararlar, formlar |
| Bölüm Başkanı | `baskan` | `Lacivert-Bb#5831` | Salt okunur izleme: tüm kartlar ve işlem kaydı; değişiklik denemeleri 403 |
| Öğrenci 1 — ÇAP | `222101001` (Elif Kaya) | `Lacivert-Og#6943` | İlerlemiş öğrenci: geriye dönük kayıtlar, bir dersi ikinci denemede geçmiş, seçmeli yuvaları dolu; **onay bekleyen** 2 dönem dersi ve ders kayıt formu; mesajlaşma |
| Öğrenci 2 — ÇAP | `232101002` (Mehmet Demir) | `Lacivert-Og#6943` | Yeni kabul: ders listesi **onay bekliyor**; katalog dışı ders talebi (dipnot 1) |
| Öğrenci 3 — YDP | `222101003` (Zeynep Arslan) | `Lacivert-Og#6943` | Uçtan uca normal akış: ders girişi → onay → transkript → not bildirimi → not onayı |
| Öğrenci 4 — YDP | `212101004` (Can Öztürk) | `Lacivert-Og#6943` | **Kritik kural uyarıları**: ana dal GANO 2,30 altı, ders almama; ek belge isteği, koordinatör mesajı |
| Öğrenci 5 — ÇAP | `222101005` (Ayşe Yıldız) | `Lacivert-Og#6943` | GANO bir kez 2,72 altına düşmüş (**uyarı**); dipnot muafiyeti belgesi; onay bekleyen ders |

Yeni öğrenci eklendiğinde geçici şifre üretilir ve ilk girişte değiştirilmesi zorunludur; şifre politikası (en az 10 karakter, yaygın şifre ve ad engeli) bu akışta denenebilir.

## 14. Docker ile kurulum bilgileri

| Bilgi | Değer |
|---|---|
| Kurulum komutu | `docker compose up -d --build` (ayrıntı: README, "Docker ile çalıştırma") |
| Hazır imaj | `ghcr.io/furkancanis/cap-ydp-otomasyon-net:latest` (herkese açık) |
| Servisler | `app` (ASP.NET Core 8 uygulaması), `db` (`postgres:16`) |
| Portlar | `8080` → uygulama (http://localhost:8080; `APP_PORT` ile değiştirilebilir). PostgreSQL `5432` yalnızca compose ağının içinde, dışarıya açılmaz |
| Kalıcı veri | `pgdata` Docker birimi (`docker compose down -v` ile sıfırlanır) |
| İmaj | İki aşamalı (SDK'da derleme, ASP.NET çalışma zamanında çalışma), 328 MB, root olmayan kullanıcı, `/saglik` sağlık kontrolü |
| Test edilen ortam | GitHub Actions, Ubuntu 26.04.1 LTS, Docker Engine 29.4.2, Docker Compose v5.1.3 (her güncellemede sıfırdan) |
| Gerekenler | Docker Desktop (Windows/macOS, WSL 2 ile) veya Docker Engine + Compose v2 eklentisi (Linux) |
| Yerel test hesapları | Bölüm 13'teki hesapların aynısı |

## 15. Gereksinimlerin karşılanması
Aşağıdaki tablo, ara değerlendirme sonrası iletilen maddeleri ve Docker isteğini, sistemde nasıl karşılandığı ve nasıl doğrulanabileceğiyle eşler.

| # | Gereksinim | Nasıl karşılandı | Nerede görülür / doğrulama |
|---|---|---|---|
| 1 | Çerçeveye uyum: başvuru/seçim yok; bölüm başkanı salt okunur; öğrenci yalnızca kendi verisi | Başvuru ekranı yok, öğrenciyi koordinatör ekler. Başkanın her POST isteği sunucuda 403. Öğrenci kimliği oturumdan alınır | Rol menüleri; `smoke.py` (403 kontrolleri), `security_and_flow.py` (IDOR) |
| 2 | Sayısal kurallar koda gömülü değil, koordinatör düzenler | `rule_sets` sürümlü JSON; "Yönerge Kuralları" ekranından yeni sürüm | Koordinatör → Yönerge Kuralları; `admin_flow.py` |
| 2 | Her sürüm yönerge maddesiyle saklanır | Her kural değerinin maddesi `rule_sets.refs`'te, sürümle birlikte | Kural ekranındaki "Dayanak" sütunu; `protocol_flow.py` |
| 2 | Geçmiş kontroller yeniden yazılmaz | Her kontrol `rule_checks`'e kural sürümüyle yazılır; UPDATE tetikleyiciyle engelli | Öğrenci kartı → Kural Kontrolleri |
| 2 | Değerler yönerge ve son protokolle uyumlu; çelişkiler bildirildi | Bölüm 10 tablosu; ÇAP md. 9/e çelişkisi e-postayla bildirildi, uygulanan yorum belgelendi | Bölüm 10 |
| 3 | Protokol ders listesi, seçmeli yuvaları, dipnot muafiyetleri | EEM→BM protokolü (135 AKTS: 20 ders, 8 yuva, 8 dipnot) sürümlü; yuvaya otomatik yerleşme; gerekçeli muafiyet | Öğrenci kartı → Protokol; Ders Protokolleri; `protocol_flow.py` |
| 3 | Her deneme ayrı; tamamlanan/kalan ders ve AKTS | `enrollments` her deneme bir satır; protokol tablosunda geçtiği dönem ve deneme sayısı | Ders Geçmişi, Protokol sekmeleri; öğrencinin Derslerim sayfası |
| 3 | Koordinatör gerekçeyle ders ekler/çıkarır, kataloğu düzenler | Ders listesi değişikliği gerekçe zorunlu; katalog ekle/güncelle/pasife al, CSV | Ders Listesi sekmesi, Ders Kataloğu; `admin_flow.py` |
| 4 | Onay bekliyor → onaylandı ve kilit; ret, düzeltme, iptal gerekçeli; silme yok | Durum makinesi (Bölüm 5); silme uç noktası yok, veritabanı tetikleyicileri | Not Onayları, Ders Geçmişi; `security_and_flow.py` |
| 4 | İşlem kaydı: kim, ne zaman, ne, eski/yeni; değiştirilemez; başkan görür | `audit_log` UPDATE/DELETE engelli; Türkçe alan adlarıyla gösterim | İşlem Kaydı sayfası, kart → İşlem Geçmişi |
| 4 | Geriye dönük giriş ve toplu CSV | Geriye dönük kayıt; öğrenci, katalog ve ders/not CSV içe aktarma (çift kayıt koruması) | Öğrenci Ekle / İçe Aktar; `admin_flow.py` |
| 5 | Belge sürümleri, arşiv, ek belge isteği, dönem sonu transkript zorunluluğu | Sürümlü belge, son tarihli istek, transkript olmadan not gönderilemez | Belgeler sekmesi; `security_and_flow.py` |
| 5 | Dosya tür/boyut/zararlı içerik kontrolü, yetkili erişim | Uzantı–içerik eşleşmesi, çift uzantı, JavaScript'li ve bozuk PDF reddi, boyut sınırı; indirme yetki kontrollü | `security_and_flow.py` (dosya testleri, IDOR) |
| 5 | Kalıcı mesajlar, ekler, bildirimler | Silinmeyen mesajlar, dosya eki, bildirim zili | Mesajlar sekmesi |
| 6 | Mezuniyet, sertifika, kayıt silme kararları; sistem uyarır, koordinatör karar verir | Kural uyarısı + gerekçeli, karar sayılı karar kaydı | Kararlar sekmesi; `admin_flow.py` |
| 6 | Form çıktıları (FORM01 vb.) | Kabul ve Ders Protokol Formu, Ders Kayıt Formu (FORM01), Özel Şartlı Muafiyet Formu, karar tutanağı | Kart → Protokol/Ders Listesi/Kararlar; `protocol_flow.py` |
| 7 | Sunucu tarafı yetkilendirme, "erişim yok" yanıtı | Rol filtresi her istekte; 403 sayfası | `smoke.py`, `security_and_flow.py` |
| 7 | CSRF, hesap kilidi / oran sınırı | Her formda belirteç (419); 5 hatada 15 dk kilit, IP başına sınır | `security_and_flow.py` |
| 7 | Güçlü ve yaygın olmayan şifreler | En az 10 karakter, 3 karakter türü, yaygın şifre listesi, ad/kullanıcı adı ve dizi engeli | `security_and_flow.py` |
| 7 | Yükleme kontrolleri, ayrıntı sızdırmama; sızma testleri belgede | Bölüm 11 ve 12 | Bölüm 12 |
| 8 | Kurumsal kimlik; ham hata, İngilizce, teknik kod, yer tutucu yok; boş durumlar ve mobil | Lacivert-sarı tema ve logo; Türkçe hata sayfaları ve alan adları; boş durum mesajları; 375 px'e kadar mobil | `smoke.py` (hata/İngilizce metin taraması) |
| 9 | README, tasarım belgesi, kurulum adımları | `README.md`, bu belge, `docs/KURULUM_VE_CANLIYA_ALMA.md` | Depo |
| 9 | Test hesapları çalışır; kaynak kod erişilebilir; canlı uygulama kararlı | Bölüm 13; GitHub deposu herkese açık; canlı sürüm 2.0.0 | Canlı adres, depo |
| 10 | Docker imajı, temiz ortamda kurulum testi, README'de Docker adımları | İki aşamalı imaj + compose; her güncellemede temiz makinede kurulum ve 80 test; README "Docker ile çalıştırma" | Bölüm 12 ve 14; `ci/build-test.yml` |

## 16. Bilinen sınırlamalar / sonraki adımlar
- Bildirimler uygulama içidir; e-posta (SMTP) bildirimi sonraki sürümde.
- OBİS bağlantısı yok (tasarım hazır: tek giriş noktası + CSV).
- Dosyalar veritabanında tutulur; büyük ölçekte nesne depolamaya (S3) taşınabilir.
- ÇAP programı not ortalaması alt sınırı yönetmelikte 100'lük (70) verildiğinden 4'lük karşılığı (varsayılan 2,00) koordinatörce kurallardan güncellenmelidir.
- Formlar tarayıcının yazdır/PDF özelliğiyle alınır; sunucuda PDF üretilmez.

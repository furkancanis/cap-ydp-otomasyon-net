# ÇAP / YDP Öğrenci Takip Otomasyonu — Tasarım Açıklaması

**Hazırlayan:** Furkan Caniş · Selçuk Üniversitesi Bilgisayar Mühendisliği 4. sınıf
**Ders:** Bilgisayar Mühendisliği Uygulamaları · **Sürüm:** 2.0 (final teslimi, Aralık 2026) · **Platform:** C# / ASP.NET Core 8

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

## 4. Veri modeli (özet)
`students` · `users` · `terms` (akademik dönem) · `courses` (katalog) · `student_courses` (öğrencinin alacağı ders listesi/protokol) · `enrollments` (**her deneme ayrı satır**: dönem, durum, not, geçtiği dönem, onay durumu) · `grade_submissions` (dönem sonu not girişleri, transkripte bağlı) · `documents` + `document_blobs` (sürümlü belge arşivi) · `document_requests` · `messages` · `notifications` · `coordinator_notes` · `gano_records` (kaynağıyla) · `course_requests` (katalog dışı ders talebi) · `protocols` · `protocol_items` · `protocol_footnotes` (sürümlü ders protokolü, seçmeli yuvaları ve dipnotlar) · `student_exemptions` (dipnot muafiyetleri) · `rule_sets` (sürümlü yönerge kuralları ve her kuralın **yönerge maddesi**) · `rule_checks` (kontrol anlık görüntüleri) · `decisions` · `audit_log` · `settings` · `sessions` · `login_attempts`.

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

## 13. Bilinen sınırlamalar / sonraki adımlar
- Bildirimler uygulama içidir; e-posta (SMTP) bildirimi sonraki sürümde.
- OBİS bağlantısı yok (tasarım hazır: tek giriş noktası + CSV).
- Dosyalar veritabanında tutulur; büyük ölçekte nesne depolamaya (S3) taşınabilir.
- ÇAP programı not ortalaması alt sınırı yönetmelikte 100'lük (70) verildiğinden 4'lük karşılığı (varsayılan 2,00) koordinatörce kurallardan güncellenmelidir.
- Formlar tarayıcının yazdır/PDF özelliğiyle alınır; sunucuda PDF üretilmez.

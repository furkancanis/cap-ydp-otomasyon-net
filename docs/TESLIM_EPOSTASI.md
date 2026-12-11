# Final Teslim E-postası

(Final değerlendirme: 17 Aralık 2026 Perşembe 10.00, 407 no.lu oda, ÇAP Komisyonu)

**Kime:** ilkerozkan@selcuk.edu.tr
**Konu:** ÇAP Takip Otomasyonu Final Teslimi - Furkan Caniş

---

Sayın Hocam,

ÇAP/YDP Öğrenci Takip Otomasyonu final teslimine ait bilgiler aşağıdadır. İlettiğiniz maddelere göre yapılan düzenlemeler kısaca belirtilmiştir.

**1. Canlı uygulama:** https://furkancanis-cap-ydp-otomasyon-net.onrender.com
(Ücretsiz sunucu 15 dakika işlem olmazsa uyku moduna geçer; ilk açılış 30-50 saniye sürebilir.)

**2. Test hesapları** (tüm veriler sentetiktir):
| Rol | Kullanıcı adı | Şifre |
|---|---|---|
| Koordinatör | koordinator | Lacivert-Kd#4729 |
| Bölüm Başkanı (salt okunur) | baskan | Lacivert-Bb#5831 |
| Öğrenci (ÇAP) | 222101001 | Lacivert-Og#6943 |
| Öğrenci (YDP) | 222101003 | Lacivert-Og#6943 |
| Öğrenci (YDP, kural uyarılı) | 212101004 | Lacivert-Og#6943 |

**3. Kaynak kod:** https://github.com/furkancanis/cap-ydp-otomasyon-net
Tasarım açıklaması (mimari, veri modeli, testler, güvenlik önlemleri): `docs/TASARIM_ACIKLAMASI.md` · Kurulum: `README.md` ve `docs/KURULUM_VE_CANLIYA_ALMA.md`

**4. Docker ile çalıştırma** (ayrıntılı adımlar README'de, "Docker ile çalıştırma" bölümü):
```
git clone https://github.com/furkancanis/cap-ydp-otomasyon-net.git
cd cap-ydp-otomasyon-net
docker compose up -d --build      ->  http://localhost:8080
```
Hazır imaj: `ghcr.io/furkancanis/cap-ydp-otomasyon-net:latest`. Kurulum ve çalıştırma her güncellemede temiz bir makinede (GitHub Actions) Docker ile sıfırdan test edilmektedir; son sonuç: derleme başarılı, konteyner sağlıklı, 80/80 test geçti, veritabanı silinerek yapılan yeniden kurulum başarılı.

**5. Maddelere göre yapılanlar**
1. **Çerçeve:** Sistemde başvuru/seçim yoktur; bölüm başkanı yalnızca izler; öğrenci yalnızca kendi verisini görür (sunucu tarafında zorunlu, testlerle doğrulandı).
2. **Kurallar:** Sayısal kurallar koda gömülü değildir, koordinatör sürümlü olarak düzenler; her kural değeri dayandığı yönerge maddesiyle birlikte saklanır; geçmiş kontroller yeniden yazılmaz. Yönergedeki çelişkiler ayrıca bildirildi; md. 9/e için uygulanan yorum tasarım belgesinde açıklanmıştır.
3. **Ders takibi ve protokol:** EEM→BM protokolü (135 AKTS) sürümlü olarak işlendi: belirli dersler, 8 teknik seçmeli yuvası ve 8 dipnot muafiyeti. Her deneme ayrı gösterilir; tamamlanan/kalan ders ve AKTS özeti; koordinatör gerekçeyle ders ekler/çıkarır, kataloğu ve protokol sürümlerini yönetir.
4. **Onay ve kayıtlar:** Onay bekliyor → onaylandı ve kilit; gerekçeli ret, düzeltme ve iptal; silme yok. Değiştirilemez işlem kaydı (kim, ne zaman, ne, eski/yeni değer) bölüm başkanına açık. Geriye dönük giriş ve öğrenci/ders/not için toplu CSV içe aktarma.
5. **Belgeler ve mesajlaşma:** Sürümlü belge arşivi, ek belge isteği, dönem sonu transkript zorunluluğu, dosya tür/boyut/zararlı içerik kontrolü, yetkiye bağlı erişim, kalıcı mesajlar, ekler ve bildirimler.
6. **Kararlar ve formlar:** Mezuniyet, sertifika ve kayıt silme kararları; Kabul ve Ders Protokol Formu, Ders Kayıt Formu (FORM01), Özel Şartlı Muafiyet Formu ve karar tutanağı sistemden yazdırılabilir. Sistem uyarır, kararı koordinatör verir.
7. **Güvenlik:** Sunucu tarafı yetkilendirme ve "erişim yok" yanıtı, CSRF koruması, hesap kilidi ve IP oran sınırı, güçlü şifre politikası (yaygın şifre listesi, kullanıcı adı/ad ve ardışık dizi engeli), dosya yükleme denetimleri, hata ayrıntısı gizleme. Sızma testleri tasarım belgesinde.
8. **Arayüz:** Selçuk kurumsal kimliğine uygun lacivert-sarı tema; Türkçe hata ve boş durum mesajları, mobil uyumlu tablolar ve formlar.
9. **Belgeler ve test:** Her güncellemede GitHub Actions üzerinde derleme ve PostgreSQL ile otomatik testler çalışır. Son sonuç: derleme 0 hata, **80/80 test geçti**.

Saygılarımla,
Furkan Caniş
Bilgisayar Mühendisliği 4. Sınıf

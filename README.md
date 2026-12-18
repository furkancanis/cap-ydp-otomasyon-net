# ÇAP / YDP Öğrenci Takip Otomasyonu (C# / ASP.NET Core 8)

Selçuk Üniversitesi Teknoloji Fakültesi Bilgisayar Mühendisliği Bölümü için **Çift Anadal (ÇAP)** ve **Yandal (YDP)** öğrenci takip sistemi.
*Bilgisayar Mühendisliği Uygulamaları dersi projesi — Furkan Caniş*

- **Teknoloji:** C# · ASP.NET Core 8 MVC (Razor görünümler) · PostgreSQL (Npgsql + Dapper)
- **Arayüz:** Selçuk Üniversitesi kurumsal sayfa düzenine yakın (lacivert #1c458b, sol menü, ekmek kırıntısı)
- **Veri:** Yalnızca **sentetik** test verisi — veritabanı boşsa ilk açılışta tablolar ve örnek veri otomatik kurulur

## Docker ile çalıştırma (önerilen)

Uygulama ve PostgreSQL veritabanı tek komutla, başka hiçbir kurulum gerektirmeden ayağa kalkar. Boş veritabanına tablolar ve sentetik örnek veri ilk açılışta otomatik kurulur.

**Gerekenler:** [Docker Desktop](https://www.docker.com/products/docker-desktop/) (Windows/macOS) veya Docker Engine + Compose eklentisi (Linux). Kontrol: `docker --version` ve `docker compose version`.

### A) Kaynak koddan imaj oluşturup çalıştırma

```bash
git clone https://github.com/furkancanis/cap-ydp-otomasyon-net.git
cd cap-ydp-otomasyon-net
docker compose up -d --build
```

- İlk derleme 3-5 dakika sürer (.NET SDK ve PostgreSQL imajları indirilir).
- Durum: `docker compose ps` → `app` satırında **(healthy)** yazınca hazırdır (yaklaşık 20-40 sn).
- Tarayıcı: **http://localhost:8080** (sağlık kontrolü: http://localhost:8080/saglik → `{"durum":"ok",...}`)
- Giriş ekranında test hesapları listelenir; aşağıdaki tabloya da bakabilirsiniz.

### B) Hazır imajı indirerek çalıştırma (derleme gerekmez)

Her güncellemede imaj otomatik olarak derlenip GitHub Container Registry'ye yüklenir: `ghcr.io/furkancanis/cap-ydp-otomasyon-net:latest`

```bash
docker network create capnet
docker run -d --name capdb --network capnet -e POSTGRES_USER=cap -e POSTGRES_PASSWORD=cap_yerel_sifre -e POSTGRES_DB=capdb -v capdata:/var/lib/postgresql/data postgres:16
docker run -d --name capapp --network capnet -p 8080:8080 -e DATABASE_URL=postgres://cap:cap_yerel_sifre@capdb:5432/capdb -e TRUST_PROXY=0 -e SHOW_TEST_ACCOUNTS=1 ghcr.io/furkancanis/cap-ydp-otomasyon-net:latest
```

Uygulama veritabanı hazır olana kadar 60 saniyeye kadar bekler; ardından http://localhost:8080 adresinden açılır.

### Docker bilgileri

| Bilgi | Değer |
|---|---|
| Servisler | `app` (uygulama), `db` (`postgres:16`) |
| Portlar | **8080** → uygulama (http://localhost:8080). PostgreSQL 5432 yalnızca compose ağının içindedir, dışarı açılmaz |
| Kalıcı veri | `pgdata` birimi |
| İmaj | `cap-ydp-otomasyon:latest` (yerel) / `ghcr.io/furkancanis/cap-ydp-otomasyon-net:latest` (hazır), 328 MB |
| Test edilen ortam | Ubuntu 26.04.1 LTS (GitHub Actions), Docker Engine 29.4.2, Docker Compose v5.1.3 |
| Gerekli | Docker Compose v2 (`docker compose` komutu); Windows'ta WSL 2 ile Docker Desktop |
| Yerel test hesapları | Aşağıdaki "Test hesapları" tablosundaki hesapların aynısı |

### Sık kullanılan komutlar

| İşlem | Komut |
|---|---|
| Günlükleri izleme | `docker compose logs -f app` |
| Durdurma (veriler korunur) | `docker compose down` |
| Yeniden başlatma | `docker compose up -d` |
| **Sıfırlama** (veritabanını silip örnek veriyi yeniden kurma) | `docker compose down -v` ardından `docker compose up -d` |
| Kod değiştiyse yeniden derleme | `docker compose up -d --build` |
| Yalnızca imajı derleme | `docker build -t cap-ydp-otomasyon .` |

### Ayarlar (ortam değişkenleri)

| Değişken | Varsayılan | Açıklama |
|---|---|---|
| `DATABASE_URL` | compose'daki `db` servisi | PostgreSQL adresi (`postgres://kullanici:sifre@sunucu:5432/veritabani`) |
| `APP_PORT` | `8080` | Bilgisayardaki port (8080 doluysa: `APP_PORT=8090 docker compose up -d`) |
| `POSTGRES_PASSWORD` | `cap_yerel_sifre` | Yerel veritabanı şifresi |
| `SEED_DEMO` | `1` | Boş veritabanına sentetik örnek veri kur (`0` = kurma) |
| `SHOW_TEST_ACCOUNTS` | `1` | Giriş ekranında test hesaplarını göster (`0` = gizle) |
| `TRUST_PROXY` | `0` (compose) | HTTPS sonlandıran bir vekil sunucunun (Render vb.) arkasında `1` |

### İmaj hakkında

- İki aşamalı derleme: kod .NET 8 SDK imajında derlenir, son imaja yalnızca ASP.NET çalışma zamanı ve yayın çıktısı girer (kaynak kod ve SDK yoktur).
- Uygulama konteyner içinde **root olmayan** `app` kullanıcısıyla çalışır.
- İmajda `/saglik` uç noktasını kullanan `HEALTHCHECK` vardır; compose, veritabanı hazır olmadan uygulamayı başlatmaz.
- Gizli bilgiler imaja girmez (`appsettings.Local.json`, `.git`, testler ve belgeler `.dockerignore` ile dışlanır).

### Temiz ortam testi

Her `git push` sonrasında GitHub Actions **sıfırdan açılan bir Ubuntu makinesinde** (önceden imaj, veritabanı ya da .NET kurulu değil) şu adımları uygular ve sonucu kaydeder (`ci/build-test.yml`):

1. `docker compose build` ile imajı derler,
2. `docker compose up -d` ile uygulama + PostgreSQL'i başlatır ve konteynerin **healthy** olmasını bekler,
3. tüm otomatik testleri (duman, iş akışı ve sızma, yönetim, protokol/form) konteynerde çalışan uygulamaya karşı koşar,
4. `docker compose down -v` ile veritabanını silip sıfırdan kurulumu tekrar dener,
5. imajı `ghcr.io`'ya yayınlar ve oturum açmadan indirilebildiğini kontrol eder.

### Sorun giderme

| Belirti | Çözüm |
|---|---|
| `port is already allocated` | 8080 kullanımda: `APP_PORT=8090 docker compose up -d` (PowerShell: `$env:APP_PORT=8090; docker compose up -d`) → http://localhost:8090 |
| Sayfa açılmıyor | `docker compose ps` ile `app` **healthy** mi bakın; değilse `docker compose logs app` |
| "Veritabanına bağlanılamadı" | `docker compose logs db`; gerekirse `docker compose down -v && docker compose up -d` |
| Windows'ta Docker başlamıyor | Docker Desktop açık olmalı ve WSL 2 etkin olmalı (Docker Desktop kurulumu bunu ister) |

## Docker olmadan çalıştırma (geliştirme)

1. **.NET 8 SDK** kurun: https://dotnet.microsoft.com/download/dotnet/8.0 (Visual Studio 2022 kuruluysa zaten vardır).
2. Bir PostgreSQL veritabanı gösterin (en kolayı ücretsiz **Neon**, ayrıntı: [`docs/KURULUM_VE_CANLIYA_ALMA.md`](docs/KURULUM_VE_CANLIYA_ALMA.md)):
   proje klasöründe `appsettings.Local.json` oluşturup (Git'e gönderilmez) `ConnectionStrings:Default` alanına adresi yazın
   (`postgresql://...` biçimi de kabul edilir) **veya** `DATABASE_URL` ortam değişkeni tanımlayın.
3. Çalıştırın: Visual Studio'da `CapYdp.csproj` → **F5**, ya da komut satırında `dotnet run` → http://localhost:5080

**Canlı sürüm:** https://furkancanis-cap-ydp-otomasyon-net.onrender.com (aynı Docker imajıyla Render üzerinde çalışır)

## Test hesapları

Yalnızca bu proje için oluşturulmuş **sentetik** hesaplardır. Canlı sürümde ve Docker ile yerel kurulumda aynıdır (boş veritabanına ilk açılışta otomatik kurulur).

| Rol | Kullanıcı adı | Şifre | Senaryo |
|---|---|---|---|
| Koordinatör | `koordinator` | `Lacivert-Kd#4729` | Tüm yönetim işlemleri |
| Bölüm Başkanı (salt okunur) | `baskan` | `Lacivert-Bb#5831` | Yalnızca izleme; değişiklik denemeleri 403 |
| Öğrenci — ÇAP, ilerlemiş | `222101001` | `Lacivert-Og#6943` | Geriye dönük kayıtlar, ikinci denemede geçilen ders, onay bekleyen dersler, mesajlaşma |
| Öğrenci — ÇAP, yeni kabul | `232101002` | `Lacivert-Og#6943` | Onay bekleyen ders listesi, katalog dışı ders talebi |
| Öğrenci — YDP, normal akış | `222101003` | `Lacivert-Og#6943` | Ders → onay → transkript → not → onay |
| Öğrenci — YDP, kritik uyarılı | `212101004` | `Lacivert-Og#6943` | GANO 2,30 altı, ders almama uyarısı, ek belge isteği |
| Öğrenci — ÇAP, GANO uyarılı | `222101005` | `Lacivert-Og#6943` | GANO bir kez 2,72 altı, dipnot muafiyet belgesi |

## Proje yapısı

```
Program.cs                 Başlangıç: veritabanı, güvenlik başlıkları, oturum, MVC
Controllers/               Auth, Coordinator (öğrenci kartı, onaylar), Catalog, Protocol, Forms, Admin, Student
Services/                  İş kuralları — TÜM veri girişi buradan geçer (form, CSV, ileride OBİS)
  Rules.cs                 Sürümlü yönerge kural motoru (her kural yönerge maddesiyle saklanır)
  ProtocolService.cs       Sürümlü ÇAP ders protokolü, seçmeli yuvaları, dipnot muafiyetleri
  FormService.cs           Yazdırılabilir resmi formlar (Kabul ve Ders Protokol, FORM01, muafiyet, karar tutanağı)
  Progress.cs              Ders ilerleme / ortalama hesabı
  FileGuard.cs             Dosya yükleme güvenlik denetimi
Infrastructure/            Db (Npgsql+Dapper), Row, oturum/CSRF (AppCtx), şifreleme, görünüm yardımcıları (H)
Web/                       Rol ve CSRF filtreleri, ortak denetleyici tabanı
Views/                     Razor arayüzleri
Data/schema.sql            PostgreSQL şeması + silme/değiştirme engelleyici tetikleyiciler
Data/migrations/           Numaralı şema göçleri (bir kez, sırayla, kilitli uygulanır)
Data/Seeder.cs             Sentetik örnek veri
wwwroot/assets/            CSS, JS
tests/                     smoke.py, security_and_flow.py (45), admin_flow.py (17), protocol_flow.py (18)
Dockerfile                 İki aşamalı üretim imajı (root olmayan kullanıcı, sağlık kontrolü)
docker-compose.yml         Uygulama + PostgreSQL tek komutla
ci/build-test.yml          GitHub Actions: temiz makinede Docker derleme, compose ile çalıştırma, tüm testler, ghcr.io yayını
docs/                      Tasarım açıklaması, kurulum/canlıya alma, teslim e-postası taslağı
```

## Testler
```bash
docker compose up -d --build                 # veya: dotnet run --urls http://127.0.0.1:8080
python3 tests/smoke.py
python3 tests/security_and_flow.py
python3 tests/admin_flow.py
python3 tests/protocol_flow.py
```
Son otomatik çalıştırma (8 Aralık 2026): derleme 0 hata/0 uyarı, **80/80 test geçti**. Ayrıntı: [`docs/TASARIM_ACIKLAMASI.md`](docs/TASARIM_ACIKLAMASI.md) bölüm 12.

"""Ders protokolü (sürüm, yuva, dipnot), kural dayanakları ve form çıktıları testleri."""
import re, sys, requests
BASE = sys.argv[1] if len(sys.argv) > 1 else "http://127.0.0.1:8080"
res = []
def ok(n, c, info=""): res.append(bool(c)); print(("PASS " if c else "FAIL ") + n + (f"  [{info}]" if info and not c else ""))
def session(u, p):
    s = requests.Session()
    t = re.search(r'name="_csrf" value="([^"]+)"', s.get(BASE + "/giris").text).group(1)
    s.post(BASE + "/giris", data={"_csrf": t, "username": u, "password": p})
    return s
def post(s, p, d, ref):
    d = dict(d); d["_csrf"] = re.search(r'name="_csrf" value="([^"]+)"', s.get(BASE + ref).text).group(1)
    return s.post(BASE + p, data=d, headers={"Referer": BASE + ref})

co = session("koordinator", "Lacivert-Kd#4729")
hd = session("baskan", "Lacivert-Bb#5831")
st = session("222101001", "Lacivert-Og#6943")

# --- protokol listesi ve sürüm ---
r = co.get(BASE + "/koordinator/protokoller")
ok("Protokol listesi açılıyor", r.status_code == 200 and "EEM-BM" in r.text and "Yürürlükte" in r.text)
pid = re.search(r'href="/koordinator/protokol/(\d+)"', r.text).group(1)
r = co.get(BASE + f"/koordinator/protokol/{pid}")
ok("Protokol detayı: 135 AKTS ve 8 dipnot", "135" in r.text and r.text.count("<strong>8</strong>") >= 1 and "Teknik seçmeli yuvası" in r.text)
ok("Yürürlükteki sürümde düzenleme formu yok", 'action="/koordinator/protokol/' + pid + '/kalem"' not in r.text)
r = post(co, f"/koordinator/protokol/{pid}/kalem", {"item_type": "ders", "course_code": "3301454", "ects": "5"}, f"/koordinator/protokol/{pid}")
ok("Yürürlükteki sürüme kalem eklenemez", "taslak" in r.text.lower() and "Protokol kalemi kaydedildi" not in r.text)
r = post(co, f"/koordinator/protokol/{pid}/yeni-surum", {"reason": "Bölüm kurulu kararı test"}, f"/koordinator/protokol/{pid}")
m = re.search(r"/koordinator/protokol/(\d+)$", r.url)
ok("Yeni taslak sürüm oluşturuldu", m and "Taslak" in r.text, r.url)
did = m.group(1) if m else pid
r = post(co, f"/koordinator/protokol/{did}/kalem", {"item_type": "secmeli", "slot_label": "8. Yarıyıl Teknik Seçmeli Ders", "semester": "8", "ects": "4"}, f"/koordinator/protokol/{did}")
ok("Taslağa seçmeli yuvası eklendi", "Protokol kalemi kaydedildi" in r.text and "8. Yarıyıl Teknik Seçmeli Ders" in r.text)
r = post(co, f"/koordinator/protokol/{did}/kalem", {"item_type": "ders", "course_code": "YOK999", "ects": "4"}, f"/koordinator/protokol/{did}")
ok("Katalogda olmayan ders eklenemez", "Protokol kalemi kaydedildi" not in r.text)
r = co.get(BASE + f"/koordinator/protokol/{pid}")
ok("Eski sürüm değişmedi", "8. Yarıyıl Teknik Seçmeli Ders" not in r.text)

# --- bölüm başkanı salt okunur ---
r = hd.get(BASE + f"/koordinator/protokol/{pid}")
ok("Bölüm başkanı protokolü görebilir", r.status_code == 200 and "/yeni-surum" not in r.text)
r = post(hd, f"/koordinator/protokol/{did}/yururluk", {"valid_from": "2026-12-08"}, "/koordinator/protokoller")
ok("Bölüm başkanı protokolü yürürlüğe alamaz", r.status_code == 403 or "erişim" in r.text.lower())

# --- öğrenci kartında protokol sekmesi ---
r = co.get(BASE + "/koordinator/ogrenciler", params={"q": "222101001"})
sid = re.search(r'/koordinator/ogrenci/(\d+)"', r.text).group(1)
r = co.get(BASE + f"/koordinator/ogrenci/{sid}?tab=protokol")
ok("Öğrenci kartında protokol durumu", r.status_code == 200 and "Dipnot" in r.text and "AKTS" in r.text)

# --- formlar ---
for path, needle in [(f"/koordinator/ogrenci/{sid}/form/protokol", "ÇİFT ANADAL KABUL"), (f"/koordinator/ogrenci/{sid}/form/ders-kayit", "FORM01"),
                     (f"/koordinator/ogrenci/{sid}/form/muafiyet", "ÖZEL ŞARTLI")]:
    r = co.get(BASE + path)
    ok("Form çıktısı: " + needle, r.status_code == 200 and needle in r.text and "Elif" in r.text.replace("ELİF", "Elif"))
r = st.get(BASE + "/ogrenci/form/protokol")
ok("Öğrenci kendi protokol formunu alır", r.status_code == 200 and "222101001" in r.text)
r = st.get(BASE + f"/koordinator/ogrenci/{sid}/form/protokol")
ok("Öğrenci koordinatör form adresine erişemez", r.status_code in (302, 403) or "erişim" in r.text.lower())
r = st.get(BASE + "/ogrenci/dersler")
ok("Öğrencinin ders sayfasında protokol tablosu", r.status_code == 200 and "Protokol" in r.text)

# --- kural dayanakları sürümle saklanır ---
r = co.get(BASE + "/koordinator/kurallar?yeni=CAP")
ok("Kural formunda dayanak alanı", 'name="r[anadal_gano_esik]"' in r.text and "9/e" in r.text)
print(f"{sum(res)}/{len(res)}"); sys.exit(0 if all(res) else 1)

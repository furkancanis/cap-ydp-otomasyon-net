namespace CapYdp.Services;

/// <summary>Sabit etiketler (durum, rol, belge türü ...)</summary>
public static class L
{
    public static readonly Dictionary<string, string> Program = new() { ["CAP"] = "Çift Anadal (ÇAP)", ["YDP"] = "Yandal (YDP)" };
    public static readonly Dictionary<string, string> ProgramShort = new() { ["CAP"] = "ÇAP", ["YDP"] = "YDP" };
    public static readonly Dictionary<string, string> Role = new() { ["koordinator"] = "Koordinatör", ["ogrenci"] = "Öğrenci", ["bolum_baskani"] = "Bölüm Başkanı" };

    public static readonly Dictionary<string, string> StudentStatus = new()
    {
        ["aktif"] = "Aktif", ["donduruldu"] = "Kaydı Donduruldu", ["mezun"] = "Mezun (ÇAP Diploması)",
        ["sertifika"] = "Sertifika Aldı", ["kaydi_silindi"] = "Kaydı Silindi", ["ayrildi"] = "Kendi İsteğiyle Ayrıldı",
    };

    public static readonly Dictionary<string, string> Approval = new()
    {
        ["onay_bekliyor"] = "Onay bekliyor", ["onaylandi"] = "Onaylandı", ["reddedildi"] = "Reddedildi",
        ["iptal"] = "İptal", ["cikarildi"] = "Listeden çıkarıldı",
        ["bekliyor"] = "Bekliyor", ["yuklendi"] = "Yüklendi", ["eklendi"] = "Kataloğa eklendi",
        ["gecerli"] = "Geçerli", ["aktif"] = "Aktif",
    };

    public static readonly Dictionary<string, string> EnrStatus = new()
    {
        ["planlandi"] = "Planlandı", ["alindi"] = "Alındı", ["gecti"] = "Geçti", ["kaldi"] = "Kaldı",
        ["muaf"] = "Muaf", ["cikarildi"] = "Çıkarıldı (bırakıldı)",
    };

    public static readonly Dictionary<string, string> Category = new()
    {
        ["zorunlu"] = "Zorunlu", ["teknik_secmeli"] = "Teknik Seçmeli", ["staj"] = "Staj / İşletmede Eğitim", ["diger"] = "Diğer",
    };

    public static readonly Dictionary<string, string> Scope = new() { ["HER_IKISI"] = "ÇAP ve YDP", ["CAP"] = "Yalnız ÇAP", ["YDP"] = "Yalnız YDP" };

    public static readonly Dictionary<string, string> DocTypes = new()
    {
        ["kabul_protokol_formu"] = "Kabul ve Ders Protokol Formu (imzalı)",
        ["ders_kayit_formu"] = "Ders Kayıt Formu (imzalı)",
        ["cap_ydp_transkript"] = "ÇAP/YDP Not Belgesi (Transkript)",
        ["anadal_transkript"] = "Ana Dal Transkripti",
        ["yonetim_kurulu_karari"] = "Yönetim Kurulu Kararı / Resmi Yazı",
        ["muafiyet_formu"] = "Özel Şartlı Derslerin Muafiyeti Formu",
        ["dilekce"] = "Dilekçe",
        ["mesaj_eki"] = "Mesaj Eki",
        ["diger"] = "Diğer Belge",
    };

    public static readonly Dictionary<string, string> Decision = new()
    {
        ["mezuniyet"] = "Mezuniyet (ÇAP diploması)", ["sertifika"] = "Yandal sertifikası",
        ["kayit_silme"] = "Kayıt silme", ["kayit_dondurma"] = "Kayıt dondurma",
        ["dondurma_kaldirma"] = "Dondurmayı kaldırma (aktifleştirme)", ["ayrilma"] = "Kendi isteğiyle ayrılma",
    };

    public static readonly Dictionary<string, string> Level = new() { ["ok"] = "Uygun", ["bilgi"] = "Bilgi", ["uyari"] = "Uyarı", ["kritik"] = "Kritik" };

    public static string Get(Dictionary<string, string> map, string? key) => key != null && map.TryGetValue(key, out var v) ? v : key ?? "";

    /// <summary>Durum anahtarı için uygun etiketi bulur</summary>
    public static string Any(string? key)
    {
        if (key == null)
        {
            return "";
        }
        if (Approval.TryGetValue(key, out var a)) return a;
        if (EnrStatus.TryGetValue(key, out var b)) return b;
        if (StudentStatus.TryGetValue(key, out var c)) return c;
        if (Level.TryGetValue(key, out var d)) return d;
        return key;
    }

    public static Dictionary<string, string> Without(Dictionary<string, string> map, params string[] keys)
    {
        return map.Where(kv => !keys.Contains(kv.Key)).ToDictionary(kv => kv.Key, kv => kv.Value);
    }

    /// <summary>İşlem kaydında gösterilen alan adları (teknik sütun adları kullanıcıya gösterilmez)</summary>
    public static readonly Dictionary<string, string> Field = new()
    {
        ["ders"] = "Ders", ["donem"] = "Dönem", ["durum"] = "Durum", ["not"] = "Not", ["onay"] = "Onay", ["geriye_donuk"] = "Geriye dönük",
        ["kod"] = "Kod", ["surum"] = "Sürüm", ["kaynak_surum"] = "Kaynak sürüm", ["aktif_surum"] = "Yürürlükteki sürüm", ["yururluk"] = "Yürürlük",
        ["yururlukte"] = "Yürürlükte", ["kalem"] = "Protokol kalemi", ["yuva"] = "Seçmeli yuvası", ["protokol"] = "Protokol", ["aciklama"] = "Açıklama",
        ["program"] = "Program", ["baslik"] = "Başlık", ["parametreler"] = "Kural değerleri", ["dayanaklar"] = "Yönerge maddeleri", ["karar"] = "Karar",
        ["ref"] = "Sayı / referans", ["tur"] = "Tür", ["adet"] = "Adet", ["sonuc"] = "Sonuç", ["toplu"] = "Toplu işlem", ["ek"] = "Ek", ["uzunluk"] = "Uzunluk",
        ["son_tarih"] = "Son tarih", ["aktif_donem"] = "Aktif dönem", ["created"] = "Eklenen", ["updated"] = "Güncellenen", ["errors"] = "Hatalı satır",
        ["body"] = "Mesaj", ["role"] = "Rol", ["username"] = "Kullanıcı adı", ["is_active"] = "Hesap aktif", ["status"] = "Durum", ["state"] = "Kayıt durumu",
        ["student_no"] = "Öğrenci no", ["full_name"] = "Ad soyad", ["email"] = "E-posta", ["program_type"] = "Program", ["admission_term_id"] = "Kabul dönemi",
        ["main_faculty"] = "Ana dal fakültesi", ["main_department"] = "Ana dal bölümü", ["main_program_years"] = "Ana dal süresi (yıl)",
        ["code"] = "Ders kodu", ["name"] = "Ders adı", ["ects"] = "AKTS", ["credit"] = "Kredi", ["semester"] = "Yarıyıl", ["category"] = "Kategori",
        ["program_scope"] = "Program kapsamı", ["is_legacy"] = "Geriye dönük", ["letter_grade"] = "Harf notu", ["grade_point"] = "Katsayı",
        ["term_id"] = "Dönem", ["course_id"] = "Ders", ["approval_state"] = "Onay durumu", ["note"] = "Not", ["gano"] = "GANO", ["item_type"] = "Kalem türü",
        ["slot_label"] = "Yuva açıklaması", ["footnote_no"] = "Dipnot", ["title"] = "Başlık", ["valid_from"] = "Yürürlük tarihi", ["reason"] = "Gerekçe",
    };

    /// <summary>İşlem kaydındaki kayıt türleri</summary>
    public static readonly Dictionary<string, string> Entity = new()
    {
        ["course"] = "Ders", ["course_request"] = "Ders talebi", ["decision"] = "Karar", ["document"] = "Belge", ["document_request"] = "Belge talebi",
        ["enrollment"] = "Dönem ders kaydı", ["gano"] = "GANO kaydı", ["grade_submission"] = "Not bildirimi", ["message"] = "Mesaj", ["note"] = "Kart notu",
        ["protocol"] = "Ders protokolü", ["rule_set"] = "Kural sürümü", ["setting"] = "Ayar", ["student"] = "Öğrenci", ["student_course"] = "Ders listesi kaydı",
        ["student_exemption"] = "Dipnot muafiyeti", ["term"] = "Dönem", ["user"] = "Kullanıcı",
    };

    /// <summary>Kayıtta saklanan kod değerini okunur metne çevirir (bilinmeyen değer olduğu gibi gösterilir)</summary>
    public static string Value(string v)
    {
        foreach (var map in new[] { StudentStatus, EnrStatus, Approval, Category, Role, ProgramShort })
        {
            if (map.TryGetValue(v, out var t))
            {
                return t;
            }
        }
        return v switch { "taslak" => "Taslak", "yururlukte" => "Yürürlükte", "arsiv" => "Arşiv", "ders" => "Belirli ders", "secmeli" => "Teknik seçmeli yuvası", _ => v };
    }
}

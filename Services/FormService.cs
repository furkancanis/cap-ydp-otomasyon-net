namespace CapYdp.Services;

/// <summary>Yazdırılabilir resmi form verisi (öğrenci bilgileri + form satırları)</summary>
public sealed class FormModel
{
    public string Kind { get; init; } = "";
    public string Title { get; init; } = "";
    public Row Student { get; init; } = null!;
    public bool IsCap => Student.S("program_type") == "CAP";
    public string TargetFaculty { get; init; } = "Teknoloji Fakültesi";
    public string TargetDepartment { get; init; } = "Bilgisayar Mühendisliği";
    public List<(string Code, string Ects, string Name, int? Footnote)> Lines { get; } = new();
    public decimal TotalEcts { get; set; }
    public List<string> FootnoteTexts { get; } = new();
    public Row? Term { get; set; }
    public List<Row> Terms { get; set; } = new();
    public Row? Footnote { get; set; }
    public Row? Exemption { get; set; }
    public Row? Decision { get; set; }
    public string? Protocol { get; set; }
    public string BackUrl { get; init; } = "/";
    public string BaseUrl { get; init; } = "/";
}

/// <summary>
/// Resmi form çıktıları: Kabul ve Ders Protokol Formu (ÇAP/YDP), Ders Kayıt Formu (FORM01 / YDP),
/// Özel Şartlı Derslerin Muafiyeti Formu ve karar tutanağı. Formlar sistemdeki ONAYLI verilerden doldurulur.
/// </summary>
public static class FormService
{
    public static Row Student(IAppCtx c, long sid) =>
        c.Db.One("SELECT s.*, t.academic_year AS adm_year, t.season AS adm_season FROM students s JOIN terms t ON t.id = s.admission_term_id WHERE s.id = @id", new { id = sid })
        ?? throw new UserError("Öğrenci bulunamadı.");

    public static FormModel Protocol(IAppCtx c, long sid, string backUrl, string baseUrl)
    {
        var s = Student(c, sid);
        var isCap = s.S("program_type") == "CAP";
        var m = new FormModel
        {
            Kind = "protokol",
            Title = isCap ? "ÇİFT ANADAL KABUL ve DERS PROTOKOL FORMU" : "YAN DAL KABUL ve DERS PROTOKOL FORMU",
            Student = s,
            TargetDepartment = Settings.Get(c, "department_name", "Bilgisayar Mühendisliği Bölümü").Replace(" Bölümü", ""),
            BackUrl = backUrl,
            BaseUrl = baseUrl,
        };
        if (isCap)
        {
            var progress = Progress.Compute(c, sid);
            var st = ProtocolService.Status(c, sid, progress);
            if (st != null)
            {
                m.Protocol = st.Protocol.S("code") + " · sürüm " + st.Protocol.I("version_no");
                foreach (var l in st.Lines)
                {
                    var name = l.Type == "ders" ? (l.Name ?? l.Label) : (l.Code != null ? l.Label + ": " + l.Name : l.Label);
                    m.Lines.Add((l.Type == "ders" ? l.Code ?? "" : l.Code ?? "", H.Ects(l.Ects), H.TrUpper(name), l.Footnote));
                }
                m.TotalEcts = st.TotalEcts;
                foreach (var f in st.Footnotes)
                {
                    m.FootnoteTexts.Add(f.I("footnote_no") + ") " + f.S("text"));
                }
                return m;
            }
        }
        // YDP: öğrencinin onaylı ders listesi
        foreach (var r in c.Db.All(@"SELECT co.code, co.name, co.ects FROM student_courses sc JOIN courses co ON co.id = sc.course_id
                                     WHERE sc.student_id = @sid AND sc.state = 'onaylandi' ORDER BY co.semester, co.code", new { sid }))
        {
            m.Lines.Add((r.S("code"), H.Ects(r.Dec("ects")), H.TrUpper(r.S("name")), null));
            m.TotalEcts += r.Dec("ects");
        }
        return m;
    }

    public static FormModel CourseRegistration(IAppCtx c, long sid, long? termId, string backUrl, string baseUrl)
    {
        var s = Student(c, sid);
        var isCap = s.S("program_type") == "CAP";
        var terms = c.Db.All(@"SELECT DISTINCT t.* FROM enrollments e JOIN terms t ON t.id = e.term_id
                               WHERE e.student_id = @sid AND e.approval_state IN ('onay_bekliyor','onaylandi') AND e.status IN ('alindi','planlandi','gecti','kaldi')
                               ORDER BY t.sort_key DESC", new { sid });
        var cur = Terms.Current(c);
        var term = termId != null ? Terms.Find(c, termId.Value) : (cur != null && terms.Any(t => t.L("id") == cur.L("id")) ? cur : terms.FirstOrDefault() ?? cur);
        var m = new FormModel
        {
            Kind = "ders-kayit",
            Title = isCap ? "ÇİFT ANADAL DERS KAYIT FORMU" : "YAN DAL DERS KAYIT FORMU",
            Student = s,
            TargetDepartment = Settings.Get(c, "department_name", "Bilgisayar Mühendisliği Bölümü").Replace(" Bölümü", ""),
            Term = term,
            Terms = terms,
            BackUrl = backUrl,
            BaseUrl = baseUrl,
        };
        if (term != null)
        {
            foreach (var r in c.Db.All(@"SELECT co.code, co.name, co.ects FROM enrollments e JOIN courses co ON co.id = e.course_id
                                         WHERE e.student_id = @sid AND e.term_id = @tid AND e.approval_state IN ('onay_bekliyor','onaylandi')
                                           AND e.status IN ('alindi','planlandi','gecti','kaldi') ORDER BY co.code", new { sid, tid = term.L("id") }))
            {
                m.Lines.Add((r.S("code"), H.Ects(r.Dec("ects")), H.TrUpper(r.S("name")), null));
                m.TotalEcts += r.Dec("ects");
            }
        }
        return m;
    }

    public static FormModel Exemption(IAppCtx c, long sid, int? footnoteNo, string backUrl, string baseUrl)
    {
        var s = Student(c, sid);
        var proto = ProtocolService.ForStudent(c, sid) ?? throw new UserError("Bu form yalnızca protokole bağlı ÇAP öğrencileri içindir.");
        var footnotes = ProtocolService.Footnotes(c, proto.L("id"));
        var f = footnoteNo == null ? footnotes.FirstOrDefault() : footnotes.FirstOrDefault(x => x.I("footnote_no") == footnoteNo);
        var m = new FormModel
        {
            Kind = "muafiyet",
            Title = "ÖZEL ŞARTLI DERSLERİN MUAFİYETİ FORMU",
            Student = s,
            TargetDepartment = Settings.Get(c, "department_name", "Bilgisayar Mühendisliği Bölümü").Replace(" Bölümü", ""),
            Footnote = f,
            Protocol = proto.S("code") + " · sürüm " + proto.I("version_no"),
            BackUrl = backUrl,
            BaseUrl = baseUrl,
        };
        foreach (var x in footnotes)
        {
            m.FootnoteTexts.Add(x.I("footnote_no") + ") " + x.S("source_course_code") + " " + x.S("source_course_name") + " → " + (x.IsNull("target_code") ? "?" : x.S("target_code") + " " + x.S("target_name")));
        }
        if (f != null)
        {
            m.Exemption = c.Db.One(@"SELECT x.*, t.academic_year, t.season FROM student_exemptions x LEFT JOIN terms t ON t.id = x.source_term_id
                                     WHERE x.student_id = @sid AND x.footnote_id = @fid AND x.state = 'gecerli'", new { sid, fid = f.L("id") });
        }
        return m;
    }

    public static FormModel Decision(IAppCtx c, long decisionId, string backUrl)
    {
        var d = c.Db.One(@"SELECT d.*, t.academic_year, t.season, u.full_name AS author FROM decisions d LEFT JOIN terms t ON t.id = d.term_id
                           JOIN users u ON u.id = d.decided_by WHERE d.id = @id", new { id = decisionId }) ?? throw new UserError("Karar bulunamadı.");
        var s = Student(c, d.L("student_id"));
        return new FormModel
        {
            Kind = "karar",
            Title = "ÇAP / YDP KOORDİNATÖRLÜĞÜ KARAR TUTANAĞI",
            Student = s,
            TargetDepartment = Settings.Get(c, "department_name", "Bilgisayar Mühendisliği Bölümü").Replace(" Bölümü", ""),
            Decision = d,
            BackUrl = backUrl,
            BaseUrl = backUrl,
        };
    }
}

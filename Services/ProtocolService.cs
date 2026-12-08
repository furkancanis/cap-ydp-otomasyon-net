using System.Globalization;

namespace CapYdp.Services;

/// <summary>Protokolün bir kaleminin öğrenci açısından durumu</summary>
public sealed class ProtocolLine
{
    public long ItemId { get; init; }
    public int Seq { get; init; }
    /// <summary>ders | secmeli</summary>
    public string Type { get; init; } = "ders";
    public int? Semester { get; init; }
    public decimal Ects { get; init; }
    public int? Footnote { get; init; }
    public string Label { get; init; } = "";
    /// <summary>Kalemi karşılayan ders (zorunlu derste protokol dersi, yuvada atanan seçmeli)</summary>
    public long? CourseId { get; set; }
    public string? Code { get; set; }
    public string? Name { get; set; }
    public long? PlanId { get; set; }
    /// <summary>gecti | muaf | devam | planlandi | kaldi | alinmadi | bos</summary>
    public string State { get; set; } = "alinmadi";
    public string? Grade { get; set; }
    public string? PassedTerm { get; set; }
    public int Attempts { get; set; }
    public bool Done => State is "gecti" or "muaf";
}

/// <summary>Öğrencinin protokole göre durumu</summary>
public sealed class ProtocolStatus
{
    public Row Protocol { get; init; } = null!;
    public List<ProtocolLine> Lines { get; } = new();
    public List<Row> Footnotes { get; set; } = new();
    public List<Row> Exemptions { get; set; } = new();
    /// <summary>Protokol yuvasına atanmamış onaylı teknik seçmeliler</summary>
    public List<PlanCourse> UnassignedElectives { get; } = new();
    public decimal TotalEcts => Lines.Sum(l => l.Ects);
    public decimal DoneEcts => Lines.Where(l => l.Done).Sum(l => l.Ects);
    public decimal RemainingEcts => TotalEcts - DoneEcts;
    public int DoneCount => Lines.Count(l => l.Done);
    public int RemainingCount => Lines.Count - DoneCount;
    public int EmptySlots => Lines.Count(l => l.Type == "secmeli" && l.CourseId == null);
    public int Percent => TotalEcts > 0 ? (int)Math.Min(100, Math.Round(100 * DoneEcts / TotalEcts)) : 0;
}

/// <summary>
/// Sürümlü ders protokolü: zorunlu dersler, teknik seçmeli yuvaları ve dipnot (özel şart) muafiyetleri.
/// Yürürlükteki protokol değiştirilemez; değişiklik yeni sürümle yapılır. Öğrenci kabul edildiği sürüme bağlıdır.
/// </summary>
public static class ProtocolService
{
    public static readonly Dictionary<string, string> States = new() { ["taslak"] = "Taslak", ["yururlukte"] = "Yürürlükte", ["arsiv"] = "Arşiv" };

    /// <summary>Sürüm durumu rozeti</summary>
    public static Microsoft.AspNetCore.Html.HtmlString StateBadge(string state) =>
        H.Badge(state switch { "yururlukte" => "aktif", "taslak" => "bekliyor", _ => "iptal" }, States.GetValueOrDefault(state, state));

    // ------------------------------------------------------------------
    //  Varsayılan protokol (Elektrik-Elektronik Müh. -> Bilgisayar Müh.)
    // ------------------------------------------------------------------

    private static readonly (string? Code, string? Slot, int Sem, int Ects, int? Fn)[] DefaultItems =
    {
        ("3301156", null, 1, 4, null),
        ("3301351", null, 3, 4, null),
        ("3301352", null, 3, 4, null),
        ("3301354", null, 3, 4, 1),
        ("3301452", null, 4, 4, null),
        ("3301454", null, 4, 5, null),
        ("3301455", null, 4, 4, null),
        ("3301456", null, 4, 4, null),
        ("3301552", null, 5, 5, null),
        ("3301553", null, 5, 5, null),
        (null, "5. Yarıyıl Teknik Seçmeli Ders", 5, 4, 2),
        (null, "5. Yarıyıl Teknik Seçmeli Ders", 5, 4, 3),
        (null, "5. Yarıyıl Teknik Seçmeli Ders", 5, 4, null),
        ("3301651", null, 6, 4, 4),
        ("3301652", null, 6, 4, null),
        ("3301653", null, 6, 4, 5),
        ("3301654", null, 6, 6, null),
        (null, "6. Yarıyıl Teknik Seçmeli Ders", 6, 4, 6),
        (null, "6. Yarıyıl Teknik Seçmeli Ders", 6, 4, 7),
        (null, "6. Yarıyıl Teknik Seçmeli Ders", 6, 4, null),
        ("3301751", null, 7, 4, null),
        ("3301752", null, 7, 4, null),
        ("3301753", null, 7, 4, null),
        (null, "7. Yarıyıl Teknik Seçmeli Ders", 7, 4, 8),
        (null, "7. Yarıyıl Teknik Seçmeli Ders", 7, 4, null),
        ("3301851", null, 8, 20, null),
        ("3301852", null, 8, 5, null),
        ("3301853", null, 8, 5, null),
    };

    private static readonly (int No, string SrcCode, string SrcName, string SrcNote, string Target)[] DefaultFootnotes =
    {
        (1, "3302458", "Veri Yapıları", "4. Yarıyıl Teknik Seçmeli", "3301354"),
        (2, "3302758", "Sayısal Sinyal İşleme", "7. Yarıyıl Teknik Seçmeli", "3301561"),
        (3, "3302459", "Mühendislik Veri Madenciliği", "4. Yarıyıl Teknik Seçmeli", "3301568"),
        (4, "3302561", "Makine Öğrenmesi ve Yapay Zekâ", "5. Yarıyıl Teknik Seçmeli", "3301651"),
        (5, "3302659", "Görüntü İşleme", "6. Yarıyıl Teknik Seçmeli", "3301653"),
        (6, "3302656", "Gömülü Sistemler", "6. Yarıyıl Teknik Seçmeli", "3301663"),
        (7, "3302563", "Robotik Sistemlere Giriş", "5. Yarıyıl Teknik Seçmeli", "3301665"),
        (8, "3302556", "Veri İletişim Teknikleri", "5. Yarıyıl Teknik Seçmeli", "3301770"),
    };

    private static long CourseIdByCode(IAppCtx c, string code) => c.Db.Count("SELECT id FROM courses WHERE code = @code", new { code });

    /// <summary>
    /// Hiç protokol yoksa resmi EEM → BM ÇAP protokolünü (135 AKTS) yürürlükte sürüm 1 olarak kurar,
    /// mevcut ÇAP öğrencilerini bu sürüme bağlar ve ders listelerini kalemlerle eşleştirir. Tekrar çalıştırılması zararsızdır.
    /// </summary>
    public static void EnsureDefault(IAppCtx c)
    {
        if (c.Db.Count("SELECT COUNT(*) FROM protocols") > 0)
        {
            return;
        }
        // Protokol dersleri katalogda yoksa (boş kurulum) protokol kurulmaz
        if (CourseIdByCode(c, "3301156") == 0)
        {
            return;
        }
        var now = Clock.Now();
        var pid = c.Db.Insert("protocols", new Data
        {
            ["program_type"] = "CAP",
            ["code"] = "EEM-BM",
            ["title"] = "Elektrik-Elektronik Mühendisliği → Bilgisayar Mühendisliği ÇAP Kabul ve Ders Protokolü",
            ["source_department"] = "Elektrik-Elektronik Mühendisliği",
            ["target_department"] = "Bilgisayar Mühendisliği",
            ["version_no"] = 1,
            ["valid_from"] = new DateTime(2026, 6, 4),
            ["total_ects"] = 0m,
            ["state"] = "yururlukte",
            ["source_ref"] = "Çift Anadal Kabul ve Ders Protokol Formu (Teknoloji Fakültesi, 04.06.2026)",
            ["note"] = "Protokol formundaki ders listesi, 8 teknik seçmeli yuvası ve 8 özel şart (dipnot) muafiyeti.",
            ["created_by"] = c.User?.Id,
            ["created_at"] = now,
            ["activated_by"] = c.User?.Id,
            ["activated_at"] = now,
        });
        var seq = 1;
        var slotByFootnote = new Dictionary<int, long>();
        foreach (var it in DefaultItems)
        {
            long? cid = it.Code == null ? null : CourseIdByCode(c, it.Code);
            var iid = c.Db.Insert("protocol_items", new Data
            {
                ["protocol_id"] = pid,
                ["seq"] = seq++,
                ["item_type"] = it.Code == null ? "secmeli" : "ders",
                ["course_id"] = cid,
                ["slot_label"] = it.Slot,
                ["semester"] = it.Sem,
                ["ects"] = (decimal)it.Ects,
                ["footnote_no"] = it.Fn,
                ["state"] = "aktif",
                ["created_at"] = now,
            });
            if (it.Fn != null)
            {
                slotByFootnote[it.Fn.Value] = iid;
            }
        }
        foreach (var f in DefaultFootnotes)
        {
            var target = CourseIdByCode(c, f.Target);
            c.Db.Insert("protocol_footnotes", new Data
            {
                ["protocol_id"] = pid,
                ["footnote_no"] = f.No,
                ["source_course_code"] = f.SrcCode,
                ["source_course_name"] = f.SrcName,
                ["source_note"] = f.SrcNote,
                ["target_course_id"] = target == 0 ? null : target,
                ["protocol_item_id"] = slotByFootnote.TryGetValue(f.No, out var sl) ? sl : null,
                ["text"] = $"Öğrenci Elektrik-Elektronik Müh. bölümünden {f.SrcCode} kodlu {f.SrcName} ({f.SrcNote}) dersini alırsa {f.Target} kodlu dersten muaf sayılır.",
                ["state"] = "aktif",
                ["created_at"] = now,
            });
        }
        RecalcTotal(c, pid);
        Audit.Log(c, "protocol_create", "protocol", pid, null, null, new Data { ["kod"] = "EEM-BM", ["surum"] = 1, ["durum"] = "yururlukte" }, "Resmi protokol formundan ilk kurulum");

        // Mevcut ÇAP öğrencilerini bağla
        foreach (var s in c.Db.All("SELECT id FROM students WHERE program_type = 'CAP' AND protocol_id IS NULL"))
        {
            c.Db.Exec("UPDATE students SET protocol_id = @pid WHERE id = @id", new { pid, id = s.L("id") });
            SyncStudent(c, s.L("id"));
        }
    }

    public static void RecalcTotal(IAppCtx c, long pid)
    {
        c.Db.Exec("UPDATE protocols SET total_ects = COALESCE((SELECT SUM(ects) FROM protocol_items WHERE protocol_id = @pid AND state = 'aktif'), 0) WHERE id = @pid", new { pid });
    }

    // ------------------------------------------------------------------
    //  Sorgular
    // ------------------------------------------------------------------

    public static Row? Active(IAppCtx c, string programType = "CAP") =>
        c.Db.One("SELECT * FROM protocols WHERE program_type = @t AND state = 'yururlukte' ORDER BY version_no DESC LIMIT 1", new { t = programType });

    public static Row? Find(IAppCtx c, long id) => c.Db.One("SELECT * FROM protocols WHERE id = @id", new { id });

    public static Row? ForStudent(IAppCtx c, long studentId)
    {
        var pid = c.Db.Scalar("SELECT protocol_id FROM students WHERE id = @id", new { id = studentId });
        return pid == null ? null : Find(c, Convert.ToInt64(pid));
    }

    public static List<Row> Items(IAppCtx c, long pid, bool includeCancelled = false) =>
        c.Db.All(@"SELECT pi.*, co.code, co.name, co.category FROM protocol_items pi LEFT JOIN courses co ON co.id = pi.course_id
                   WHERE pi.protocol_id = @pid" + (includeCancelled ? "" : " AND pi.state = 'aktif'") + " ORDER BY pi.seq", new { pid });

    public static List<Row> Footnotes(IAppCtx c, long pid) =>
        c.Db.All(@"SELECT f.*, co.code AS target_code, co.name AS target_name, pi.seq AS item_seq FROM protocol_footnotes f
                   LEFT JOIN courses co ON co.id = f.target_course_id LEFT JOIN protocol_items pi ON pi.id = f.protocol_item_id
                   WHERE f.protocol_id = @pid AND f.state = 'aktif' ORDER BY f.footnote_no", new { pid });

    /// <summary>Öğrencinin protokol durumu (yalnızca ONAYLI kayıtlar üzerinden). Protokolü yoksa null.</summary>
    public static ProtocolStatus? Status(IAppCtx c, long studentId, ProgressInfo progress)
    {
        var proto = ForStudent(c, studentId);
        if (proto == null)
        {
            return null;
        }
        var st = new ProtocolStatus { Protocol = proto };
        var pid = proto.L("id");
        var items = Items(c, pid);
        st.Footnotes = Footnotes(c, pid);
        st.Exemptions = c.Db.All(@"SELECT x.*, f.footnote_no, f.source_course_code, f.source_course_name, co.code, co.name, t.academic_year, t.season, u.full_name AS author
                FROM student_exemptions x JOIN protocol_footnotes f ON f.id = x.footnote_id JOIN courses co ON co.id = x.course_id
                LEFT JOIN terms t ON t.id = x.source_term_id JOIN users u ON u.id = x.created_by
                WHERE x.student_id = @sid ORDER BY x.id DESC", new { sid = studentId });

        // Öğrencinin onaylı ders listesi (yuva atamalarıyla)
        var plan = c.Db.All("SELECT sc.id, sc.course_id, sc.protocol_item_id FROM student_courses sc WHERE sc.student_id = @sid AND sc.state = 'onaylandi'", new { sid = studentId });
        var byPlanId = progress.Plan.ToDictionary(p => p.PlanId);
        var slotFill = new Dictionary<long, Row>();
        foreach (var p in plan.Where(p => !p.IsNull("protocol_item_id")))
        {
            slotFill[p.L("protocol_item_id")] = p;
        }
        var planByCourse = plan.GroupBy(p => p.L("course_id")).ToDictionary(g => g.Key, g => g.First());
        var usedPlanIds = new HashSet<long>();

        foreach (var it in items)
        {
            var line = new ProtocolLine
            {
                ItemId = it.L("id"),
                Seq = it.I("seq"),
                Type = it.S("item_type"),
                Semester = it.IsNull("semester") ? null : it.I("semester"),
                Ects = it.Dec("ects"),
                Footnote = it.IsNull("footnote_no") ? null : it.I("footnote_no"),
                Label = it.S("item_type") == "ders" ? it.S("name") : it.S("slot_label"),
            };
            Row? planRow = null;
            if (line.Type == "ders")
            {
                line.CourseId = it.Ln("course_id");
                line.Code = it.Sn("code");
                line.Name = it.Sn("name");
                if (line.CourseId != null && planByCourse.TryGetValue(line.CourseId.Value, out var pr))
                {
                    planRow = pr;
                }
            }
            else if (slotFill.TryGetValue(line.ItemId, out var fr))
            {
                planRow = fr;
                var co = c.Db.One("SELECT code, name FROM courses WHERE id = @id", new { id = fr.L("course_id") });
                line.CourseId = fr.L("course_id");
                line.Code = co?.S("code");
                line.Name = co?.S("name");
            }
            if (planRow != null)
            {
                line.PlanId = planRow.L("id");
                usedPlanIds.Add(line.PlanId.Value);
                if (byPlanId.TryGetValue(line.PlanId.Value, out var pc))
                {
                    line.State = pc.State;
                    line.Grade = pc.Grade;
                    line.PassedTerm = pc.PassedTerm;
                    line.Attempts = pc.AttemptCount;
                }
            }
            else if (line.Type == "secmeli")
            {
                line.State = "bos";
            }
            st.Lines.Add(line);
        }
        foreach (var pc in progress.Plan)
        {
            if (!usedPlanIds.Contains(pc.PlanId) && pc.Category == "teknik_secmeli")
            {
                st.UnassignedElectives.Add(pc);
            }
        }
        return st;
    }

    // ------------------------------------------------------------------
    //  Öğrenci ile eşleştirme
    // ------------------------------------------------------------------

    /// <summary>Öğrencinin protokol sürümünü ayarlar (yeni ÇAP öğrencisi: yürürlükteki sürüm)</summary>
    public static void AssignToStudent(IAppCtx c, long studentId, long? protocolId = null)
    {
        var p = protocolId != null ? Find(c, protocolId.Value) : Active(c);
        if (p == null)
        {
            return;
        }
        c.Db.Exec("UPDATE students SET protocol_id = @pid WHERE id = @id", new { pid = p.L("id"), id = studentId });
    }

    /// <summary>Onaylı teknik seçmelileri boş yuvalara yerleştirir (önce aynı yarıyıl, yoksa herhangi bir boş yuva)</summary>
    public static void SyncStudent(IAppCtx c, long studentId)
    {
        var proto = ForStudent(c, studentId);
        if (proto == null)
        {
            return;
        }
        var pid = proto.L("id");
        var slots = c.Db.All("SELECT id, semester FROM protocol_items WHERE protocol_id = @pid AND item_type = 'secmeli' AND state = 'aktif' ORDER BY seq", new { pid });
        var plan = c.Db.All(@"SELECT sc.id, sc.protocol_item_id, co.semester, co.category FROM student_courses sc JOIN courses co ON co.id = sc.course_id
                              WHERE sc.student_id = @sid AND sc.state = 'onaylandi' ORDER BY sc.id", new { sid = studentId });
        var filled = plan.Where(p => !p.IsNull("protocol_item_id")).Select(p => p.L("protocol_item_id")).ToHashSet();
        foreach (var p in plan.Where(p => p.IsNull("protocol_item_id") && p.S("category") == "teknik_secmeli"))
        {
            var free = slots.Where(s => !filled.Contains(s.L("id"))).ToList();
            if (free.Count == 0)
            {
                break;
            }
            var pick = free.FirstOrDefault(s => !p.IsNull("semester") && s.I("semester") == p.I("semester")) ?? free[0];
            c.Db.Exec("UPDATE student_courses SET protocol_item_id = @item WHERE id = @id", new { item = pick.L("id"), id = p.L("id") });
            filled.Add(pick.L("id"));
        }
    }

    /// <summary>Koordinatör onaylı bir seçmeliyi belirli bir yuvaya (ya da yuvasız) atar</summary>
    public static long AssignSlot(IAppCtx c, long planId, long? itemId, string reason)
    {
        var p = c.Db.One("SELECT sc.*, co.code, co.category FROM student_courses sc JOIN courses co ON co.id = sc.course_id WHERE sc.id = @id AND sc.state = 'onaylandi'", new { id = planId })
                ?? throw new UserError("Onaylı ders listesi kaydı bulunamadı.");
        var sid = p.L("student_id");
        var proto = ForStudent(c, sid) ?? throw new UserError("Öğrenciye bağlı protokol yok.");
        string? label = null;
        if (itemId != null)
        {
            var item = c.Db.One("SELECT * FROM protocol_items WHERE id = @id AND protocol_id = @pid AND item_type = 'secmeli' AND state = 'aktif'", new { id = itemId, pid = proto.L("id") })
                       ?? throw new UserError("Seçilen yuva bu öğrencinin protokolünde yok.");
            if (c.Db.Scalar("SELECT id FROM student_courses WHERE student_id = @sid AND protocol_item_id = @item AND state = 'onaylandi' AND id <> @id", new { sid, item = itemId, id = planId }) != null)
            {
                throw new UserError("Bu yuva başka bir dersle dolu. Önce o dersi yuvadan alın.");
            }
            label = item.I("seq") + ". kalem — " + item.S("slot_label");
        }
        var old = p.Ln("protocol_item_id");
        c.Db.Exec("UPDATE student_courses SET protocol_item_id = @item WHERE id = @id", new { item = itemId, id = planId });
        Audit.Log(c, "protocol_slot_assign", "student_course", planId, sid, new Data { ["yuva"] = old }, new Data { ["yuva"] = itemId, ["ders"] = p.S("code"), ["aciklama"] = label ?? "yuvadan alındı" },
            string.IsNullOrWhiteSpace(reason) ? null : reason);
        return sid;
    }

    // ------------------------------------------------------------------
    //  Dipnot (özel şart) muafiyetleri
    // ------------------------------------------------------------------

    public static long ApplyExemption(IAppCtx c, long studentId, long footnoteId, long? sourceTermId, string? sourceGrade, string reason, long? documentId)
    {
        var st = c.Db.One("SELECT * FROM students WHERE id = @id", new { id = studentId }) ?? throw new UserError("Öğrenci bulunamadı.");
        var proto = ForStudent(c, studentId) ?? throw new UserError("Öğrenciye bağlı protokol yok.");
        var f = c.Db.One("SELECT * FROM protocol_footnotes WHERE id = @id AND protocol_id = @pid AND state = 'aktif'", new { id = footnoteId, pid = proto.L("id") })
                ?? throw new UserError("Dipnot bu öğrencinin protokolünde bulunamadı.");
        if (f.IsNull("target_course_id"))
        {
            throw new UserError("Dipnotun muaf tuttuğu ders katalogda tanımlı değil. Önce dersi kataloğa ekleyin.");
        }
        StudentService.RequireReason(reason);
        if (sourceTermId == null || Terms.Find(c, sourceTermId.Value) == null)
        {
            throw new UserError("Ana dal dersinin alındığı dönem seçilmelidir.");
        }
        sourceGrade = string.IsNullOrWhiteSpace(sourceGrade) ? null : sourceGrade.Trim().ToUpperInvariant();
        if (sourceGrade != null)
        {
            var p = Rules.ActiveSet(c, "CAP").Params;
            if (!p.Scale.ContainsKey(sourceGrade) || !p.PassGrades.Contains(sourceGrade))
            {
                throw new UserError("Ana dal dersinin notu geçer bir harf notu olmalıdır.");
            }
        }
        if (documentId != null && c.Db.Scalar("SELECT id FROM documents WHERE id = @id AND student_id = @sid AND state <> 'iptal'", new { id = documentId, sid = studentId }) == null)
        {
            throw new UserError("Seçilen belge bu öğrenciye ait değil.");
        }
        if (c.Db.Scalar("SELECT id FROM student_exemptions WHERE student_id = @sid AND footnote_id = @fid AND state = 'gecerli'", new { sid = studentId, fid = footnoteId }) != null)
        {
            throw new UserError("Bu dipnot muafiyeti öğrenciye zaten uygulanmış.");
        }
        var target = f.L("target_course_id");
        if (c.Db.Scalar("SELECT id FROM enrollments WHERE student_id = @sid AND course_id = @cid AND approval_state = 'onaylandi' AND status IN ('gecti','muaf')", new { sid = studentId, cid = target }) != null)
        {
            throw new UserError("Öğrenci bu dersi zaten tamamlamış; muafiyete gerek yok.");
        }
        long exId = 0;
        c.Db.Tx(() =>
        {
            // Ders listede yoksa ekle; dipnot bir seçmeli yuvasına bağlıysa o yuvaya yerleştir
            var planId = c.Db.Scalar("SELECT id FROM student_courses WHERE student_id = @sid AND course_id = @cid AND state = 'onaylandi'", new { sid = studentId, cid = target });
            if (planId == null)
            {
                planId = CourseService.PlanAdd(c, studentId, target, $"Protokol dipnotu {f.I("footnote_no")} muafiyeti");
            }
            if (!f.IsNull("protocol_item_id"))
            {
                var item = c.Db.One("SELECT item_type FROM protocol_items WHERE id = @id", new { id = f.L("protocol_item_id") });
                if (item?.S("item_type") == "secmeli")
                {
                    var occupant = c.Db.Scalar("SELECT id FROM student_courses WHERE student_id = @sid AND protocol_item_id = @item AND state = 'onaylandi' AND id <> @id",
                        new { sid = studentId, item = f.L("protocol_item_id"), id = Convert.ToInt64(planId) });
                    if (occupant != null)
                    {
                        // yuvadaki diğer dersi boş bir yuvaya kaydır
                        c.Db.Exec("UPDATE student_courses SET protocol_item_id = NULL WHERE id = @id", new { id = Convert.ToInt64(occupant) });
                    }
                    c.Db.Exec("UPDATE student_courses SET protocol_item_id = @item WHERE id = @id", new { item = f.L("protocol_item_id"), id = Convert.ToInt64(planId) });
                    SyncStudent(c, studentId);
                }
            }
            var note = $"Protokol dipnotu {f.I("footnote_no")}: ana dalda {f.S("source_course_code")} {f.S("source_course_name")}" + (sourceGrade != null ? $" ({sourceGrade})" : "") + " alındı.";
            var eid = EnrollmentService.CoordinatorAdd(c, studentId, target, sourceTermId.Value, "muaf", null, false, note);
            exId = c.Db.Insert("student_exemptions", new Data
            {
                ["student_id"] = studentId,
                ["footnote_id"] = footnoteId,
                ["course_id"] = target,
                ["enrollment_id"] = eid,
                ["source_term_id"] = sourceTermId,
                ["source_grade"] = sourceGrade,
                ["document_id"] = documentId,
                ["reason"] = reason.Trim().Length > 500 ? reason.Trim()[..500] : reason.Trim(),
                ["state"] = "gecerli",
                ["created_by"] = c.User!.Id,
                ["created_at"] = Clock.Now(),
            });
            Audit.Log(c, "exemption_apply", "student_exemption", exId, studentId, null,
                new Data { ["dipnot"] = f.I("footnote_no"), ["ana_dal_dersi"] = f.S("source_course_code") + " " + f.S("source_course_name"), ["not"] = sourceGrade, ["muaf_ders_id"] = target }, reason);
        });
        Notify.Student(c, studentId, $"Protokol dipnotu {f.I("footnote_no")} kapsamında muafiyetiniz işlendi.", "/ogrenci/dersler");
        return exId;
    }

    public static long CancelExemption(IAppCtx c, long exemptionId, string reason)
    {
        var x = c.Db.One("SELECT * FROM student_exemptions WHERE id = @id AND state = 'gecerli'", new { id = exemptionId }) ?? throw new UserError("Geçerli muafiyet kaydı bulunamadı.");
        StudentService.RequireReason(reason);
        c.Db.Tx(() =>
        {
            c.Db.Update("student_exemptions", new Data { ["state"] = "iptal", ["cancel_reason"] = reason, ["cancelled_by"] = c.User!.Id, ["cancelled_at"] = Clock.Now() }, "id = @id", new { id = exemptionId });
            if (!x.IsNull("enrollment_id") && c.Db.Scalar("SELECT id FROM enrollments WHERE id = @id AND approval_state = 'onaylandi'", new { id = x.L("enrollment_id") }) != null)
            {
                EnrollmentService.Cancel(c, x.L("enrollment_id"), "Muafiyet iptali: " + reason);
            }
            Audit.Log(c, "exemption_cancel", "student_exemption", exemptionId, x.L("student_id"), new Data { ["state"] = "gecerli" }, new Data { ["state"] = "iptal" }, reason);
        });
        return x.L("student_id");
    }

    // ------------------------------------------------------------------
    //  Sürüm yönetimi (taslak üzerinde düzenleme, yürürlüğe alma)
    // ------------------------------------------------------------------

    public static long NewVersion(IAppCtx c, long fromId, string note)
    {
        var src = Find(c, fromId) ?? throw new UserError("Protokol bulunamadı.");
        if (c.Db.Scalar("SELECT id FROM protocols WHERE code = @code AND state = 'taslak'", new { code = src.S("code") }) != null)
        {
            throw new UserError("Bu protokolün zaten bir taslak sürümü var. Önce onu tamamlayın.");
        }
        var ver = (int)c.Db.Count("SELECT COALESCE(MAX(version_no), 0) FROM protocols WHERE code = @code", new { code = src.S("code") }) + 1;
        var now = Clock.Now();
        var nid = c.Db.Insert("protocols", new Data
        {
            ["program_type"] = src.S("program_type"),
            ["code"] = src.S("code"),
            ["title"] = src.S("title"),
            ["source_department"] = src.Sn("source_department"),
            ["target_department"] = src.Sn("target_department"),
            ["version_no"] = ver,
            ["valid_from"] = now.Date,
            ["total_ects"] = src.Dec("total_ects"),
            ["state"] = "taslak",
            ["source_ref"] = src.Sn("source_ref"),
            ["note"] = string.IsNullOrWhiteSpace(note) ? null : (note.Length > 1000 ? note[..1000] : note),
            ["created_by"] = c.User!.Id,
            ["created_at"] = now,
        });
        var map = new Dictionary<long, long>();
        foreach (var it in Items(c, fromId))
        {
            map[it.L("id")] = c.Db.Insert("protocol_items", new Data
            {
                ["protocol_id"] = nid, ["seq"] = it.I("seq"), ["item_type"] = it.S("item_type"), ["course_id"] = it.Ln("course_id"),
                ["slot_label"] = it.Sn("slot_label"), ["semester"] = it.IsNull("semester") ? null : it.I("semester"), ["ects"] = it.Dec("ects"),
                ["footnote_no"] = it.IsNull("footnote_no") ? null : it.I("footnote_no"), ["state"] = "aktif", ["created_at"] = now,
            });
        }
        foreach (var f in Footnotes(c, fromId))
        {
            c.Db.Insert("protocol_footnotes", new Data
            {
                ["protocol_id"] = nid, ["footnote_no"] = f.I("footnote_no"), ["source_course_code"] = f.S("source_course_code"), ["source_course_name"] = f.S("source_course_name"),
                ["source_note"] = f.Sn("source_note"), ["target_course_id"] = f.Ln("target_course_id"),
                ["protocol_item_id"] = !f.IsNull("protocol_item_id") && map.TryGetValue(f.L("protocol_item_id"), out var m) ? m : null,
                ["text"] = f.S("text"), ["state"] = "aktif", ["created_at"] = now,
            });
        }
        Audit.Log(c, "protocol_version", "protocol", nid, null, null, new Data { ["kod"] = src.S("code"), ["surum"] = ver, ["kaynak_surum"] = src.I("version_no") }, note);
        return nid;
    }

    private static Row Draft(IAppCtx c, long pid)
    {
        var p = Find(c, pid) ?? throw new UserError("Protokol bulunamadı.");
        if (p.S("state") != "taslak")
        {
            throw new UserError("Yürürlükteki veya arşivdeki protokol değiştirilemez. Değişiklik için yeni sürüm oluşturun.");
        }
        return p;
    }

    public static void SaveItem(IAppCtx c, long pid, long? itemId, string type, string courseCode, string slotLabel, string semester, string ects, string footnote)
    {
        Draft(c, pid);
        if (type is not ("ders" or "secmeli"))
        {
            throw new UserError("Kalem türü geçersiz.");
        }
        long? cid = null;
        if (type == "ders")
        {
            cid = c.Db.Count("SELECT id FROM courses WHERE code = @code", new { code = (courseCode ?? "").Trim().ToUpperInvariant() });
            if (cid == 0)
            {
                throw new UserError("Ders kodu katalogda bulunamadı: " + courseCode);
            }
        }
        else if ((slotLabel ?? "").Trim().Length < 3)
        {
            throw new UserError("Seçmeli yuva için açıklama girilmelidir (ör. 5. Yarıyıl Teknik Seçmeli Ders).");
        }
        var e = CourseService.ParseDec(ects);
        if (e == null || e <= 0 || e > 40)
        {
            throw new UserError("AKTS 0-40 arasında olmalıdır.");
        }
        int? sem = int.TryParse(semester, out var sv) && sv is >= 1 and <= 12 ? sv : null;
        int? fn = int.TryParse(footnote, out var fv) && fv > 0 ? fv : null;
        var data = new Data
        {
            ["item_type"] = type, ["course_id"] = cid, ["slot_label"] = type == "secmeli" ? slotLabel!.Trim() : null,
            ["semester"] = sem, ["ects"] = e.Value, ["footnote_no"] = fn,
        };
        if (itemId == null)
        {
            data["protocol_id"] = pid;
            data["seq"] = (int)c.Db.Count("SELECT COALESCE(MAX(seq), 0) FROM protocol_items WHERE protocol_id = @pid", new { pid }) + 1;
            data["state"] = "aktif";
            data["created_at"] = Clock.Now();
            var nid = c.Db.Insert("protocol_items", data);
            Audit.Log(c, "protocol_item_add", "protocol", pid, null, null, new Data(data) { ["kalem"] = nid });
        }
        else
        {
            var old = c.Db.One("SELECT * FROM protocol_items WHERE id = @id AND protocol_id = @pid AND state = 'aktif'", new { id = itemId, pid }) ?? throw new UserError("Kalem bulunamadı.");
            var (o, n) = Audit.Diff(old, data);
            if (n.Count > 0)
            {
                c.Db.Update("protocol_items", n, "id = @id", new { id = itemId });
                Audit.Log(c, "protocol_item_update", "protocol", pid, null, o, n);
            }
        }
        RecalcTotal(c, pid);
    }

    public static void RemoveItem(IAppCtx c, long pid, long itemId, string reason)
    {
        Draft(c, pid);
        StudentService.RequireReason(reason);
        var n = c.Db.Exec("UPDATE protocol_items SET state = 'iptal' WHERE id = @id AND protocol_id = @pid AND state = 'aktif'", new { id = itemId, pid });
        if (n == 0)
        {
            throw new UserError("Kalem bulunamadı.");
        }
        Audit.Log(c, "protocol_item_remove", "protocol", pid, null, new Data { ["kalem"] = itemId, ["state"] = "aktif" }, new Data { ["state"] = "iptal" }, reason);
        RecalcTotal(c, pid);
    }

    public static void Activate(IAppCtx c, long pid, string validFrom)
    {
        var p = Draft(c, pid);
        if (!DateTime.TryParseExact(validFrom ?? "", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var vf))
        {
            throw new UserError("Yürürlük tarihi seçilmelidir.");
        }
        if (c.Db.Count("SELECT COUNT(*) FROM protocol_items WHERE protocol_id = @pid AND state = 'aktif'", new { pid }) == 0)
        {
            throw new UserError("Kalemsiz protokol yürürlüğe alınamaz.");
        }
        c.Db.Tx(() =>
        {
            c.Db.Exec("UPDATE protocols SET state = 'arsiv' WHERE code = @code AND state = 'yururlukte'", new { code = p.S("code") });
            c.Db.Exec("UPDATE protocols SET state = 'yururlukte', valid_from = @vf, activated_by = @u, activated_at = @t WHERE id = @id",
                new { vf, u = c.User!.Id, t = Clock.Now(), id = pid });
            Audit.Log(c, "protocol_activate", "protocol", pid, null, new Data { ["state"] = "taslak" }, new Data { ["state"] = "yururlukte", ["yururluk"] = validFrom, ["surum"] = p.I("version_no") },
                "Önceki sürüm arşive alındı; mevcut öğrenciler kabul edildikleri sürümde kalır.");
        });
    }

    /// <summary>Öğrenciyi başka bir protokol sürümüne bağlar (ör. yönetim kurulu kararıyla geçiş)</summary>
    public static void ChangeStudentProtocol(IAppCtx c, long studentId, long protocolId, string reason)
    {
        StudentService.RequireReason(reason);
        var p = Find(c, protocolId) ?? throw new UserError("Protokol bulunamadı.");
        if (p.S("state") == "taslak")
        {
            throw new UserError("Taslak protokole öğrenci bağlanamaz.");
        }
        var old = c.Db.Scalar("SELECT protocol_id FROM students WHERE id = @id", new { id = studentId });
        c.Db.Tx(() =>
        {
            c.Db.Exec("UPDATE students SET protocol_id = @pid WHERE id = @id", new { pid = protocolId, id = studentId });
            // eski sürüm yuva atamaları geçersiz olur; yeniden yerleştirilir
            c.Db.Exec("UPDATE student_courses SET protocol_item_id = NULL WHERE student_id = @sid AND protocol_item_id IS NOT NULL", new { sid = studentId });
            SyncStudent(c, studentId);
            Audit.Log(c, "protocol_student_change", "student", studentId, studentId, new Data { ["protokol"] = old }, new Data { ["protokol"] = protocolId, ["surum"] = p.I("version_no") }, reason);
        });
    }
}

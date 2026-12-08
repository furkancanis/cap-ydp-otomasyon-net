using CapYdp.Web;
using Microsoft.AspNetCore.Mvc;

namespace CapYdp.Controllers;

/// <summary>Sürümlü ders protokolleri (yürürlükteki sürüm değiştirilemez; değişiklik yeni taslak sürümle yapılır)</summary>
public sealed class ProtocolController : AppController
{
    [HttpGet("/koordinator/protokoller"), Roles("koordinator", "bolum_baskani")]
    public IActionResult Index()
    {
        ViewBag.Rows = C.Db.All(@"SELECT p.*, (SELECT COUNT(*) FROM students s WHERE s.protocol_id = p.id) AS students,
                                         (SELECT COUNT(*) FROM protocol_items i WHERE i.protocol_id = p.id AND i.state = 'aktif') AS items
                                  FROM protocols p ORDER BY p.code, p.version_no DESC");
        Title("Ders Protokolleri");
        return View("~/Views/Coord/Protocols.cshtml");
    }

    [HttpGet("/koordinator/protokol/{id:long}"), Roles("koordinator", "bolum_baskani")]
    public IActionResult Detail(long id)
    {
        var p = ProtocolService.Find(C, id);
        if (p == null)
        {
            return Err(404, "Protokol bulunamadı.");
        }
        ViewBag.P = p;
        ViewBag.Items = ProtocolService.Items(C, id, true);
        ViewBag.Footnotes = ProtocolService.Footnotes(C, id);
        ViewBag.Students = C.Db.Count("SELECT COUNT(*) FROM students WHERE protocol_id = @id", new { id });
        ViewBag.Catalog = C.Db.All("SELECT code, name, ects, semester FROM courses WHERE is_active = 1 ORDER BY code");
        ViewBag.Logs = C.Db.All("SELECT * FROM audit_log WHERE entity_type = 'protocol' AND entity_id = @id ORDER BY id DESC LIMIT 100", new { id });
        Title(p.S("code") + " — sürüm " + p.I("version_no"));
        return View("~/Views/Coord/Protocol.cshtml");
    }

    private static string To(long id) => "/koordinator/protokol/" + id;

    [HttpPost("/koordinator/protokol/{id:long}/yeni-surum"), Roles("koordinator")]
    public IActionResult NewVersion(long id) => ActTo(() => To(ProtocolService.NewVersion(C, id, In("reason", 1000))), "Yeni taslak sürüm oluşturuldu. Kalemleri düzenleyip yürürlüğe alabilirsiniz.");

    [HttpPost("/koordinator/protokol/{id:long}/kalem"), Roles("koordinator")]
    public IActionResult SaveItem(long id) => Act(() => ProtocolService.SaveItem(C, id, InLong("item_id"), In("item_type", 10), In("course_code", 20), In("slot_label", 150),
        In("semester", 2), In("ects", 6), In("footnote_no", 3)), "Protokol kalemi kaydedildi.", To(id));

    [HttpPost("/koordinator/protokol/{id:long}/kalem/{iid:long}/cikar"), Roles("koordinator")]
    public IActionResult RemoveItem(long id, long iid) => Act(() => ProtocolService.RemoveItem(C, id, iid, In("reason", 500)), "Kalem taslaktan çıkarıldı.", To(id));

    [HttpPost("/koordinator/protokol/{id:long}/yururluk"), Roles("koordinator")]
    public IActionResult Activate(long id) => Act(() => ProtocolService.Activate(C, id, In("valid_from", 10)),
        "Sürüm yürürlüğe alındı. Yeni kabul edilen ÇAP öğrencileri bu sürüme bağlanır; mevcut öğrenciler kendi sürümlerinde kalır.", To(id));
}

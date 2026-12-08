using CapYdp.Web;
using Microsoft.AspNetCore.Mvc;

namespace CapYdp.Controllers;

/// <summary>Yazdırılabilir formlar. Öğrenci yalnızca kendi formlarını, koordinatör ve bölüm başkanı tüm öğrencilerinkini görür.</summary>
public sealed class FormsController : AppController
{
    private IActionResult Show(Func<FormModel> build, string view)
    {
        try
        {
            var m = build();
            Title(m.Title);
            return View("~/Views/Forms/" + view + ".cshtml", m);
        }
        catch (UserError e)
        {
            return Err(404, e.Message);
        }
    }

    private long Sid => C.User?.StudentId ?? 0;

    // ---- Öğrenci (yalnızca kendi kaydı; kimlik oturumdan alınır) ----
    [HttpGet("/ogrenci/form/protokol"), Roles("ogrenci")]
    public IActionResult MyProtocol() => Show(() => FormService.Protocol(C, Sid, "/ogrenci/dersler", "/ogrenci/form"), "Protocol");

    [HttpGet("/ogrenci/form/ders-kayit"), Roles("ogrenci")]
    public IActionResult MyCourseReg() => Show(() => FormService.CourseRegistration(C, Sid, InLong("donem"), "/ogrenci/dersler", "/ogrenci/form"), "CourseReg");

    [HttpGet("/ogrenci/form/muafiyet"), Roles("ogrenci")]
    public IActionResult MyExemption() => Show(() => FormService.Exemption(C, Sid, (int?)InLong("dipnot"), "/ogrenci/belgeler", "/ogrenci/form"), "Exemption");

    // ---- Koordinatör / bölüm başkanı ----
    [HttpGet("/koordinator/ogrenci/{id:long}/form/protokol"), Roles("koordinator", "bolum_baskani")]
    public IActionResult Protocol(long id) => Show(() => FormService.Protocol(C, id, "/koordinator/ogrenci/" + id + "?tab=protokol", "/koordinator/ogrenci/" + id + "/form"), "Protocol");

    [HttpGet("/koordinator/ogrenci/{id:long}/form/ders-kayit"), Roles("koordinator", "bolum_baskani")]
    public IActionResult CourseReg(long id) => Show(() => FormService.CourseRegistration(C, id, InLong("donem"), "/koordinator/ogrenci/" + id + "?tab=dersler", "/koordinator/ogrenci/" + id + "/form"), "CourseReg");

    [HttpGet("/koordinator/ogrenci/{id:long}/form/muafiyet"), Roles("koordinator", "bolum_baskani")]
    public IActionResult Exemption(long id) => Show(() => FormService.Exemption(C, id, (int?)InLong("dipnot"), "/koordinator/ogrenci/" + id + "?tab=protokol", "/koordinator/ogrenci/" + id + "/form"), "Exemption");

    [HttpGet("/koordinator/karar/{id:long}/tutanak"), Roles("koordinator", "bolum_baskani")]
    public IActionResult Decision(long id) => Show(() =>
    {
        var sid = C.Db.Count("SELECT student_id FROM decisions WHERE id = @id", new { id });
        return FormService.Decision(C, id, "/koordinator/ogrenci/" + sid + "?tab=kararlar");
    }, "Decision");
}

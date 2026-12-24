using System.Security.Claims;
using System.Text.Json;
using Intibak.Web.Data;
using Intibak.Web.Domain;

namespace Intibak.Web.Services;

public sealed record DenetimAktoru(string? Id, string Ad, string Rol)
{
    public static DenetimAktoru Oturum(ClaimsPrincipal kullanici) => new(
        kullanici.FindFirstValue(ClaimTypes.NameIdentifier),
        kullanici.Identity?.Name ?? "",
        string.Join(",", kullanici.FindAll(ClaimTypes.Role).Select(r => r.Value)));

    public static DenetimAktoru Konsol() => new(null, Environment.UserDomainName + "\\" + Environment.UserName, "Konsol");
}

public interface IDenetimKaydi
{
    Task YazAsync(IslemTuru tur, DenetimAktoru aktor, object ayrinti, int? basvuruId = null);
}

public sealed class DenetimKaydi(IntibakDbContext db, TimeProvider zaman) : IDenetimKaydi
{
    public async Task YazAsync(IslemTuru tur, DenetimAktoru aktor, object ayrinti, int? basvuruId = null)
    {
        db.IslemKayitlari.Add(new IslemKaydi
        {
            Zaman = zaman.GetUtcNow().UtcDateTime,
            KullaniciId = aktor.Id,
            KullaniciAdi = aktor.Ad.Length <= 256 ? aktor.Ad : aktor.Ad[..256],
            Rol = aktor.Rol.Length <= 64 ? aktor.Rol : aktor.Rol[..64],
            Tur = tur,
            BasvuruId = basvuruId,
            Ayrinti = JsonSerializer.Serialize(ayrinti),
        });
        await db.SaveChangesAsync();
    }
}

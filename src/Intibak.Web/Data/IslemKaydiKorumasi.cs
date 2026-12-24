using Intibak.Web.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Intibak.Web.Data;

/// <summary>
/// İşlem kaydının uygulama düzeyindeki korunması (B6 kararı 23): kayıt yalnızca eklenir. Değiştirilmiş veya silinmek üzere
/// işaretlenmiş bir kayıt varsa <c>SaveChanges</c> veritabanına gitmeden hata verir. Veritabanındaki tetikleyiciler aynı
/// kuralı, EF dışından gelen değişikliklere karşı da uygular.
/// </summary>
public static class IslemKaydiKorumasi
{
    public static void Denetle(ChangeTracker izleyici)
    {
        if (izleyici.Entries<IslemKaydi>().Any(e => e.State is EntityState.Modified or EntityState.Deleted))
        {
            throw new InvalidOperationException("İşlem kaydı değiştirilemez ve silinemez.");
        }
    }
}

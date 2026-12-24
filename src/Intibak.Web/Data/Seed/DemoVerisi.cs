using System.Text;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace Intibak.Web.Data.Seed;

public static class DemoVerisi
{
    public static async Task HazirlaAsync(IServiceProvider services)
    {
        await using var kapsam = services.CreateAsyncScope();
        var servisler = kapsam.ServiceProvider;
        var db = servisler.GetRequiredService<IntibakDbContext>();
        await db.Database.MigrateAsync();

        var kullanicilar = servisler.GetRequiredService<UserManager<Kullanici>>();
        var ogrenci = await HesapAsync(kullanicilar, "990000001", "Örnek Sunum Öğrencisi", Roller.Ogrenci,
            "ogrenci@ogrenci.example.test");
        await HesapAsync(kullanicilar, "99001", "Örnek Komisyon Üyesi", Roller.KomisyonUyesi);

        if (!await db.KaydaUygunOgrenciler.AnyAsync(x => x.OgrenciNo == "990000002"))
            db.KaydaUygunOgrenciler.Add(new()
            {
                OgrenciNo = "990000002",
                AdSoyad = "Örnek Yeni Öğrenci",
                Eposta = "kayit@ogrenci.example.test",
            });

        if (!await db.OgrenciProfilleri.AnyAsync(p => p.KullaniciId == ogrenci.Id))
            db.OgrenciProfilleri.Add(new()
            {
                KullaniciId = ogrenci.Id,
                CepTelefonu = "5551234567",
                GirisTuru = GirisTuru.Yks,
                GirisYili = 2024,
                OgretimTuru = OgretimTuru.Normal,
                GuncellenmeZamani = DateTime.UtcNow,
            });

        if (!await db.Mufredatlar.AnyAsync(m => m.Gecerli))
        {
            var dil = await db.OgretimDilleri.SingleOrDefaultAsync(d => d.Ad == "Türkçe")
                ?? new OgretimDili { Ad = "Türkçe" };
            db.Mufredatlar.Add(new Mufredat
            {
                Ad = "Sentetik Sunum Müfredatı",
                Gecerli = true,
                ProgramAkts = 240m,
                OlusturulmaZamani = DateTime.UtcNow,
                Dersler =
                [
                    new Ders
                    {
                        Kod = "DM101", Ad = "Programlamaya Giriş", Yariyil = 1, Kredi = 3m, Akts = 5m,
                        OgretimDili = dil, Tur = DersTuru.Zorunlu, TeorikSaat = 2, UygulamaSaat = 1, Sira = 1,
                    },
                ],
            });
        }

        await db.SaveChangesAsync();

        var basvurular = servisler.GetRequiredService<BasvuruServisi>();
        if (await basvurular.OgrencininBasvurusuAsync(ogrenci.Id) is not null) return;
        var basvuru = await basvurular.TaslakAcAsync(ogrenci.Id);
        await basvurular.KayitBilgileriniKaydetAsync(basvuru, "Örnek Üniversite", "Teknoloji Fakültesi / Bilgisayar Mühendisliği");
        var belgeler = servisler.GetRequiredService<BelgeServisi>();
        await BelgeAsync(belgeler, basvuru, BelgeTuru.Transkript, "ornek-transkript.pdf", "Ornek transkript");
        await BelgeAsync(belgeler, basvuru, BelgeTuru.DersIcerigi, "ornek-ders-icerigi.pdf", "Ornek ders icerigi");
        var icerik = await db.Belgeler.SingleAsync(b => b.BasvuruId == basvuru.Id && b.Tur == BelgeTuru.DersIcerigi);
        var dersler = servisler.GetRequiredService<DersServisi>();
        HataVarsa(await dersler.EkleAsync(basvuru,
            new DersBilgisi("OR101", "Programlama Temelleri", 3m, 5m, HarfNotu.BB, false, icerik.Id, 3)));
        await basvurular.TalebiKaydetAsync(basvuru, MuafiyetTalebiTuru.TumUygunDersler, null, []);
        var hatalar = await basvurular.GonderAsync(basvuru);
        if (hatalar.Count > 0) HataVarsa(string.Join(" ", hatalar));
    }

    private static async Task<Kullanici> HesapAsync(UserManager<Kullanici> kullanicilar, string no, string ad, string rol,
        string? eposta = null)
    {
        if (await kullanicilar.FindByNameAsync(no) is { } mevcut) return mevcut;
        var kullanici = new Kullanici { UserName = no, AdSoyad = ad, Email = eposta, EmailConfirmed = eposta is not null };
        Denetle(await kullanicilar.CreateAsync(kullanici, "Demo-Sunum-2026!"));
        Denetle(await kullanicilar.AddToRoleAsync(kullanici, rol));
        return kullanici;
    }

    private static void Denetle(IdentityResult sonuc)
    {
        if (!sonuc.Succeeded) HataVarsa(string.Join(" ", sonuc.Errors.Select(x => x.Description)));
    }

    private static void HataVarsa(string? hata)
    {
        if (hata is not null) throw new InvalidOperationException($"Demo verisi hazırlanamadı. {hata}");
    }

    private static async Task BelgeAsync(BelgeServisi servis, MuafiyetBasvurusu basvuru, BelgeTuru tur, string ad, string baslik)
    {
        var metin = $"BT /F1 18 Tf 60 760 Td ({baslik}) Tj 0 -28 Td /F1 12 Tf (Sentetik sunum verisi - resmi belge degildir.) Tj 0 -24 Td (OR101 Programlama Temelleri - 5 AKTS - BB) Tj ET";
        var nesneler = new[]
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
            $"<< /Length {metin.Length} >>\nstream\n{metin}\nendstream",
        };
        var pdf = new StringBuilder("%PDF-1.4\n");
        var konumlar = new List<int>();
        for (var i = 0; i < nesneler.Length; i++)
        {
            konumlar.Add(pdf.Length);
            pdf.Append($"{i + 1} 0 obj\n{nesneler[i]}\nendobj\n");
        }
        var xref = pdf.Length;
        pdf.Append($"xref\n0 {nesneler.Length + 1}\n0000000000 65535 f \n");
        foreach (var konum in konumlar) pdf.Append($"{konum:0000000000} 00000 n \n");
        pdf.Append($"trailer\n<< /Size {nesneler.Length + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        var veri = Encoding.ASCII.GetBytes(pdf.ToString());
        HataVarsa(await servis.YukleAsync(basvuru, tur, ad, veri.Length, () => new MemoryStream(veri, writable: false)));
    }
}

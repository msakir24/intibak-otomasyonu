using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;
using Intibak.Web.Controllers;
using Intibak.Web.Data;
using Intibak.Web.Data.Seed;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Belgeler;
using Intibak.Web.Services.Hesap;
using Intibak.Web.Services.Komisyon;
using Intibak.Web.Services.MufredatAktarimi;
using Intibak.Web.Services.Panel;
using Intibak.Web.Services.Yayin;
using Intibak.Web.Services.YazOkulu;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);
var demo = builder.Environment.IsEnvironment(DemoOrtam.Ad);
if (demo)
{
    builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, DemoOrtam.Port));
    builder.Configuration["Belgeler:Klasor"] = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "IntibakDemo", "Belgeler");
    builder.Configuration["Hesap:OgrenciEpostaAlanAdi"] = "ogrenci.example.test";
}

// Yayın ortamı ayarları (AŞ8), hepsi yapılandırmadan; ayrıntı ve gerekçe Services/Yayin/ altındaki sınıflarda.
// - ForwardedHeaders: yalnızca bilinen vekil/ağ listesi doluysa etkin (boşsa ara katman eklenmez).
// - Data Protection: anahtar klasörü verilmişse kalıcı saklanır; Production'da zorunludur (aşağıda denetlenir).
// - HSTS süresi: Hsts:MaxAgeGun (varsayılan 30 gün).
var vekilAyarlari = VekilAyarlari.Oku(builder.Configuration);
if (vekilAyarlari is not null) builder.Services.Configure<ForwardedHeadersOptions>(vekilAyarlari.Uygula);
builder.Services.AddIntibakVeriKoruma(builder.Configuration);
builder.Services.AddHsts(options => HstsAyarlari.Uygula(options, builder.Configuration));

// Her POST'ta anti-forgery (CSRF) belirteci denetlenir; tek tek [ValidateAntiForgeryToken] unutulsa da korunur.
builder.Services.AddControllersWithViews(options =>
{
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());

    // Model bağlama hataları (ör. sayı alanına metin) varsayılan olarak İngilizcedir.
    var iletiler = options.ModelBindingMessageProvider;
    iletiler.SetValueMustBeANumberAccessor(alan => $"{alan} alanına bir sayı girin.");
    iletiler.SetAttemptedValueIsInvalidAccessor((deger, alan) => $"'{deger}' değeri {alan} için geçerli değil.");
    iletiler.SetUnknownValueIsInvalidAccessor(alan => $"{alan} için girilen değer geçerli değil.");
    iletiler.SetValueIsInvalidAccessor(deger => $"'{deger}' değeri geçerli değil.");
    iletiler.SetValueMustNotBeNullAccessor(alan => $"{alan} boş bırakılamaz.");
    iletiler.SetMissingBindRequiredValueAccessor(alan => $"{alan} boş bırakılamaz.");
});

// Bağlantı dizesi kaynak kodda değil, yapılandırmadadır (geliştirmede User Secrets).
// Kayıt sırasında bağlantı açılmaz; ilk sorguda açılır.
var baglantiDizesi = demo ? DemoOrtam.Baglanti : builder.Configuration.GetConnectionString("IntibakOtomasyonu");
if (string.IsNullOrWhiteSpace(baglantiDizesi))
{
    throw new InvalidOperationException(
        "'IntibakOtomasyonu' bağlantı dizesi bulunamadı. Geliştirmede User Secrets içinde " +
        "'ConnectionStrings:IntibakOtomasyonu' anahtarını tanımlayın.");
}
builder.Services.AddDbContext<IntibakDbContext>(options => options.UseSqlServer(baglantiDizesi));

// Kimlik: ASP.NET Core Identity, aynı veritabanında. Parolalar Identity'nin parola özetiyle (PBKDF2) saklanır.
// Önceden açılan yerel hesaplar numara ile giriş yapmaya devam eder.
builder.Services
    .AddIdentity<Kullanici, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = false;
        options.SignIn.RequireConfirmedAccount = false;
        options.Password.RequiredLength = 10;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddEntityFrameworkStores<IntibakDbContext>()
    .AddClaimsPrincipalFactory<KullaniciTalepFabrikasi>()
    .AddDefaultTokenProviders();
builder.Services.Configure<DataProtectionTokenProviderOptions>(options => options.TokenLifespan = TimeSpan.FromHours(1));

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = demo ? "Intibak.Demo.Oturum" : "Intibak.Oturum";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    // Geliştirme profili http üzerinden çalışır; diğer ortamlarda çerez yalnızca HTTPS ile gönderilir.
    options.Cookie.SecurePolicy = builder.Environment.IsDevelopment() || demo
        ? CookieSecurePolicy.SameAsRequest
        : CookieSecurePolicy.Always;
    options.ExpireTimeSpan = TimeSpan.FromMinutes(30);
    options.SlidingExpiration = true;
    options.LoginPath = "/Hesap/Giris";
    options.LogoutPath = "/Hesap/Cikis";
    options.AccessDeniedPath = "/Hesap/ErisimEngellendi";
});

// Rol değişikliği veya hesap kilidi açık oturumlara en geç bu aralıkta yansır (Identity varsayılanı 30 dakika).
builder.Services.Configure<SecurityStampValidatorOptions>(options => options.ValidationInterval = TimeSpan.FromMinutes(5));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(HesapController.GirisHizPolitikasi, context =>
        RateLimitPartition.GetSlidingWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "adres-yok",
            _ => new SlidingWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                SegmentsPerWindow = 6,
                QueueLimit = 0,
            }));
    options.AddPolicy(OgrenciKayitServisi.HizPolitikasi, context =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "adres-yok",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    options.AddPolicy(SifreYenilemeServisi.HizPolitikasi, context =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "adres-yok",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    options.AddPolicy(ParolaDegistirmeServisi.HizPolitikasi, context =>
        RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "adres-yok",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
    options.OnRejected = async (context, iptal) =>
    {
        var yanit = context.HttpContext.Response;
        yanit.Headers.CacheControl = "no-store";
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var bekleme))
            yanit.Headers.RetryAfter = Math.Max(1, Math.Ceiling(bekleme.TotalSeconds)).ToString(CultureInfo.InvariantCulture);

        await yanit.WriteAsync("Çok fazla istek gönderildi. Lütfen biraz bekleyip yeniden deneyin.", iptal);
    };
});

builder.Services.AddAuthorizationBuilder().PolitikalariEkle();
builder.Services.AddSingleton<IAuthorizationHandler, KayitYetkiIsleyicisi>();

builder.Services.AddSingleton<TimeProvider>(new TurkiyeSaatiSaglayici());
builder.Services.AddScoped<OgrenciProfiliServisi>();
builder.Services.AddScoped<OgrenciListesiServisi>();
builder.Services.AddScoped<OgrenciKayitServisi>();
builder.Services.AddScoped<SifreYenilemeServisi>();
builder.Services.AddScoped<Intibak.Web.Services.IMufredatYonetimiServisi, Intibak.Web.Services.MufredatYonetimiServisi>();
builder.Services.AddScoped<Intibak.Web.Services.IMufredatEtkinlestirmeServisi, Intibak.Web.Services.MufredatEtkinlestirmeServisi>();
builder.Services.Configure<HesapPostaAyarlari>(builder.Configuration.GetSection("Hesap:Smtp"));
if (demo)
{
    builder.Services.AddSingleton<DemoPostaKutusu>();
    builder.Services.AddSingleton<IHesapPostasi>(s => s.GetRequiredService<DemoPostaKutusu>());
}
else
{
    // Gönderim arka planda yapılır (istek SMTP'yi beklemez) ve aynı adrese kısa sürede tekrar gönderilmez.
    builder.Services.AddSingleton<SmtpHesapPostasi>();
    builder.Services.AddSingleton(s => new KuyrukluHesapPostasi(s.GetRequiredService<SmtpHesapPostasi>(),
        s.GetRequiredService<TimeProvider>(), s.GetRequiredService<ILogger<KuyrukluHesapPostasi>>()));
    builder.Services.AddSingleton<IHesapPostasi>(s => s.GetRequiredService<KuyrukluHesapPostasi>());
    builder.Services.AddHostedService(s => s.GetRequiredService<KuyrukluHesapPostasi>());
}
builder.Services.AddScoped<BasvuruServisi>();
builder.Services.AddScoped<OgrenciAdinaBasvuruServisi>();
builder.Services.Configure<BelgeDeposuSecenekleri>(builder.Configuration.GetSection("Belgeler"));
builder.Services.AddSingleton<IBelgeDeposu, DiskBelgeDeposu>();
builder.Services.AddSingleton<IBelgeKontrolu, MetinBelgeKontrolu>();
builder.Services.AddScoped<BelgeServisi>();
builder.Services.AddScoped<DersServisi>();
builder.Services.AddScoped<YazismaServisi>();
builder.Services.AddScoped<BelgeAyarlariServisi>();
builder.Services.AddScoped<KomisyonIslemi>();
builder.Services.AddScoped<IDenetimKaydi, DenetimKaydi>();
builder.Services.AddScoped<KomisyonDegerlendirmeServisi>();
builder.Services.AddScoped<MufredatKaydedici>();
builder.Services.AddScoped<IMufredatKaydedici>(s => s.GetRequiredService<MufredatKaydedici>());
builder.Services.AddSingleton<MufredatOnizlemeDeposu>();
builder.Services.AddScoped<MufredatIceAktarmaServisi>();
builder.Services.AddScoped<IcerikKaydedici>();
builder.Services.AddScoped<IHesapIslemi, EfHesapIslemi>();
builder.Services.AddScoped<PersonelHesapServisi>();
builder.Services.AddScoped<ParolaDegistirmeServisi>();
builder.Services.AddScoped<IBasvuruPaneliVerisi, EfBasvuruPaneliVerisi>();
builder.Services.Configure<IsGunuTakvimiAyarlari>(builder.Configuration.GetSection("IsGunuTakvimi"));
builder.Services.AddScoped<BasvuruSureTakibi>();
builder.Services.AddScoped<MufredatServisi>();
// Yaz okulu modülü (AŞ7): YazOkulu:Etkin kapalıyken servisler kurulamaz ve modülün uç noktaları 404 döner.
builder.Services.AddYazOkulu();
// Kurum içinde çalışan model (AŞ9): ilk kullanımda yüklenir; dosyası yoksa uygulama çalışır, karşılaştırma hesaplanmaz.
builder.Services.AddSingleton<Intibak.Web.Services.YapayZeka.IMetinGomucu, Intibak.Web.Services.YapayZeka.OnnxMetinGomucu>();
builder.Services.AddSingleton<Intibak.Web.Services.YapayZeka.IcerikKarsilastirmaServisi>();

var app = builder.Build();

if (demo)
{
    app.Use(async (context, next) =>
    {
        if (!DemoOrtam.IstekYerelMi(context))
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }
        await next(context);
    });
    await DemoVerisi.HazirlaAsync(app.Services);
}

if (args is [OgrenciListesiKomutu.Ad, ..])
{
    Environment.ExitCode = await OgrenciListesiKomutu.CalistirAsync(app.Services, args[1..]);
    return;
}

// Yönetim komutu: `dotnet run --project src/Intibak.Web -- mufredat-aktar <klasör> [--deneme]`. Web sunucusu başlamaz;
// müfredat CSV dosyaları doğrulanır, (deneme değilse) tek transaction'da kaydedilir ve veritabanından denetlenir.
if (args is ["mufredat-aktar", var mufredatKlasoru, ..])
{
    Environment.ExitCode = await MufredatAktarimKomutu.CalistirAsync(app.Services, mufredatKlasoru, deneme: args.Contains("--deneme"));
    return;
}

// `dotnet run --project src/Intibak.Web -- mufredat-icerik-aktar <müfredat klasörü> [--deneme | --geri-alma-denemesi]`:
// ders içeriği anlık görüntüsünü (Icerik/*.csv) doğrular ve yalnızca içerik alanlarını tek transaction'da yazar.
if (args is ["mufredat-icerik-aktar", var icerikKlasoru, ..])
{
    var mod = args.Contains("--deneme") ? IcerikAktarimModu.Deneme
        : args.Contains("--geri-alma-denemesi") ? IcerikAktarimModu.GeriAlmaDenemesi
        : IcerikAktarimModu.Kaydet;
    Environment.ExitCode = await IcerikAktarimKomutu.CalistirAsync(app.Services, icerikKlasoru, mod);
    return;
}

// Açık yönetim işlemi: `dotnet run --project src/Intibak.Web -- mufredat-etkinlestir <kimlik> <program AKTS>`.
// Önce denetler; yalnızca kimlik ve AKTS açıkça verilince müfredat ile ProgramAkts aynı işlemde etkinleşir.
if (args is ["mufredat-etkinlestir", var mufredatKimligi, var programAkts] &&
    int.TryParse(mufredatKimligi, NumberStyles.None, CultureInfo.InvariantCulture, out var etkinlestirId) &&
    decimal.TryParse(programAkts, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var etkinlestirAkts))
{
    Environment.ExitCode = await MufredatAktiflestirmeKomutu.CalistirAsync(app.Services, etkinlestirId, etkinlestirAkts);
    return;
}

if (args.Length > 0 && args[0] == "mufredat-etkinlestir")
{
    Console.Error.WriteLine("Kullanım: mufredat-etkinlestir <müfredat kimliği> <program AKTS> (AKTS nokta ile, ör. 240 veya 240.5)");
    Environment.ExitCode = 2;
    return;
}

// `dotnet run --project src/Intibak.Web -- personel-hesap ekle <personel no> "<ad soyad>" <rol>` veya
// `... personel-hesap rol <personel no> <rol>`: personel hesabı oluşturur ya da rolünü değiştirir. Parola görünmeden sorulur.
if (args is [PersonelHesapKomutu.Ad, ..])
{
    Environment.ExitCode = await PersonelHesapKomutu.CalistirAsync(app.Services, args[1..], PersonelHesapKomutu.KonsoldanParolaOku);
    return;
}

// `dotnet run --project src/Intibak.Web -- ilk-sistem-yoneticisi <kullanıcı no> "<ad soyad>"`: temiz kurulumda ilk sistem
// yöneticisini oluşturur. Yalnızca sistemde hiç sistem yöneticisi yokken çalışır; parola görünmeden iki kez sorulur.
if (args is [IlkSistemYoneticisiKomutu.Ad, ..])
{
    Environment.ExitCode = await IlkSistemYoneticisiKomutu.CalistirAsync(app.Services, args[1..], PersonelHesapKomutu.KonsoldanParolaOku);
    return;
}

// Production'da AllowedHosts ve Data Protection anahtar klasörü gerçek değerlerle tanımlı olmalı; değilse açılmaz.
// Yönetim komutlarından sonra denetlenir: komutlar web sunucusu başlatmaz ve bu ayarlara gerek duymaz.
UretimOnKosullari.Zorunlu(app.Configuration, app.Environment);

// Vekil arkasındaysa gerçek istemci adresi ve https şeması, hız sınırı / HTTPS yönlendirme / HSTS'den önce okunur.
if (vekilAyarlari is not null) app.UseForwardedHeaders();

// Hata sayfaları dahil her yanıta güvenlik başlıkları (CSP, nosniff, çerçeveleme yasağı) eklenir.
app.UseGuvenlikBasliklari();

// PDF/Excel/CSV indirmeleri (kişisel veri) tarayıcı ve vekil önbelleğine girmesin: Cache-Control: no-store.
app.UseIndirmeOnbellegiKapali();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    if (!demo) app.UseHsts();
}

// Tarih, sayı ve sıralama biçimleri her yerde Türkçe olsun.
var turkce = new CultureInfo("tr-TR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(turkce),
    SupportedCultures = [turkce],
    SupportedUICultures = [turkce]
});

if (!demo) app.UseHttpsRedirection();

// Gövdesiz 4xx/5xx yanıtlar (bulunamadı, geçersiz istek, geçersiz form belirteci) sade Türkçe sayfayla döner; durum kodu
// değişmez, yönlendirme yapılmaz. Yeniden yürütme isteğin yöntemini (POST) korur; HomeController buna göre hazırdır.
app.UseStatusCodePagesWithReExecute("/Home/Durum");
app.UseRouting();
app.UseRateLimiter();

app.UseAuthentication();
app.UseAuthorization();

// Statik dosyalar (CSS, yazı tipi, logo) giriş ekranında da gerekir; varsayılan "oturum açmış olmalı" politikası
// bunlara uygulanmaz. Kişisel veri statik dosya olarak sunulmaz.
app.MapStaticAssets().AllowAnonymous();

app.MapControllerRoute(
    name: "areas",
    pattern: "{area:exists}/{controller=AnaSayfa}/{action=Index}/{id?}")
    .WithStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Hesap}/{action=Giris}/{id?}")
    .WithStaticAssets();

if (app.Environment.IsDevelopment())
{
    await GelistirmeHesaplari.OlusturAsync(app.Services, app.Configuration, app.Logger);
}

app.Run();

// Entegrasyon testleri (WebApplicationFactory) için.
public partial class Program;

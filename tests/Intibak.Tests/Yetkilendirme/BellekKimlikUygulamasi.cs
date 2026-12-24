using System.Collections.Concurrent;
using Intibak.Tests.Panel;
using Intibak.Web.Domain;
using Intibak.Web.Services;
using Intibak.Web.Services.Panel;
using Intibak.Web.Services.Yetkilendirme;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Intibak.Tests.Yetkilendirme;

/// <summary>
/// Gerçek uygulama (Identity, çerez, politikalar, controller'lar), yalnızca kullanıcı ve rol deposu bellekte. SQL Server'a
/// bağlanmaz. Gerçek giriş akışını, personel hesap servisini ve bölüm panelini uçtan uca sınamak içindir; panel verisi
/// de bellektedir (<see cref="BellekPanelVerisi"/>). Günlükler toplanır.
/// </summary>
public sealed class BellekKimlikUygulamasi : WebApplicationFactory<Program>
{
    public BellekKimlikDeposu Depo { get; } = new();
    public GunlukToplayici Gunlukler { get; } = new();
    public BellekPanelVerisi Panel { get; } = new();

    /// <summary>Yazılan denetim kayıtları (işlem türü, aktör ve JSON ayrıntı); veritabanına yazılmaz.</summary>
    public BellekDenetimKaydi Denetim { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:IntibakOtomasyonu", "Server=veritabani-yok.invalid;Database=Yok;Connect Timeout=1");
        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IUserStore<Kullanici>>(Depo);
            services.AddSingleton<IRoleStore<IdentityRole>>(Depo);
            services.AddSingleton<IHesapIslemi>(Depo);
            services.AddSingleton<IDenetimKaydi>(Denetim);
            services.AddSingleton<IBasvuruPaneliVerisi>(Panel);
            services.AddLogging(b => b.AddProvider(Gunlukler));
        });
    }

    public sealed record DenetimGirdisi(IslemTuru Tur, DenetimAktoru Aktor, string AyrintiJson);

    public sealed class BellekDenetimKaydi : IDenetimKaydi
    {
        private readonly ConcurrentQueue<DenetimGirdisi> _girdiler = new();

        public IReadOnlyCollection<DenetimGirdisi> Girdiler => _girdiler;

        public Task YazAsync(IslemTuru tur, DenetimAktoru aktor, object ayrinti, int? basvuruId = null)
        {
            _girdiler.Enqueue(new DenetimGirdisi(tur, aktor, System.Text.Json.JsonSerializer.Serialize(ayrinti)));
            return Task.CompletedTask;
        }
    }

    /// <summary>Testte kullanılan sentetik parola (Identity'nin parola kurallarına uyar; gerçek bir parola değildir).</summary>
    public const string TestParolasi = "Sentetik-Parola-2026!";

    /// <summary>Oturum çerezi taşıyan istemci (Testing ortamında çerez yalnızca HTTPS'te gönderilir).</summary>
    public HttpClient CerezliIstemci() => CreateClient(new WebApplicationFactoryClientOptions
    {
        AllowAutoRedirect = false,
        BaseAddress = new Uri("https://localhost"),
    });

    /// <summary>Gerçek giriş formuyla (anti-forgery belirteciyle) oturum açar.</summary>
    public static async Task<HttpResponseMessage> GirisYapAsync(HttpClient istemci, string no, string parola = TestParolasi)
    {
        var html = await istemci.GetStringAsync("/Hesap/Giris", TestContext.Current.CancellationToken);
        var belirtec = System.Text.RegularExpressions.Regex.Match(html, "name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"").Groups[1].Value;
        return await istemci.PostAsync("/Hesap/Giris", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["KullaniciNo"] = no,
            ["Sifre"] = parola,
            ["__RequestVerificationToken"] = System.Net.WebUtility.HtmlDecode(belirtec),
        }), TestContext.Current.CancellationToken);
    }

    public async Task<Kullanici> HesapOlusturAsync(string kullaniciAdi, string? rol, string parola = TestParolasi)
    {
        using var kapsam = Services.CreateScope();
        var kullanicilar = kapsam.ServiceProvider.GetRequiredService<UserManager<Kullanici>>();
        var kullanici = new Kullanici { UserName = kullaniciAdi, AdSoyad = $"Test {kullaniciAdi}" };
        Assert.True((await kullanicilar.CreateAsync(kullanici, parola)).Succeeded);
        if (rol is not null) Assert.True((await kullanicilar.AddToRoleAsync(kullanici, rol)).Succeeded);
        return kullanici;
    }
}

/// <summary>Bellekte kullanıcı ve rol deposu; hesap işlemi başarısızsa anlık görüntüye geri döner.</summary>
public sealed class BellekKimlikDeposu :
    IUserPasswordStore<Kullanici>, IUserRoleStore<Kullanici>, IUserSecurityStampStore<Kullanici>, IUserLockoutStore<Kullanici>,
    IRoleStore<IdentityRole>, IHesapIslemi
{
    private sealed record Kayit(Kullanici Kullanici, HashSet<string> Roller);

    private readonly object _kilit = new();
    private Dictionary<string, Kayit> _kayitlar = new();

    public IReadOnlyList<string> RoldekiKullanicilar(string rol)
    {
        lock (_kilit) return _kayitlar.Values.Where(k => k.Roller.Contains(rol)).Select(k => k.Kullanici.UserName!).ToList();
    }

    public bool Var(string kullaniciAdi)
    {
        lock (_kilit) return _kayitlar.Values.Any(k => k.Kullanici.UserName == kullaniciAdi);
    }

    /// <summary>Kullanıcı adının Identity kimliği; hesap yoksa <c>null</c>.</summary>
    public string? KimlikBul(string kullaniciAdi)
    {
        lock (_kilit) return _kayitlar.Values.FirstOrDefault(k => k.Kullanici.UserName == kullaniciAdi)?.Kullanici.Id;
    }

    /// <summary>Hesabın rolleri (sıralı); hesap yoksa boş.</summary>
    public IReadOnlyList<string> RolleriOku(string kullaniciAdi)
    {
        lock (_kilit) return _kayitlar.Values.FirstOrDefault(k => k.Kullanici.UserName == kullaniciAdi)?.Roller.Order().ToList() ?? [];
    }

    public async Task<bool> CalistirAsync(Func<Task<bool>> islem)
    {
        Dictionary<string, Kayit> anlik;
        lock (_kilit) anlik = _kayitlar.ToDictionary(x => x.Key, x => x.Value with { Roller = [.. x.Value.Roller] });
        if (await islem()) return true;
        lock (_kilit) _kayitlar = anlik;
        return false;
    }

    // ---- Kullanıcı ----

    public Task<IdentityResult> CreateAsync(Kullanici user, CancellationToken c)
    {
        lock (_kilit)
        {
            if (_kayitlar.Values.Any(k => k.Kullanici.NormalizedUserName == user.NormalizedUserName))
                return Task.FromResult(IdentityResult.Failed(new IdentityError { Code = "DuplicateUserName" }));
            _kayitlar[user.Id] = new Kayit(user, []);
        }
        return Task.FromResult(IdentityResult.Success);
    }

    public Task<IdentityResult> UpdateAsync(Kullanici user, CancellationToken c) => Task.FromResult(IdentityResult.Success);

    public Task<IdentityResult> DeleteAsync(Kullanici user, CancellationToken c)
    {
        lock (_kilit) _kayitlar.Remove(user.Id);
        return Task.FromResult(IdentityResult.Success);
    }

    public Task<Kullanici?> FindByIdAsync(string userId, CancellationToken c)
    {
        lock (_kilit) return Task.FromResult(_kayitlar.TryGetValue(userId, out var k) ? k.Kullanici : null);
    }

    public Task<Kullanici?> FindByNameAsync(string normalizedUserName, CancellationToken c)
    {
        lock (_kilit) return Task.FromResult(_kayitlar.Values.FirstOrDefault(k => k.Kullanici.NormalizedUserName == normalizedUserName)?.Kullanici);
    }

    public Task<string> GetUserIdAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.Id);
    public Task<string?> GetUserNameAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.UserName);
    public Task SetUserNameAsync(Kullanici user, string? userName, CancellationToken c) { user.UserName = userName; return Task.CompletedTask; }
    public Task<string?> GetNormalizedUserNameAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.NormalizedUserName);
    public Task SetNormalizedUserNameAsync(Kullanici user, string? normalizedName, CancellationToken c) { user.NormalizedUserName = normalizedName; return Task.CompletedTask; }

    public Task SetPasswordHashAsync(Kullanici user, string? passwordHash, CancellationToken c) { user.PasswordHash = passwordHash; return Task.CompletedTask; }
    public Task<string?> GetPasswordHashAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.PasswordHash);
    public Task<bool> HasPasswordAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.PasswordHash is not null);

    public Task SetSecurityStampAsync(Kullanici user, string stamp, CancellationToken c) { user.SecurityStamp = stamp; return Task.CompletedTask; }
    public Task<string?> GetSecurityStampAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.SecurityStamp);

    // ---- Kilit (üretimdeki EF deposu gibi nesne üzerinde tutulur; yeni hesapta LockoutEnabled = true) ----

    public Task<DateTimeOffset?> GetLockoutEndDateAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.LockoutEnd);
    public Task SetLockoutEndDateAsync(Kullanici user, DateTimeOffset? lockoutEnd, CancellationToken c) { user.LockoutEnd = lockoutEnd; return Task.CompletedTask; }
    public Task<int> IncrementAccessFailedCountAsync(Kullanici user, CancellationToken c) => Task.FromResult(++user.AccessFailedCount);
    public Task ResetAccessFailedCountAsync(Kullanici user, CancellationToken c) { user.AccessFailedCount = 0; return Task.CompletedTask; }
    public Task<int> GetAccessFailedCountAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.AccessFailedCount);
    public Task<bool> GetLockoutEnabledAsync(Kullanici user, CancellationToken c) => Task.FromResult(user.LockoutEnabled);
    public Task SetLockoutEnabledAsync(Kullanici user, bool enabled, CancellationToken c) { user.LockoutEnabled = enabled; return Task.CompletedTask; }

    // ---- Kullanıcı rolleri (rol adları normalleştirilmiş gelir) ----

    private static string RolAdi(string normalized) => Roller.Tumu.Single(r => r.ToUpperInvariant() == normalized);

    public Task AddToRoleAsync(Kullanici user, string roleName, CancellationToken c)
    {
        lock (_kilit) _kayitlar[user.Id].Roller.Add(RolAdi(roleName));
        return Task.CompletedTask;
    }

    public Task RemoveFromRoleAsync(Kullanici user, string roleName, CancellationToken c)
    {
        lock (_kilit) _kayitlar[user.Id].Roller.Remove(RolAdi(roleName));
        return Task.CompletedTask;
    }

    public Task<IList<string>> GetRolesAsync(Kullanici user, CancellationToken c)
    {
        lock (_kilit) return Task.FromResult<IList<string>>(_kayitlar.TryGetValue(user.Id, out var k) ? k.Roller.ToList() : []);
    }

    public Task<bool> IsInRoleAsync(Kullanici user, string roleName, CancellationToken c)
    {
        lock (_kilit) return Task.FromResult(_kayitlar.TryGetValue(user.Id, out var k) && k.Roller.Contains(RolAdi(roleName)));
    }

    public Task<IList<Kullanici>> GetUsersInRoleAsync(string roleName, CancellationToken c)
    {
        lock (_kilit) return Task.FromResult<IList<Kullanici>>(_kayitlar.Values.Where(k => k.Roller.Contains(RolAdi(roleName))).Select(k => k.Kullanici).ToList());
    }

    // ---- Roller (sabit; veritabanındaki tohum verisiyle aynı adlar) ----

    private static IdentityRole Rol(string ad) => new(ad) { Id = ad, NormalizedName = ad.ToUpperInvariant() };

    Task<IdentityRole?> IRoleStore<IdentityRole>.FindByNameAsync(string normalizedRoleName, CancellationToken c) =>
        Task.FromResult(Roller.Tumu.Where(r => r.ToUpperInvariant() == normalizedRoleName).Select(Rol).FirstOrDefault());
    Task<IdentityRole?> IRoleStore<IdentityRole>.FindByIdAsync(string roleId, CancellationToken c) =>
        Task.FromResult(Roller.Tumu.Where(r => r == roleId).Select(Rol).FirstOrDefault());
    Task<IdentityResult> IRoleStore<IdentityRole>.CreateAsync(IdentityRole role, CancellationToken c) => throw new NotSupportedException();
    Task<IdentityResult> IRoleStore<IdentityRole>.UpdateAsync(IdentityRole role, CancellationToken c) => throw new NotSupportedException();
    Task<IdentityResult> IRoleStore<IdentityRole>.DeleteAsync(IdentityRole role, CancellationToken c) => throw new NotSupportedException();
    Task<string> IRoleStore<IdentityRole>.GetRoleIdAsync(IdentityRole role, CancellationToken c) => Task.FromResult(role.Id);
    Task<string?> IRoleStore<IdentityRole>.GetRoleNameAsync(IdentityRole role, CancellationToken c) => Task.FromResult(role.Name);
    Task IRoleStore<IdentityRole>.SetRoleNameAsync(IdentityRole role, string? roleName, CancellationToken c) => throw new NotSupportedException();
    Task<string?> IRoleStore<IdentityRole>.GetNormalizedRoleNameAsync(IdentityRole role, CancellationToken c) => Task.FromResult(role.NormalizedName);
    Task IRoleStore<IdentityRole>.SetNormalizedRoleNameAsync(IdentityRole role, string? normalizedName, CancellationToken c) { role.NormalizedName = normalizedName; return Task.CompletedTask; }

    public void Dispose() { }
}

/// <summary>Uygulamanın bütün günlük iletilerini biçimlenmiş hâlleriyle toplar.</summary>
public sealed class GunlukToplayici : ILoggerProvider
{
    private readonly ConcurrentQueue<string> _iletiler = new();
    public IReadOnlyCollection<string> Iletiler => _iletiler;

    public ILogger CreateLogger(string categoryName) => new Gunluk(_iletiler);
    public void Dispose() { }

    private sealed class Gunluk(ConcurrentQueue<string> iletiler) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            iletiler.Enqueue(formatter(state, exception) + (exception is null ? "" : " " + exception));
    }
}

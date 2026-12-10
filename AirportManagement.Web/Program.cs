using AirportManagement.API;
using AirportManagement.Infrastructure;
using AirportManagement.Web.Services;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

// BİRLEŞİK BARINDIRMA: Tek siteye izin veren barındırmada (ör. ücretsiz plan) API, web sitesiyle aynı
// süreçte /api altında çalışır. Web sayfaları yine API'ye HTTP ile (ApiClient) konuşur; mimari değişmez.
var combinedApi = builder.Configuration.GetValue<bool>("Hosting:CombinedApi");
// HTTPS henüz açılmamış barındırmada geçici olarak http ile çalışabilmek için (varsayılan: HTTPS zorunlu)
var requireHttps = builder.Configuration.GetValue("Hosting:RequireHttps", true);

// MVC: Controller + View
var mvc = builder.Services.AddControllersWithViews();
if (combinedApi)
{
    builder.Services.AddAirportApiServices(builder.Configuration);
    mvc.AddAirportApiControllers();
    // Oturum çerezlerinin şifreleme anahtarları uygulama yeniden başlasa da korunur (yoksa herkes çıkış yapmış olur)
    builder.Services.AddDataProtection()
        .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "keys")))
        .SetApplicationName("AirportManagement");
}

// API istemcisi: Web veritabanına bağlanmaz, her şeyi API'den alır
var apiBase = builder.Configuration["ApiSettings:BaseUrl"] ?? "https://localhost:7001/";
builder.Services.AddHttpContextAccessor();
builder.Services.AddHttpClient<ApiClient>(c =>
{
    c.BaseAddress = new Uri(apiBase.EndsWith('/') ? apiBase : apiBase + "/");
    c.Timeout = TimeSpan.FromSeconds(30);
})
.ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new HttpClientHandler();
    // Yalnızca geliştirmede: localhost geliştirme sertifikası güvenilir değilse de API'ye bağlanabilsin
    if (builder.Environment.IsDevelopment())
        handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    return handler;
});

// Oturum: API'den alınan JWT, şifreli ve HttpOnly bir çerezde saklanır (tarayıcı JavaScript'i okuyamaz)
// Birleşik modda: /api istekleri JWT, sayfalar çerez ile doğrulanır ("smart" şema yönlendirir)
var auth = builder.Services.AddAuthentication(combinedApi ? "smart" : CookieAuthenticationDefaults.AuthenticationScheme);
auth.AddCookie(o =>
    {
        o.LoginPath = "/account/login";
        o.AccessDeniedPath = "/account/denied";
        o.Cookie.Name = "ams.auth";
        o.Cookie.HttpOnly = true;
        o.Cookie.SameSite = SameSiteMode.Lax;
        o.Cookie.SecurePolicy = requireHttps ? CookieSecurePolicy.Always : CookieSecurePolicy.SameAsRequest;
        o.SlidingExpiration = false;
        // Yönetim paneline giriş yapmadan gelen kullanıcı yolcu girişine değil, yönetim girişine yönlendirilir
        o.Events.OnRedirectToLogin = ctx =>
        {
            var path = ctx.Request.Path;
            if (path.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase))
                ctx.RedirectUri = "/yonetim/giris?returnUrl=" + Uri.EscapeDataString(path + ctx.Request.QueryString);
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
    });
if (combinedApi)
{
    auth.AddAirportJwt(builder.Configuration);
    auth.AddPolicyScheme("smart", "Çerez veya JWT", o => o.ForwardDefaultSelector = ctx =>
        ctx.IsApiRequest() ? JwtBearerDefaults.AuthenticationScheme : CookieAuthenticationDefaults.AuthenticationScheme);
}
builder.Services.AddAuthorization();

// Ziyaret kaydı için arka plan istemcisi (sayfa yanıtını bekletmez)
builder.Services.AddHttpClient("api-bg", c => { c.BaseAddress = new Uri(apiBase.EndsWith('/') ? apiBase : apiBase + "/"); c.Timeout = TimeSpan.FromSeconds(10); })
.ConfigurePrimaryHttpMessageHandler(() =>
{
    var handler = new HttpClientHandler();
    if (builder.Environment.IsDevelopment())
        handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    return handler;
});

var app = builder.Build();

// Birleşik modda veritabanı (migration + başlangıç verisi) web sitesi açılırken hazırlanır
if (combinedApi && app.Configuration.GetValue("Database:MigrateOnStartup", true))
    await app.Services.InitializeDatabaseAsync();

// Sayfa hataları HTML hata sayfasına, API hataları JSON'a (ExceptionHandlingMiddleware) gider
if (!app.Environment.IsDevelopment())
{
    app.UseWhen(c => !c.IsApiRequest(), b => b.UseExceptionHandler("/home/error"));
    if (requireHttps) app.UseHsts();
}
app.UseWhen(c => !c.IsApiRequest(), b => b.UseStatusCodePagesWithReExecute("/home/status/{0}"));
if (combinedApi)
    app.UseWhen(c => c.IsApiRequest(), b => b.UseAirportApiErrorsAndCulture(app.Configuration));

if (requireHttps) app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
if (combinedApi) app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

// "Kim girdi?" — her tarayıcı oturumu için (30 dk) bir ziyaret kaydı API'ye gönderilir; yöneticiye bildirim gider.
// KVKK: IP adresi API'de yalnızca özetlenerek (hash) saklanır.
app.UseVisitTracking();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
if (combinedApi)
{
    app.MapControllers();              // /api/... uç noktaları
    app.MapHealthChecks("/health");
}

app.Run();

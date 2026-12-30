using System.Globalization;
using Microsoft.AspNetCore.DataProtection;
using Treinbaan;
using Treinbaan.Baan;
using Treinbaan.Components;
using Treinbaan.Z21;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("nl-NL");

var builder = WebApplication.CreateBuilder(args);
// Opmaak en scripts uit Treinbaan.Kern en het framework ook vinden bij 'dotnet run'.
builder.WebHost.UseStaticWebAssets();
builder.Services.AddRazorComponents().AddInteractiveServerComponents();
var map = Path.Combine(builder.Environment.ContentRootPath, builder.Configuration["Opslag:Map"] ?? "data");
// Sleutels bij de instellingen bewaren, zodat open pagina's blijven werken na een nieuwe container.
builder.Services.AddDataProtection().SetApplicationName("Seinhuis").PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(map, "sleutels")));
builder.Services.AddTreinbaan(new AppOmgeving(map, Mobiel: false));
builder.Services.AddHostedService(s => s.GetRequiredService<Z21Client>());
builder.Services.AddHostedService(s => s.GetRequiredService<DemoBaan>());
builder.Services.AddHostedService(s => s.GetRequiredService<Rijder>());
builder.Services.AddHostedService(s => s.GetRequiredService<Dienstregeling>());

var app = builder.Build();
// De browser vraagt steeds of een bestand nieuwer is; anders blijft na een nieuwe versie de oude 3D staan.
app.UseStaticFiles(new StaticFileOptions { OnPrepareResponse = c => c.Context.Response.Headers.CacheControl = "no-cache" });
app.UseAntiforgery();
app.MapGet("/health", (Z21Client z) => Results.Ok(new { status = "ok", z21 = z.Verbonden }));
app.MapRazorComponents<App>().AddAdditionalAssemblies(typeof(Routes).Assembly).AddInteractiveServerRenderMode();
app.Run();

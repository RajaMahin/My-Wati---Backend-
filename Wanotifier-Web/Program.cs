using Wanotifier_Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();

// All API calls go from this server to the backend (no browser CORS involved).
var backendUrl = builder.Configuration["Backend:BaseUrl"] ?? "http://localhost:5207/";
builder.Services.AddHttpClient<BackendApi>(c =>
{
    c.BaseAddress = new Uri(backendUrl.EndsWith('/') ? backendUrl : backendUrl + "/");
    c.Timeout = TimeSpan.FromSeconds(60);
});

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Tenants/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseStaticFiles();
app.UseRouting();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Tenants}/{action=Index}/{id?}");

app.Run();

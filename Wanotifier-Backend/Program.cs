using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Wanotifier_Backend.Data;
using Wanotifier_Backend.Options;
using Wanotifier_Backend.Services;
using Wanotifier_Backend.Webhooks;
using Wanotifier_Backend.WhatsApp;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------- Configuration
// Secrets (AppSecret, DevAccount:AccessToken) come from User Secrets in Development:
//   dotnet user-secrets set "WhatsApp:AppSecret" "..."
builder.Services.Configure<WhatsAppOptions>(builder.Configuration.GetSection(WhatsAppOptions.SectionName));

// ---------------------------------------------------------------- Database (SQL Server)
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(builder.Configuration.GetConnectionString("Default")));

// ---------------------------------------------------------------- Encryption for stored tokens
// Keys live in ./keys locally. In production use a shared, persistent store (Azure Blob + Key Vault, DB, etc.).
builder.Services.AddDataProtection()
    .SetApplicationName("Wanotifier")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "keys")));
builder.Services.AddSingleton<ISecretProtector, SecretProtector>();

// ---------------------------------------------------------------- WhatsApp Cloud API
builder.Services.AddHttpClient<WhatsAppCloudClient>(c => c.Timeout = TimeSpan.FromSeconds(30));

// ---------------------------------------------------------------- App services
builder.Services.AddScoped<AccountResolver>();
builder.Services.AddScoped<TemplateService>();
builder.Services.AddScoped<OnboardingService>();

builder.Services.AddSingleton<WebhookQueue>();
builder.Services.AddHostedService<WebhookProcessor>();

builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddProblemDetails();

// ---------------------------------------------------------------- Web
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var frontendOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(o => o.AddPolicy("frontend", p =>
    p.WithOrigins(frontendOrigins).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

// Apply EF Core migrations automatically in Development (creates the database on first run).
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Not redirecting to HTTPS in Development so the dev tunnel / Meta webhooks can reach plain http locally.
if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
}

app.UseCors("frontend");
app.UseAuthorization();
app.MapControllers();

app.Run();

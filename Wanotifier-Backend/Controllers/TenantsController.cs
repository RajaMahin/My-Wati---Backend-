using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Wanotifier_Backend.Contracts;
using Wanotifier_Backend.Data;
using Wanotifier_Backend.Data.Entities;

namespace Wanotifier_Backend.Controllers;

// NOTE: no authentication yet. Before going live, add login (e.g. ASP.NET Identity + JWT)
// and take the tenant from the signed-in user instead of the URL.
[ApiController]
[Route("api/tenants")]
public class TenantsController : ControllerBase
{
    private readonly AppDbContext _db;

    public TenantsController(AppDbContext db) => _db = db;

    [HttpGet]
    public async Task<List<TenantDto>> List(CancellationToken ct)
    {
        var tenants = await _db.Tenants.AsNoTracking()
            .Include(t => t.WhatsAppAccounts).ThenInclude(a => a.PhoneNumbers)
            .OrderBy(t => t.CreatedAtUtc).ToListAsync(ct);
        return tenants.Select(ToDto).ToList();
    }

    [HttpGet("{tenantId:guid}")]
    public async Task<ActionResult<TenantDto>> Get(Guid tenantId, CancellationToken ct)
    {
        var tenant = await _db.Tenants.AsNoTracking()
            .Include(t => t.WhatsAppAccounts).ThenInclude(a => a.PhoneNumbers)
            .FirstOrDefaultAsync(t => t.Id == tenantId, ct);
        return tenant is null ? NotFound() : ToDto(tenant);
    }

    [HttpPost]
    public async Task<ActionResult<TenantDto>> Create(CreateTenantRequest req, CancellationToken ct)
    {
        var tenant = new Tenant { Name = req.Name.Trim() };
        _db.Tenants.Add(tenant);
        await _db.SaveChangesAsync(ct);
        return CreatedAtAction(nameof(Get), new { tenantId = tenant.Id }, ToDto(tenant));
    }

    internal static TenantDto ToDto(Tenant t) => new(
        t.Id, t.Name, t.CreatedAtUtc,
        t.WhatsAppAccounts.Select(a => new WhatsAppAccountDto(
            a.Id, a.WabaId, a.Name, a.Source.ToString(), a.WebhooksSubscribed, a.CreatedAtUtc,
            a.PhoneNumbers.Select(p => new PhoneNumberDto(
                p.Id, p.PhoneNumberId, p.DisplayPhoneNumber, p.VerifiedName, p.QualityRating, p.IsRegistered)).ToList()
        )).ToList());
}

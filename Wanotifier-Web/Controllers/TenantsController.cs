using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Wanotifier_Web.Models;
using Wanotifier_Web.Services;

namespace Wanotifier_Web.Controllers;

public class TenantsController : Controller
{
    private readonly BackendApi _api;

    public TenantsController(BackendApi api) => _api = api;

    // GET /  and  /Tenants
    public async Task<IActionResult> Index()
    {
        var res = await _api.GetTenantsAsync();
        return View(new TenantsIndexViewModel
        {
            Tenants = res.Data ?? new(),
            LoadError = res.Ok ? null : ApiErrorViewModel.From(res)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            TempData["Error"] = "Enter a tenant name.";
            return RedirectToAction(nameof(Index));
        }

        var res = await _api.CreateTenantAsync(name);
        if (res.Ok) TempData["Success"] = $"Tenant \"{res.Data!.Name}\" created.";
        else TempData["Error"] = res.Error;
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Attach the test WABA from the backend's User Secrets to a new or existing tenant.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConnectDev(Guid? tenantId, string? tenantName)
    {
        var res = await _api.ConnectDevAccountAsync(new ConnectDevAccountRequest
        {
            TenantId = tenantId,
            TenantName = tenantId is null ? (string.IsNullOrWhiteSpace(tenantName) ? "My Test Business" : tenantName) : null
        });

        if (!res.Ok)
        {
            var extra = res.Errors.Where(e => res.Error?.Contains(e) != true).ToList();
            TempData["Error"] = res.Error + (extra.Count > 0 ? " — " + string.Join("; ", extra) : "");
            return tenantId is null ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id = tenantId });
        }

        var steps = string.Join(" | ", res.Data!.Steps.Select(s => $"{(s.Success ? "✔" : "✘")} {s.Step}{(s.Error is null ? "" : ": " + s.Error)}"));
        TempData["Success"] = $"Test account connected (WABA {res.Data.WabaId}). {steps}";
        return RedirectToAction(nameof(Details), new { id = res.Data.TenantId });
    }

    // GET /Tenants/Details/{id}
    public async Task<IActionResult> Details(Guid id)
    {
        var res = await _api.GetTenantAsync(id);
        if (!res.Ok)
        {
            TempData["Error"] = res.Error;
            return RedirectToAction(nameof(Index));
        }
        return View(res.Data);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
        => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

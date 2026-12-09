using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Wanotifier_Web.Models;
using Wanotifier_Web.Services;

namespace Wanotifier_Web.Controllers;

[Route("Tenants/{tenantId:guid}/Templates")]
public class TemplatesController : Controller
{
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true };
    private readonly BackendApi _api;

    public TemplatesController(BackendApi api) => _api = api;

    // GET /Tenants/{tenantId}/Templates?accountId=&status=
    [HttpGet("")]
    public async Task<IActionResult> Index(Guid tenantId, Guid? accountId, string? status)
    {
        var tenant = await _api.GetTenantAsync(tenantId);
        if (!tenant.Ok)
        {
            TempData["Error"] = tenant.Error;
            return RedirectToAction("Index", "Tenants");
        }

        var templates = await _api.GetTemplatesAsync(tenantId, accountId, status);
        return View(new TemplatesIndexViewModel
        {
            Tenant = tenant.Data!,
            Templates = templates.Data ?? new(),
            AccountId = accountId,
            Status = status,
            LoadError = templates.Ok ? null : ApiErrorViewModel.From(templates)
        });
    }

    [HttpPost("Sync"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Sync(Guid tenantId, Guid accountId)
    {
        var res = await _api.SyncTemplatesAsync(tenantId, accountId);
        if (res.Ok) TempData["Success"] = $"Synced from Meta: {res.Data!.Added} added, {res.Data.Updated} updated, {res.Data.Removed} removed ({res.Data.Total} total).";
        else TempData["Error"] = res.Error;
        return RedirectToAction(nameof(Index), new { tenantId, accountId });
    }

    [HttpPost("{templateId:guid}/Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid tenantId, Guid templateId)
    {
        var res = await _api.DeleteTemplateAsync(tenantId, templateId);
        if (res.Ok) TempData["Success"] = "Template deleted on Meta and locally.";
        else TempData["Error"] = res.Error;
        return RedirectToAction(nameof(Index), new { tenantId });
    }

    // ---------------------------------------------------------------- Create / validate

    [HttpGet("Create")]
    public async Task<IActionResult> Create(Guid tenantId, Guid? accountId)
    {
        var form = new TemplateFormViewModel { TenantId = tenantId };
        if (!await LoadTenantAsync(form)) return RedirectToAction("Index", "Tenants");
        form.WhatsAppAccountId = accountId ?? form.Tenant!.WhatsAppAccounts.FirstOrDefault()?.Id ?? Guid.Empty;
        form.PadButtons();
        return View(form);
    }

    /// <summary>One form, two buttons: submitAction = "validate" (dry run) or "create" (submit to Meta).</summary>
    [HttpPost("Create"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Guid tenantId, TemplateFormViewModel form, string submitAction)
    {
        form.TenantId = tenantId;
        if (!await LoadTenantAsync(form)) return RedirectToAction("Index", "Tenants");
        form.PadButtons();

        if (!ModelState.IsValid) return View(form);

        var request = form.ToRequest();

        if (submitAction == "validate")
        {
            var v = await _api.ValidateTemplateAsync(tenantId, request);
            if (v.Ok)
            {
                form.Validation = v.Data;
                if (v.Data!.Payload is { } p && p.ValueKind != JsonValueKind.Null)
                    form.PayloadJson = JsonSerializer.Serialize(p, Pretty);
            }
            else form.ApiError = ApiErrorViewModel.From(v);
            return View(form);
        }

        var res = await _api.CreateTemplateAsync(tenantId, request);
        if (!res.Ok)
        {
            form.ApiError = ApiErrorViewModel.From(res);
            return View(form);
        }

        TempData["Success"] = $"Template \"{res.Data!.Name}\" submitted to Meta. Status: {res.Data.Status}. Click Sync later to refresh the status.";
        return RedirectToAction(nameof(Index), new { tenantId, accountId = form.WhatsAppAccountId });
    }

    // ---------------------------------------------------------------- Send test

    [HttpGet("{templateId:guid}/SendTest")]
    public async Task<IActionResult> SendTest(Guid tenantId, Guid templateId)
    {
        var vm = new SendTestViewModel { TenantId = tenantId, TemplateId = templateId };
        if (!await LoadTemplateAsync(vm)) return RedirectToAction(nameof(Index), new { tenantId });
        return View(vm);
    }

    [HttpPost("{templateId:guid}/SendTest"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SendTest(Guid tenantId, Guid templateId, SendTestViewModel vm)
    {
        vm.TenantId = tenantId;
        vm.TemplateId = templateId;
        if (!await LoadTemplateAsync(vm)) return RedirectToAction(nameof(Index), new { tenantId });
        if (!ModelState.IsValid) return View(vm);

        var res = await _api.SendTestTemplateAsync(tenantId, templateId, new SendTestTemplateRequest
        {
            To = vm.To,
            FromPhoneNumberId = vm.FromPhoneNumberId,
            BodyParameters = TemplateFormViewModel.SplitLines(vm.BodyParameters),
            HeaderTextParameter = NullIfEmpty(vm.HeaderTextParameter),
            HeaderMediaUrl = NullIfEmpty(vm.HeaderMediaUrl),
            UrlButtonParameter = NullIfEmpty(vm.UrlButtonParameter)
        });

        if (res.Ok) vm.Result = res.Data;
        else vm.ApiError = ApiErrorViewModel.From(res);
        return View(vm);
    }

    // ---------------------------------------------------------------- Helpers

    private async Task<bool> LoadTenantAsync(TemplateFormViewModel form)
    {
        var tenant = await _api.GetTenantAsync(form.TenantId);
        if (!tenant.Ok) { TempData["Error"] = tenant.Error; return false; }
        form.Tenant = tenant.Data;
        return true;
    }

    private async Task<bool> LoadTemplateAsync(SendTestViewModel vm)
    {
        var template = await _api.GetTemplateAsync(vm.TenantId, vm.TemplateId);
        if (!template.Ok) { TempData["Error"] = template.Error; return false; }
        vm.Template = template.Data;
        vm.ComponentsJson = JsonSerializer.Serialize(template.Data!.Components, Pretty);

        var tenant = await _api.GetTenantAsync(vm.TenantId);
        vm.Account = tenant.Data?.WhatsAppAccounts.FirstOrDefault(a => a.Id == template.Data.WhatsAppAccountId);
        return true;
    }

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}

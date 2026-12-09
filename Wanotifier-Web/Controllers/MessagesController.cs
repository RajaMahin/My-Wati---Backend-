using Microsoft.AspNetCore.Mvc;
using Wanotifier_Web.Models;
using Wanotifier_Web.Services;

namespace Wanotifier_Web.Controllers;

[Route("Tenants/{tenantId:guid}/Messages")]
public class MessagesController : Controller
{
    private readonly BackendApi _api;

    public MessagesController(BackendApi api) => _api = api;

    [HttpGet("SendText")]
    public async Task<IActionResult> SendText(Guid tenantId, Guid? accountId)
    {
        var vm = new SendTextViewModel { TenantId = tenantId };
        if (!await LoadTenantAsync(vm)) return RedirectToAction("Index", "Tenants");
        vm.WhatsAppAccountId = accountId ?? vm.Tenant!.WhatsAppAccounts.FirstOrDefault()?.Id ?? Guid.Empty;
        return View(vm);
    }

    [HttpPost("SendText"), ValidateAntiForgeryToken]
    public async Task<IActionResult> SendText(Guid tenantId, SendTextViewModel vm)
    {
        vm.TenantId = tenantId;
        if (!await LoadTenantAsync(vm)) return RedirectToAction("Index", "Tenants");
        if (!ModelState.IsValid) return View(vm);

        var res = await _api.SendTextAsync(tenantId, new SendTextRequest
        {
            WhatsAppAccountId = vm.WhatsAppAccountId,
            FromPhoneNumberId = vm.FromPhoneNumberId,
            To = vm.To,
            Text = vm.Text
        });

        if (res.Ok) vm.Result = res.Data;
        else vm.ApiError = ApiErrorViewModel.From(res);
        return View(vm);
    }

    private async Task<bool> LoadTenantAsync(SendTextViewModel vm)
    {
        var tenant = await _api.GetTenantAsync(vm.TenantId);
        if (!tenant.Ok) { TempData["Error"] = tenant.Error; return false; }
        vm.Tenant = tenant.Data;
        return true;
    }
}

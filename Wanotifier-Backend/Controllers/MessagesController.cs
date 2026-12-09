using Microsoft.AspNetCore.Mvc;
using Wanotifier_Backend.Contracts;
using Wanotifier_Backend.Services;
using Wanotifier_Backend.WhatsApp;

namespace Wanotifier_Backend.Controllers;

[ApiController]
[Route("api/tenants/{tenantId:guid}/messages")]
public class MessagesController : ControllerBase
{
    private readonly AccountResolver _accounts;
    private readonly WhatsAppCloudClient _wa;

    public MessagesController(AccountResolver accounts, WhatsAppCloudClient wa)
    {
        _accounts = accounts;
        _wa = wa;
    }

    /// <summary>Send a plain text reply. Only works within 24 hours of the customer's last message.</summary>
    [HttpPost("text")]
    public async Task<SendMessageResultDto> SendText(Guid tenantId, SendTextRequest req, CancellationToken ct)
    {
        var (account, token) = await _accounts.GetAsync(tenantId, req.WhatsAppAccountId, ct);
        var from = req.FromPhoneNumberId is null
            ? account.PhoneNumbers.OrderByDescending(p => p.IsRegistered).FirstOrDefault()
            : account.PhoneNumbers.FirstOrDefault(p => p.Id == req.FromPhoneNumberId);
        if (from is null) throw new ValidationFailedException("This WhatsApp account has no phone number to send from.");

        var to = new string(req.To.Where(char.IsDigit).ToArray());
        var res = await _wa.SendTextMessageAsync(from.PhoneNumberId, to, req.Text, token, ct);
        var msg = res.Messages.FirstOrDefault();
        return new SendMessageResultDto(msg?.Id, res.Contacts.FirstOrDefault()?.WaId, msg?.MessageStatus);
    }
}

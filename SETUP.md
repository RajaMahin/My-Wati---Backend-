# Wanotifier backend – local setup

## 1. Store your secrets (never in code)
Run in the folder that contains `Wanotifier-Backend.csproj`:

```
dotnet user-secrets set "WhatsApp:AppId" "<App ID from App settings > Basic>"
dotnet user-secrets set "WhatsApp:AppSecret" "<App secret from App settings > Basic>"
dotnet user-secrets set "WhatsApp:DevAccount:WabaId" "<WhatsApp Business Account ID from API Setup>"
dotnet user-secrets set "WhatsApp:DevAccount:PhoneNumberId" "<Phone number ID from API Setup>"
dotnet user-secrets set "WhatsApp:DevAccount:AccessToken" "<system user permanent token>"
```
(Visual Studio: right-click the project > Manage User Secrets, and paste the same keys as JSON.)
Later, for Embedded Signup: `dotnet user-secrets set "WhatsApp:EmbeddedSignupConfigId" "<config id>"`

## 2. Create the database (SQL Server LocalDB, comes with Visual Studio)
```
dotnet tool install --global dotnet-ef
dotnet ef migrations add InitialCreate
```
The app applies migrations automatically when it starts in Development.
(Or in Visual Studio's Package Manager Console: `Add-Migration InitialCreate`.)
To use another SQL Server, change `ConnectionStrings:Default` in appsettings.json.

## 3. Run + tunnel
- Run the `http` profile (http://localhost:5207, Swagger at /swagger).
- Visual Studio Dev Tunnel (persistent, public) or `ngrok http 5207`.
- Meta App Dashboard > WhatsApp > Configuration > Webhook:
  - Callback URL: `https://<tunnel>/webhooks`
  - Verify token: `hello_my_wati_Mahin` (from appsettings.Development.json)
  - Subscribe fields: `messages`, `message_template_status_update`,
    `template_category_update`, `message_template_quality_update`

## 4. Try it
Open `Wanotifier-Backend.http` and run the requests top to bottom:
connect test account > sync templates > validate > create > send-test.

### Sample template with variables (paste into Swagger > POST /templates)
```json
{
  "whatsAppAccountId": "<accountId>",
  "name": "order_confirmation_1",
  "language": "en_US",
  "category": "UTILITY",
  "header": { "format": "TEXT", "text": "Order {{1}} confirmed", "example": "#1042" },
  "body": {
    "text": "Hi {{1}}, thanks for your order! Your total is {{2}} and it will arrive by {{3}}.",
    "examples": [ "Ali", "Rs 2,500", "Friday" ]
  },
  "footer": { "text": "Reply STOP to opt out" },
  "buttons": [
    { "type": "URL", "text": "Track order", "url": "https://example.com/track/{{1}}", "example": "1042" },
    { "type": "QUICK_REPLY", "text": "Talk to us" }
  ]
}
```
Send it later with send-test: `"bodyParameters": ["Ali","Rs 2,500","Friday"], "headerTextParameter": "#1042", "urlButtonParameter": "1042"`.

## Endpoints
| Method | Route | Purpose |
|---|---|---|
| GET/POST | /webhooks | Meta verification + events (signature-checked) |
| GET/POST | /api/tenants | Tenants with their WhatsApp accounts & numbers |
| POST | /api/onboarding/dev/connect-test-account | Attach your test WABA (Development only) |
| GET | /api/onboarding/embedded-signup/config | App ID + config ID for the frontend |
| POST | /api/onboarding/embedded-signup/complete | Code exchange > subscribe webhooks > register number |
| GET/POST | /api/tenants/{id}/templates | List / create (submit for review) |
| POST | /api/tenants/{id}/templates/validate | Check against Meta rules without submitting |
| POST | /api/tenants/{id}/templates/sync | Pull templates + statuses from Meta |
| DELETE | /api/tenants/{id}/templates/{templateId} | Delete on Meta and locally |
| POST | /api/tenants/{id}/templates/{templateId}/send-test | Send an approved template |
| POST | /api/tenants/{id}/messages/text | Free text reply (24h window only) |

## Not done yet
- Authentication: the tenant is taken from the URL. Add login before going live.
- Media header upload (Resumable Upload API) – media headers accept a handle for now.
- Bulk and scheduled messaging.

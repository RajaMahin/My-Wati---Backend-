using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Wanotifier_Backend.Contracts;

namespace Wanotifier_Backend.Services;

/// <summary>
/// Validates a Template Studio request against Meta's rules and builds the
/// JSON payload for POST /{waba_id}/message_templates.
/// Catching problems here means fewer rejections from Meta.
/// </summary>
public static partial class TemplatePayloadBuilder
{
    public const int BodyMaxLength = 1024;
    public const int HeaderTextMaxLength = 60;
    public const int FooterMaxLength = 60;
    public const int ButtonTextMaxLength = 25;
    public const int MaxButtons = 10;

    private static readonly HashSet<string> Categories = new(StringComparer.OrdinalIgnoreCase) { "MARKETING", "UTILITY" };
    private static readonly HashSet<string> HeaderFormats = new(StringComparer.OrdinalIgnoreCase) { "TEXT", "IMAGE", "VIDEO", "DOCUMENT", "LOCATION" };

    [GeneratedRegex(@"^[a-z0-9_]+$")] private static partial Regex NameRegex();
    [GeneratedRegex(@"\{\{\s*(\d+)\s*\}\}")] private static partial Regex PositionalVarRegex();
    [GeneratedRegex(@"\{\{(.*?)\}\}")] private static partial Regex AnyVarRegex();
    [GeneratedRegex(@"\}\}\s*\{\{")] private static partial Regex AdjacentVarsRegex();
    [GeneratedRegex(@"^\+[1-9]\d{6,14}$")] private static partial Regex PhoneRegex();

    public static List<string> Validate(CreateTemplateRequest r)
    {
        var errors = new List<string>();

        // ---- name / language / category
        if (string.IsNullOrWhiteSpace(r.Name) || !NameRegex().IsMatch(r.Name))
            errors.Add("Name may only contain lowercase letters, digits and underscores (e.g. order_update_1).");
        if (string.IsNullOrWhiteSpace(r.Language))
            errors.Add("Language is required (e.g. en_US).");
        if (!Categories.Contains(r.Category ?? ""))
            errors.Add("Category must be MARKETING or UTILITY.");

        // ---- header
        if (r.Header is not null)
        {
            var fmt = r.Header.Format?.ToUpperInvariant() ?? "";
            if (!HeaderFormats.Contains(fmt))
                errors.Add("Header format must be TEXT, IMAGE, VIDEO, DOCUMENT or LOCATION.");
            else if (fmt == "TEXT")
            {
                var text = r.Header.Text ?? "";
                if (string.IsNullOrWhiteSpace(text)) errors.Add("Header text is required for a TEXT header.");
                if (text.Length > HeaderTextMaxLength) errors.Add($"Header text must be at most {HeaderTextMaxLength} characters.");
                errors.AddRange(CheckVariables("Header", text, r.Header.Example is null ? new List<string>() : new List<string> { r.Header.Example }, maxVars: 1));
            }
            else if (fmt is "IMAGE" or "VIDEO" or "DOCUMENT" && string.IsNullOrWhiteSpace(r.Header.MediaHandle))
            {
                errors.Add($"A {fmt} header needs a sample media handle (upload the sample with the Resumable Upload API first).");
            }
        }

        // ---- body
        var body = r.Body?.Text ?? "";
        if (string.IsNullOrWhiteSpace(body)) errors.Add("Body text is required.");
        if (body.Length > BodyMaxLength) errors.Add($"Body must be at most {BodyMaxLength} characters.");
        errors.AddRange(CheckVariables("Body", body, r.Body?.Examples ?? new List<string>(), maxVars: int.MaxValue));
        var trimmed = body.Trim();
        if (trimmed.StartsWith("{{") || trimmed.EndsWith("}}"))
            errors.Add("Body cannot start or end with a variable. Add some text before/after it.");
        if (AdjacentVarsRegex().IsMatch(body))
            errors.Add("Body cannot have two variables next to each other.");

        // ---- footer
        if (r.Footer is not null && !string.IsNullOrEmpty(r.Footer.Text))
        {
            if (r.Footer.Text.Length > FooterMaxLength) errors.Add($"Footer must be at most {FooterMaxLength} characters.");
            if (AnyVarRegex().IsMatch(r.Footer.Text)) errors.Add("Footer cannot contain variables.");
        }

        // ---- buttons
        var buttons = r.Buttons ?? new List<TemplateButtonDto>();
        if (buttons.Count > MaxButtons) errors.Add($"At most {MaxButtons} buttons are allowed.");
        int urlCount = 0, phoneCount = 0, copyCount = 0;
        for (var i = 0; i < buttons.Count; i++)
        {
            var b = buttons[i];
            var label = $"Button {i + 1}";
            var type = b.Type?.ToUpperInvariant() ?? "";
            if (type != "COPY_CODE")
            {
                if (string.IsNullOrWhiteSpace(b.Text)) errors.Add($"{label}: text is required.");
                else if (b.Text.Length > ButtonTextMaxLength) errors.Add($"{label}: text must be at most {ButtonTextMaxLength} characters.");
            }

            switch (type)
            {
                case "QUICK_REPLY":
                    break;
                case "URL":
                    urlCount++;
                    if (string.IsNullOrWhiteSpace(b.Url) || !(b.Url.StartsWith("https://") || b.Url.StartsWith("http://")))
                        errors.Add($"{label}: a valid http(s) URL is required.");
                    else
                    {
                        var vars = PositionalVarRegex().Matches(b.Url);
                        if (vars.Count > 1) errors.Add($"{label}: URL can contain at most one variable.");
                        if (vars.Count == 1)
                        {
                            if (!b.Url.TrimEnd().EndsWith("}}")) errors.Add($"{label}: the URL variable must be at the end of the URL.");
                            if (string.IsNullOrWhiteSpace(b.Example)) errors.Add($"{label}: give a sample value for the URL variable.");
                        }
                    }
                    break;
                case "PHONE_NUMBER":
                    phoneCount++;
                    if (string.IsNullOrWhiteSpace(b.PhoneNumber) || !PhoneRegex().IsMatch(b.PhoneNumber))
                        errors.Add($"{label}: phone number must be in international format, e.g. +923001234567.");
                    break;
                case "COPY_CODE":
                    copyCount++;
                    if (string.IsNullOrWhiteSpace(b.Example) || b.Example.Length > 15)
                        errors.Add($"{label}: COPY_CODE needs a sample code of at most 15 characters.");
                    break;
                default:
                    errors.Add($"{label}: type must be QUICK_REPLY, URL, PHONE_NUMBER or COPY_CODE.");
                    break;
            }
        }
        if (urlCount > 2) errors.Add("At most 2 URL buttons are allowed.");
        if (phoneCount > 1) errors.Add("At most 1 phone number button is allowed.");
        if (copyCount > 1) errors.Add("At most 1 copy code button is allowed.");

        return errors;
    }

    /// <summary>Checks that variables are {{1}}..{{n}} in sequence and that every one has a sample value.</summary>
    private static IEnumerable<string> CheckVariables(string part, string text, List<string> examples, int maxVars)
    {
        var all = AnyVarRegex().Matches(text);
        var positional = PositionalVarRegex().Matches(text);
        if (all.Count != positional.Count)
        {
            yield return $"{part}: use numbered variables like {{{{1}}}}, {{{{2}}}}. Named variables are not supported yet.";
            yield break;
        }

        var numbers = positional.Select(m => int.Parse(m.Groups[1].Value)).Distinct().OrderBy(n => n).ToList();
        if (numbers.Count == 0) yield break;

        if (numbers.Count > maxVars)
            yield return $"{part}: at most {maxVars} variable(s) allowed.";
        if (!numbers.SequenceEqual(Enumerable.Range(1, numbers.Count)))
            yield return $"{part}: variables must be numbered in sequence starting at {{{{1}}}}.";

        var cleanExamples = examples.Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
        if (cleanExamples.Count != numbers.Count)
            yield return $"{part}: provide exactly {numbers.Count} sample value(s), one per variable (Meta requires samples for review).";
    }

    public static JsonObject Build(CreateTemplateRequest r)
    {
        var components = new JsonArray();

        if (r.Header is not null)
        {
            var fmt = r.Header.Format.ToUpperInvariant();
            var header = new JsonObject { ["type"] = "HEADER", ["format"] = fmt };
            if (fmt == "TEXT")
            {
                header["text"] = r.Header.Text;
                if (PositionalVarRegex().IsMatch(r.Header.Text ?? "") && !string.IsNullOrWhiteSpace(r.Header.Example))
                    header["example"] = new JsonObject { ["header_text"] = new JsonArray(r.Header.Example) };
            }
            else if (fmt is "IMAGE" or "VIDEO" or "DOCUMENT")
            {
                header["example"] = new JsonObject { ["header_handle"] = new JsonArray(r.Header.MediaHandle) };
            }
            components.Add(header);
        }

        var body = new JsonObject { ["type"] = "BODY", ["text"] = r.Body.Text };
        var bodyExamples = r.Body.Examples.Where(e => !string.IsNullOrWhiteSpace(e)).ToList();
        if (bodyExamples.Count > 0)
        {
            var row = new JsonArray(bodyExamples.Select(e => (JsonNode?)JsonValue.Create(e)).ToArray());
            body["example"] = new JsonObject { ["body_text"] = new JsonArray(row) };
        }
        components.Add(body);

        if (r.Footer is not null && !string.IsNullOrWhiteSpace(r.Footer.Text))
            components.Add(new JsonObject { ["type"] = "FOOTER", ["text"] = r.Footer.Text });

        if (r.Buttons is { Count: > 0 })
        {
            var buttons = new JsonArray();
            foreach (var b in r.Buttons)
            {
                var type = b.Type.ToUpperInvariant();
                var btn = new JsonObject { ["type"] = type };
                switch (type)
                {
                    case "QUICK_REPLY":
                        btn["text"] = b.Text;
                        break;
                    case "URL":
                        btn["text"] = b.Text;
                        btn["url"] = b.Url;
                        if (PositionalVarRegex().IsMatch(b.Url ?? ""))
                        {
                            // Meta wants the full sample URL, with the variable filled in.
                            var sample = PositionalVarRegex().Replace(b.Url!, b.Example ?? "");
                            btn["example"] = new JsonArray(sample);
                        }
                        break;
                    case "PHONE_NUMBER":
                        btn["text"] = b.Text;
                        btn["phone_number"] = b.PhoneNumber;
                        break;
                    case "COPY_CODE":
                        btn["example"] = b.Example;
                        break;
                }
                buttons.Add(btn);
            }
            components.Add(new JsonObject { ["type"] = "BUTTONS", ["buttons"] = buttons });
        }

        return new JsonObject
        {
            ["name"] = r.Name,
            ["language"] = r.Language,
            ["category"] = r.Category.ToUpperInvariant(),
            ["components"] = components
        };
    }
}

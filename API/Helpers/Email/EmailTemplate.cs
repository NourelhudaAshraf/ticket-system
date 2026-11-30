using System.Net;
using System.Text;

namespace API.Helpers.Email;

// What goes into one email card (contracts/emails.md). Quote and Note are optional; Summary may be
// empty (account emails have no ticket summary).
//   Quote   — a comment preview or re-open reason, shown as a quoted block.
//   Summary — label/value rows, e.g. ("Status", "In Progress").
public record EmailCard(
    string Title,
    string Greeting,
    string Message,
    string? Quote,
    IReadOnlyList<KeyValuePair<string, string>> Summary,
    string ButtonText,
    string ButtonUrl,
    string? Note);

// Turns an EmailCard into the HTML and plain-text bodies, using the card.html template compiled into
// the DLL (API.csproj, EmbeddedResource). Static and free of database calls, so it lives in Helpers/.
//
// Safety (FR-124): every value is HTML-encoded before it goes into the HTML, so a name like
// "<b>Bold</b>" or "<script>" shows up as text instead of becoming markup.
public static class EmailTemplate
{
    // Lazy<T> runs the loader once, the first time .Value is read, then keeps the result — like a
    // module-level `let cache; const get = () => cache ??= load()` in JS.
    private static readonly Lazy<string> Template = new(LoadTemplate);

    public static string RenderHtml(EmailCard card)
    {
        // Built in C# from encoded values, so these two may be inserted as-is.
        var quoteBlock = string.IsNullOrWhiteSpace(card.Quote)
            ? string.Empty
            : $"""
              <div style="margin:0 0 20px; padding:12px 16px; background-color:#f8fafc; border-left:4px solid #6366f1; border-radius:6px; color:#334155; white-space:normal;">{EncodeMultiline(card.Quote)}</div>
              """;

        var summaryRows = card.Summary.Count == 0 ? string.Empty : BuildSummaryTable(card.Summary);

        return Template.Value
            .Replace("{{Title}}", Encode(card.Title))
            .Replace("{{Greeting}}", Encode(card.Greeting))
            .Replace("{{Message}}", Encode(card.Message))
            .Replace("{{QuoteBlock}}", quoteBlock)
            .Replace("{{SummaryRows}}", summaryRows)
            .Replace("{{ButtonText}}", Encode(card.ButtonText))
            .Replace("{{ButtonUrl}}", Encode(card.ButtonUrl))
            .Replace("{{Note}}", Encode(card.Note ?? string.Empty))
            .Replace("{{Year}}", DateTime.UtcNow.Year.ToString());
    }

    // The plain-text version, for email clients that don't show HTML (and for spam filters, which
    // trust emails that have both).
    public static string RenderText(EmailCard card)
    {
        var text = new StringBuilder();
        text.AppendLine(card.Title).AppendLine();
        text.AppendLine(card.Greeting).AppendLine();
        text.AppendLine(card.Message).AppendLine();

        if (!string.IsNullOrWhiteSpace(card.Quote))
        {
            foreach (var line in card.Quote.Split('\n'))
            {
                text.Append("> ").AppendLine(line.TrimEnd('\r'));
            }
            text.AppendLine();
        }

        foreach (var (label, value) in card.Summary)
        {
            text.Append(label).Append(": ").AppendLine(value);
        }
        if (card.Summary.Count > 0)
        {
            text.AppendLine();
        }

        text.Append(card.ButtonText).Append(": ").AppendLine(card.ButtonUrl);

        if (!string.IsNullOrWhiteSpace(card.Note))
        {
            text.AppendLine().AppendLine(card.Note);
        }

        return text.ToString();
    }

    private static string BuildSummaryTable(IReadOnlyList<KeyValuePair<string, string>> rows)
    {
        var html = new StringBuilder(
            """<table role="presentation" width="100%" cellpadding="0" cellspacing="0" border="0" style="margin:0 0 24px; border:1px solid #e2e8f0; border-radius:10px; border-collapse:separate;">""");

        foreach (var (label, value) in rows)
        {
            html.Append(
                $"""<tr><td style="padding:10px 16px; width:35%; font-size:13px; color:#64748b; border-bottom:1px solid #f1f5f9;">{Encode(label)}</td><td style="padding:10px 16px; font-size:14px; font-weight:600; color:#0f172a; border-bottom:1px solid #f1f5f9;">{Encode(value)}</td></tr>""");
        }

        return html.Append("</table>").ToString();
    }

    private static string Encode(string value) => WebUtility.HtmlEncode(value);

    // Encode first, then turn line breaks into <br>, so the user's own text can never add tags.
    private static string EncodeMultiline(string value) =>
        Encode(value).Replace("\r\n", "\n").Replace("\n", "<br>");

    private static string LoadTemplate()
    {
        using var stream = typeof(EmailTemplate).Assembly.GetManifestResourceStream("EmailTemplates.card.html")
            ?? throw new InvalidOperationException(
                "Email template 'EmailTemplates.card.html' is missing. Check the EmbeddedResource entry in API.csproj.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

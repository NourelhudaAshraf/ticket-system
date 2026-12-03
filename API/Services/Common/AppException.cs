using API.Models.Enums;

namespace API.Services.Common;

// The single error type services throw. It carries the HTTP status and a stable "code" from
// contracts/rest-api.md; Middleware/ApiExceptionHandler turns it into { code, message }.
// Services never build HTTP responses themselves — they throw, and one handler formats every error.
public class AppException(int status, string code, string message, IDictionary<string, object?>? extensions = null)
    : Exception(message)
{
    public int Status { get; } = status;

    // Machine-readable error code the React client switches on, e.g. "email_taken".
    public string Code { get; } = code;

    // Extra fields added to the error body next to code and message, e.g. "allowedNext" or field "errors".
    public IDictionary<string, object?> Extensions { get; } = extensions ?? new Dictionary<string, object?>();

    // Factory methods: services write `throw AppException.NotFound()` instead of repeating status
    // codes and strings, so every use of an error looks the same.

    public static AppException Forbidden() =>
        new(StatusCodes.Status403Forbidden, "forbidden", "You are not allowed to do this.");

    public static AppException EmailNotVerified() =>
        new(StatusCodes.Status403Forbidden, "email_not_verified", "Verify your email address first.");

    // Sign-in with the right password but an unverified email: same code, so the login page can offer
    // "send the link again".
    public static AppException EmailNotVerifiedSignIn() =>
        new(StatusCodes.Status403Forbidden, "email_not_verified",
            "Verify your email to sign in. Use the link we emailed you, or send a new one.");

    // Also used for records that exist but are not visible to the caller, so their existence is hidden.
    public static AppException NotFound() =>
        new(StatusCodes.Status404NotFound, "not_found", "The requested item was not found.");

    public static AppException EmailTaken() =>
        new(StatusCodes.Status409Conflict, "email_taken", "An account with this email already exists.");

    public static AppException NameTaken() =>
        new(StatusCodes.Status409Conflict, "name_taken", "A category with this name already exists.");

    public static AppException InvalidTransition(IEnumerable<TicketStatus> allowedNext) =>
        new(StatusCodes.Status422UnprocessableEntity, "invalid_transition", "This status change is not allowed.",
            // As text ("Resolved"), so the JSON matches how enums appear everywhere else in the API.
            new Dictionary<string, object?> { ["allowedNext"] = allowedNext.Select(s => s.ToString()).ToList() });

    // FR-163: the ticket is Closed, or its 7 days to re-open have passed.
    public static AppException ReopenPeriodEnded() =>
        new(StatusCodes.Status422UnprocessableEntity, "reopen_period_ended",
            "This ticket can no longer be re-opened. Please submit a new ticket.");

    public static AppException TicketReadOnly() =>
        new(StatusCodes.Status422UnprocessableEntity, "ticket_read_only",
            "Resolved and closed tickets cannot be commented on. Re-open the ticket to continue.");

    // FR-152: the name belongs to a deleted category. categoryId tells the client which one it can
    // restore with POST /categories/{id}/restore.
    public static AppException CategoryDeletedExists(string categoryId) =>
        new(StatusCodes.Status409Conflict, "category_deleted_exists",
            "A deleted category with this name already exists.\nDo you want to restore it?",
            new Dictionary<string, object?> { ["categoryId"] = categoryId });

    public static AppException CategoryDeleted() =>
        new(StatusCodes.Status422UnprocessableEntity, "category_deleted", "This category is no longer available.");

    public static AppException AgentNotEligible() =>
        new(StatusCodes.Status422UnprocessableEntity, "agent_not_eligible",
            "The selected user is not an agent of this category.");

    public static AppException AgentIsDefault() =>
        new(StatusCodes.Status422UnprocessableEntity, "agent_is_default",
            "This agent is a category's default agent; choose another default agent first.");

    // FR-148: a category can only be deleted once its agents (other than its default agent) have moved.
    public static AppException CategoryHasAgents() =>
        new(StatusCodes.Status422UnprocessableEntity, "category_has_agents",
            "Move this category’s agents to another category first.");

    public static AppException InvalidCredentials() =>
        new(StatusCodes.Status401Unauthorized, "invalid_credentials", "Email or password is incorrect.");

    // Image storage failed part-way; the already-stored images were removed, so nothing was saved.
    public static AppException UploadFailed() =>
        new(StatusCodes.Status503ServiceUnavailable, "upload_failed",
            "We could not store your images. Nothing was saved. Please try again.");

    // The whole request was over the 30 MB limit, so it was cut off before being read.
    public static AppException RequestTooLarge() =>
        new(StatusCodes.Status413PayloadTooLarge, "request_too_large",
            "The upload is too large. Attach up to 5 images of at most 5 MB each.");

    // Every problem with the chosen images, under errors.images, so the form can list them all.
    // The first one doubles as the main message.
    public static AppException ImagesInvalid(IReadOnlyList<string> messages) =>
        new(StatusCodes.Status400BadRequest, "validation_failed", messages[0],
            new Dictionary<string, object?> { ["errors"] = new Dictionary<string, string[]> { ["images"] = [.. messages] } });

    // A business-rule problem with one input field. Uses the same shape as automatic data-annotation
    // errors ({ errors: { field: [messages] } }), so the client shows both the same way.
    public static AppException Validation(string field, string message) =>
        new(StatusCodes.Status400BadRequest, "validation_failed", message,
            new Dictionary<string, object?> { ["errors"] = new Dictionary<string, string[]> { [field] = [message] } });
}

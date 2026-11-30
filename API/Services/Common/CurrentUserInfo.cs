using API.Models.Enums;

namespace API.Services.Common;

// Who is making the request, as a plain value. Controllers build it from the sign-in cookie's
// claims (Extensions/ClaimsPrincipalExtensions.cs) and pass it to services, so services never
// depend on HttpContext and every permission check reads from one small object.
// CategoryId is the agent's category (null for customers, admins, and agents without one).
public record CurrentUserInfo(string UserId, string Name, UserRole Role, string? CategoryId)
{
    // The actor for things the app does by itself, with no person behind them — the background job's
    // automatic close (FR-162). Events and notifications always record who did something, and
    // notifications store that id as a MongoDB ObjectId, so it is the all-zero ObjectId rather than
    // made-up text. No real user can have this id. Role Admin only so it passes the same checks as
    // staff; it is never used to sign in.
    public static readonly CurrentUserInfo System =
        new("000000000000000000000000", "System", UserRole.Admin, null);
}

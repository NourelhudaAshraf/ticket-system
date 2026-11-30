using API.DTOs.Comments;
using API.DTOs.Common;
using API.DTOs.Tickets;
using API.Extensions;
using API.Services.Tickets;
using Microsoft.AspNetCore.Mvc;

namespace API.Controllers;

// Ticket endpoints under /api/v1/tickets. Thin on purpose: each action reads the request, calls
// TicketService (which checks who may do what), and picks the status code. Any signed-in user may
// call these (fallback policy); the service answers 403/404 per ticket.
[ApiController]
[Route("api/v1/tickets")]
public class TicketsController(TicketService ticketService) : ControllerBase
{
    // GET /api/v1/tickets?scope=mine&status=Open&page=1 — [FromQuery] fills TicketListQuery from the
    // query string, like req.query in Express but typed and validated.
    [HttpGet]
    public async Task<ActionResult<PagedResult<TicketSummaryDto>>> List([FromQuery] TicketListQuery query,
        CancellationToken cancellationToken)
    {
        return Ok(await ticketService.ListAsync(User.ToCurrentUser(), query, cancellationToken));
    }

    // The three posts that can carry images (create, comment, re-open) are multipart/form-data:
    // text fields plus 0–5 files in the "images" part — like multer in Express. [FromForm] reads both;
    // images is an empty list when no files are sent. The size limit (30 MB = 5 × 5 MB + the text)
    // cuts off an oversized upload before it is read into memory (research R22, R23); it then
    // answers 413 request_too_large via ApiExceptionHandler.
    private const long MaxUploadBytes = 30 * 1024 * 1024;

    // Answers 201 with a Location header pointing at GET /api/v1/tickets/{id}.
    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<ActionResult<TicketDetailDto>> Create([FromForm] CreateTicketRequest request,
        [FromForm] List<IFormFile> images, CancellationToken cancellationToken)
    {
        var ticket = await ticketService.CreateAsync(User.ToCurrentUser(), request, images, cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = ticket.Id }, ticket);
    }

    // 404 both when the ticket doesn't exist and when the user may not see it.
    [HttpGet("{id}")]
    public async Task<ActionResult<TicketDetailDto>> Get(string id, CancellationToken cancellationToken)
    {
        return Ok(await ticketService.GetDetailAsync(User.ToCurrentUser(), id, cancellationToken));
    }

    // { "status": "InProgress" }. 422 invalid_transition (with allowedNext) for a step that isn't next.
    [HttpPost("{id}/status")]
    public async Task<ActionResult<TicketDetailDto>> ChangeStatus(string id, ChangeStatusRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await ticketService.ChangeStatusAsync(User.ToCurrentUser(), id, request, cancellationToken));
    }

    // { "priority": "High" }. PATCH = change part of the ticket (only the priority is editable).
    [HttpPatch("{id}")]
    public async Task<ActionResult<TicketDetailDto>> UpdatePriority(string id, UpdatePriorityRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await ticketService.UpdatePriorityAsync(User.ToCurrentUser(), id, request, cancellationToken));
    }

    // { "agentId": "...", "categoryId": "..." } — the ticket moves to that agent and category.
    [HttpPost("{id}/assign")]
    public async Task<ActionResult<TicketDetailDto>> Assign(string id, AssignTicketRequest request,
        CancellationToken cancellationToken)
    {
        return Ok(await ticketService.AssignAsync(User.ToCurrentUser(), id, request, cancellationToken));
    }

    // The customer re-opens a Resolved ticket, within its 7 days, with a reason and optional images.
    // 422 invalid_transition when the ticket is not Resolved; 422 reopen_period_ended when it is Closed
    // or its 7 days have passed; 403 for anyone but its customer.
    [HttpPost("{id}/reopen")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<ActionResult<TicketDetailDto>> Reopen(string id, [FromForm] ReopenTicketRequest request,
        [FromForm] List<IFormFile> images, CancellationToken cancellationToken)
    {
        return Ok(await ticketService.ReopenAsync(User.ToCurrentUser(), id, request, images, cancellationToken));
    }

    // Text, images, or both.
    [HttpPost("{id}/comments")]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxUploadBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = MaxUploadBytes)]
    public async Task<ActionResult<CommentDto>> AddComment(string id, [FromForm] AddCommentRequest request,
        [FromForm] List<IFormFile> images, CancellationToken cancellationToken)
    {
        var comment = await ticketService.AddCommentAsync(User.ToCurrentUser(), id, request, images, cancellationToken);
        return StatusCode(StatusCodes.Status201Created, comment);
    }
}

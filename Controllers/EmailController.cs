using eAccountNoteService.Filters;
using eAccountNoteService.Models;
using eAccountNoteService.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;

namespace eAccountNoteService.Controllers;

[SkipAuthFilter]
[ApiController]
[Route("api/email")]
public class EmailController : ControllerBase
{
    private readonly NotifyServiceClient _notifyService;
    private readonly ILogger<EmailController> _logger;

    public EmailController(NotifyServiceClient notifyService, ILogger<EmailController> logger)
    {
        _notifyService = notifyService;
        _logger = logger;
    }

    [HttpPost("demo-request")]
    public async Task<ActionResult<ServerResponse>> DemoRequest([FromBody] DemoRequest? request)
    {
        if (request == null)
        {
            return BadRequest(new ServerResponse
            {
                IsSuccess = false,
                Error = "Invalid demo request payload."
            });
        }

        _logger.LogInformation("DemoRequest endpoint called for UseCaseType={UseCaseType}, Source={Source}",
            request.UseCaseType, request.Source);

        var (response, statusCode) = await _notifyService.SendDemoRequestAsync(request);
        return StatusCode(statusCode, response);
    }
}

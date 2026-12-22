using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Booky.Api.Controllers;

[ApiController]
[AllowAnonymous]
[Route("api/diagnostics")]
public sealed class DiagnosticsController(IHostEnvironment environment) : ControllerBase
{
    [HttpGet("error")]
    public IActionResult ThrowError()
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        throw new InvalidOperationException("Test exception from /api/diagnostics/error.");
    }
}

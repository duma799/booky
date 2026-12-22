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

    [HttpGet("slow")]
    public async Task<IActionResult> Slow([FromQuery] int ms = 700)
    {
        if (!environment.IsDevelopment())
        {
            return NotFound();
        }

        await Task.Delay(Math.Clamp(ms, 0, 5000), HttpContext.RequestAborted);
        return NoContent();
    }
}

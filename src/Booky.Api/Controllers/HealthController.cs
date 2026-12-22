using Microsoft.AspNetCore.Mvc;

namespace Booky.Api.Controllers;

[ApiController]
[Route("health")]
public sealed class HealthController : ControllerBase
{
    [HttpGet]
    public ActionResult<HealthResponse> Get() => new HealthResponse("ok");
}

public sealed record HealthResponse(string Status);

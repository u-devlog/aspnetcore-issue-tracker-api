using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace Starter.Api.Controllers;

[ApiController]
[Authorize]
public abstract class AuthenticatedController : ControllerBase
{
    protected Guid UserId => Guid.TryParse(User.FindFirst("sub")?.Value, out var id)
        ? id : throw new UnauthorizedAccessException();
}

using AuthSystem.Infrastructure.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace AuthSystem.Api.Controllers;

[ApiController]
[Route("api/admin")]
[Authorize(Roles = "Admin")]
public sealed class AdminController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;

    public AdminController(UserManager<ApplicationUser> users)
    {
        _users = users;
    }

    [HttpGet("users")]
    [Authorize(Policy = "perm:users.read")]
    public async Task<ActionResult<List<UserSummary>>> GetUsers(CancellationToken ct)
    {
        var items = await _users.Users
            .OrderBy(u => u.Email)
            .Select(u => new UserSummary(u.Id, u.Email, u.EmailConfirmed))
            .Take(50)
            .ToListAsync(ct);

        return Ok(items);
    }

    public sealed record UserSummary(Guid Id, string? Email, bool EmailConfirmed);
}


using AuthSystem.Api.Auth;
using AuthSystem.Api.Models;
using AuthSystem.Domain.Entities;
using AuthSystem.Infrastructure.Identity;
using AuthSystem.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace AuthSystem.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly AuthDbContext _db;
    private readonly IJwtTokenService _jwt;
    private readonly RefreshTokenService _refreshTokens;
    private readonly AuthOptions _options;

    public AuthController(
        UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn,
        AuthDbContext db,
        IJwtTokenService jwt,
        RefreshTokenService refreshTokens,
        IOptions<AuthOptions> optionsAccessor)
    {
        _users = users;
        _signIn = signIn;
        _db = db;
        _jwt = jwt;
        _refreshTokens = refreshTokens;
        _options = optionsAccessor.Value;
    }

    [HttpGet("csrf")]
    public ActionResult GetCsrf()
    {
        AuthSystem.Api.Middleware.CsrfMiddleware.SetCsrfCookie(Response, secure: Request.IsHttps);
        return Ok();
    }

    [EnableRateLimiting("auth")]
    [HttpPost("register")]
    public async Task<ActionResult<RegisterResponse>> Register(RegisterRequest request, CancellationToken ct)
    {
        var user = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            UserName = request.Email,
            Email = request.Email
        };

        var result = await _users.CreateAsync(user, request.Password);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description) });

        var token = await _users.GenerateEmailConfirmationTokenAsync(user);

        // Mock email service: log token server-side. In Development we also return it
        // to make the flow testable without external infrastructure.
        Console.WriteLine($"[MOCK EMAIL] Verify userId={user.Id} token={token}");

        AuthSystem.Api.Middleware.CsrfMiddleware.SetCsrfCookie(Response, secure: Request.IsHttps);

        return Ok(new RegisterResponse(
            UserId: user.Id,
            Email: user.Email!,
            VerificationToken: HttpContext.RequestServices.GetRequiredService<IHostEnvironment>().IsDevelopment()
                ? token
                : null
        ));
    }

    [HttpPost("email/verify")]
    public async Task<ActionResult> VerifyEmail(VerifyEmailRequest request)
    {
        var user = await _users.FindByIdAsync(request.UserId.ToString());
        if (user is null)
            return NotFound();

        var result = await _users.ConfirmEmailAsync(user, request.Token);
        if (!result.Succeeded)
            return BadRequest(new { errors = result.Errors.Select(e => e.Description) });

        return Ok();
    }

    [EnableRateLimiting("auth")]
    [HttpPost("login")]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var user = await _users.FindByEmailAsync(request.Email);
        if (user is null)
            return Unauthorized();

        var result = await _signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
        if (result.IsLockedOut)
            return StatusCode(StatusCodes.Status423Locked);
        if (!result.Succeeded)
            return Unauthorized();

        if (!_options.Jwt.Issuer.Any() || !_options.Jwt.Audience.Any())
            return StatusCode(StatusCodes.Status500InternalServerError, "JWT config missing");

        if (!_options.Jwt.SigningKey.Any() || _options.Jwt.SigningKey.Length < 32)
            return StatusCode(StatusCodes.Status500InternalServerError, "JWT signing key too short");

        if (user.EmailConfirmed == false)
            return Forbid();

        var roles = await _users.GetRolesAsync(user);
        var permissions = await GetPermissionsForUserAsync(user.Id, ct);

        var accessToken = _jwt.CreateAccessToken(user, roles, permissions);

        var (entity, rawRefresh) = await _refreshTokens.IssueAsync(
            user.Id,
            ip: HttpContext.Connection.RemoteIpAddress?.ToString(),
            userAgent: Request.Headers.UserAgent.ToString(),
            ct
        );

        SetRefreshTokenCookie(rawRefresh, entity.ExpiresAt);
        AuthSystem.Api.Middleware.CsrfMiddleware.SetCsrfCookie(Response, secure: Request.IsHttps);

        return Ok(new LoginResponse(accessToken));
    }

    [EnableRateLimiting("auth")]
    [HttpPost("refresh")]
    public async Task<ActionResult<LoginResponse>> Refresh(CancellationToken ct)
    {
        var presented = Request.Cookies[_options.RefreshTokens.CookieName];
        if (string.IsNullOrWhiteSpace(presented))
            return Unauthorized();

        var rotated = await _refreshTokens.RotateAsync(
            presented,
            ip: HttpContext.Connection.RemoteIpAddress?.ToString(),
            userAgent: Request.Headers.UserAgent.ToString(),
            ct
        );

        if (rotated is null)
            return Unauthorized();

        var user = await _users.FindByIdAsync(rotated.Value.NewToken.UserId.ToString());
        if (user is null)
            return Unauthorized();

        var roles = await _users.GetRolesAsync(user);
        var permissions = await GetPermissionsForUserAsync(user.Id, ct);

        var accessToken = _jwt.CreateAccessToken(user, roles, permissions);

        SetRefreshTokenCookie(rotated.Value.NewRawToken, rotated.Value.NewToken.ExpiresAt);
        AuthSystem.Api.Middleware.CsrfMiddleware.SetCsrfCookie(Response, secure: Request.IsHttps);

        return Ok(new LoginResponse(accessToken));
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<ActionResult> Logout(CancellationToken ct)
    {
        var presented = Request.Cookies[_options.RefreshTokens.CookieName];
        if (!string.IsNullOrWhiteSpace(presented))
        {
            await _refreshTokens.RevokeAsync(
                presented,
                ip: HttpContext.Connection.RemoteIpAddress?.ToString(),
                userAgent: Request.Headers.UserAgent.ToString(),
                ct
            );
        }

        Response.Cookies.Delete(_options.RefreshTokens.CookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/auth"
        });

        return Ok();
    }

    [Authorize]
    [HttpPost("logout-all")]
    public async Task<ActionResult> LogoutAll(CancellationToken ct)
    {
        var userId = GetUserId();

        var now = DateTimeOffset.UtcNow;
        var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
        await _db.RefreshTokens
            .Where(x => x.UserId == userId && x.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(x => x.RevokedAt, now)
                .SetProperty(x => x.RevokedByIp, ip), ct);

        Response.Cookies.Delete(_options.RefreshTokens.CookieName, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Path = "/api/auth"
        });

        return Ok();
    }

    [Authorize]
    [HttpGet("me")]
    public async Task<ActionResult<MeResponse>> Me(CancellationToken ct)
    {
        var userId = GetUserId();
        var user = await _users.FindByIdAsync(userId.ToString());
        if (user is null)
            return Unauthorized();

        var roles = await _users.GetRolesAsync(user);
        var permissions = await GetPermissionsForUserAsync(userId, ct);

        return Ok(new MeResponse(user.Id, user.Email, roles.ToArray(), permissions.ToArray()));
    }

    private Guid GetUserId()
    {
        var sub = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.Parse(sub!);
    }

    private void SetRefreshTokenCookie(string rawRefreshToken, DateTimeOffset expiresAt)
    {
        Response.Cookies.Append(_options.RefreshTokens.CookieName, rawRefreshToken, new CookieOptions
        {
            HttpOnly = true,
            Secure = Request.IsHttps,
            SameSite = SameSiteMode.Lax,
            Expires = expiresAt.UtcDateTime,
            Path = "/api/auth"
        });
    }

    private async Task<List<string>> GetPermissionsForUserAsync(Guid userId, CancellationToken ct)
    {
        var roleIds = await _db.UserRoles
            .Where(ur => ur.UserId == userId)
            .Select(ur => ur.RoleId)
            .ToListAsync(ct);

        if (roleIds.Count == 0)
            return [];

        var perms = await (
            from rp in _db.RolePermissions
            join p in _db.Permissions on rp.PermissionId equals p.Id
            where roleIds.Contains(rp.RoleId)
            select p.Key
        ).Distinct().ToListAsync(ct);

        return perms;
    }
}


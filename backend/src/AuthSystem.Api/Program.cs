using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using System.Text;
using FluentValidation;
using FluentValidation.AspNetCore;
using System.Threading.RateLimiting;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddDataProtection();

builder.Services.AddFluentValidationAutoValidation();
builder.Services.AddValidatorsFromAssemblyContaining<AuthSystem.Api.Validation.RegisterRequestValidator>();

builder.Services.AddOptions<AuthSystem.Api.Auth.AuthOptions>()
    .Bind(builder.Configuration.GetSection("Auth"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddDbContext<AuthSystem.Infrastructure.Persistence.AuthDbContext>(options =>
    options.UseNpgsql(builder.Configuration.GetConnectionString("AuthDb")));

builder.Services
    .AddIdentity<AuthSystem.Infrastructure.Identity.ApplicationUser, Microsoft.AspNetCore.Identity.IdentityRole<Guid>>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedEmail = true;

        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<AuthSystem.Infrastructure.Persistence.AuthDbContext>()
    .AddTokenProvider<
        Microsoft.AspNetCore.Identity.DataProtectorTokenProvider<AuthSystem.Infrastructure.Identity.ApplicationUser>
    >(Microsoft.AspNetCore.Identity.TokenOptions.DefaultProvider);

builder.Services.AddScoped<AuthSystem.Api.Auth.IJwtTokenService, AuthSystem.Api.Auth.JwtTokenService>();
builder.Services.AddScoped<AuthSystem.Api.Auth.RefreshTokenService>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("Frontend", policy =>
    {
        var origins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        policy.WithOrigins(origins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
    });
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", httpContext =>
    {
        var ip = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ip,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            });
    });
});

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = "LocalJwt";
        options.DefaultChallengeScheme = "LocalJwt";
    })
    .AddJwtBearer("LocalJwt", options =>
    {
        var jwt = builder.Configuration.GetSection("Auth:Jwt");
        var signingKey = jwt.GetValue<string>("SigningKey") ?? throw new InvalidOperationException("Auth:Jwt:SigningKey missing");

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.GetValue<string>("Issuer"),
            ValidateAudience = true,
            ValidAudience = jwt.GetValue<string>("Audience"),
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider, AuthSystem.Api.Authorization.PermissionPolicyProvider>();
builder.Services.AddSingleton<Microsoft.AspNetCore.Authorization.IAuthorizationHandler, AuthSystem.Api.Authorization.PermissionAuthorizationHandler>();

var b2cEnabled = builder.Configuration.GetValue<bool>("Auth:B2C:Enabled");
if (b2cEnabled)
{
    builder.Services.AddAuthentication()
        .AddJwtBearer("B2C", options =>
        {
            options.Authority = builder.Configuration.GetValue<string>("Auth:B2C:Authority");
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidAudience = builder.Configuration.GetValue<string>("Auth:B2C:Audience"),
                ValidateLifetime = true,
                ClockSkew = TimeSpan.FromSeconds(30)
            };
        });
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseCors("Frontend");
app.UseRateLimiter();
app.UseMiddleware<AuthSystem.Api.Middleware.CsrfMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

if (b2cEnabled)
{
    app.MapPost("/api/auth/b2c/exchange",
        [Microsoft.AspNetCore.Authorization.Authorize(AuthenticationSchemes = "B2C")]
        async (
            Microsoft.AspNetCore.Http.HttpContext httpContext,
            AuthSystem.Infrastructure.Persistence.AuthDbContext db,
            Microsoft.AspNetCore.Identity.UserManager<AuthSystem.Infrastructure.Identity.ApplicationUser> users,
            Microsoft.AspNetCore.Identity.RoleManager<Microsoft.AspNetCore.Identity.IdentityRole<Guid>> roles,
            AuthSystem.Api.Auth.IJwtTokenService jwt,
            AuthSystem.Api.Auth.RefreshTokenService refreshTokens,
            Microsoft.Extensions.Options.IOptions<AuthSystem.Api.Auth.AuthOptions> optionsAccessor,
            CancellationToken ct) =>
        {
            var email =
                httpContext.User.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value
                ?? httpContext.User.FindFirst("emails")?.Value
                ?? httpContext.User.FindFirst("preferred_username")?.Value;

            if (string.IsNullOrWhiteSpace(email))
                return Results.BadRequest(new { error = "B2C token missing email claim." });

            var user = await users.FindByEmailAsync(email);
            if (user is null)
            {
                user = new AuthSystem.Infrastructure.Identity.ApplicationUser
                {
                    Id = Guid.NewGuid(),
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true
                };

                var create = await users.CreateAsync(user);
                if (!create.Succeeded)
                    return Results.BadRequest(new { errors = create.Errors.Select(e => e.Description) });
            }

            // Ensure a baseline role exists for B2C users.
            if (!await roles.RoleExistsAsync("User"))
                await roles.CreateAsync(new Microsoft.AspNetCore.Identity.IdentityRole<Guid>("User") { Id = Guid.NewGuid() });

            if (!await users.IsInRoleAsync(user, "User"))
                await users.AddToRoleAsync(user, "User");

            var userRoles = await users.GetRolesAsync(user);

            // Permissions are still driven by our DB (role->permission mapping).
            var roleIds = await db.UserRoles
                .Where(ur => ur.UserId == user.Id)
                .Select(ur => ur.RoleId)
                .ToListAsync(ct);

            var perms = roleIds.Count == 0
                ? new List<string>()
                : await (
                    from rp in db.RolePermissions
                    join p in db.Permissions on rp.PermissionId equals p.Id
                    where roleIds.Contains(rp.RoleId)
                    select p.Key
                ).Distinct().ToListAsync(ct);

            var accessToken = jwt.CreateAccessToken(user, userRoles, perms);

            var (rtEntity, rtRaw) = await refreshTokens.IssueAsync(
                user.Id,
                ip: httpContext.Connection.RemoteIpAddress?.ToString(),
                userAgent: httpContext.Request.Headers.UserAgent.ToString(),
                ct
            );

            var opts = optionsAccessor.Value;
            httpContext.Response.Cookies.Append(opts.RefreshTokens.CookieName, rtRaw, new CookieOptions
            {
                HttpOnly = true,
                Secure = httpContext.Request.IsHttps,
                SameSite = SameSiteMode.Lax,
                Expires = rtEntity.ExpiresAt.UtcDateTime,
                Path = "/api/auth"
            });

            AuthSystem.Api.Middleware.CsrfMiddleware.SetCsrfCookie(httpContext.Response, secure: httpContext.Request.IsHttps);

            return Results.Ok(new AuthSystem.Api.Models.LoginResponse(accessToken));
        })
        .WithTags("Auth");
}

app.MapControllers();

app.Run();

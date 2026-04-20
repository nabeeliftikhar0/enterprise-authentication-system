using System.Security.Cryptography;

namespace AuthSystem.Api.Middleware;

public sealed class CsrfMiddleware
{
    private const string CsrfCookieName = "XSRF-TOKEN";
    private const string CsrfHeaderName = "X-XSRF-TOKEN";

    private readonly RequestDelegate _next;

    public CsrfMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (RequiresCsrf(context.Request))
        {
            var cookie = context.Request.Cookies[CsrfCookieName];
            var header = context.Request.Headers[CsrfHeaderName].ToString();

            if (string.IsNullOrWhiteSpace(cookie) || string.IsNullOrWhiteSpace(header) || !FixedTimeEquals(cookie, header))
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                await context.Response.WriteAsync("CSRF validation failed.");
                return;
            }
        }

        await _next(context);
    }

    private static bool RequiresCsrf(HttpRequest req)
    {
        if (!HttpMethods.IsPost(req.Method))
            return false;

        var path = req.Path.Value ?? "";
        return path.StartsWith("/api/auth/refresh", StringComparison.OrdinalIgnoreCase)
            || path.StartsWith("/api/auth/logout", StringComparison.OrdinalIgnoreCase);
    }

    private static bool FixedTimeEquals(string a, string b)
    {
        var ba = System.Text.Encoding.UTF8.GetBytes(a);
        var bb = System.Text.Encoding.UTF8.GetBytes(b);
        return ba.Length == bb.Length && CryptographicOperations.FixedTimeEquals(ba, bb);
    }

    public static void SetCsrfCookie(HttpResponse response, bool secure)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');

        response.Cookies.Append(CsrfCookieName, token, new CookieOptions
        {
            HttpOnly = false,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/"
        });
    }
}


using System.Security.Cryptography;
using System.Text;
using AuthSystem.Domain.Entities;
using AuthSystem.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthSystem.Api.Auth;

public sealed class RefreshTokenService
{
    private readonly AuthDbContext _db;
    private readonly RefreshTokenOptions _options;

    public RefreshTokenService(AuthDbContext db, IOptions<AuthOptions> optionsAccessor)
    {
        _db = db;
        _options = optionsAccessor.Value.RefreshTokens;
    }

    public static string GenerateRawRefreshToken()
    {
        // 64 bytes -> 86 chars base64url, high entropy for long-lived tokens.
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Base64UrlEncode(bytes);
    }

    public static string HashToken(string rawToken)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(rawToken));
        return Convert.ToHexString(bytes);
    }

    public async Task<(RefreshToken Entity, string RawToken)> IssueAsync(
        Guid userId,
        string? ip,
        string? userAgent,
        CancellationToken ct)
    {
        var raw = GenerateRawRefreshToken();
        var hash = HashToken(raw);

        var now = DateTimeOffset.UtcNow;

        var entity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = hash,
            IssuedAt = now,
            ExpiresAt = now.AddDays(_options.RefreshTokenDays),
            CreatedByIp = ip,
            CreatedByUserAgent = userAgent
        };

        _db.RefreshTokens.Add(entity);
        await _db.SaveChangesAsync(ct);

        return (entity, raw);
    }

    public async Task<(RefreshToken OldToken, RefreshToken NewToken, string NewRawToken)?> RotateAsync(
        string presentedRawToken,
        string? ip,
        string? userAgent,
        CancellationToken ct)
    {
        var hash = HashToken(presentedRawToken);
        var now = DateTimeOffset.UtcNow;

        var token = await _db.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (token is null)
            return null;

        if (token.RevokedAt is not null)
        {
            // Refresh token reuse signal: a previously-revoked token is being presented again.
            // Defensive response: revoke all still-active refresh tokens for this user.
            var now2 = DateTimeOffset.UtcNow;
            await _db.RefreshTokens
                .Where(x => x.UserId == token.UserId && x.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.RevokedAt, now2), ct);

            return null;
        }

        if (token.ExpiresAt <= now)
            return null;

        var (newEntity, newRaw) = await IssueAsync(token.UserId, ip, userAgent, ct);

        token.RevokedAt = now;
        token.RevokedByIp = ip;
        token.RevokedByUserAgent = userAgent;
        token.ReplacedByTokenId = newEntity.Id;

        await _db.SaveChangesAsync(ct);

        return (token, newEntity, newRaw);
    }

    public async Task<bool> RevokeAsync(string presentedRawToken, string? ip, string? userAgent, CancellationToken ct)
    {
        var hash = HashToken(presentedRawToken);
        var now = DateTimeOffset.UtcNow;

        var token = await _db.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (token is null)
            return false;

        if (token.RevokedAt is not null)
            return true;

        token.RevokedAt = now;
        token.RevokedByIp = ip;
        token.RevokedByUserAgent = userAgent;

        await _db.SaveChangesAsync(ct);
        return true;
    }

    private static string Base64UrlEncode(byte[] bytes)
    {
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }
}


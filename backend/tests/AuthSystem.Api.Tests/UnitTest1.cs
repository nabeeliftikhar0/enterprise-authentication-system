using AuthSystem.Api.Auth;
using AuthSystem.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuthSystem.Api.Tests;

public sealed class RefreshTokenRotationTests
{
    private static AuthDbContext CreateDb(out SqliteConnection connection)
    {
        connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<AuthDbContext>()
            .UseSqlite(connection)
            .Options;

        var db = new AuthDbContext(options);
        db.Database.EnsureCreated();
        return db;
    }

    private static RefreshTokenService CreateService(AuthDbContext db)
    {
        var authOptions = Options.Create(new AuthOptions
        {
            Jwt = new JwtOptions
            {
                Issuer = "test",
                Audience = "test",
                SigningKey = "test_test_test_test_test_test_test_test",
                AccessTokenMinutes = 10
            },
            RefreshTokens = new RefreshTokenOptions
            {
                CookieName = "auth_rt",
                RefreshTokenDays = 14
            },
            B2C = new B2COptions { Enabled = false }
        });

        return new RefreshTokenService(db, authOptions);
    }

    [Fact]
    public async Task Rotate_revokes_old_and_issues_new()
    {
        await using var db = CreateDb(out var conn);
        await using var _ = conn;

        var svc = CreateService(db);
        var userId = Guid.NewGuid();

        var (oldEntity, oldRaw) = await svc.IssueAsync(userId, "1.2.3.4", "ua", CancellationToken.None);

        var rotated = await svc.RotateAsync(oldRaw, "1.2.3.4", "ua", CancellationToken.None);
        Assert.NotNull(rotated);

        var oldReloaded = await db.RefreshTokens.SingleAsync(x => x.Id == oldEntity.Id);
        Assert.NotNull(oldReloaded.RevokedAt);
        Assert.NotNull(oldReloaded.ReplacedByTokenId);

        var newReloaded = await db.RefreshTokens.SingleAsync(x => x.Id == rotated!.Value.NewToken.Id);
        Assert.Null(newReloaded.RevokedAt);
        Assert.True(newReloaded.ExpiresAt > newReloaded.IssuedAt);
    }

    [Fact]
    public async Task Reuse_of_revoked_refresh_token_revokes_active_tokens()
    {
        await using var db = CreateDb(out var conn);
        await using var _ = conn;

        var svc = CreateService(db);
        var userId = Guid.NewGuid();

        var (_, oldRaw) = await svc.IssueAsync(userId, "1.2.3.4", "ua", CancellationToken.None);
        var rotated = await svc.RotateAsync(oldRaw, "1.2.3.4", "ua", CancellationToken.None);
        Assert.NotNull(rotated);

        // Present the old (revoked) token again.
        var reuseAttempt = await svc.RotateAsync(oldRaw, "1.2.3.4", "ua", CancellationToken.None);
        Assert.Null(reuseAttempt);

        var active = await db.RefreshTokens
            .Where(x => x.UserId == userId && x.RevokedAt == null)
            .ToListAsync();
        Assert.Empty(active);
    }
}

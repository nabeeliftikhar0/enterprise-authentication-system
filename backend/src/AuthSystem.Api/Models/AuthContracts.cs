namespace AuthSystem.Api.Models;

public sealed record RegisterRequest(string Email, string Password);
public sealed record RegisterResponse(Guid UserId, string Email, string? VerificationToken);

public sealed record VerifyEmailRequest(Guid UserId, string Token);

public sealed record LoginRequest(string Email, string Password);
public sealed record LoginResponse(string AccessToken);

public sealed record MeResponse(Guid UserId, string? Email, string[] Roles, string[] Permissions);


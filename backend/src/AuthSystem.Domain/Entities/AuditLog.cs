namespace AuthSystem.Domain.Entities;

public sealed class AuditLog
{
    public Guid Id { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public Guid? UserId { get; set; }

    public required string EventType { get; set; }

    public string? Ip { get; set; }

    public string? UserAgent { get; set; }

    public string? DataJson { get; set; }
}


namespace AuthSystem.Domain.Entities;

public sealed class Permission
{
    public Guid Id { get; set; }

    public required string Key { get; set; }

    public required string Name { get; set; }

    public string? Description { get; set; }
}


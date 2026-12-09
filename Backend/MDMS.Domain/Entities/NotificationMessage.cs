namespace MDMS.Domain.Entities;

public sealed class NotificationMessage
{
    public int Id { get; set; }
    public int RecipientId { get; set; }
    public User Recipient { get; set; } = null!;
    public string Channel { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public bool Sent { get; set; }
    public int Attempts { get; set; }
    public DateTime? LastAttemptAtUtc { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

using System.ComponentModel.DataAnnotations;

namespace FruitStore.Models;

public enum SupportType { Question = 0, Complaint = 1, Suggestion = 2 }

public enum SupportStatus { New = 0, Replied = 1, Closed = 2 }

/// <summary>A question or complaint sent from the site's contact page.</summary>
public class SupportMessage
{
    public int Id { get; set; }
    public SupportType Type { get; set; }
    public SupportStatus Status { get; set; }

    [MaxLength(450)] public string? UserId { get; set; }
    [MaxLength(100)] public string Name { get; set; } = string.Empty;
    [MaxLength(20)] public string? Phone { get; set; }
    [MaxLength(200)] public string? Email { get; set; }
    public int? OrderId { get; set; }
    [MaxLength(2000)] public string Message { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [MaxLength(2000)] public string? Reply { get; set; }
    public DateTime? RepliedAt { get; set; }
}

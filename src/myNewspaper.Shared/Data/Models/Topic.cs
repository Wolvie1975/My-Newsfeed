using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace myNewspaper.Shared.Data.Models;

/// <summary>A word or phrase the site follows (db/025, "Your topics"): one list for everyone.</summary>
[Table("MyDailyFeedTopics")]
public sealed class Topic
{
    public int Id { get; set; }
    [MaxLength(300)] public string Terms { get; set; } = "";       // comma-separated alternatives
    [MaxLength(200)] public string? ExceptTerms { get; set; }     // comma-separated
    [MaxLength(16)] public string? Hub { get; set; }               // null = all sections
    public DateTime CreatedAt { get; set; }
    public DateTime? LastViewedAt { get; set; }
}

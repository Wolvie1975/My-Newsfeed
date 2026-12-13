using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace myNewspaper.Shared.Data.Models;

// App-owned request tables (db/020, db/025). Requests carry no name: anyone on the site may send one.

/// <summary>A YouTube channel or news source someone asked the admin to add.</summary>
[Table("MyDailyFeedContentRequests")]
public sealed class ContentRequest
{
    public int Id { get; set; }
    [MaxLength(16)] public string Kind { get; set; } = "youtube";   // youtube | news
    [MaxLength(200)] public string Name { get; set; } = "";
    [MaxLength(2048)] public string? Link { get; set; }
    [MaxLength(500)] public string? Note { get; set; }
    [MaxLength(16)] public string Status { get; set; } = "waiting";  // waiting | added | declined
    public bool? CheckOk { get; set; }                                // null = not checked yet
    [MaxLength(300)] public string? CheckSummary { get; set; }
    [MaxLength(40)] public string? ResolvedChannelId { get; set; }
    public string? ResolvedFeedUrls { get; set; }                     // JSON array of discovered feed URLs
    [MaxLength(500)] public string? AdminReply { get; set; }          // shown under Recent requests when declined
    public int? YoutubeVideoFeedId { get; set; }
    public int? SourceId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? DecidedAt { get; set; }
}

/// <summary>The single household row (Id = 1). Only Admin's "Mark all seen" time is left on it.</summary>
[Table("MyDailyFeedHousehold")]
public sealed class Household
{
    public int Id { get; set; } = 1;
    public DateTime? RequestsSeenAt { get; set; }
}

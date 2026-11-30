using System.ComponentModel.DataAnnotations;

namespace SemesterProsjekt.Models;

/// En kobling mellom ett behov og én ressurs. Speiler Match-tabellen i databasen.
public class Match
{
    public int MatchId { get; set; }

    public int NeedId { get; set; }

    public int ResourceId { get; set; }

    public decimal? AssignedQuantity { get; set; }
    public string? AssignedUnit { get; set; }
    
    [StringLength(255)]
    public string? ProposedByUserId { get; set; }

    [Required]
    [StringLength(50)]
    public string Status { get; set; } = MatchStatuses.Proposed;

    public DateTime MatchedAt { get; set; }

    public DateTime? ResolvedAt { get; set; }

    // Valgfri merknad til matchen.
    public string? Notes { get; set; }
    public DateTime? DeliveryAt { get; set; }
    public DateTime? DeliveredAt { get; set; }
    public string? DeliveryLocation { get; set; }
    public string? DeliveryContact { get; set; }
    public string? RequestNeedTitle { get; set; }
    public string? RequestResourceTitle { get; set; }
}

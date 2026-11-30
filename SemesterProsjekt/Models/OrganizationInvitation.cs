using System.ComponentModel.DataAnnotations;

namespace SemesterProsjekt.Models;

public class OrganizationInvitation
{
    
    public int OrganizationInvitationId { get; set; }
    public bool IsOrganizationAdminInvitation { get; set; } = false;


    public int OrganizationId { get; set; }

    public Organization Organization { get; set; } = null!;

    [Required]
    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MaxLength(64)]
    public string TokenHash { get; set; } = string.Empty;

    [Required]
    public string InvitedByUserId { get; set; } = string.Empty;

    public ApplicationUser InvitedByUser { get; set; } = null!;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAt { get; set; }

    public DateTime? AcceptedAt { get; set; }

    public DateTime? RevokedAt { get; set; }
}
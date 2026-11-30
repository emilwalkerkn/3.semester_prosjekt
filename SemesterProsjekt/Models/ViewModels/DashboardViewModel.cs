namespace SemesterProsjekt.Models;

/// Data til forsiden (dashboardet): totalt antall behov og ressurser,
/// pluss de nyeste registreringene. Fylles i HomeController.Index.
public class DashboardViewModel
{
    // Antall regisrerte behov og ressurser totalt.
    public int TotalNeeds { get; set; }
    public int TotalResources { get; set; }

    // De sist registrerte behovene (de tre med høyest ID).
    public IEnumerable<Need> RecentNeeds { get; set; } = new List<Need>();

    // De sist registrerte ressursene (de tre med høyest ID).
    public IEnumerable<Resource> RecentResources { get; set; } = new List<Resource>();
    public IEnumerable<SemesterProsjekt.Models.ViewModels.MatchListItemViewModel> DeliveryActions { get; set; } = [];
}

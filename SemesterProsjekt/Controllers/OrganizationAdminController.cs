using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SemesterProsjekt.Data;
using SemesterProsjekt.Models;

namespace SemesterProsjekt.Controllers;

//krever OrganizationAdmin-rolle for å få tilgang til denne kontrolleren
[Authorize(Roles = AppRoles.OrganizationAdmin)]
public class OrganizationAdminController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;

    public OrganizationAdminController(
        UserManager<ApplicationUser> userManager,
        ApplicationDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }
    // Viser ansatte og rollene deres i administratorens egen godkjente organisasjon.
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
            return Challenge();

        if (currentUser.OrganizationId == null)
            return Forbid();
        
        var organization = await _context.Organizations
            .FindAsync(currentUser.OrganizationId.Value);

        if (organization == null || organization.Status != "Approved")
            return Forbid();

        var employees = await _context.Users
            .Where(u => u.OrganizationId == currentUser.OrganizationId)
            .OrderBy(u => u.LastName)
            .ThenBy(u => u.FirstName)
            .ToListAsync();

        var employeeRoles = new Dictionary<string, IList<string>>();

        foreach (var employee in employees)
        {
            employeeRoles[employee.Id] =
                await _userManager.GetRolesAsync(employee);
        }

        ViewBag.EmployeeRoles = employeeRoles;

        return View(employees);
        
    }
    // Fjerner behovsaktørrollen fra en ansatt i administratorens egen godkjente organisasjon.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveNeedsActorRole(string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        if (currentUser == null)
            return Challenge();

        if (currentUser.OrganizationId == null)
            return Forbid();
        

        var employee = await _userManager.FindByIdAsync(userId);

        if (employee == null)
            return NotFound();

        if (employee.OrganizationId != currentUser.OrganizationId)
            return Forbid();
        
        var organization = await _context.Organizations
            .FindAsync(currentUser.OrganizationId.Value);

        if (organization == null || organization.Status != "Approved")
            return Forbid();

        if (!await _userManager.IsInRoleAsync(
                employee, AppRoles.NeedsActor))
        {
            TempData["Error"] = "Brukeren har ikke behovsaktørrollen.";
            return RedirectToAction(nameof(Index));
        }

        var result = await _userManager.RemoveFromRoleAsync(
            employee, AppRoles.NeedsActor);

        if (!result.Succeeded)
        {
            TempData["Error"] = "Kunne ikke fjerne rollen.";
            return RedirectToAction(nameof(Index));
        }

        TempData["Success"] = "Behovsaktørrollen ble fjernet.";
        return RedirectToAction(nameof(Index));
    }

}
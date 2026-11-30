using Microsoft.AspNetCore.Identity;
using SemesterProsjekt.Models;
using Microsoft.EntityFrameworkCore;

namespace SemesterProsjekt.Data;

public static class LocalDemoSeeder
{
    private const string AdminEmail = "admin@kriseportal.local";
    private const string NeedsActorEmail = "behov@kriseportal.local";
    private const string ResourceOwnerEmail = "ressurs@kriseportal.local";
    private const string OrganizationAdminEmail = "orgadmin@kriseportal.local";
    private const string DemoOrganizationName = "Kriseportal Demoorganisasjon";
    private const string DemoOrganizationDomain = "kriseportal.local";

    /// Klargjør demobrukere og rollene deres når LocalDemo er aktivert.
    /// Demoorganisasjonen og organisasjonsadministratoren klargjøres bare i utviklingsmiljøet.
    public static async Task SeedAsync(
        IServiceProvider services,
        IConfiguration configuration)
    {
        if (!configuration.GetValue<bool>("LocalDemo:Enabled"))
        {
            return;
        }

        var password = configuration["LocalDemo:Password"];

        if (string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "LocalDemo er aktivert, men LocalDemo:Password mangler.");
        }

        using var scope = services.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<ApplicationUser>>();

        var environment = scope.ServiceProvider
            .GetRequiredService<IWebHostEnvironment>();

        if (environment.IsDevelopment())
        {
            var db = scope.ServiceProvider
                .GetRequiredService<ApplicationDbContext>();

            var organization = await db.Organizations
                .SingleOrDefaultAsync(o => o.Name == DemoOrganizationName);

            if (organization is null)
            {
                organization = new Organization
                {
                    Name = DemoOrganizationName,
                    Status = "Approved",
                    AllowedEmailDomain = DemoOrganizationDomain
                };

                db.Organizations.Add(organization);
                await db.SaveChangesAsync();
            }
            else if (organization.Status != "Approved" ||
                     organization.AllowedEmailDomain != DemoOrganizationDomain)
            {
                throw new InvalidOperationException(
                    "Demoorganisasjonen har uventet status eller e-postdomene.");
            }

            var orgAdmin = await userManager.FindByEmailAsync(
                OrganizationAdminEmail);

            if (orgAdmin is null)
            {
                orgAdmin = new ApplicationUser
                {
                    UserName = OrganizationAdminEmail,
                    Email = OrganizationAdminEmail,
                    EmailConfirmed = true,
                    FirstName = "Demo",
                    LastName = "Organisasjonsadministrator",
                    OrganizationId = organization.OrganizationId
                };

                var createResult = await userManager.CreateAsync(
                    orgAdmin, password);

                EnsureSucceeded(
                    createResult,
                    $"opprette demobrukeren {OrganizationAdminEmail}");
            }
            else if (orgAdmin.OrganizationId != organization.OrganizationId)
            {
                throw new InvalidOperationException(
                    "E-postadressen til demoorganisasjonsadministratoren er allerede i bruk.");
            }

            if (!await userManager.IsInRoleAsync(
                    orgAdmin, AppRoles.OrganizationAdmin))
            {
                var roleResult = await userManager.AddToRoleAsync(
                    orgAdmin, AppRoles.OrganizationAdmin);

                EnsureSucceeded(
                    roleResult,
                    "tildele OrganizationAdmin til demobrukeren");
            }

            if (!await userManager.IsInRoleAsync(
                    orgAdmin, AppRoles.NeedsActor))
            {
                var roleResult = await userManager.AddToRoleAsync(
                    orgAdmin, AppRoles.NeedsActor);

                EnsureSucceeded(
                    roleResult,
                    "tildele Behovsaktør til demo-organisasjonsadministratoren");
            }
        }

        await GetOrCreateUserAsync(
            userManager,
            AdminEmail,
            "Test",
            "Administrator",
            AppRoles.Admin,
            password);

        await GetOrCreateUserAsync(
            userManager,
            NeedsActorEmail,
            "Test",
            "Behovsaktør",
            AppRoles.NeedsActor,
            password);

        await GetOrCreateUserAsync(
            userManager,
            ResourceOwnerEmail,
            "Test",
            "Ressurseier",
            AppRoles.ResourceOwner,
            password);
    }

    /// Finner eller oppretter en demobruker og tildeler den angitte rollen ved behov.
    private static async Task<ApplicationUser> GetOrCreateUserAsync(
        UserManager<ApplicationUser> userManager,
        string email,
        string firstName,
        string lastName,
        string role,
        string password)
    {
        var user = await userManager.FindByEmailAsync(email);

        if (user is null)
        {
            user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                FirstName = firstName,
                LastName = lastName
            };

            var createResult = await userManager.CreateAsync(user, password);

            EnsureSucceeded(
                createResult,
                $"opprette demobrukeren {email}");
        }

        if (!await userManager.IsInRoleAsync(user, role))
        {
            var roleResult = await userManager.AddToRoleAsync(user, role);

            EnsureSucceeded(
                roleResult,
                $"gi rollen {role} til {email}");
        }

        return user;
    }

    
    /// Kaster et unntak med feilmeldingene fra Identity hvis operasjonen mislykkes.
    private static void EnsureSucceeded(
        IdentityResult result,
        string operation)
    {
        if (result.Succeeded)
        {
            return;
        }

        var errors = string.Join(
            ", ",
            result.Errors.Select(error => error.Description));

        throw new InvalidOperationException(
            $"Kunne ikke {operation}: {errors}");
    }
}
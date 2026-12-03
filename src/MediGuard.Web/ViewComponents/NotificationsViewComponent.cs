using MediGuard.Application.Administration;
using MediGuard.Application.Reviews;
using MediGuard.Application.Screening;
using MediGuard.Domain;
using MediGuard.Infrastructure.Identity;
using MediGuard.Web.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace MediGuard.Web.ViewComponents;

/// <summary>A notification: something in the user's own data that is waiting for them.</summary>
public sealed record Notification(string Tone, string Title, string Text, string Url);

public sealed record NotificationList(IReadOnlyList<Notification> Items, bool Unavailable = false);

/// <summary>
/// The notification menu in the top bar. Notifications are derived from the user's own
/// data on each page (work waiting for them), using the same services as the pages, so
/// they need no storage and respect the same permissions and organisation isolation.
/// </summary>
public class NotificationsViewComponent(
    IAuthorizationService authorization,
    IServiceProvider services,
    ILogger<NotificationsViewComponent> logger) : ViewComponent
{
    private const int MaxItems = 6;

    public async Task<IViewComponentResult> InvokeAsync()
    {
        try
        {
            return View(new NotificationList(await CollectAsync()));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The page must still render (including error pages) when the data cannot be read.
            logger.LogWarning(ex, "Notifications could not be loaded.");
            return View(new NotificationList([], Unavailable: true));
        }
    }

    private async Task<IReadOnlyList<Notification>> CollectAsync()
    {
        var user = UserClaimsPrincipal;
        var cancellationToken = HttpContext.RequestAborted;
        async Task<bool> Can(string policy) => (await authorization.AuthorizeAsync(user, policy)).Succeeded;

        if (await Can(Policies.Administer))
        {
            var users = await services.GetRequiredService<UserAdministration>().ListAsync(cancellationToken);
            var organisations = await services.GetRequiredService<OrganisationService>().ListAsync(cancellationToken);
            var usersUrl = Url.Action("Users", "Admin")!;
            return users.Where(u => u.IsLockedOut)
                .Select(u => new Notification("danger", $"{u.DisplayName} is locked out", "After repeated failed sign-ins", usersUrl))
                .Concat(organisations
                    .Where(o => !users.Any(u => u.Organisation == o.Name && !u.IsDisabled))
                    .Select(o => new Notification("warning", o.Name, "No active users yet", Url.Action("CreateUser", "Admin")!)))
                .Take(MaxItems)
                .ToList();
        }

        if (await Can(Policies.ScreenBrands))
        {
            var screenings = await services.GetRequiredService<ScreeningService>().ListAsync(cancellationToken);
            return screenings
                .Where(s => s.Status is ScreeningStatus.AwaitingReview or ScreeningStatus.NeedsDiscussion)
                .Select(s => s.Status == ScreeningStatus.NeedsDiscussion
                    ? new Notification("warning", s.ProposedName, "Marked for discussion", Url.Action("Details", "Screenings", new { id = s.Id })!)
                    : new Notification("info", s.ProposedName, $"{s.PendingCount} match(es) to assess", Url.Action("Details", "Screenings", new { id = s.Id })!))
                .Take(MaxItems)
                .ToList();
        }

        if (await Can(Policies.ReviewPairs))
        {
            var reviews = await services.GetRequiredService<CatalogueReviewService>().ListAsync(cancellationToken);
            var items = new List<Notification>();

            if (reviews.FirstOrDefault(r => r.Status is ReviewRunStatus.Queued or ReviewRunStatus.Running) is { } active)
                items.Add(new Notification("info", "Catalogue review in progress", $"Requested {active.RequestedAt:d MMM HH:mm} UTC", Url.Action("Details", "Reviews", new { id = active.Id })!));

            if (reviews.FirstOrDefault() is { Status: ReviewRunStatus.Failed } failed)
                items.Add(new Notification("danger", "The latest catalogue review failed", failed.FailureReason ?? "See the review for details", Url.Action("Details", "Reviews", new { id = failed.Id })!));

            if (reviews.FirstOrDefault(r => r.Status == ReviewRunStatus.Completed) is { PendingCount: > 0 } latest)
                items.Add(new Notification("warning", $"{latest.PendingCount} pair(s) waiting for a decision", "In the latest completed review", Url.Action("Details", "Reviews", new { id = latest.Id, status = PairStatus.Pending })!));

            return items;
        }

        return [];
    }
}

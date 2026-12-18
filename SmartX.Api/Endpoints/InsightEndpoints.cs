using SmartX.Api.Models;
using SmartX.Api.Services;

namespace SmartX.Api.Endpoints;

// represents the search term sent by the dashboard
public record SearchActivityRequest(string Term);

// provides dashboard insights and learned patterns through the API endpoints
// also, it records user searches so the predictive engine can learn from them
public static class InsightEndpoints
{
    public static void MapInsightEndpoints(this WebApplication app)
    {
        // group related insight routes under /insights
        var insights = app.MapGroup("/insights");

        // return the highest-ranked dashboard insights
        insights.MapGet("/", (InsightService service) => Results.Ok(service.GetInsights()));

        // return all recorded patterns for diagnostics
        insights.MapGet("/patterns", (PredictiveActionEngine engine) => Results.Ok(engine.GetPatterns()));

        // record searches as user actions for the predictive engine
        app.MapPost("/activity/search", (SearchActivityRequest request, PredictiveActionEngine engine) =>
        {
            var term = request.Term?.Trim().ToLowerInvariant();
            if (string.IsNullOrEmpty(term))
            {
                return Results.BadRequest("Search term is empty.");
            }

            engine.RecordUserAction(new FollowUpAction(FollowUpKinds.Search, term, string.Empty, false));
            return Results.NoContent();
        });
    }
}
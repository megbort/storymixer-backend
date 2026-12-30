using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StoryMixer.Api.Data;
using StoryMixer.Api.Entities;
using StoryMixer.Api.Features.Auth;

namespace StoryMixer.Api.Features.Stories;

public static class StoryEndpoints
{
    public static IEndpointRouteBuilder MapStoryEndpoints(this IEndpointRouteBuilder app)
    {
        var stories = app.MapGroup("/stories").WithTags("Stories").RequireAuthorization();

        stories.MapPost("/", CreateStory);
        stories.MapGet("/", ListStories);
        stories.MapGet("/{id:guid}", GetStory);
        stories.MapDelete("/{id:guid}", DeleteStory);
        stories.MapDelete("/", DeleteAllStories);

        return app;
    }

    private static async Task<IResult> CreateStory(
        CreateStoryRequest request,
        ClaimsPrincipal principal,
        AppDbContext db,
        TimeProvider timeProvider)
    {
        if (!principal.TryGetUserId(out var userId))
        {
            return Results.Unauthorized();
        }

        var existing = await db.Stories.AsNoTracking().SingleOrDefaultAsync(story => story.Id == request.Id);
        if (existing is not null)
        {
            return ExistingStoryResult(existing, userId);
        }

        var now = timeProvider.GetUtcNow();
        var createdAt = request.CreatedAt is { } requested && requested > DateTimeOffset.UnixEpoch && requested < now
            ? requested.ToUniversalTime()
            : now;
        var story = new Story
        {
            Id = request.Id,
            UserId = userId,
            TemplateId = request.TemplateId,
            Title = request.Title,
            Result = request.Result,
            Answers = request.Answers,
            CreatedAt = createdAt,
        };

        db.Stories.Add(story);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // A concurrent request with the same id won the insert.
            var winner = await db.Stories.AsNoTracking().SingleOrDefaultAsync(saved => saved.Id == request.Id);
            return winner is null
                ? Results.Conflict(new { error = "A story with this id was just changed. Please try again." })
                : ExistingStoryResult(winner, userId);
        }

        return Results.Created($"/stories/{story.Id}", StoryResponse.From(story));
    }

    private static IResult ExistingStoryResult(Story story, Guid userId) =>
        story.UserId == userId
            ? Results.Ok(StoryResponse.From(story))
            : Results.Conflict(new { error = "A story with this id already exists." });

    private static async Task<IResult> ListStories(ClaimsPrincipal principal, AppDbContext db)
    {
        if (!principal.TryGetUserId(out var userId))
        {
            return Results.Unauthorized();
        }

        var stories = await db.Stories
            .AsNoTracking()
            .Where(story => story.UserId == userId)
            .OrderByDescending(story => story.CreatedAt)
            .ToListAsync();

        return Results.Ok(stories.Select(StoryResponse.From));
    }

    private static async Task<IResult> GetStory(Guid id, ClaimsPrincipal principal, AppDbContext db)
    {
        if (!principal.TryGetUserId(out var userId))
        {
            return Results.Unauthorized();
        }

        var story = await db.Stories
            .AsNoTracking()
            .SingleOrDefaultAsync(story => story.Id == id && story.UserId == userId);

        return story is null ? Results.NotFound() : Results.Ok(StoryResponse.From(story));
    }

    private static async Task<IResult> DeleteStory(Guid id, ClaimsPrincipal principal, AppDbContext db)
    {
        if (!principal.TryGetUserId(out var userId))
        {
            return Results.Unauthorized();
        }

        var deleted = await db.Stories
            .Where(story => story.Id == id && story.UserId == userId)
            .ExecuteDeleteAsync();

        return deleted == 0 ? Results.NotFound() : Results.NoContent();
    }

    private static async Task<IResult> DeleteAllStories(ClaimsPrincipal principal, AppDbContext db)
    {
        if (!principal.TryGetUserId(out var userId))
        {
            return Results.Unauthorized();
        }

        await db.Stories.Where(story => story.UserId == userId).ExecuteDeleteAsync();

        return Results.NoContent();
    }
}

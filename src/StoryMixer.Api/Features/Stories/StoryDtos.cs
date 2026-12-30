using System.ComponentModel.DataAnnotations;
using StoryMixer.Api.Entities;

namespace StoryMixer.Api.Features.Stories;

public record CreateStoryRequest(
    Guid Id,
    [property: Required, MaxLength(50)] string TemplateId,
    [property: Required, MaxLength(200)] string Title,
    [property: Required, MaxLength(10_000)] string Result,
    [property: Required] Dictionary<string, string> Answers,
    DateTimeOffset? CreatedAt) : IValidatableObject
{
    public const int MaxAnswers = 30;
    public const int MaxAnswerLength = 100;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Id == Guid.Empty)
        {
            yield return new ValidationResult("Id is required.", [nameof(Id)]);
        }

        if (ContainsNul(TemplateId) || ContainsNul(Title) || ContainsNul(Result))
        {
            yield return new ValidationResult("Text must not contain null characters.", [nameof(TemplateId), nameof(Title), nameof(Result)]);
        }

        if (Answers is null)
        {
            yield break;
        }

        if (Answers.Count > MaxAnswers)
        {
            yield return new ValidationResult($"At most {MaxAnswers} answers are allowed.", [nameof(Answers)]);
        }

        if (Answers.Values.Any(value => value is null))
        {
            yield return new ValidationResult("Answer values are required.", [nameof(Answers)]);
            yield break;
        }

        if (Answers.Any(answer => answer.Key.Length > MaxAnswerLength || answer.Value.Length > MaxAnswerLength))
        {
            yield return new ValidationResult(
                $"Answer ids and values must be at most {MaxAnswerLength} characters.", [nameof(Answers)]);
        }

        if (Answers.Any(answer => ContainsNul(answer.Key) || ContainsNul(answer.Value)))
        {
            yield return new ValidationResult("Answers must not contain null characters.", [nameof(Answers)]);
        }
    }

    // PostgreSQL rejects U+0000 in text and jsonb.
    private static bool ContainsNul(string? text) => text?.Contains('\0') == true;
}

public record StoryResponse(
    Guid Id,
    string TemplateId,
    string Title,
    string Result,
    Dictionary<string, string> Answers,
    DateTimeOffset CreatedAt)
{
    public static StoryResponse From(Story story) =>
        new(story.Id, story.TemplateId, story.Title, story.Result, story.Answers, story.CreatedAt);
}

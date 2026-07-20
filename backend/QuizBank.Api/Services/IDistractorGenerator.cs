namespace QuizBank.Api.Services;

public record DistractorResult(IReadOnlyList<string> Distractors, IReadOnlyList<string> Explanations);

public record FactCheckResult(string? Concern, string? SuggestedAnswer = null);

public interface IDistractorGenerator
{
    Task<DistractorResult> GenerateAsync(
        string questionText,
        string categoryName,
        IReadOnlyList<string> correctAnswers,
        int distractorCount,
        IReadOnlyList<string> rejectedCandidates,
        CancellationToken cancellationToken);

    Task<FactCheckResult> FactCheckAnswerAsync(
        string questionText,
        string categoryName,
        string correctAnswer,
        CancellationToken cancellationToken);

    Task<FactCheckResult> FactCheckClaimAsync(
        string questionText,
        string categoryName,
        string claimedAnswer,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> FindSuspectDistractorsAsync(
        string questionText,
        string categoryName,
        IReadOnlyList<string> correctAnswers,
        IReadOnlyList<string> distractors,
        CancellationToken cancellationToken);
}

public class DistractorGenerationException(string message, Exception? inner = null)
    : Exception(message, inner);

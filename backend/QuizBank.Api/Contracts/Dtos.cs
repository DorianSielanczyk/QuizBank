using QuizBank.Api.Models;
using QuizBank.Api.Services;

namespace QuizBank.Api.Contracts;

public record CategoryDto(int Id, string Name, int QuestionCount, int ReadyCount, int FlaggedCount);

public record CategoryRequest(string Name);

public record AnswerOptionDto(
    int Id, string Text, bool IsCorrect, string? Explanation,
    string? Concern, string? SuggestedText, bool Confirmed);

public record QuestionDto(
    int Id,
    int CategoryId,
    string Text,
    string CorrectAnswerText,
    DateTime CreatedAt,
    string Status,
    string? GenerationError,
    string? ExplanationText,
    string? AnswerConcern,
    string? SuggestedAnswer,
    bool AnswerConfirmed,
    string Language,
    bool IsMultiSelect,
    IReadOnlyList<AnswerOptionDto> Options)
{
    public static QuestionDto From(Question q) => new(
        q.Id,
        q.CategoryId,
        q.Text,
        q.CorrectAnswerText,
        q.CreatedAt,
        q.Status.ToString(),
        q.GenerationError,
        q.ExplanationText,
        q.AnswerConcern,
        q.SuggestedAnswer,
        q.AnswerConfirmed,
        LanguageDetector.LanguageCode(q.Text, q.CorrectAnswerText),
        q.IsMultiSelect,
        q.Options.Select(o => new AnswerOptionDto(
            o.Id, o.Text, o.IsCorrect, o.Explanation, o.Concern, o.SuggestedText, o.Confirmed)).ToList());
}

public record CreateQuestionRequest(
    int CategoryId,
    string Text,
    string? CorrectAnswerText = null,
    bool IsMultiSelect = false,
    List<string>? CorrectAnswers = null);

public record UpdateQuestionRequest(
    int CategoryId,
    string Text,
    string? CorrectAnswerText = null,
    bool IsMultiSelect = false,
    List<string>? CorrectAnswers = null);

public record QuizQuestionDto(
    int Id, string Text, string? ExplanationText, string? AnswerConcern, string Language,
    bool IsMultiSelect, IReadOnlyList<AnswerOptionDto> Options);

public record UpdateAnswerOptionRequest(string Text);

public record RecordAttemptRequest(int QuestionId, bool WasCorrect);

public record CategoryStatsDto(
    int CategoryId,
    string Name,
    int QuestionCount,
    int TotalAttempts,
    int CorrectAttempts,
    DateTime? LastPracticedAt);

namespace QuizBank.Api.Models;

public enum GenerationStatus
{
    Pending = 0,
    Ready = 1,
    Failed = 2,
}

public class Question
{
    public int Id { get; set; }
    public int CategoryId { get; set; }
    public required string Text { get; set; }
    public required string CorrectAnswerText { get; set; }
    public bool IsMultiSelect { get; set; }
    public DateTime CreatedAt { get; set; }
    public GenerationStatus Status { get; set; }
    public string? GenerationError { get; set; }
    public string? ExplanationText { get; set; }
    public string? AnswerConcern { get; set; }
    public string? SuggestedAnswer { get; set; }
    public bool AnswerConfirmed { get; set; }

    // Null marks questions still needing a check with the current fact-check method.
    public DateTime? FactCheckedAt { get; set; }

    public Category? Category { get; set; }
    public List<AnswerOption> Options { get; set; } = [];
}

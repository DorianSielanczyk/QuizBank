namespace QuizBank.Api.Models;

public class AnswerOption
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public required string Text { get; set; }
    public bool IsCorrect { get; set; }
    public string? Explanation { get; set; }
    public string? Concern { get; set; }
    public string? SuggestedText { get; set; }
    public bool Confirmed { get; set; }

    public Question? Question { get; set; }
}

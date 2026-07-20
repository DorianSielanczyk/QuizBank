namespace QuizBank.Api.Models;

public class AnswerAttempt
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public bool WasCorrect { get; set; }
    public DateTime AnsweredAt { get; set; }

    public Question? Question { get; set; }
}

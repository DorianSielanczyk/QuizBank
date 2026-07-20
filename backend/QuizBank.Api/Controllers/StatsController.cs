using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizBank.Api.Contracts;
using QuizBank.Api.Data;
using QuizBank.Api.Models;

namespace QuizBank.Api.Controllers;

[ApiController]
[Route("api")]
public class StatsController(QuizDbContext db) : ControllerBase
{
    [HttpPost("attempts")]
    public async Task<IActionResult> RecordAttempt(RecordAttemptRequest request)
    {
        if (!await db.Questions.AnyAsync(q => q.Id == request.QuestionId))
        {
            return ValidationProblem($"Question {request.QuestionId} does not exist.");
        }

        db.AnswerAttempts.Add(new AnswerAttempt
        {
            QuestionId = request.QuestionId,
            WasCorrect = request.WasCorrect,
            AnsweredAt = DateTime.UtcNow,
        });
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("stats")]
    public async Task<IReadOnlyList<CategoryStatsDto>> GetStats()
    {
        return await db.Categories
            .OrderBy(c => c.Name)
            .Select(c => new CategoryStatsDto(
                c.Id,
                c.Name,
                c.Questions.Count,
                db.AnswerAttempts.Count(a => a.Question!.CategoryId == c.Id),
                db.AnswerAttempts.Count(a => a.Question!.CategoryId == c.Id && a.WasCorrect),
                db.AnswerAttempts
                    .Where(a => a.Question!.CategoryId == c.Id)
                    .Max(a => (DateTime?)a.AnsweredAt)))
            .ToListAsync();
    }
}

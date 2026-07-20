using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizBank.Api.Contracts;
using QuizBank.Api.Data;
using QuizBank.Api.Models;

namespace QuizBank.Api.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(QuizDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IReadOnlyList<CategoryDto>> GetAll()
    {
        return await db.Categories
            .OrderBy(c => c.Name)
            .Select(c => new CategoryDto(
                c.Id,
                c.Name,
                c.Questions.Count,
                c.Questions.Count(q => q.Status == GenerationStatus.Ready
                    && q.AnswerConcern == null
                    && !q.Options.Any(o => o.IsCorrect && o.Concern != null)),
                c.Questions.Count(q => q.AnswerConcern != null
                    || q.Options.Any(o => o.IsCorrect && o.Concern != null))))
            .ToListAsync();
    }

    [HttpPost]
    public async Task<ActionResult<CategoryDto>> Create(CategoryRequest request)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return ValidationProblem("Category name must not be empty.");
        }

        if (await db.Categories.AnyAsync(c => c.Name == name))
        {
            return Conflict(new ProblemDetails { Detail = $"A category named \"{name}\" already exists." });
        }

        var category = new Category { Name = name };
        db.Categories.Add(category);
        await db.SaveChangesAsync();

        return CreatedAtAction(nameof(GetAll), new CategoryDto(category.Id, category.Name, 0, 0, 0));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<CategoryDto>> Rename(int id, CategoryRequest request)
    {
        var name = request.Name.Trim();
        if (name.Length == 0)
        {
            return ValidationProblem("Category name must not be empty.");
        }

        var category = await db.Categories.FindAsync(id);
        if (category is null)
        {
            return NotFound();
        }

        if (await db.Categories.AnyAsync(c => c.Id != id && c.Name == name))
        {
            return Conflict(new ProblemDetails { Detail = $"A category named \"{name}\" already exists." });
        }

        category.Name = name;
        await db.SaveChangesAsync();

        var counts = await db.Questions
            .Where(q => q.CategoryId == id)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Total = g.Count(),
                Ready = g.Count(q => q.Status == GenerationStatus.Ready
                    && q.AnswerConcern == null
                    && !q.Options.Any(o => o.IsCorrect && o.Concern != null)),
                Flagged = g.Count(q => q.AnswerConcern != null
                    || q.Options.Any(o => o.IsCorrect && o.Concern != null)),
            })
            .FirstOrDefaultAsync();

        return new CategoryDto(
            category.Id, category.Name, counts?.Total ?? 0, counts?.Ready ?? 0, counts?.Flagged ?? 0);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var category = await db.Categories.FindAsync(id);
        if (category is null)
        {
            return NotFound();
        }

        db.Categories.Remove(category);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id:int}/questions")]
    public async Task<ActionResult<IReadOnlyList<QuestionDto>>> GetQuestions(int id)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == id))
        {
            return NotFound();
        }

        var questions = await db.Questions
            .Where(q => q.CategoryId == id)
            .Include(q => q.Options)
            .OrderByDescending(q => q.CreatedAt)
            .ToListAsync();

        return questions.Select(QuestionDto.From).ToList();
    }

    [HttpGet("{id:int}/quiz")]
    public async Task<ActionResult<IReadOnlyList<QuizQuestionDto>>> GetQuiz(int id)
    {
        if (!await db.Categories.AnyAsync(c => c.Id == id))
        {
            return NotFound();
        }

        var questions = await db.Questions
            .Where(q => q.CategoryId == id
                && q.Status == GenerationStatus.Ready
                && q.AnswerConcern == null
                && !q.Options.Any(o => o.IsCorrect && o.Concern != null))
            .Include(q => q.Options)
            .ToListAsync();

        return questions
            .Select(q => new QuizQuestionDto(
                q.Id,
                q.Text,
                q.ExplanationText,
                q.AnswerConcern,
                Services.LanguageDetector.LanguageCode(q.Text, q.CorrectAnswerText),
                q.IsMultiSelect,
                q.Options.Select(o => new AnswerOptionDto(
                    o.Id, o.Text, o.IsCorrect, o.Explanation, o.Concern, o.SuggestedText, o.Confirmed)).ToList()))
            .ToList();
    }
}

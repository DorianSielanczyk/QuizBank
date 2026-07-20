using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuizBank.Api.Contracts;
using QuizBank.Api.Data;
using QuizBank.Api.Models;
using QuizBank.Api.Services;

namespace QuizBank.Api.Controllers;

[ApiController]
[Route("api/questions")]
public class QuestionsController(QuizDbContext db, DistractorGenerationQueue queue) : ControllerBase
{
    [HttpGet("{id:int}")]
    public async Task<ActionResult<QuestionDto>> Get(int id)
    {
        var question = await db.Questions
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id);

        return question is null ? NotFound() : QuestionDto.From(question);
    }

    private static List<string>? ExtractAnswers(
        List<string>? correctAnswers, string? correctAnswerText, bool isMultiSelect, out string? error)
    {
        var answers = (correctAnswers is { Count: > 0 }
                ? correctAnswers
                : [correctAnswerText ?? ""])
            .Select(a => a.Trim())
            .Where(a => a.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (answers.Count == 0)
        {
            error = "At least one correct answer is required.";
            return null;
        }
        if (answers.Count > 4)
        {
            error = "A question can have at most 4 correct answers.";
            return null;
        }
        if (!isMultiSelect && answers.Count != 1)
        {
            error = "A single-choice question must have exactly one correct answer.";
            return null;
        }

        error = null;
        return answers;
    }

    [HttpPost]
    public async Task<ActionResult<QuestionDto>> Create(CreateQuestionRequest request)
    {
        var text = request.Text.Trim();
        if (text.Length == 0)
        {
            return ValidationProblem("Question text must not be empty.");
        }

        var answers = ExtractAnswers(
            request.CorrectAnswers, request.CorrectAnswerText, request.IsMultiSelect, out var answersError);
        if (answers is null)
        {
            return ValidationProblem(answersError!);
        }

        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId))
        {
            return ValidationProblem($"Category {request.CategoryId} does not exist.");
        }

        var question = new Question
        {
            CategoryId = request.CategoryId,
            Text = text,
            CorrectAnswerText = string.Join("; ", answers),
            IsMultiSelect = request.IsMultiSelect && answers.Count > 1,
            CreatedAt = DateTime.UtcNow,
            Status = GenerationStatus.Pending,
        };
        question.Options.AddRange(answers.Select(a => new AnswerOption { Text = a, IsCorrect = true }));

        db.Questions.Add(question);
        await db.SaveChangesAsync();
        queue.Enqueue(question.Id);

        return CreatedAtAction(nameof(Get), new { id = question.Id }, QuestionDto.From(question));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<QuestionDto>> Update(int id, UpdateQuestionRequest request)
    {
        var text = request.Text.Trim();
        if (text.Length == 0)
        {
            return ValidationProblem("Question text must not be empty.");
        }

        var answers = ExtractAnswers(
            request.CorrectAnswers, request.CorrectAnswerText, request.IsMultiSelect, out var answersError);
        if (answers is null)
        {
            return ValidationProblem(answersError!);
        }

        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId))
        {
            return ValidationProblem($"Category {request.CategoryId} does not exist.");
        }

        var question = await db.Questions
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (question is null)
        {
            return NotFound();
        }

        var currentAnswers = question.Options
            .Where(o => o.IsCorrect)
            .OrderBy(o => o.Id)
            .Select(o => o.Text)
            .ToList();
        if (currentAnswers.Count == 0)
        {
            currentAnswers = [question.CorrectAnswerText];
        }

        var effectiveMulti = request.IsMultiSelect && answers.Count > 1;
        var contentChanged = question.Text != text
            || question.IsMultiSelect != effectiveMulti
            || !currentAnswers.SequenceEqual(answers);

        question.CategoryId = request.CategoryId;
        question.Text = text;
        question.IsMultiSelect = effectiveMulti;
        question.CorrectAnswerText = string.Join("; ", answers);

        if (contentChanged)
        {
            question.Options.Clear();
            question.Options.AddRange(answers.Select(a => new AnswerOption { Text = a, IsCorrect = true }));
            question.ExplanationText = null;
            question.AnswerConcern = null;
            question.SuggestedAnswer = null;
            question.AnswerConfirmed = false;
            question.Status = GenerationStatus.Pending;
            question.GenerationError = null;
        }

        await db.SaveChangesAsync();

        if (contentChanged)
        {
            queue.Enqueue(question.Id);
        }

        return QuestionDto.From(question);
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var question = await db.Questions.FindAsync(id);
        if (question is null)
        {
            return NotFound();
        }

        db.Questions.Remove(question);
        await db.SaveChangesAsync();
        return NoContent();
    }

    [HttpPut("/api/answer-options/{id:int}")]
    public async Task<ActionResult<QuestionDto>> UpdateAnswerOption(int id, UpdateAnswerOptionRequest request)
    {
        var text = request.Text.Trim();
        if (text.Length == 0)
        {
            return ValidationProblem("Answer option text must not be empty.");
        }

        var option = await db.AnswerOptions
            .Include(o => o.Question!)
            .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (option is null)
        {
            return NotFound();
        }

        var question = option.Question!;
        if (question.Options.Any(o => o.Id != id
                && string.Equals(o.Text.Trim(), text, StringComparison.OrdinalIgnoreCase)))
        {
            return ValidationProblem("Another option of this question already has that text.");
        }

        option.Text = text;
        if (option.IsCorrect)
        {
            question.CorrectAnswerText = string.Join("; ", question.Options
                .Where(o => o.IsCorrect)
                .OrderBy(o => o.Id)
                .Select(o => o.Text));
            question.AnswerConcern = null;
            question.SuggestedAnswer = null;
            question.AnswerConfirmed = false;
            option.Concern = null;
            option.SuggestedText = null;
            option.Confirmed = false;
        }

        await db.SaveChangesAsync();
        return QuestionDto.From(question);
    }

    [HttpPost("{id:int}/regenerate")]
    public async Task<ActionResult<QuestionDto>> Regenerate(int id)
    {
        var question = await db.Questions
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (question is null)
        {
            return NotFound();
        }

        foreach (var stale in question.Options.Where(o => !o.IsCorrect).ToList())
        {
            question.Options.Remove(stale);
        }
        question.ExplanationText = null;
        question.AnswerConcern = null;
        question.SuggestedAnswer = null;
        question.Status = GenerationStatus.Pending;
        question.GenerationError = null;
        await db.SaveChangesAsync();

        queue.Enqueue(question.Id);
        return QuestionDto.From(question);
    }

    [HttpPost("{id:int}/accept-suggestion")]
    public async Task<ActionResult<QuestionDto>> AcceptSuggestion(int id)
    {
        var question = await db.Questions
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (question is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(question.SuggestedAnswer))
        {
            return ValidationProblem("This question has no AI-suggested answer to accept.");
        }

        question.CorrectAnswerText = question.SuggestedAnswer;
        question.Options.Clear();
        question.Options.Add(new AnswerOption { Text = question.CorrectAnswerText, IsCorrect = true });
        question.ExplanationText = null;
        question.AnswerConcern = null;
        question.SuggestedAnswer = null;
        question.AnswerConfirmed = false;
        question.FactCheckedAt = null;
        question.Status = GenerationStatus.Pending;
        question.GenerationError = null;
        await db.SaveChangesAsync();

        queue.Enqueue(question.Id);
        return QuestionDto.From(question);
    }

    [HttpPost("/api/answer-options/{id:int}/accept-suggestion")]
    public async Task<ActionResult<QuestionDto>> AcceptOptionSuggestion(int id)
    {
        var option = await db.AnswerOptions
            .Include(o => o.Question!)
            .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (option is null)
        {
            return NotFound();
        }
        if (!option.IsCorrect || string.IsNullOrWhiteSpace(option.SuggestedText))
        {
            return ValidationProblem("This option has no AI-suggested replacement to accept.");
        }

        var question = option.Question!;
        var suggestionAlreadyExists = question.Options.Any(o =>
            o.IsCorrect && o.Id != option.Id &&
            string.Equals(o.Text.Trim(), option.SuggestedText.Trim(), StringComparison.OrdinalIgnoreCase));

        if (suggestionAlreadyExists)
        {
            question.Options.Remove(option);
            var remaining = question.Options.Where(o => o.IsCorrect).OrderBy(o => o.Id).ToList();
            if (remaining.Count == 1)
            {
                question.IsMultiSelect = false;
                question.AnswerConcern = remaining[0].Concern;
                question.SuggestedAnswer = remaining[0].SuggestedText;
                question.AnswerConfirmed = remaining[0].Confirmed;
                remaining[0].Concern = null;
                remaining[0].SuggestedText = null;
            }
        }
        else
        {
            option.Text = option.SuggestedText;
            option.Concern = null;
            option.SuggestedText = null;
            option.Confirmed = false;
        }

        question.CorrectAnswerText = string.Join("; ", question.Options
            .Where(o => o.IsCorrect).OrderBy(o => o.Id).Select(o => o.Text));

        foreach (var stale in question.Options.Where(o => !o.IsCorrect).ToList())
        {
            question.Options.Remove(stale);
        }
        question.ExplanationText = null;
        question.FactCheckedAt = null;
        question.Status = GenerationStatus.Pending;
        question.GenerationError = null;
        await db.SaveChangesAsync();

        queue.Enqueue(question.Id);
        return QuestionDto.From(question);
    }

    [HttpDelete("/api/answer-options/{id:int}")]
    public async Task<ActionResult<QuestionDto>> RemoveCorrectAnswer(int id)
    {
        var option = await db.AnswerOptions
            .Include(o => o.Question!)
            .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (option is null)
        {
            return NotFound();
        }

        var question = option.Question!;
        if (!option.IsCorrect || !question.IsMultiSelect)
        {
            return ValidationProblem("Only correct answers of multi-select questions can be removed.");
        }
        if (question.Options.Count(o => o.IsCorrect) < 2)
        {
            return ValidationProblem("A question must keep at least one correct answer.");
        }

        question.Options.Remove(option);

        var remaining = question.Options.Where(o => o.IsCorrect).OrderBy(o => o.Id).ToList();
        question.CorrectAnswerText = string.Join("; ", remaining.Select(o => o.Text));

        if (remaining.Count == 1)
        {
            question.IsMultiSelect = false;
            question.AnswerConcern = remaining[0].Concern;
            question.SuggestedAnswer = remaining[0].SuggestedText;
            question.AnswerConfirmed = remaining[0].Confirmed;
            remaining[0].Concern = null;
            remaining[0].SuggestedText = null;
        }

        foreach (var stale in question.Options.Where(o => !o.IsCorrect).ToList())
        {
            question.Options.Remove(stale);
        }
        question.ExplanationText = null;
        question.Status = GenerationStatus.Pending;
        question.GenerationError = null;
        await db.SaveChangesAsync();

        queue.Enqueue(question.Id);
        return QuestionDto.From(question);
    }

    [HttpPost("/api/answer-options/{id:int}/confirm")]
    public async Task<ActionResult<QuestionDto>> ConfirmOption(int id)
    {
        var option = await db.AnswerOptions
            .Include(o => o.Question!)
            .ThenInclude(q => q.Options)
            .FirstOrDefaultAsync(o => o.Id == id);
        if (option is null)
        {
            return NotFound();
        }
        if (!option.IsCorrect)
        {
            return ValidationProblem("Only correct answers can be confirmed.");
        }

        option.Concern = null;
        option.SuggestedText = null;
        option.Confirmed = true;
        await db.SaveChangesAsync();

        return QuestionDto.From(option.Question!);
    }

    [HttpPost("{id:int}/confirm-answer")]
    public async Task<ActionResult<QuestionDto>> ConfirmAnswer(int id)
    {
        var question = await db.Questions
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == id);
        if (question is null)
        {
            return NotFound();
        }

        question.AnswerConcern = null;
        question.SuggestedAnswer = null;
        question.AnswerConfirmed = true;
        await db.SaveChangesAsync();

        return QuestionDto.From(question);
    }
}

using Microsoft.EntityFrameworkCore;
using QuizBank.Api.Data;
using QuizBank.Api.Models;

namespace QuizBank.Api.Services;

public class DistractorGenerationWorker(
    DistractorGenerationQueue queue,
    IServiceScopeFactory scopeFactory,
    ILogger<DistractorGenerationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await RequeuePendingFromDatabaseAsync(stoppingToken);
        await FactCheckBackfillAsync(stoppingToken);

        await foreach (var questionId in queue.DequeueAllAsync(stoppingToken))
        {
            try
            {
                await ProcessQuestionAsync(questionId, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Unexpected error while generating distractors for question {Id}", questionId);
            }
        }
    }

    private async Task RequeuePendingFromDatabaseAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizDbContext>();

        var missingExplanation = await db.Questions
            .Where(q => q.Status == GenerationStatus.Ready && q.ExplanationText == null)
            .ToListAsync(cancellationToken);
        foreach (var question in missingExplanation)
        {
            question.Status = GenerationStatus.Pending;
        }
        if (missingExplanation.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogInformation(
                "Queued {Count} question(s) without explanations for regeneration", missingExplanation.Count);
        }

        var pendingIds = await db.Questions
            .Where(q => q.Status == GenerationStatus.Pending)
            .Select(q => q.Id)
            .ToListAsync(cancellationToken);

        foreach (var id in pendingIds)
        {
            queue.Enqueue(id);
        }

        if (pendingIds.Count > 0)
        {
            logger.LogInformation("Re-enqueued {Count} pending questions from the database", pendingIds.Count);
        }
    }

    private async Task ProcessQuestionAsync(int questionId, CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
        var generator = scope.ServiceProvider.GetRequiredService<IDistractorGenerator>();

        var question = await db.Questions
            .Include(q => q.Category)
            .Include(q => q.Options)
            .FirstOrDefaultAsync(q => q.Id == questionId, cancellationToken);

        if (question is null || question.Status != GenerationStatus.Pending)
        {
            return;
        }

        try
        {
            var correctOptions = question.Options.Where(o => o.IsCorrect).OrderBy(o => o.Id).ToList();
            if (correctOptions.Count == 0)
            {
                var legacy = new AnswerOption { Text = question.CorrectAnswerText, IsCorrect = true };
                question.Options.Add(legacy);
                correctOptions.Add(legacy);
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var duplicate in correctOptions.Where(o => !seen.Add(o.Text.Trim())).ToList())
            {
                logger.LogInformation(
                    "Removing duplicate correct answer \"{Text}\" from question {Id}", duplicate.Text, question.Id);
                question.Options.Remove(duplicate);
                correctOptions.Remove(duplicate);
            }
            if (correctOptions.Count == 1 && question.IsMultiSelect)
            {
                question.IsMultiSelect = false;
                question.AnswerConcern = correctOptions[0].Concern;
                question.SuggestedAnswer = correctOptions[0].SuggestedText;
                question.AnswerConfirmed = correctOptions[0].Confirmed;
                correctOptions[0].Concern = null;
                correctOptions[0].SuggestedText = null;
            }
            question.CorrectAnswerText = string.Join("; ", correctOptions.Select(o => o.Text));

            var correctAnswers = correctOptions.Select(o => o.Text).ToList();
            var distractorCount = 4 - correctOptions.Count;

            if (!question.IsMultiSelect)
            {
                await ApplyFactCheckAsync(generator, question, cancellationToken);
            }
            else
            {
                await ApplyPerOptionFactCheckAsync(generator, question, correctOptions, cancellationToken);
            }

            var result = await GenerateVerifiedAsync(
                generator, question, correctAnswers, distractorCount, cancellationToken);

            foreach (var stale in question.Options.Where(o => !o.IsCorrect).ToList())
            {
                question.Options.Remove(stale);
            }
            question.Options.AddRange(result.Distractors.Select(d => new AnswerOption { Text = d, IsCorrect = false }));

            for (var i = 0; i < correctOptions.Count; i++)
            {
                correctOptions[i].Explanation = result.Explanations[i];
            }

            var duplicates = question.Options
                .GroupBy(o => o.Text.Trim(), StringComparer.OrdinalIgnoreCase)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key)
                .ToList();
            if (duplicates.Count > 0)
            {
                throw new DistractorGenerationException(
                    $"Duplicate answer options detected: {string.Join(" | ", duplicates)}.");
            }

            question.ExplanationText = question.IsMultiSelect ? null : result.Explanations[0];
            question.Status = GenerationStatus.Ready;
            question.GenerationError = null;
        }
        catch (Exception ex) when (ex is DistractorGenerationException or HttpRequestException or TaskCanceledException)
        {
            if (cancellationToken.IsCancellationRequested)
            {
                throw new OperationCanceledException(cancellationToken);
            }

            logger.LogWarning(ex, "Distractor generation failed for question {Id}", questionId);
            question.Status = GenerationStatus.Failed;
            question.GenerationError = ex.Message;
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task FactCheckBackfillAsync(CancellationToken cancellationToken)
    {
        using var scope = scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuizDbContext>();
        var generator = scope.ServiceProvider.GetRequiredService<IDistractorGenerator>();

        var unchecked_ = await db.Questions
            .Include(q => q.Category)
            .Where(q => q.Status == GenerationStatus.Ready && q.FactCheckedAt == null)
            .ToListAsync(cancellationToken);

        if (unchecked_.Count == 0)
        {
            return;
        }

        logger.LogInformation("Fact-check backfill: re-checking {Count} existing question(s)", unchecked_.Count);
        foreach (var question in unchecked_)
        {
            await ApplyFactCheckAsync(generator, question, cancellationToken);
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    private async Task ApplyPerOptionFactCheckAsync(
        IDistractorGenerator generator, Question question, IReadOnlyList<AnswerOption> correctOptions,
        CancellationToken cancellationToken)
    {
        question.AnswerConcern = null;
        question.SuggestedAnswer = null;

        foreach (var option in correctOptions)
        {
            if (option.Confirmed)
            {
                option.Concern = null;
                option.SuggestedText = null;
                continue;
            }

            try
            {
                var factCheck = await WithRetryAsync(
                    ct => generator.FactCheckClaimAsync(
                        question.Text, question.Category!.Name, option.Text, ct),
                    question.Id, $"claim-check ({option.Text})", cancellationToken);

                option.Concern = factCheck.Concern;
                option.SuggestedText = factCheck.Concern is null ? null : factCheck.SuggestedAnswer;

                if (factCheck.Concern is not null)
                {
                    logger.LogInformation(
                        "Claim check flagged answer \"{Answer}\" of question {Id}: {Concern}",
                        option.Text, question.Id, factCheck.Concern);
                }
            }
            catch (Exception ex) when (ex is DistractorGenerationException or HttpRequestException or TaskCanceledException
                                       && !cancellationToken.IsCancellationRequested)
            {
                logger.LogWarning(ex,
                    "Claim check failed for answer \"{Answer}\" of question {Id}; continuing without a verdict",
                    option.Text, question.Id);
                option.Concern = null;
                option.SuggestedText = null;
            }
        }

        question.FactCheckedAt = DateTime.UtcNow;
    }

    private async Task ApplyFactCheckAsync(
        IDistractorGenerator generator, Question question, CancellationToken cancellationToken)
    {
        if (question.AnswerConfirmed)
        {
            question.AnswerConcern = null;
            question.SuggestedAnswer = null;
            question.FactCheckedAt = DateTime.UtcNow;
            return;
        }

        try
        {
            var factCheck = await WithRetryAsync(
                ct => generator.FactCheckAnswerAsync(
                    question.Text, question.Category!.Name, question.CorrectAnswerText, ct),
                question.Id, "fact-check", cancellationToken);

            question.AnswerConcern = factCheck.Concern;
            question.SuggestedAnswer = factCheck.Concern is null ? null : factCheck.SuggestedAnswer;

            if (factCheck.Concern is not null)
            {
                logger.LogInformation(
                    "Fact-check flagged the correct answer of question {Id}: {Concern}",
                    question.Id, factCheck.Concern);
            }
        }
        catch (Exception ex) when (ex is DistractorGenerationException or HttpRequestException or TaskCanceledException
                                   && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Fact-check failed for question {Id}; continuing without a verdict", question.Id);
            question.AnswerConcern = null;
            question.SuggestedAnswer = null;
        }

        question.FactCheckedAt = DateTime.UtcNow;
    }

    private async Task<DistractorResult> GenerateVerifiedAsync(
        IDistractorGenerator generator, Question question, IReadOnlyList<string> correctAnswers,
        int distractorCount, CancellationToken cancellationToken)
    {
        var result = await WithRetryAsync(
            ct => generator.GenerateAsync(
                question.Text, question.Category!.Name, correctAnswers, distractorCount, [], ct),
            question.Id, "generation", cancellationToken);

        if (distractorCount == 0)
        {
            return result;
        }

        var suspects = await WithRetryAsync(
            ct => generator.FindSuspectDistractorsAsync(
                question.Text, question.Category!.Name, correctAnswers, result.Distractors, ct),
            question.Id, "verification", cancellationToken);

        if (suspects.Count == 0)
        {
            return result;
        }

        logger.LogInformation(
            "Verification flagged {Count} distractor(s) for question {Id} ({Suspects}); regenerating",
            suspects.Count, question.Id, string.Join(" | ", suspects));

        result = await WithRetryAsync(
            ct => generator.GenerateAsync(
                question.Text, question.Category!.Name, correctAnswers, distractorCount, suspects, ct),
            question.Id, "regeneration", cancellationToken);

        suspects = await WithRetryAsync(
            ct => generator.FindSuspectDistractorsAsync(
                question.Text, question.Category!.Name, correctAnswers, result.Distractors, ct),
            question.Id, "re-verification", cancellationToken);

        if (suspects.Count > 0)
        {
            throw new DistractorGenerationException(
                $"Could not produce {distractorCount} verified-incorrect answers; still flagged after regeneration: " +
                string.Join(" | ", suspects));
        }

        return result;
    }

    private async Task<T> WithRetryAsync<T>(
        Func<CancellationToken, Task<T>> operation, int questionId, string stage, CancellationToken cancellationToken)
    {
        try
        {
            return await operation(cancellationToken);
        }
        catch (Exception ex) when (ex is DistractorGenerationException or HttpRequestException or TaskCanceledException
                                   && !cancellationToken.IsCancellationRequested)
        {
            logger.LogInformation(ex, "First {Stage} attempt failed for question {Id}; retrying once", stage, questionId);
            await Task.Delay(TimeSpan.FromSeconds(2), cancellationToken);
            return await operation(cancellationToken);
        }
    }
}

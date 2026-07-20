using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace QuizBank.Api.Services;

public class GroqOptions
{
    public string ApiKey { get; set; } = "";
    public string Model { get; set; } = "llama-3.3-70b-versatile";
    public string FactCheckModel { get; set; } = "openai/gpt-oss-120b";
    public string BaseUrl { get; set; } = "https://api.groq.com/openai/v1/";
}

public class GroqDistractorGenerator(
    HttpClient httpClient,
    IOptions<GroqOptions> options,
    ILogger<GroqDistractorGenerator> logger) : IDistractorGenerator
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task<DistractorResult> GenerateAsync(
        string questionText, string categoryName, IReadOnlyList<string> correctAnswers,
        int distractorCount, IReadOnlyList<string> rejectedCandidates, CancellationToken cancellationToken)
    {
        var joinedAnswers = string.Join("; ", correctAnswers);
        var distractorInstruction = distractorCount > 0
            ? $"produce exactly {distractorCount} INCORRECT but highly plausible answer options. They must be " +
              "believable to someone who half-knows the topic, mutually distinct, and none of them may be " +
              "correct, match any of the correct answers, or be a rephrasing of one. " +
              "FORMAT RULE: each distractor must mirror the exact style, length, and format of the correct " +
              "answers. If a correct answer is a bare number like \"5\", every distractor is a bare number " +
              "like \"8\" — never a sentence. If it is a short phrase, distractors are short phrases of " +
              "similar length. Never add commentary, justification, or full sentences around the value. "
            : "produce NO distractors — the \"distractors\" array must be empty. ";

        var systemPrompt =
            "You write multiple-choice quiz content. Given a question, its category and its correct answer(s), " +
            distractorInstruction +
            $"OUTPUT LANGUAGE: {LanguageDetector.OutputLanguage(questionText, joinedAnswers)}. Write ALL output " +
            "in this language only, even if the question uses another language. Never mix languages or scripts. " +
            "Also write, for EACH correct answer, one very short explanation (1 sentence, 2 at most) of why " +
            "that specific answer is correct. Each explanation MUST directly state the specific fact — the " +
            "answer value itself must appear in it — optionally followed by one short justification clause. " +
            "Example: for 'How many Ballon d'Or awards has Cristiano Ronaldo won?' with answer '5', write " +
            "'Cristiano Ronaldo has won 5 Ballon d'Or awards, the most in his era alongside Messi's 8.' — NOT " +
            "generic background. No quiz meta-language such as \"the correct answer is\" or \"this option\". " +
            "Respond with JSON only, in the shape: " +
            "{\"distractors\": [\"...\"], \"explanations\": [\"...\"]} where \"explanations\" has exactly one " +
            "entry per correct answer, in the same order the correct answers are listed.";

        var rejectedNote = rejectedCandidates.Count > 0
            ? "\nIMPORTANT — the following candidates were already REJECTED because they are in fact " +
              "CORRECT answers to this question. Do NOT propose them (or trivial variants of them) again; " +
              $"choose distractors that are genuinely incorrect: {string.Join("; ", rejectedCandidates)}\n"
            : "";

        var userPrompt =
            $"Category: {categoryName}\n" +
            $"Question: {questionText}\n" +
            $"Correct answer(s), in order:\n{string.Join("\n", correctAnswers.Select((a, i) => $"{i + 1}. {a}"))}\n" +
            rejectedNote + "\n" +
            $"Return exactly {distractorCount} plausible but incorrect answers plus one short explanation per correct answer.";

        var content = await CompleteAsync(
            systemPrompt, userPrompt, temperature: 0.8, options.Value.Model, cancellationToken);
        var result = ParseGeneration(content, correctAnswers, distractorCount);

        var rejectedSet = rejectedCandidates.Select(r => r.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (result.Distractors.Any(d => rejectedSet.Contains(d.Trim())))
        {
            throw new DistractorGenerationException(
                "The model re-proposed a candidate that verification already rejected.");
        }

        return result;
    }

    public async Task<FactCheckResult> FactCheckAnswerAsync(
        string questionText, string categoryName, string correctAnswer, CancellationToken cancellationToken)
    {
        var language = LanguageDetector.OutputLanguage(questionText, correctAnswer);
        var answerSystemPrompt =
            "You are a subject-matter expert answering quiz questions. Answer the question concisely and " +
            "factually. If the true answer is a range or approximation, state the range. " +
            $"OUTPUT LANGUAGE: {language}. Answer in this language only, even if the question uses another " +
            "language. Respond with JSON only, in the shape: {\"answer\": \"...\"}";

        var answerUserPrompt =
            $"Category: {categoryName}\n" +
            $"Question: {questionText}";

        var referenceContent = await CompleteAsync(
            answerSystemPrompt, answerUserPrompt, temperature: 0.0, options.Value.FactCheckModel, cancellationToken);
        var referenceAnswer = ParseReferenceAnswer(referenceContent);

        var compareSystemPrompt =
            "You compare a quiz author's claimed correct answer against a reference answer to the same question. " +
            "Decide whether the claimed answer is substantively correct. Differences in wording, style, " +
            "abbreviations, or precision within a stated range are fine; contradictions in facts, numbers, " +
            "magnitudes, or meaning are NOT. " +
            "Respond with JSON only, in the shape: " +
            "{\"isClaimedAnswerCorrect\": true} when it is fine, or " +
            "{\"isClaimedAnswerCorrect\": false, \"correctAnswerStatement\": \"<ONE sentence stating what the " +
            $"correct answer should be, written in {language} only>\", " +
            "\"suggestedAnswer\": \"<the correct answer as a SHORT value suitable as a quiz answer option, " +
            $"in {language}, similar in length to the claimed answer>\"}} when it is not.";

        var compareUserPrompt =
            $"Question: {questionText}\n" +
            $"Claimed correct answer: {correctAnswer}\n" +
            $"Reference answer: {referenceAnswer}";

        var verdictContent = await CompleteAsync(
            compareSystemPrompt, compareUserPrompt, temperature: 0.0, options.Value.FactCheckModel, cancellationToken);
        return ParseFactCheck(verdictContent);
    }

    public async Task<FactCheckResult> FactCheckClaimAsync(
        string questionText, string categoryName, string claimedAnswer, CancellationToken cancellationToken)
    {
        var language = LanguageDetector.OutputLanguage(questionText, claimedAnswer);
        var systemPrompt =
            "You are a careful fact-checker for a quiz with multiple correct answers per question. You are " +
            "given the question and ONE answer the author claims is among the correct ones. Judge that single " +
            "claim on its own: is it definitely a correct answer to the question? Only flag it when it is " +
            "likely wrong or meaningfully inaccurate — not for style, abbreviations, or acceptable " +
            "simplifications. Respond with JSON only, in the shape: " +
            "{\"isClaimedAnswerCorrect\": true} when the claim holds, or " +
            "{\"isClaimedAnswerCorrect\": false, \"correctAnswerStatement\": \"<ONE sentence explaining what " +
            $"is wrong and what would be right, written in {language} only>\", " +
            "\"suggestedAnswer\": \"<a SHORT replacement value that IS a correct answer to the question, " +
            $"in {language}, similar in length to the claimed answer>\"}} when it does not.";

        var userPrompt =
            $"Category: {categoryName}\n" +
            $"Question (has multiple correct answers): {questionText}\n" +
            $"Claimed correct answer to judge: {claimedAnswer}";

        var content = await CompleteAsync(
            systemPrompt, userPrompt, temperature: 0.0, options.Value.FactCheckModel, cancellationToken);
        return ParseFactCheck(content);
    }

    internal static string ParseReferenceAnswer(string content)
    {
        ReferenceAnswerPayload? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<ReferenceAnswerPayload>(content, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new DistractorGenerationException("The reference-answer model did not return valid JSON.", ex);
        }

        var answer = parsed?.Answer?.Trim();
        if (string.IsNullOrWhiteSpace(answer))
        {
            throw new DistractorGenerationException("The reference-answer response was empty.");
        }

        return answer;
    }

    internal static FactCheckResult ParseFactCheck(string content)
    {
        FactCheckPayload? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<FactCheckPayload>(content, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new DistractorGenerationException("The fact-check model did not return valid JSON.", ex);
        }

        if (parsed?.IsClaimedAnswerCorrect is null)
        {
            throw new DistractorGenerationException("The fact-check response was missing a verdict.");
        }

        if (parsed.IsClaimedAnswerCorrect == true)
        {
            return new FactCheckResult(null);
        }

        var statement = parsed.CorrectAnswerStatement?.Trim();
        var suggested = parsed.SuggestedAnswer?.Trim();
        return new FactCheckResult(
            string.IsNullOrWhiteSpace(statement)
                ? "The AI could not confirm this answer but did not state an alternative."
                : statement,
            string.IsNullOrWhiteSpace(suggested) ? null : suggested);
    }

    private sealed class ReferenceAnswerPayload
    {
        [JsonPropertyName("answer")]
        public string? Answer { get; set; }
    }

    private sealed class FactCheckPayload
    {
        [JsonPropertyName("isClaimedAnswerCorrect")]
        public bool? IsClaimedAnswerCorrect { get; set; }

        [JsonPropertyName("correctAnswerStatement")]
        public string? CorrectAnswerStatement { get; set; }

        [JsonPropertyName("suggestedAnswer")]
        public string? SuggestedAnswer { get; set; }
    }

    public async Task<IReadOnlyList<string>> FindSuspectDistractorsAsync(
        string questionText, string categoryName, IReadOnlyList<string> correctAnswers,
        IReadOnlyList<string> distractors, CancellationToken cancellationToken)
    {
        var systemPrompt =
            "You are a strict fact-checker for multiple-choice quizzes. You are given a question, its correct " +
            "answer(s), and candidate wrong answers. For EACH candidate, decide whether it is definitely an " +
            "incorrect answer to the question. A candidate fails the check if it is actually correct, could " +
            "reasonably be considered correct, or is merely a rephrasing of any correct answer. " +
            "Respond with JSON only, in the shape: " +
            "{\"verdicts\": [{\"answer\": \"...\", \"isDefinitelyIncorrect\": true}, ...]} " +
            "with exactly one verdict per candidate, preserving the candidate text verbatim.";

        var userPrompt =
            $"Category: {categoryName}\n" +
            $"Question: {questionText}\n" +
            $"Correct answer(s): {string.Join("; ", correctAnswers)}\n" +
            $"Candidates:\n{string.Join("\n", distractors.Select((d, i) => $"{i + 1}. {d}"))}";

        var content = await CompleteAsync(
            systemPrompt, userPrompt, temperature: 0.0, options.Value.FactCheckModel, cancellationToken);
        return ParseSuspects(content, distractors);
    }

    private async Task<string> CompleteAsync(
        string systemPrompt, string userPrompt, double temperature, string model,
        CancellationToken cancellationToken)
    {
        var payload = new
        {
            model,
            messages = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt },
            },
            temperature,
            response_format = new { type = "json_object" },
        };

        using var response = await httpClient.PostAsJsonAsync("chat/completions", payload, JsonOptions, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            logger.LogWarning("Groq API returned {Status}: {Body}", (int)response.StatusCode, body);
            throw new DistractorGenerationException($"Groq API returned HTTP {(int)response.StatusCode}.");
        }

        try
        {
            var completion = JsonSerializer.Deserialize<ChatCompletionResponse>(body, JsonOptions);
            return completion?.Choices?.FirstOrDefault()?.Message?.Content
                ?? throw new DistractorGenerationException("Groq response contained no message content.");
        }
        catch (JsonException ex)
        {
            throw new DistractorGenerationException("Could not parse the Groq API response.", ex);
        }
    }

    internal static IReadOnlyList<string> ParseSuspects(string content, IReadOnlyList<string> distractors)
    {
        VerdictPayload? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<VerdictPayload>(content, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new DistractorGenerationException("The verification model did not return valid JSON.", ex);
        }

        var verdicts = parsed?.Verdicts ?? [];

        return distractors
            .Where(d => !verdicts.Any(v =>
                v.IsDefinitelyIncorrect == true &&
                string.Equals(v.Answer?.Trim(), d.Trim(), StringComparison.OrdinalIgnoreCase)))
            .ToList();
    }

    private sealed class VerdictPayload
    {
        [JsonPropertyName("verdicts")]
        public List<Verdict>? Verdicts { get; set; }

        public sealed class Verdict
        {
            [JsonPropertyName("answer")]
            public string? Answer { get; set; }

            [JsonPropertyName("isDefinitelyIncorrect")]
            public bool? IsDefinitelyIncorrect { get; set; }
        }
    }

    internal static DistractorResult ParseGeneration(
        string content, IReadOnlyList<string> correctAnswers, int distractorCount)
    {
        DistractorPayload? parsed;
        try
        {
            parsed = JsonSerializer.Deserialize<DistractorPayload>(content, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new DistractorGenerationException("The model did not return valid JSON.", ex);
        }

        var correctSet = correctAnswers.Select(a => a.Trim()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var distractors = (parsed?.Distractors ?? [])
            .Select(d => d?.Trim())
            .Where(d => !string.IsNullOrWhiteSpace(d))
            .Select(d => d!)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(d => !correctSet.Contains(d))
            .ToList();

        if (distractors.Count != distractorCount)
        {
            throw new DistractorGenerationException(
                $"Expected exactly {distractorCount} valid distractors but got {distractors.Count}.");
        }

        var explanations = (parsed?.Explanations ?? [])
            .Select(e => e?.Trim())
            .Where(e => !string.IsNullOrWhiteSpace(e))
            .Select(e => e!)
            .ToList();

        if (explanations.Count != correctAnswers.Count)
        {
            throw new DistractorGenerationException(
                $"Expected {correctAnswers.Count} explanation(s) but got {explanations.Count}.");
        }

        return new DistractorResult(distractors, explanations);
    }

    private sealed class DistractorPayload
    {
        [JsonPropertyName("distractors")]
        public List<string?>? Distractors { get; set; }

        [JsonPropertyName("explanations")]
        public List<string?>? Explanations { get; set; }
    }

    private sealed class ChatCompletionResponse
    {
        [JsonPropertyName("choices")]
        public List<Choice>? Choices { get; set; }

        public sealed class Choice
        {
            [JsonPropertyName("message")]
            public Message? Message { get; set; }
        }

        public sealed class Message
        {
            [JsonPropertyName("content")]
            public string? Content { get; set; }
        }
    }
}

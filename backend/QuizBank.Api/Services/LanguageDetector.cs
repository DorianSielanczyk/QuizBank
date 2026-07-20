using System.Text.RegularExpressions;

namespace QuizBank.Api.Services;

public static partial class LanguageDetector
{
    [GeneratedRegex(
        @"\b(jak|jest|są|sie|się|czy|ile|który|ktory|która|ktora|które|ktore|nazywa|czym|jaki|jaka|jakie|gdzie|kiedy|dlaczego|polega|oraz|albo|lub|nie|tak|może|moze|traci|robi|działa|dziala|oznacza|służy|sluzy|język|jezyk)\b",
        RegexOptions.IgnoreCase)]
    private static partial Regex PolishWords();

    public static bool IsPolish(string questionText, string correctAnswer)
    {
        var combined = questionText + " " + correctAnswer;
        var hasPolishDiacritics = combined.IndexOfAny("ąćęłńóśźżĄĆĘŁŃÓŚŹŻ".ToCharArray()) >= 0;
        return hasPolishDiacritics || PolishWords().IsMatch(combined);
    }

    public static string OutputLanguage(string questionText, string correctAnswer) =>
        IsPolish(questionText, correctAnswer) ? "Polish" : "English";

    public static string LanguageCode(string questionText, string correctAnswer) =>
        IsPolish(questionText, correctAnswer) ? "pl" : "en";
}

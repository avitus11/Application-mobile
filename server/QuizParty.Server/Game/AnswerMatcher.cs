using System.Globalization;
using System.Text;

namespace QuizParty.Server.Game;

/// <summary>
/// Validation tolérante des réponses tapées librement : majuscules, accents, ponctuation et petites fautes
/// de frappe ne comptent pas. « macron », « Emmanuel Macron » et « Macrom » valent « Emmanuel Macron ».
/// L'animateur garde le dernier mot et peut corriger avant que les points soient comptés.
/// </summary>
public static class AnswerMatcher
{
    public static bool IsMatch(string? input, string answer, IEnumerable<string>? accepted = null)
    {
        var given = Normalize(input);
        if (given.Length == 0) return false;

        var candidates = new List<string> { Normalize(answer) };
        candidates.AddRange((accepted ?? []).Select(Normalize));
        // Le nom de famille seul suffit (dernier mot de la réponse attendue, s'il est assez long).
        var last = Normalize(answer).Split(' ').LastOrDefault();
        if (last is { Length: >= 4 }) candidates.Add(last);
        candidates = candidates.Where(c => c.Length > 0).Distinct().ToList();

        var givenWords = given.Split(' ');
        foreach (var candidate in candidates)
        {
            if (Levenshtein(given, candidate) <= Tolerance(candidate.Length)) return true;
            // « c'est emmanuel macron » contient la réponse attendue.
            if (candidate.Length >= 4 && ContainsWords(givenWords, candidate.Split(' '))) return true;
        }
        return false;
    }

    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var decomposed = text.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        }
        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>Fautes tolérées selon la longueur : 0 jusqu'à 4 lettres, 1 jusqu'à 8, 2 au-delà.</summary>
    private static int Tolerance(int length) => length <= 4 ? 0 : length <= 8 ? 1 : 2;

    private static bool ContainsWords(string[] words, string[] expected)
    {
        for (var i = 0; i + expected.Length <= words.Length; i++)
        {
            var ok = true;
            for (var j = 0; j < expected.Length && ok; j++)
                ok = Levenshtein(words[i + j], expected[j]) <= Tolerance(expected[j].Length);
            if (ok) return true;
        }
        return false;
    }

    private static int Levenshtein(string a, string b)
    {
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) prev[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                cur[j] = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
            }
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }
}

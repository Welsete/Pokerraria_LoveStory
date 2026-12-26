using System.Globalization;
using System.Text;

namespace Pokerraria.Content.GUI;

/// <summary>
///     Finds what someone means in the test panel: it doesn't mind accents, endings or a wrong letter, and knows words that
///     mean the same ("teleport" finds everything that takes the player somewhere). Only words: nothing here knows about the
///     panel or the game.
/// </summary>
internal sealed class PanelSearch
{
    // How sure each kind of likeness is, from 0 to 1
    private const float Same = 1f, Starts = 0.92f, Stem = 0.8f, Inside = 0.7f, Synonym = 0.66f, Typo = 0.5f;

    // Words that say nothing about what's wanted
    private static readonly HashSet<string> Small =
    [
        "a", "o", "as", "os", "e", "de", "do", "da", "dos", "das", "no", "na", "nos", "nas", "em", "ao", "aos", "um", "uma", "pra", "para", "pro", "por", "com", "que", "eu", "me", "meu", "minha", "quero", "queria", "como", "the", "to", "of", "an", "in", "on", "my",
        "i", "want", "how"
    ];

    private readonly string[][] _groups;

    /// <param name="groups">Words that mean the same, a line for each group.</param>
    public PanelSearch(string groups)
        => _groups = (groups ?? "").Split('\n').Select(line => Words(line)).Where(words => words.Length > 1).ToArray();

    /// <summary>
    ///     The words of a text, plain: no accents or capital letters. "TeleportSpawn" is two.
    /// </summary>
    public static string[] Words(string text)
    {
        var words = new List<string>();
        var word = new StringBuilder();
        var last = ' ';
        foreach (var letter in (text ?? "").Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(letter) == UnicodeCategory.NonSpacingMark)
                continue;
            if (!char.IsLetterOrDigit(letter) || char.IsUpper(letter) && char.IsLower(last))
                End();
            if (char.IsLetterOrDigit(letter))
                word.Append(char.ToLowerInvariant(letter));
            last = letter;
        }

        End();
        return words.ToArray();

        void End()
        {
            if (word.Length > 0)
                words.Add(word.ToString());
            word.Clear();
        }
    }

    /// <summary>
    ///     The words of what's asked for that matter. All of them if none does.
    /// </summary>
    public static string[] Asked(string text)
    {
        var all = Words(text);
        var some = all.Where(word => !Small.Contains(word)).ToArray();
        return some.Length > 0 ? some : all;
    }

    /// <summary>
    ///     How much something is what's asked for: 0 if it isn't, and up to 1.
    /// </summary>
    /// <param name="asked">See <see cref="Asked" />.</param>
    /// <param name="about">Its words, with how much each part of them counts.</param>
    public float Match(IReadOnlyList<string> asked, params (string[] Words, float Weight)[] about)
    {
        if (asked.Count == 0)
            return 0f;
        var sum = 0f;
        foreach (var word in asked)
        {
            var best = 0f;
            foreach (var (words, weight) in about)
            {
                for (var i = 0; i < words.Length; i++)
                {
                    best = Math.Max(best, weight * Like(word, words[i]));
                    // "Poké Bola" is also what's written in one word
                    if (i > 0 && words[i - 1].Length + words[i].Length <= word.Length + 2)
                        best = Math.Max(best, weight * Like(word, words[i - 1] + words[i]));
                }
            }

            foreach (var group in _groups)
            {
                // Whoever says one of them may mean any of the others
                var knows = 0f;
                foreach (var one in group)
                    knows = Math.Max(knows, Like(word, one) is var like && like >= Typo ? like : 0f);
                if (knows <= 0f)
                    continue;
                foreach (var (words, weight) in about)
                {
                    foreach (var other in words)
                    {
                        foreach (var one in group)
                        {
                            // The short ones are only themselves here, or "go" would be "gold" too
                            if (one == other || one.Length >= 4 && other.Length >= 4 && Like(one, other) >= Stem)
                                best = Math.Max(best, weight * knows * Synonym);
                        }
                    }
                }
            }

            // Every word has to mean something, but one that doesn't isn't the end
            sum += best <= 0f ? -0.2f : best;
        }

        return Math.Max(0f, sum / asked.Count);
    }

    private static float Like(string asked, string other)
    {
        if (asked == other)
            return Same;
        // Very short ones are only themselves, or the start of something
        if (other.StartsWith(asked, StringComparison.Ordinal))
            return asked.Length >= 2 ? Starts : 0f;
        if (asked.Length < 3 || other.Length < 3)
            return 0f;
        var same = 0;
        while (same < asked.Length && same < other.Length && asked[same] == other[same])
            same++;
        var longest = Math.Max(asked.Length, other.Length);
        if (same >= 4 && same >= longest * 0.7f)
            return Stem;
        if (asked.Length >= 4 && other.Contains(asked, StringComparison.Ordinal))
            return Inside;
        // With four letters or less, another word is another word
        if (asked.Length < 5 || other.Length < 4)
            return 0f;
        // As far as what's written goes: it may not be the whole word yet
        var part = other.Length > asked.Length + 1 ? other[..(asked.Length + 1)] : other;
        var wrong = Math.Min(Wrong(asked, part), Wrong(asked, other.Length > asked.Length ? other[..asked.Length] : other));
        return wrong <= (asked.Length >= 7 ? 2 : 1) ? Typo + 0.12f * (2 - wrong) : 0f;
    }

    // How many letters are missing, extra, wrong or swapped
    private static int Wrong(string a, string b)
    {
        var rows = new int[a.Length + 1, b.Length + 1];
        for (var i = 0; i <= a.Length; i++)
            rows[i, 0] = i;
        for (var j = 0; j <= b.Length; j++)
            rows[0, j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            for (var j = 1; j <= b.Length; j++)
            {
                var best = Math.Min(Math.Min(rows[i - 1, j], rows[i, j - 1]) + 1, rows[i - 1, j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                    best = Math.Min(best, rows[i - 2, j - 2] + 1);
                rows[i, j] = best;
            }
        }

        return rows[a.Length, b.Length];
    }
}

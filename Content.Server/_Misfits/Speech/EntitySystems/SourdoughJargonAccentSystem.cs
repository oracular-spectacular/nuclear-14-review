using Content.Server._Misfits.Speech.Components;
using Content.Server.Speech;
using Content.Server.Speech.EntitySystems;
using System.Text.RegularExpressions;

namespace Content.Server._Misfits.Speech.EntitySystems;

/// <summary>
/// Sourdough Jargon: same mechanics as the DeltaV Scottish accent (word list, then letter shifts on unlisted words),
/// with a far-north word list and frontier tag words.
/// </summary>
public sealed class SourdoughJargonAccentSystem : EntitySystem
{
    [Dependency] private readonly ReplacementAccentSystem _replacement = default!;

    private static readonly Regex RegexCh = new(@"ch", RegexOptions.IgnoreCase);
    private static readonly Regex RegexShch = new(@"shch", RegexOptions.IgnoreCase);
    private static readonly Regex RegexZh = new(@"zh", RegexOptions.IgnoreCase);
    private static readonly Regex RegexE = new(@"e", RegexOptions.IgnoreCase);
    private static readonly Regex RegexY = new(@"y", RegexOptions.IgnoreCase);
    private static readonly Regex RegexA = new(@"a", RegexOptions.IgnoreCase);

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SourdoughJargonAccentComponent, AccentGetEvent>(OnAccentGet);
    }

    public string Accentuate(string message)
    {
        var words = message.Split(' ');
        var accentuatedWords = new List<string>();

        foreach (var word in words)
        {
            // Apply FTL dictionary replacements first.
            var accentuatedWord = _replacement.ApplyReplacements(word, "n14SourdoughJargon");

            // If the word was not replaced by the dictionary, apply the letter shifts.
            if (accentuatedWord == word)
            {
                accentuatedWord = ApplyRegexReplacements(accentuatedWord);
            }

            // Rare frontier tag words.
            if (Random.Shared.NextDouble() < 0.01)
            {
                accentuatedWord += " eh";
            }
            else if (Random.Shared.NextDouble() < 0.01)
            {
                accentuatedWord += " tillicum";
            }

            accentuatedWords.Add(accentuatedWord);
        }

        return string.Join(" ", accentuatedWords);
    }

    private static string ApplyRegexReplacements(string word)
    {
        // shch first, or ch eats it.
        word = RegexShch.Replace(word, "sh");
        word = RegexCh.Replace(word, "tsh");
        word = RegexZh.Replace(word, "dzh");
        word = RegexE.Replace(word, "'e");
        word = RegexY.Replace(word, "i");
        word = RegexA.Replace(word, "e");
        return word;
    }

    private void OnAccentGet(EntityUid uid, SourdoughJargonAccentComponent component, AccentGetEvent args)
    {
        args.Message = Accentuate(args.Message);
    }
}

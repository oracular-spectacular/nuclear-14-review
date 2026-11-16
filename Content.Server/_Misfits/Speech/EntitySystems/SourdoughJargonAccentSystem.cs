using System.Linq;
using System.Text.RegularExpressions;
using Content.Server._Misfits.Speech.Components;
using Content.Server.Speech;
using Content.Server.Speech.Components;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._Misfits.Speech.EntitySystems;

/// <summary>
/// Sourdough Jargon: a word list, then letter shifts on words the list didn't catch, with frontier tag words.
/// One regex pass over the whole message: a listed word, or any other run of letters.
/// </summary>
public sealed class SourdoughJargonAccentSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;
    [Dependency] private readonly IRobustRandom _random = default!;

    private const string Accent = "n14SourdoughJargon";

    // Built on first use, after locale and prototypes load.
    private Regex? _regex;
    private readonly Dictionary<string, string> _words = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<SourdoughJargonAccentComponent, AccentGetEvent>(OnAccentGet);
    }

    public string Accentuate(string message)
    {
        if (_regex == null)
        {
            // In prototype order: a contraction sits before its stem, and alternation tries left to right.
            foreach (var (key, value) in _proto.Index<ReplacementAccentPrototype>(Accent).WordReplacements!)
                _words.TryAdd(Loc.GetString(key).ToLowerInvariant(), Loc.GetString(value));
            var listed = string.Join("|", _words.Keys.Select(Regex.Escape));
            _regex = new Regex($@"(?<!\w)(?<w>{listed})(?!\w)|\p{{L}}+", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        }

        return _regex.Replace(message.Replace('’', '\''), m =>
            MatchCase(m.Value, m.Groups["w"].Success ? _words[m.Value.ToLowerInvariant()] : Shift(m.Value.ToLowerInvariant())));
    }

    private static string Shift(string word)
    {
        // shch first, or ch eats it.
        return word.Replace("shch", "sh").Replace("ch", "tsh").Replace("zh", "dzh")
            .Replace("e", "'e").Replace("y", "i").Replace("a", "e");
    }

    // As ReplacementAccentSystem: all caps stays all caps, a capital first letter stays capital.
    private static string MatchCase(string original, string replacement)
    {
        if (replacement.Length == 0)
            return replacement;
        if (!original.Any(char.IsLower) && (original.Length > 1 || replacement.Length == 1))
            return replacement.ToUpperInvariant();
        if (!char.IsUpper(original[0]))
            return replacement;
        var i = replacement.TakeWhile(c => !char.IsLetter(c)).Count();
        return i == replacement.Length ? replacement : replacement[..i] + char.ToUpperInvariant(replacement[i]) + replacement[(i + 1)..];
    }

    private void OnAccentGet(EntityUid uid, SourdoughJargonAccentComponent component, AccentGetEvent args)
    {
        args.Message = Accentuate(args.Message);

        // Rare frontier tag word, at most one per message.
        if (_random.Prob(0.02f))
            args.Message += _random.Prob(0.5f) ? " eh" : " tillicum";
    }
}

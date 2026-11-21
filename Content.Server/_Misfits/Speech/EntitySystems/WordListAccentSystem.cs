using System.Linq;
using System.Text.RegularExpressions;
using Content.Server._Misfits.Speech.Components;
using Content.Server.Speech;
using Content.Server.Speech.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Misfits.Speech.EntitySystems;

/// <summary>
/// Says exactly what <c>ReplacementAccentSystem.ApplyReplacements</c> says, but only tries the rules whose first word
/// is in the message, each with a regex built once. ReplacementAccentSystem tries every rule and builds its regex on
/// each message: about 33 ms a message for an accent with 2,000 rules.
/// </summary>
public sealed class WordListAccentSystem : EntitySystem
{
    [Dependency] private readonly IPrototypeManager _proto = default!;

    private static readonly Regex Word = new(@"\w+", RegexOptions.Compiled);

    private sealed record Rule(int Order, Regex Pattern, string Replacement);

    // Per accent: the rules under the lower-case first word of their source.
    private readonly Dictionary<string, Dictionary<string, List<Rule>>> _index = new();

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<WordListAccentComponent, AccentGetEvent>(OnAccentGet);
    }

    private void OnAccentGet(EntityUid uid, WordListAccentComponent component, AccentGetEvent args)
    {
        args.Message = Apply(args.Message, component.Accent);
    }

    public string Apply(string message, string accent)
    {
        if (!_index.TryGetValue(accent, out var byWord))
            _index[accent] = byWord = Build(accent);

        var rules = Word.Matches(message).Select(m => m.Value.ToLowerInvariant()).Distinct()
            .SelectMany(w => byWord.GetValueOrDefault(w) ?? new List<Rule>())
            .OrderBy(r => r.Order);

        // As ReplacementAccentSystem: a replaced word is masked with underscores, so no later rule touches it.
        var mask = message;
        foreach (var rule in rules)
        {
            for (var match = rule.Pattern.Match(mask); match.Success; match = rule.Pattern.Match(mask))
            {
                var replacement = rule.Replacement;
                if (!match.Value.Any(char.IsLower) && (match.Length > 1 || replacement.Length == 1))
                    replacement = replacement.ToUpperInvariant();
                else if (replacement.Length >= 1 && char.IsUpper(match.Value[0]))
                    replacement = char.ToUpper(replacement[0]) + replacement[1..];

                message = message.Remove(match.Index, match.Length).Insert(match.Index, replacement);
                mask = mask.Remove(match.Index, match.Length).Insert(match.Index, new string('_', replacement.Length));
            }
        }

        return message;
    }

    private Dictionary<string, List<Rule>> Build(string accent)
    {
        var byWord = new Dictionary<string, List<Rule>>();
        if (!_proto.TryIndex<ReplacementAccentPrototype>(accent, out var prototype) || prototype.WordReplacements == null)
            return byWord;

        var order = 0;
        foreach (var (first, replace) in prototype.WordReplacements)
        {
            var f = Loc.GetString(first);
            // A source is a word or words: letters, digits, spaces, ' and -, so its first word is a whole word of
            // any message it matches.
            var key = Word.Match(f).Value.ToLowerInvariant();
            var pattern = new Regex($@"(?<!\w){f}(?!\w)", RegexOptions.IgnoreCase); // not Compiled: 4,000 of those would stall the first message
            if (!byWord.TryGetValue(key, out var list))
                byWord[key] = list = new List<Rule>();
            list.Add(new Rule(order++, pattern, Loc.GetString(replace)));
        }

        return byWord;
    }
}

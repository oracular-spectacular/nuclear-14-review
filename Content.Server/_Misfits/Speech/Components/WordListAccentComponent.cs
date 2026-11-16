using Content.Server._Misfits.Speech.EntitySystems;
using Content.Server.Speech.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._Misfits.Speech.Components;

/// <summary>
/// A word-list accent, as <see cref="ReplacementAccentComponent"/>, for lists with thousands of rules.
/// </summary>
[RegisterComponent]
[Access(typeof(WordListAccentSystem))]
public sealed partial class WordListAccentComponent : Component
{
    [DataField(required: true)]
    public ProtoId<ReplacementAccentPrototype> Accent = default!;
}

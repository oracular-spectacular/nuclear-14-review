using Content.Server._Misfits.Speech.EntitySystems;

namespace Content.Server._Misfits.Speech.Components;

/// <summary>
/// Sourdough Jargon: a far-north frontier dialect. Replaces the Scottish accent on trait N14ScottishAccent.
/// </summary>
[RegisterComponent]
[Access(typeof(SourdoughJargonAccentSystem))]
public sealed partial class SourdoughJargonAccentComponent : Component
{
}

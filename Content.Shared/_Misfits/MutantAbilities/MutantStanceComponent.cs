// #Misfits Add - On a mutant holding the braced stance.
using Robust.Shared.GameStates;

namespace Content.Shared._Misfits.MutantAbilities;

[RegisterComponent, NetworkedComponent]
public sealed partial class MutantStanceComponent : Component
{
    /// <summary>
    /// When the brace is set and starts to protect.
    /// </summary>
    [ViewVariables]
    public TimeSpan BracedAt;

    [ViewVariables]
    public TimeSpan NextUpkeep;

    /// <summary>
    /// The action that shows the stance as on.
    /// </summary>
    [ViewVariables]
    public EntityUid? Action;
}

// #Misfits Add - On a mutant winding up or charging a headbutt. It cannot walk until the charge is over.
using System.Numerics;
using Robust.Shared.GameStates;

namespace Content.Shared._Misfits.MutantAbilities;

[RegisterComponent, NetworkedComponent]
public sealed partial class MutantHeadbuttComponent : Component
{
    [ViewVariables]
    public Vector2 Direction;

    /// <summary>
    /// When the wind-up ends.
    /// </summary>
    [ViewVariables]
    public TimeSpan ChargeAt;

    [ViewVariables]
    public bool Charging;

    /// <summary>
    /// Whether the charge has met a character.
    /// </summary>
    [ViewVariables]
    public bool Hit;
}

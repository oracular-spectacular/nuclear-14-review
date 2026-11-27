// #Misfits Add - Stealth Boy Junkie perk: a hand-held Stealth Boy cloaks its user for longer.
using Robust.Shared.GameStates;

namespace Content.Shared._Misfits.StealthBoy;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StealthBoyJunkieComponent : Component
{
    [DataField, AutoNetworkedField]
    public float DurationMultiplier = 1.5f;
}

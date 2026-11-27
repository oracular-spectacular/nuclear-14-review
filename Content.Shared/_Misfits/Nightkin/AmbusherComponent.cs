// #Misfits Add - Ambusher perk: the first melee attack soon after a cloak ends hits harder.
using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared._Misfits.Nightkin;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class AmbusherComponent : Component
{
    [DataField, AutoNetworkedField]
    public float DamageMultiplier = 1.5f;

    // how long after the cloak ends the bonus waits for an attack
    [DataField, AutoNetworkedField]
    public TimeSpan Window = TimeSpan.FromSeconds(5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoNetworkedField]
    public TimeSpan ReadyUntil;
}

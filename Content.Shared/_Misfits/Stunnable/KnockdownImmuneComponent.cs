// #Misfits Add - On an entity that cannot be knocked down. Stuns and paralysis still land.
using Robust.Shared.GameStates;

namespace Content.Shared._Misfits.Stunnable;

[RegisterComponent, NetworkedComponent]
public sealed partial class KnockdownImmuneComponent : Component;

// #Misfits Add - On a character a headbutt has pushed: further headbutts hurt but do not push until the time is up.
namespace Content.Server._Misfits.MutantAbilities;

[RegisterComponent]
public sealed partial class HeadbuttKnockbackImmuneComponent : Component
{
    [ViewVariables]
    public TimeSpan Until;
}

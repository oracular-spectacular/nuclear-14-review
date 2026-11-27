// #Misfits Add - what a Super Mutant or Nightkin frame changes beyond melee damage.
using Content.Shared.Body.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Shared._Misfits.Mutant;

/// <summary>
/// Multipliers for a mutant body. Every value is neutral at 1, so the component does nothing until a prototype sets one.
/// </summary>
[RegisterComponent]
public sealed partial class MutantPhysiqueComponent : Component
{
    /// <summary>Damage of anything this mob throws.</summary>
    [DataField]
    public float ThrowDamageMultiplier = 1f;

    /// <summary>Speed of anything this mob throws.</summary>
    [DataField]
    public float ThrowSpeedMultiplier = 1f;

    /// <summary>Integrity damage to a worn power armour suit this mob hits in melee. The wearer's share stays as it was.</summary>
    [DataField]
    public float PowerArmorMeleeMultiplier = 1f;

    /// <summary>Strength of reagent effects metabolised in <see cref="ChemGroups"/>. Below 1 is weaker.</summary>
    [DataField]
    public float ChemPotency = 1f;

    /// <summary>Metabolism groups that <see cref="ChemPotency"/> applies to.</summary>
    [DataField]
    public HashSet<ProtoId<MetabolismGroupPrototype>> ChemGroups = new();

    /// <summary>Length of this mob's timed medical, construction and hand-crafting work.</summary>
    [DataField]
    public float WorkDelayMultiplier = 1f;
}

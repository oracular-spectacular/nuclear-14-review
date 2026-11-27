// #Misfits Add - Settings for the three Super Mutant and Nightkin abilities: the roar, the braced stance and the headbutt.
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared._Misfits.MutantAbilities;

[RegisterComponent]
public sealed partial class MutantAbilitiesComponent : Component
{
    /// <summary>
    /// Hunger one activation costs, as a share of a full stomach.
    /// </summary>
    [DataField]
    public float HungerCost = 0.02f;

    /// <summary>
    /// The most the roar and the stance may take off a hit together.
    /// </summary>
    [DataField]
    public float MinDamageFactor = 0.7f;

    /// <summary>
    /// The damage the roar and the stance reduce. Healing, internal damage and hunger are left alone.
    /// </summary>
    [DataField]
    public List<ProtoId<DamageTypePrototype>> CombatDamage = new() { "Blunt", "Slash", "Piercing", "Heat", "Cold", "Shock", "Caustic" };

    [DataField]
    public float RoarDamageFactor = 0.9f;

    [DataField]
    public float RoarRadius = 20f;

    [DataField]
    public float RoarAudibleRange = 25f;

    [DataField]
    public TimeSpan RoarDuration = TimeSpan.FromSeconds(10);

    [DataField]
    public SoundSpecifier RoarSound = new SoundCollectionSpecifier("N14SupermutantAttack", AudioParams.Default.WithVolume(6f).WithPitchScale(0.8f));

    /// <summary>
    /// The roars shielding this mutant, by caster: when each ends and what it multiplies damage by.
    /// </summary>
    [ViewVariables]
    public Dictionary<EntityUid, (TimeSpan Ends, float Factor)> Roars = new();

    [DataField]
    public float StanceDamageFactor = 0.85f;

    /// <summary>
    /// Walking pace while braced, as a share of the normal walk. Sprinting is no faster.
    /// </summary>
    [DataField]
    public float StanceWalkFactor = 0.5f;

    /// <summary>
    /// How long bracing takes before it protects.
    /// </summary>
    [DataField]
    public TimeSpan StanceActivation = TimeSpan.FromSeconds(0.5);

    /// <summary>
    /// Hunger the stance costs every interval, as a share of a full stomach. Unpaid, the stance ends.
    /// </summary>
    [DataField]
    public float StanceUpkeep = 0.01f;

    [DataField]
    public TimeSpan StanceUpkeepInterval = TimeSpan.FromSeconds(5);

    [DataField]
    public bool StanceNeedsShield;

    /// <summary>
    /// What the headbutt deals before the mutant's own melee modifier. The held weapon plays no part.
    /// </summary>
    [DataField]
    public DamageSpecifier HeadbuttDamage = new() { DamageDict = { ["Blunt"] = 8 } };

    [DataField]
    public float HeadbuttTravel = 3f;

    [DataField]
    public float HeadbuttSpeed = 10f;

    [DataField]
    public TimeSpan HeadbuttWindup = TimeSpan.FromSeconds(0.6);

    [DataField]
    public float HeadbuttKnockback = 1f;

    [DataField]
    public float HeadbuttKnockbackSpeed = 5f;

    /// <summary>
    /// How long a pushed character ignores further headbutt pushes. The damage still lands.
    /// </summary>
    [DataField]
    public TimeSpan HeadbuttKnockbackImmunity = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Movement factor after a headbutt that hit no one.
    /// </summary>
    [DataField]
    public float HeadbuttMissSlow = 0.6f;

    [DataField]
    public TimeSpan HeadbuttMissSlowTime = TimeSpan.FromSeconds(1);
}

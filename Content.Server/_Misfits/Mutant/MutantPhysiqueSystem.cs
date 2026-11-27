// #Misfits Add - Super Mutants and Nightkin take medicine, drugs and poison weaker.
using Content.Server._Misfits.EntityEffects.Effects;
using Content.Server._Misfits.EntityEffects.Effects.Addiction;
using Content.Shared._Misfits.EntityEffects;
using Content.Shared._Misfits.Mutant;
using Content.Shared.Body.Prototypes;
using Content.Shared.EntityEffects;
using Content.Shared.Damage;
using Content.Shared.Stunnable;
using Robust.Shared.Prototypes;
using BaseEffects = Content.Server.EntityEffects.Effects;

namespace Content.Server._Misfits.Mutant;

public sealed class MutantPhysiqueSystem : EntitySystem
{
    [Dependency] private readonly SharedStunSystem _stun = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<MutantPhysiqueComponent, DamageChangedEvent>(OnDamaged);
    }

    private void OnDamaged(EntityUid uid, MutantPhysiqueComponent component, DamageChangedEvent args)
    {
        if (!args.DamageIncreased || args.Origin is null || args.Origin == uid)
            return;

        _stun.SlowOnHit(uid, TimeSpan.FromSeconds(0.5), 0.8f);
    }

    /// <summary>
    /// Effects whose size or duration follows <see cref="EntityEffectReagentArgs.Scale"/>.
    /// Effects that only switch on or off (vomiting, curing, a SPECIAL boost) are not here:
    /// they follow the dose instead, through <see cref="EntityEffectReagentArgs.DoseScale"/>.
    /// </summary>
    private static readonly HashSet<Type> Scaled = new()
    {
        typeof(BaseEffects.AdjustReagent),
        typeof(BaseEffects.AdjustTemperature),
        typeof(BaseEffects.ChemCleanBloodstream),
        typeof(BaseEffects.Drunk),
        typeof(BaseEffects.HealthChange),
        typeof(BaseEffects.ModifyBleedAmount),
        typeof(BaseEffects.ModifyBloodLevel),
        typeof(BaseEffects.MovespeedModifier),
        typeof(BaseEffects.Paralyze),
        typeof(BaseEffects.StatusEffects.GenericStatusEffect),
        typeof(BaseEffects.StatusEffects.Jitter),
        typeof(TemperatureScaledHealthChange),
        typeof(Addicting),
        typeof(SuppressAddiction),
        typeof(GeneticsHealthChange),
        typeof(GeneticsJitter),
        typeof(GeneticsTakeStaminaDamage),
    };

    /// <summary>
    /// How strongly this body takes reagents metabolised in this group. 1 = as anyone.
    /// </summary>
    public float ChemPotency(EntityUid body, ProtoId<MetabolismGroupPrototype> group)
    {
        return TryComp<MutantPhysiqueComponent>(body, out var physique) && physique.ChemGroups.Contains(group)
            ? physique.ChemPotency
            : 1f;
    }

    /// <summary>
    /// The arguments one effect runs with: a scaled effect is made weaker or shorter,
    /// any other effect sees a smaller dose. Never both, so nothing is weakened twice.
    /// </summary>
    public EntityEffectReagentArgs ChemArgs(EntityEffectReagentArgs args, EntityEffect effect, float potency)
    {
        if (potency == 1f)
            return args;

        return Scaled.Contains(effect.GetType())
            ? args with { Scale = args.Scale * potency }
            : args with { DoseScale = potency };
    }
}

// #Misfits Add - The three Super Mutant and Nightkin abilities: what they share. Each ability has its own file.
using Content.Shared._Misfits.MutantAbilities;
using Content.Shared._Misfits.StealthBoy;
using Content.Shared.ActionBlocker;
using Content.Shared.Actions;
using Content.Shared.Damage;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Systems;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Popups;
using Content.Shared.Stunnable;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Player;
using Robust.Shared.Timing;

namespace Content.Server._Misfits.MutantAbilities;

public sealed partial class MutantAbilitiesSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;
    [Dependency] private readonly DamageableSystem _damageable = default!;
    [Dependency] private readonly HungerSystem _hunger = default!;
    [Dependency] private readonly MeleeThrowOnHitSystem _meleeThrow = default!;
    [Dependency] private readonly MobStateSystem _mobState = default!;
    [Dependency] private readonly MovementSpeedModifierSystem _speed = default!;
    [Dependency] private readonly SharedActionsSystem _actions = default!;
    [Dependency] private readonly SharedAudioSystem _audio = default!;
    [Dependency] private readonly SharedHandsSystem _hands = default!;
    [Dependency] private readonly SharedPhysicsSystem _physics = default!;
    [Dependency] private readonly SharedPopupSystem _popup = default!;
    [Dependency] private readonly SharedStunSystem _stun = default!;
    [Dependency] private readonly SharedTransformSystem _transform = default!;
    [Dependency] private readonly ThrowingSystem _throwing = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MutantAbilitiesComponent, MutantRoarActionEvent>(OnRoar);
        SubscribeLocalEvent<MutantAbilitiesComponent, MutantStanceActionEvent>(OnStance);
        SubscribeLocalEvent<MutantAbilitiesComponent, MutantHeadbuttActionEvent>(OnHeadbutt);
        SubscribeLocalEvent<MutantHeadbuttComponent, ThrowDoHitEvent>(OnHeadbuttHit);
        SubscribeLocalEvent<MutantHeadbuttComponent, StopThrowEvent>(OnHeadbuttStopped);

        SubscribeLocalEvent<MutantAbilitiesComponent, DamageModifyEvent>(OnDamageModify);
        SubscribeLocalEvent<MutantAbilitiesComponent, MobStateChangedEvent>(OnMobStateChanged);
        SubscribeLocalEvent<MutantAbilitiesComponent, PlayerDetachedEvent>(OnPlayerDetached);
        SubscribeLocalEvent<MutantAbilitiesComponent, ComponentShutdown>(OnShutdown);
    }

    public override void Update(float frameTime)
    {
        UpdateStances();
        UpdateHeadbutts();
    }

    /// <summary>
    /// Pays for one activation and drops any cloak, before any cue. False when the mutant is too hungry: then nothing happens.
    /// </summary>
    private bool TryActivate(Entity<MutantAbilitiesComponent> ent)
    {
        if (!TryPayHunger(ent, ent.Comp.HungerCost))
        {
            _popup.PopupEntity(Loc.GetString("mutant-ability-too-hungry"), ent, ent, PopupType.SmallCaution);
            return false;
        }

        RemComp<StealthBoyActiveComponent>(ent);
        return true;
    }

    /// <summary>
    /// Takes a share of a full stomach. False, taking nothing, when the mutant has less than that.
    /// </summary>
    private bool TryPayHunger(EntityUid uid, float share)
    {
        if (!TryComp<HungerComponent>(uid, out var hunger))
            return true;

        var cost = share * hunger.Thresholds[HungerThreshold.Overfed];
        if (hunger.CurrentHunger < cost)
            return false;

        _hunger.ModifyHunger(uid, -cost, hunger);
        return true;
    }

    /// <summary>
    /// The roars and the stance take their share off combat damage, down to the floor. Healing passes unchanged.
    /// </summary>
    private void OnDamageModify(Entity<MutantAbilitiesComponent> ent, ref DamageModifyEvent args)
    {
        var factor = RoarFactor(ent.Comp);
        if (TryComp<MutantStanceComponent>(ent, out var stance) && _timing.CurTime >= stance.BracedAt)
            factor *= ent.Comp.StanceDamageFactor;

        if (factor >= 1f)
            return;

        var shield = new DamageModifierSet();
        foreach (var type in ent.Comp.CombatDamage)
        {
            shield.Coefficients[type] = MathF.Max(factor, ent.Comp.MinDamageFactor);
        }

        args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, shield);
    }

    private void OnMobStateChanged(Entity<MutantAbilitiesComponent> ent, ref MobStateChangedEvent args)
    {
        if (args.NewMobState != MobState.Alive)
            Interrupt(ent);
    }

    private void OnPlayerDetached(Entity<MutantAbilitiesComponent> ent, ref PlayerDetachedEvent args)
    {
        Interrupt(ent);
    }

    private void OnShutdown(Entity<MutantAbilitiesComponent> ent, ref ComponentShutdown args)
    {
        if (!TerminatingOrDeleted(ent))
            Interrupt(ent);
    }

    /// <summary>
    /// Ends the stance and any headbutt under way.
    /// </summary>
    private void Interrupt(EntityUid uid)
    {
        EndStance(uid);
        RemComp<MutantHeadbuttComponent>(uid);
    }
}

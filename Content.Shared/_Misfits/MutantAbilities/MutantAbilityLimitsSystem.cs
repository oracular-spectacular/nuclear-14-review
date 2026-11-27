// #Misfits Add - What a braced or charging mutant cannot do: move freely, or cloak.
using Content.Shared._Misfits.StealthBoy;
using Content.Shared.ActionBlocker;
using Content.Shared.Movement.Components;
using Content.Shared.Movement.Events;
using Content.Shared.Movement.Systems;

namespace Content.Shared._Misfits.MutantAbilities;

public sealed class MutantAbilityLimitsSystem : EntitySystem
{
    [Dependency] private readonly ActionBlockerSystem _blocker = default!;

    public override void Initialize()
    {
        SubscribeLocalEvent<MutantStanceComponent, RefreshMovementSpeedModifiersEvent>(OnStanceSpeed);
        SubscribeLocalEvent<MutantStanceComponent, StealthBoyCloakAttemptEvent>(OnStanceCloak);
        SubscribeLocalEvent<MutantHeadbuttComponent, StealthBoyCloakAttemptEvent>(OnHeadbuttCloak);
        SubscribeLocalEvent<MutantHeadbuttComponent, UpdateCanMoveEvent>(OnHeadbuttMove);
        SubscribeLocalEvent<MutantHeadbuttComponent, ComponentInit>(OnHeadbuttInit);
        SubscribeLocalEvent<MutantHeadbuttComponent, ComponentShutdown>(OnHeadbuttShutdown);
    }

    private void OnStanceSpeed(Entity<MutantStanceComponent> ent, ref RefreshMovementSpeedModifiersEvent args)
    {
        if (!TryComp<MutantAbilitiesComponent>(ent, out var abilities)
            || !TryComp<MovementSpeedModifierComponent>(ent, out var move)
            || move.BaseSprintSpeed <= 0)
            return;

        // A share of the walking pace, and a sprint no faster than that walk.
        args.ModifySpeed(abilities.StanceWalkFactor, abilities.StanceWalkFactor * move.BaseWalkSpeed / move.BaseSprintSpeed, true);
    }

    private void OnStanceCloak(Entity<MutantStanceComponent> ent, ref StealthBoyCloakAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnHeadbuttCloak(Entity<MutantHeadbuttComponent> ent, ref StealthBoyCloakAttemptEvent args)
    {
        args.Cancelled = true;
    }

    private void OnHeadbuttMove(Entity<MutantHeadbuttComponent> ent, ref UpdateCanMoveEvent args)
    {
        if (ent.Comp.LifeStage > ComponentLifeStage.Running)
            return;

        args.Cancel();
    }

    private void OnHeadbuttInit(Entity<MutantHeadbuttComponent> ent, ref ComponentInit args)
    {
        _blocker.UpdateCanMove(ent);
    }

    private void OnHeadbuttShutdown(Entity<MutantHeadbuttComponent> ent, ref ComponentShutdown args)
    {
        _blocker.UpdateCanMove(ent);
    }
}

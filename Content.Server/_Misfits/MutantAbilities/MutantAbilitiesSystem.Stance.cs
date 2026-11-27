// #Misfits Add - GET 'ARD!: a braced stance. Slow, no sprint, less combat damage and no knockdowns, for hunger.
using Content.Shared._Misfits.MutantAbilities;
using Content.Shared._Misfits.Stunnable;
using Content.Shared.Blocking;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;

namespace Content.Server._Misfits.MutantAbilities;

public sealed partial class MutantAbilitiesSystem
{
    private void OnStance(Entity<MutantAbilitiesComponent> ent, ref MutantStanceActionEvent args)
    {
        if (args.Handled)
            return;

        // Standing down is free.
        if (HasComp<MutantStanceComponent>(ent))
        {
            EndStance(ent);
            args.Handled = true;
            return;
        }

        if (HasComp<MutantHeadbuttComponent>(ent))
            return;

        if (ent.Comp.StanceNeedsShield && !_hands.EnumerateHeld(ent).Any(held => HasComp<BlockingComponent>(held)))
        {
            _popup.PopupEntity(Loc.GetString("mutant-stance-needs-shield"), ent, ent, PopupType.SmallCaution);
            return;
        }

        if (!TryActivate(ent))
            return;

        args.Handled = true;

        var stance = AddComp<MutantStanceComponent>(ent);
        stance.BracedAt = _timing.CurTime + ent.Comp.StanceActivation;
        stance.NextUpkeep = _timing.CurTime + ent.Comp.StanceUpkeepInterval;
        stance.Action = args.Action.Owner;
        _actions.SetToggled(stance.Action, true);
        _speed.RefreshMovementSpeedModifiers(ent);
        _popup.PopupEntity(Loc.GetString("mutant-stance-popup", ("mutant", Identity.Entity(ent, EntityManager))), ent, PopupType.Medium);
    }

    private void UpdateStances()
    {
        var now = _timing.CurTime;
        var unpaid = new List<EntityUid>();
        var stances = EntityQueryEnumerator<MutantStanceComponent, MutantAbilitiesComponent>();
        while (stances.MoveNext(out var uid, out var stance, out var abilities))
        {
            if (now >= stance.BracedAt)
                EnsureComp<KnockdownImmuneComponent>(uid);

            if (now < stance.NextUpkeep)
                continue;

            stance.NextUpkeep += abilities.StanceUpkeepInterval;
            if (!TryPayHunger(uid, abilities.StanceUpkeep))
                unpaid.Add(uid);
        }

        foreach (var uid in unpaid)
        {
            EndStance(uid);
            _popup.PopupEntity(Loc.GetString("mutant-stance-ended-hungry"), uid, uid, PopupType.SmallCaution);
        }
    }

    private void EndStance(EntityUid uid)
    {
        if (!TryComp<MutantStanceComponent>(uid, out var stance))
            return;

        _actions.SetToggled(stance.Action, false);
        RemComp<MutantStanceComponent>(uid);
        RemComp<KnockdownImmuneComponent>(uid);
        _speed.RefreshMovementSpeedModifiers(uid);
    }
}

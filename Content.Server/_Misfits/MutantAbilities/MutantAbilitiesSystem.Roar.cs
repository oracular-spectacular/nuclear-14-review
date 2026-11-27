// #Misfits Add - WAARGH!: a roar that shields the caster and every Super Mutant and Nightkin in range for a while.
using Content.Shared._Misfits.MutantAbilities;
using Content.Shared.IdentityManagement;
using Content.Shared.Popups;
using Robust.Shared.Player;

namespace Content.Server._Misfits.MutantAbilities;

public sealed partial class MutantAbilitiesSystem
{
    private void OnRoar(Entity<MutantAbilitiesComponent> ent, ref MutantRoarActionEvent args)
    {
        if (args.Handled || !TryActivate(ent))
            return;

        args.Handled = true;

        var now = _timing.CurTime;
        var origin = _transform.GetMapCoordinates(ent);
        var mutants = EntityQueryEnumerator<MutantAbilitiesComponent, TransformComponent>();
        while (mutants.MoveNext(out var uid, out var abilities, out var xform))
        {
            if (!origin.InRange(_transform.GetMapCoordinates(uid, xform), ent.Comp.RoarRadius))
                continue;

            foreach (var over in abilities.Roars.Where(roar => roar.Value.Ends <= now).Select(roar => roar.Key).ToList())
            {
                abilities.Roars.Remove(over);
            }

            // One entry per caster: roaring again renews it, another caster's roar stacks with it.
            abilities.Roars[ent.Owner] = (now + ent.Comp.RoarDuration, ent.Comp.RoarDamageFactor);
        }

        _popup.PopupEntity(Loc.GetString("mutant-roar-popup", ("mutant", Identity.Entity(ent, EntityManager))), ent, PopupType.LargeCaution);
        _audio.PlayEntity(
            filename: _audio.ResolveSound(ent.Comp.RoarSound),
            Filter.Empty().AddInRange(origin, ent.Comp.RoarAudibleRange),
            ent,
            recordReplay: true,
            ent.Comp.RoarSound.Params.WithMaxDistance(ent.Comp.RoarAudibleRange));
    }

    /// <summary>
    /// What the roars still running multiply this mutant's combat damage by.
    /// </summary>
    private float RoarFactor(MutantAbilitiesComponent abilities)
    {
        var factor = 1f;
        foreach (var roar in abilities.Roars.Values)
        {
            if (roar.Ends > _timing.CurTime)
                factor *= roar.Factor;
        }

        return factor;
    }
}

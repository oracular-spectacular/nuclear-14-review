// #Misfits Add - Ambusher perk: a cloak that fully ends readies one stronger melee attack.
using Content.Shared._Misfits.StealthBoy;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.Timing;

namespace Content.Shared._Misfits.Nightkin;

public sealed class AmbusherSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<AmbusherComponent, StealthBoyCloakEndedEvent>(OnCloakEnded);
        SubscribeLocalEvent<AmbusherComponent, GetMeleeDamageEvent>(OnGetMeleeDamage);
        SubscribeLocalEvent<AmbusherComponent, MeleeAttackEvent>(OnMeleeAttack);
    }

    private void OnCloakEnded(Entity<AmbusherComponent> ent, ref StealthBoyCloakEndedEvent args)
    {
        ent.Comp.ReadyUntil = _timing.CurTime + ent.Comp.Window;
        Dirty(ent);
    }

    // Raised on the attacker for fists and held weapons alike. Only reads: examining a weapon asks too.
    private void OnGetMeleeDamage(Entity<AmbusherComponent> ent, ref GetMeleeDamageEvent args)
    {
        if (args.User == ent.Owner && _timing.CurTime < ent.Comp.ReadyUntil)
            args.Damage *= ent.Comp.DamageMultiplier;
    }

    // Raised after the swing's damage is worked out, hit or miss: the bonus is spent.
    private void OnMeleeAttack(Entity<AmbusherComponent> ent, ref MeleeAttackEvent args)
    {
        if (ent.Comp.ReadyUntil == TimeSpan.Zero)
            return;

        ent.Comp.ReadyUntil = TimeSpan.Zero;
        Dirty(ent);
    }
}

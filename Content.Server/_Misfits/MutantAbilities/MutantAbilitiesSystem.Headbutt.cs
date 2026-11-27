// #Misfits Add - 'EADBUTT!: a short wind-up, then a straight charge that stops at the first character or obstacle.
using System.Numerics;
using Content.Server.Abilities.Oni;
using Content.Shared._Misfits.MutantAbilities;
using Content.Shared.Buckle;
using Content.Shared.Stunnable;
using Content.Shared.Damage;
using Content.Shared.IdentityManagement;
using Content.Shared.Mobs.Components;
using Content.Shared.Movement.Components;
using Content.Shared.Popups;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee.Components;

namespace Content.Server._Misfits.MutantAbilities;

public sealed partial class MutantAbilitiesSystem
{
    [Dependency] private readonly SharedBuckleSystem _buckle = default!;

    private void OnHeadbutt(Entity<MutantAbilitiesComponent> ent, ref MutantHeadbuttActionEvent args)
    {
        if (args.Handled || HasComp<MutantHeadbuttComponent>(ent) || !_blocker.CanMove(ent))
            return;

        if (HasComp<MutantStanceComponent>(ent))
        {
            _popup.PopupEntity(Loc.GetString("mutant-headbutt-braced"), ent, ent, PopupType.SmallCaution);
            return;
        }

        var from = _transform.GetMapCoordinates(ent);
        var to = _transform.ToMapCoordinates(args.Target);
        var direction = to.Position - from.Position;
        if (to.MapId != from.MapId || direction.LengthSquared() < 0.01f || !TryActivate(ent))
            return;

        args.Handled = true;

        var headbutt = AddComp<MutantHeadbuttComponent>(ent);
        headbutt.Direction = direction.Normalized();
        headbutt.ChargeAt = _timing.CurTime + ent.Comp.HeadbuttWindup;
        _transform.SetWorldRotation(ent, headbutt.Direction.ToWorldAngle());
        _popup.PopupEntity(Loc.GetString("mutant-headbutt-popup", ("mutant", Identity.Entity(ent, EntityManager))), ent, PopupType.MediumCaution);
    }

    private void UpdateHeadbutts()
    {
        var headbutts = EntityQueryEnumerator<MutantHeadbuttComponent, MutantAbilitiesComponent>();
        while (headbutts.MoveNext(out var uid, out var headbutt, out var abilities))
        {
            if (headbutt.Charging || _timing.CurTime < headbutt.ChargeAt)
                continue;

            if (HasComp<StunnedComponent>(uid) || _buckle.IsBuckled(uid))
            {
                RemCompDeferred<MutantHeadbuttComponent>(uid);
                continue;
            }

            headbutt.Charging = true;
            Shove(uid, headbutt.Direction * abilities.HeadbuttTravel, abilities.HeadbuttSpeed);

            // A charge that could not start must not leave the mutant rooted.
            if (!HasComp<ThrownItemComponent>(uid))
                RemCompDeferred<MutantHeadbuttComponent>(uid);
        }
    }

    /// <summary>
    /// The charge is a throw of the mutant itself, so it meets walls, doors and windows as any body does.
    /// This is where it meets a character.
    /// </summary>
    private void OnHeadbuttHit(Entity<MutantHeadbuttComponent> ent, ref ThrowDoHitEvent args)
    {
        var target = args.Target;
        if (!ent.Comp.Charging
            || ent.Comp.Hit
            || !TryComp<MutantAbilitiesComponent>(ent, out var abilities)
            || !HasComp<MobStateComponent>(target)
            || _mobState.IsDead(target)
            || Vector2.Dot(_transform.GetWorldPosition(target) - _transform.GetWorldPosition(ent), ent.Comp.Direction) <= 0)
            return;

        ent.Comp.Hit = true;
        // Characters do not block each other's bodies, so the charge is stopped here.
        _physics.SetLinearVelocity(ent, Vector2.Zero);

        var blow = abilities.HeadbuttDamage;
        if (TryComp<OniComponent>(ent, out var oni))
            blow = DamageSpecifier.ApplyModifierSet(blow, oni.MeleeModifiers);

        _damageable.TryChangeDamage(target, blow, origin: ent);

        // The push respects whatever already refuses a mutant's melee knockback.
        var immune = EnsureComp<HeadbuttKnockbackImmuneComponent>(target);
        if (_timing.CurTime < immune.Until
            || TryComp<MeleeThrowOnHitComponent>(ent, out var knockback) && !_meleeThrow.CanThrowOnHit((ent.Owner, knockback), target))
            return;

        immune.Until = _timing.CurTime + abilities.HeadbuttKnockbackImmunity;
        Shove(target, ent.Comp.Direction * abilities.HeadbuttKnockback, abilities.HeadbuttKnockbackSpeed);
    }

    private void OnHeadbuttStopped(Entity<MutantHeadbuttComponent> ent, ref StopThrowEvent args)
    {
        if (!ent.Comp.Charging)
            return;

        if (!ent.Comp.Hit && TryComp<MutantAbilitiesComponent>(ent, out var abilities))
            _stun.TrySlowdown(ent, abilities.HeadbuttMissSlowTime, true, abilities.HeadbuttMissSlow, abilities.HeadbuttMissSlow);

        RemCompDeferred<MutantHeadbuttComponent>(ent);
    }

    /// <summary>
    /// Throws a body a set way along the ground: no thrower, no spin, no sound, and friction as when walking.
    /// </summary>
    private void Shove(EntityUid uid, Vector2 push, float speed)
    {
        _throwing.TryThrow(uid,
            push,
            speed,
            user: null,
            pushbackRatio: 0f,
            friction: MovementSpeedModifierComponent.DefaultFrictionNoInput,
            compensateFriction: true,
            recoil: false,
            animated: false,
            playSound: false,
            doSpin: false);
    }
}

// #Misfits Add - Refuses the knockdown status on entities immune to it.
using Content.Shared.StatusEffect;

namespace Content.Shared._Misfits.Stunnable;

public sealed class KnockdownImmuneSystem : EntitySystem
{
    public override void Initialize()
    {
        SubscribeLocalEvent<KnockdownImmuneComponent, BeforeStatusEffectAddedEvent>(OnBeforeStatus);
    }

    private void OnBeforeStatus(Entity<KnockdownImmuneComponent> ent, ref BeforeStatusEffectAddedEvent args)
    {
        if (args.Key == "KnockedDown")
            args.Cancelled = true;
    }
}

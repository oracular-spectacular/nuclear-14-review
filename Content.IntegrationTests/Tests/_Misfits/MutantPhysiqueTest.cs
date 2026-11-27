// #Misfits Add - Super Mutant and Nightkin readjustment: weaker chems, harder hits on power armour.
using Content.Server._Misfits.EntityEffects.Effects;
using Content.Server._Misfits.Mutant;
using Content.Server.Body.Systems;
using Content.Server.EntityEffects.EffectConditions;
using Content.Shared._Misfits.Mutant;
using Content.Shared._Misfits.PowerArmor;
using Content.Shared._Misfits.SpecialStats;
using Content.Shared.Chemistry.Components;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.Damage;
using Content.Shared.Damage.Components;
using Content.Shared.Damage.Prototypes;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Content.Shared.Movement.Components;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;
using BaseEffects = Content.Server.EntityEffects.Effects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class MutantPhysiqueTest
{
    private const string SuperMutant = "N14MobSuperMutant";
    private const string Nightkin = "N14MobNightkinPlayer";
    private const string Human = "MobHuman";
    private const string Medicine = "Bicaridine";
    private const string PowerArmour = "N14ClothingOuterPowerArmorT45";

    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task OrdinaryHitBrieflySlowsMovement(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        EntityUid mutant = default;
        float before = default;

        await server.WaitAssertion(() =>
        {
            mutant = entities.SpawnEntity(mob, map.GridCoords);
            var attacker = entities.SpawnEntity(Human, map.GridCoords);
            var movement = entities.GetComponent<MovementSpeedModifierComponent>(mutant);
            before = movement.SprintSpeedModifier;
            var hit = new DamageSpecifier(prototypes.Index<DamageTypePrototype>("Blunt"), FixedPoint2.New(8));
            for (var i = 0; i < 2; i++)
            {
                entities.System<DamageableSystem>().TryChangeDamage(mutant, hit, origin: attacker);
                Assert.That(entities.GetComponent<DamageableComponent>(mutant).TotalDamage.Float(), Is.InRange(0.01f, 89f));
                Assert.That(movement.SprintSpeedModifier, Is.EqualTo(before * 0.8f).Within(0.001f));
            }
        });
        await pair.RunSeconds(1f);
        await server.WaitAssertion(() => Assert.That(
            entities.GetComponent<MovementSpeedModifierComponent>(mutant).SprintSpeedModifier,
            Is.EqualTo(before).Within(0.001f)));
        await pair.CleanReturnAsync();
    }

    // Medicine, drugs and poison are 25% weaker; food and drink are not.
    // A sized effect shrinks; an on/off effect needs a third more of the dose instead. Never both.
    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task ChemsAreAQuarterWeaker(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var physique = entities.System<MutantPhysiqueSystem>();

        await server.WaitAssertion(() =>
        {
            var human = entities.SpawnEntity(Human, map.GridCoords);
            var mutant = entities.SpawnEntity(mob, map.GridCoords);

            EntityEffectReagentArgs Dose(int units) => new(mutant, entities, null,
                new Solution(Medicine, FixedPoint2.New(units)), FixedPoint2.New(1),
                prototypes.Index<ReagentPrototype>(Medicine), null, FixedPoint2.New(1));

            var potency = physique.ChemPotency(mutant, "Medicine");
            var plain = Dose(18);
            var sized = physique.ChemArgs(plain, new BaseEffects.HealthChange(), potency);
            var switched = physique.ChemArgs(plain, new BaseEffects.ChemVomit(), potency);
            var overdose = new ReagentThreshold { Min = 15 };

            var combatDrug = new SpecialStatBoostEffect { StrengthBoost = 4, AgilityBoost = 1, IntelligenceBoost = 7 };
            combatDrug.Effect(physique.ChemArgs(plain, combatDrug, potency));
            var boost = entities.GetComponent<DrugSpecialBoostComponent>(mutant);

            Assert.Multiple(() =>
            {
                Assert.That(potency, Is.EqualTo(0.75f));
                Assert.That(physique.ChemPotency(mutant, "Narcotic"), Is.EqualTo(0.75f));
                Assert.That(physique.ChemPotency(mutant, "Poison"), Is.EqualTo(0.75f));
                Assert.That(physique.ChemPotency(mutant, "Food"), Is.EqualTo(1f));
                Assert.That(physique.ChemPotency(mutant, "Drink"), Is.EqualTo(1f));
                Assert.That(physique.ChemPotency(human, "Medicine"), Is.EqualTo(1f));

                Assert.That(sized.Scale.Float(), Is.EqualTo(0.75f).Within(0.001f));
                Assert.That(sized.DoseScale, Is.EqualTo(1f));
                Assert.That(switched.Scale.Float(), Is.EqualTo(1f).Within(0.001f));
                Assert.That(switched.DoseScale, Is.EqualTo(0.75f));
                Assert.That(physique.ChemArgs(plain, new BaseEffects.HealthChange(), 1f), Is.SameAs(plain));

                // An overdose at 15u needs 20u.
                Assert.That(overdose.Condition(plain), Is.True);
                Assert.That(overdose.Condition(switched), Is.False);
                Assert.That(overdose.Condition(physique.ChemArgs(Dose(20), new BaseEffects.ChemVomit(), potency)), Is.True);

                // Combat-drug SPECIAL boosts round to a whole point, never below one.
                Assert.That(boost.StrengthBoost, Is.EqualTo(3));
                Assert.That(boost.AgilityBoost, Is.EqualTo(1));
                Assert.That(boost.IntelligenceBoost, Is.EqualTo(5));
            });
        });

        await pair.CleanReturnAsync();
    }

    // The same dose in two Super Mutants, one with the physique taken away: the real one heals three quarters as much.
    [Test]
    public async Task MedicineHealsThreeQuarters()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var bloodstream = entities.System<BloodstreamSystem>();
        var damageable = entities.System<DamageableSystem>();

        EntityUid mutant = default;
        EntityUid control = default;
        FixedPoint2 before = default;

        FixedPoint2 Blunt(EntityUid uid) => entities.GetComponent<DamageableComponent>(uid).Damage.DamageDict["Blunt"];

        await server.WaitAssertion(() =>
        {
            mutant = entities.SpawnEntity(SuperMutant, map.GridCoords);
            control = entities.SpawnEntity(SuperMutant, map.GridCoords);
            entities.RemoveComponent<MutantPhysiqueComponent>(control);

            foreach (var uid in new[] { mutant, control })
            {
                // Only the medicine may heal.
                entities.RemoveComponent<PassiveDamageComponent>(uid);
                // A fresh wound can spill part of the injected dose. Start with equal, stable injuries.
                var body = entities.GetComponent<DamageableComponent>(uid);
                var injury = new DamageSpecifier(body.Damage);
                injury.DamageDict["Blunt"] = FixedPoint2.New(100);
                damageable.SetDamage(uid, body, injury);
                Assert.That(bloodstream.TryAddToChemicals(uid, new Solution(Medicine, FixedPoint2.New(5))), Is.True);
            }

            before = Blunt(control);
            Assert.That(Blunt(mutant), Is.EqualTo(before));
        });

        await pair.RunSeconds(20f);

        await server.WaitAssertion(() =>
        {
            var healedMutant = (before - Blunt(mutant)).Float();
            var healedControl = (before - Blunt(control)).Float();

            Assert.Multiple(() =>
            {
                Assert.That(healedControl, Is.GreaterThan(5f));
                Assert.That(healedMutant / healedControl, Is.EqualTo(0.75f).Within(0.02f));
            });
        });

        await pair.CleanReturnAsync();
    }

    // A mutant's melee hit costs a power armour suit 1.5x the integrity; the wearer takes the same.
    // Damage from a mutant that is not a melee hit costs the usual amount.
    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task MeleeWearsPowerArmourFaster(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var damageable = entities.System<DamageableSystem>();

        await server.WaitAssertion(() =>
        {
            var blow = new DamageSpecifier(prototypes.Index<DamageTypePrototype>("Blunt"), FixedPoint2.New(40));

            (float Armour, float Wearer) Hit(string attackerId, bool melee)
            {
                var (wearer, armour) = Worn(entities, map.GridCoords);
                var attacker = entities.SpawnEntity(attackerId, map.GridCoords);

                if (melee)
                    entities.EventBus.RaiseLocalEvent(wearer, new AttackedEvent(attacker, attacker, map.GridCoords));

                damageable.TryChangeDamage(wearer, blow, origin: attacker);
                return (entities.GetComponent<DamageableComponent>(armour).TotalDamage.Float(),
                    entities.GetComponent<DamageableComponent>(wearer).TotalDamage.Float());
            }

            var byHuman = Hit(Human, true);
            var byMutant = Hit(mob, true);
            var notMelee = Hit(mob, false);

            Assert.Multiple(() =>
            {
                Assert.That(byHuman.Armour, Is.GreaterThan(1f));
                Assert.That(byMutant.Armour, Is.EqualTo(byHuman.Armour * 1.5f).Within(0.02f));
                Assert.That(byMutant.Wearer, Is.EqualTo(byHuman.Wearer).Within(0.001f));
                Assert.That(notMelee.Armour, Is.EqualTo(byHuman.Armour).Within(0.001f));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EqualHitsInOneTickEachSpendIntegrity()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var (wearer, armour) = Worn(entities, map.GridCoords);
            var attacker = entities.SpawnEntity(SuperMutant, map.GridCoords);
            var damage = entities.System<DamageableSystem>();
            var armourDamage = entities.GetComponent<DamageableComponent>(armour);
            var blunt = prototypes.Index<DamageTypePrototype>("Blunt");

            void Hit()
            {
                entities.EventBus.RaiseLocalEvent(wearer, new AttackedEvent(attacker, attacker, map.GridCoords));
                damage.TryChangeDamage(wearer, new DamageSpecifier(blunt, FixedPoint2.New(40)), origin: attacker);
            }

            Hit();
            var first = armourDamage.TotalDamage.Float();
            Assert.That(first, Is.GreaterThan(0));
            Hit();
            Assert.That(armourDamage.TotalDamage.Float(), Is.EqualTo(first * 2).Within(0.02f));
        });
        await pair.CleanReturnAsync();
    }

    // The melee note is for one blow. A blow that deals nothing must not pass the 1.5x on to the next
    // damage that mutant deals to that wearer in that tick.
    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task ABlowThatDealsNothingLeavesNoMeleeNote(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var damageable = entities.System<DamageableSystem>();

        await server.WaitAssertion(() =>
        {
            var blunt = prototypes.Index<DamageTypePrototype>("Blunt");

            float SuitLoss(string attackerId)
            {
                var (wearer, armour) = Worn(entities, map.GridCoords);
                var attacker = entities.SpawnEntity(attackerId, map.GridCoords);

                entities.EventBus.RaiseLocalEvent(wearer, new AttackedEvent(attacker, attacker, map.GridCoords));
                damageable.TryChangeDamage(wearer, new DamageSpecifier(blunt, FixedPoint2.Zero), origin: attacker);
                damageable.TryChangeDamage(wearer, new DamageSpecifier(blunt, FixedPoint2.New(40)), origin: attacker);
                return entities.GetComponent<DamageableComponent>(armour).TotalDamage.Float();
            }

            var byHuman = SuitLoss(Human);
            Assert.That(byHuman, Is.GreaterThan(1f));
            Assert.That(SuitLoss(mob), Is.EqualTo(byHuman).Within(0.001f));
        });

        await pair.CleanReturnAsync();
    }

    // A suit with little integrity left. The 1.5x never takes it past what it has left, and adds nothing
    // to a blow that already takes all of it. The wearer takes what a human's blow would deal.
    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task MeleeNeverOverdrawsASuit(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var damageable = entities.System<DamageableSystem>();

        await server.WaitAssertion(() =>
        {
            DamageSpecifier Of(string type, FixedPoint2 amount) => new(prototypes.Index<DamageTypePrototype>(type), amount);
            var blunt = Of("Blunt", 40);
            var mixed = blunt + Of("Slash", 40);

            // One melee blow on a suit with this much integrity left (a sound suit when not given).
            (float Armour, float Wearer) Hit(string attackerId, DamageSpecifier blow, float? left = null)
            {
                var (wearer, armour) = Worn(entities, map.GridCoords);
                var attacker = entities.SpawnEntity(attackerId, map.GridCoords);
                var suit = entities.GetComponent<DamageableComponent>(armour);
                if (left is { } integrity)
                {
                    var worn = entities.GetComponent<PowerArmorIntegrityComponent>(armour).MaxIntegrity - FixedPoint2.New(integrity);
                    damageable.TryChangeDamage(armour, Of("Blunt", worn), ignoreResistances: true);
                }

                var before = suit.TotalDamage;
                entities.EventBus.RaiseLocalEvent(wearer, new AttackedEvent(attacker, attacker, map.GridCoords));
                damageable.TryChangeDamage(wearer, blow, origin: attacker);
                return ((suit.TotalDamage - before).Float(), entities.GetComponent<DamageableComponent>(wearer).TotalDamage.Float());
            }

            var sound = Hit(Human, blunt).Armour;
            var left = sound * 1.25f;
            var byHuman = Hit(Human, blunt, left);
            var byMutant = Hit(mob, blunt, left);
            var mixedByHuman = Hit(Human, mixed, 2f);
            var mixedByMutant = Hit(mob, mixed, 2f);

            Assert.Multiple(() =>
            {
                Assert.That(sound, Is.GreaterThan(1f));
                Assert.That(byHuman.Armour, Is.EqualTo(sound).Within(0.02f));
                // All that is left: 1.25x, not 1.5x.
                Assert.That(byMutant.Armour, Is.EqualTo(left).Within(0.02f));
                Assert.That(byMutant.Wearer, Is.EqualTo(byHuman.Wearer).Within(0.001f));
                // Each damage type alone already takes all that is left, so the suit loses the same to both.
                Assert.That(mixedByHuman.Armour, Is.GreaterThanOrEqualTo(2f));
                Assert.That(mixedByMutant.Armour, Is.EqualTo(mixedByHuman.Armour).Within(0.02f));
                Assert.That(mixedByMutant.Wearer, Is.EqualTo(mixedByHuman.Wearer).Within(0.001f));
            });
        });

        await pair.CleanReturnAsync();
    }

    // A human wearing a power armour suit, and the suit.
    private static (EntityUid Wearer, EntityUid Armour) Worn(IEntityManager entities, EntityCoordinates at)
    {
        var wearer = entities.SpawnEntity(Human, at);
        var armour = entities.SpawnEntity(PowerArmour, at);
        Assert.That(entities.System<InventorySystem>().TryEquip(wearer, armour, "outerClothing", force: true), Is.True);
        Assert.That(entities.HasComponent<PowerArmorWornComponent>(wearer), Is.True);
        return (wearer, armour);
    }
}

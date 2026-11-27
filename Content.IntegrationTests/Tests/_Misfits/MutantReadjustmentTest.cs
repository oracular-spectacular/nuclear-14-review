// #Misfits Add - Super Mutant and Nightkin readjustment: melee, thrown and gun handling numbers.
using System.Numerics;
using Content.Shared.Damage.Systems;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Movement.Components;
using Content.Shared.Throwing;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Ranged.Components;
using Content.Shared.Weapons.Ranged.Systems;
using Content.Shared.Wieldable;
using Content.Shared.Wieldable.Components;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class MutantReadjustmentTest
{
    private const string SuperMutant = "N14MobSuperMutant";
    private const string Nightkin = "N14MobNightkinPlayer";
    private const string Human = "MobHuman";
    private const string Rifle = "N14WeaponRifle556R91";
    private const string Hatchet = "N14Hatchet";

    // Sledgehammer 60 blunt + 60 structural and super sledge 90 + 35 when wielded:
    // every type x1.5, structural x1.5 again, and the bonus counted once for a held weapon.
    [TestCase(SuperMutant, "N14SledgeHammer", 90f, 135f)]
    [TestCase(SuperMutant, "N14SuperSledgeHammer", 135f, 78.75f)]
    [TestCase(Nightkin, "N14SledgeHammer", 90f, 135f)]
    [TestCase(Nightkin, "N14SuperSledgeHammer", 135f, 78.75f)]
    public async Task WieldedHammerDamage(string mob, string hammer, float blunt, float structural)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var hands = entities.System<SharedHandsSystem>();
        var wielding = entities.System<WieldableSystem>();
        var melee = entities.System<SharedMeleeWeaponSystem>();

        await server.WaitAssertion(() =>
        {
            var mutant = entities.SpawnEntity(mob, map.GridCoords);
            var weapon = entities.SpawnEntity(hammer, map.GridCoords);
            Assert.That(hands.TryPickupAnyHand(mutant, weapon, checkActionBlocker: false), Is.True);
            Assert.That(wielding.TryWield(weapon, entities.GetComponent<WieldableComponent>(weapon), mutant), Is.True);

            var damage = melee.GetDamage(weapon, mutant);
            Assert.Multiple(() =>
            {
                Assert.That(damage.DamageDict["Blunt"].Float(), Is.EqualTo(blunt).Within(0.01f));
                Assert.That(damage.DamageDict["Structural"].Float(), Is.EqualTo(structural).Within(0.01f));
            });
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task FistDamage(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var melee = entities.System<SharedMeleeWeaponSystem>();

        await server.WaitAssertion(() =>
        {
            var mutant = entities.SpawnEntity(mob, map.GridCoords);
            var damage = melee.GetDamage(mutant, mutant);
            Assert.That(damage.DamageDict["Blunt"].Float(), Is.EqualTo(22.5f).Within(0.01f));
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task ThrownDamageAndSpeed(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var thrown = entities.System<SharedDamageOtherOnHitSystem>();

        await server.WaitAssertion(() =>
        {
            var human = entities.SpawnEntity(Human, map.GridCoords);
            var mutant = entities.SpawnEntity(mob, map.GridCoords);
            var hatchet = entities.SpawnEntity(Hatchet, map.GridCoords);

            var byHuman = thrown.GetDamage(hatchet, user: human);
            var byMutant = thrown.GetDamage(hatchet, user: mutant);

            var humanThrow = new BeforeThrowEvent(hatchet, Vector2.UnitX, 10f, human);
            entities.EventBus.RaiseLocalEvent(human, ref humanThrow);
            var mutantThrow = new BeforeThrowEvent(hatchet, Vector2.UnitX, 10f, mutant);
            entities.EventBus.RaiseLocalEvent(mutant, ref mutantThrow);

            Assert.Multiple(() =>
            {
                Assert.That(byHuman.GetTotal().Float(), Is.GreaterThan(0f));
                foreach (var (type, amount) in byHuman.DamageDict)
                {
                    Assert.That(byMutant.DamageDict[type].Float(), Is.EqualTo(amount.Float() * 1.5f).Within(0.01f), type);
                }

                Assert.That(mutantThrow.ThrowSpeed, Is.EqualTo(humanThrow.ThrowSpeed * 1.25f).Within(0.001f));
            });
        });

        await pair.CleanReturnAsync();
    }

    // Super Mutant: aim 25% wider, spread growth per shot a tenth. Nightkin keeps its own 0.02.
    [TestCase(SuperMutant, 1.25, 0.1)]
    [TestCase(Nightkin, 0.02, 0.02)]
    public async Task GunSpread(string mob, double spread, double growth)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var hands = entities.System<SharedHandsSystem>();
        var guns = entities.System<SharedGunSystem>();

        await server.WaitAssertion(() =>
        {
            GunComponent Held(string holder)
            {
                var uid = entities.SpawnEntity(holder, map.GridCoords);
                var rifle = entities.SpawnEntity(Rifle, map.GridCoords);
                Assert.That(hands.TryPickupAnyHand(uid, rifle, checkActionBlocker: false), Is.True);
                guns.RefreshModifiers(rifle);
                return entities.GetComponent<GunComponent>(rifle);
            }

            var human = Held(Human);
            var mutant = Held(mob);

            Assert.Multiple(() =>
            {
                Assert.That(human.AngleIncreaseModified.Theta, Is.GreaterThan(0d));
                Assert.That(mutant.MinAngleModified.Theta, Is.EqualTo(human.MinAngleModified.Theta * spread).Within(1e-6));
                Assert.That(mutant.MaxAngleModified.Theta, Is.EqualTo(human.MaxAngleModified.Theta * spread).Within(1e-6));
                Assert.That(mutant.AngleIncreaseModified.Theta, Is.EqualTo(human.AngleIncreaseModified.Theta * growth).Within(1e-6));
            });
        });

        await pair.CleanReturnAsync();
    }

    // A wielded gun still slows a Super Mutant; a Nightkin stays unslowed.
    [TestCase(SuperMutant, true)]
    [TestCase(Nightkin, false)]
    public async Task GunWieldSlowdown(string mob, bool slowed)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var hands = entities.System<SharedHandsSystem>();
        var wielding = entities.System<WieldableSystem>();

        await server.WaitAssertion(() =>
        {
            var mutant = entities.SpawnEntity(mob, map.GridCoords);
            var rifle = entities.SpawnEntity(Rifle, map.GridCoords);
            var movement = entities.GetComponent<MovementSpeedModifierComponent>(mutant);
            var before = movement.SprintSpeedModifier;

            Assert.That(hands.TryPickupAnyHand(mutant, rifle, checkActionBlocker: false), Is.True);
            Assert.That(wielding.TryWield(rifle, entities.GetComponent<WieldableComponent>(rifle), mutant), Is.True);

            Assert.That(movement.SprintSpeedModifier, slowed ? Is.LessThan(before) : Is.EqualTo(before));
        });

        await pair.CleanReturnAsync();
    }
}

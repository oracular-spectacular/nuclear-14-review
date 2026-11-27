// #Misfits Add - The Super Mutant and Nightkin species perks, given the way a spawning character gets them.
using System;
using Content.Server.Traits;
using Content.Shared._Misfits.Hallucinations;
using Content.Shared._Misfits.Nightkin;
using Content.Shared._Misfits.StealthBoy;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Interaction.Events;
using Content.Shared.Traits;
using Content.Shared.Weapons.Melee;
using Content.Shared.Weapons.Melee.Events;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class MutantPerksTest
{
    private const string SuperMutant = "N14MobSuperMutant";
    private const string Nightkin = "N14MobNightkinPlayer";

    [TestCase("Blunt", 0.9f)]
    [TestCase("Slash", 0.9f)]
    [TestCase("Piercing", 1f)]
    public async Task BehemothHideSoftensBluntAndSlash(string type, float expected)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var plain = entities.SpawnEntity(SuperMutant, map.GridCoords);
            var tough = entities.SpawnEntity(SuperMutant, map.GridCoords);
            entities.System<TraitSystem>().AddTrait(tough, prototypes.Index<TraitPrototype>("MisfitsBehemothHide"));

            float Taken(EntityUid uid)
            {
                var hit = new DamageSpecifier(prototypes.Index<DamageTypePrototype>(type), 50);
                entities.System<DamageableSystem>().TryChangeDamage(uid, hit, doPartDamage: false);
                return entities.GetComponent<DamageableComponent>(uid).TotalDamage.Float();
            }

            var baseline = Taken(plain);
            Assert.That(baseline, Is.GreaterThan(0f));
            Assert.That(Taken(tough), Is.EqualTo(baseline * expected).Within(0.02f));
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RadFeederRegeneratesInRadiation()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var uid = entities.SpawnEntity(SuperMutant, map.GridCoords);
            Assert.That(entities.HasComponent<RadiationRegenComponent>(uid), Is.False, "every Super Mutant has it already");

            entities.System<TraitSystem>().AddTrait(uid, prototypes.Index<TraitPrototype>("MisfitsRadFeeder"));
            Assert.That(entities.GetComponent<RadiationRegenComponent>(uid).HealPerSecond, Is.EqualTo(0.25f));
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(false, 30)]
    [TestCase(true, 45)]
    public async Task StealthBoyJunkieCloaksLonger(bool junkie, int seconds)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();

        await server.WaitAssertion(() =>
        {
            var uid = entities.SpawnEntity(Nightkin, map.GridCoords);
            if (junkie)
                entities.System<TraitSystem>().AddTrait(uid, prototypes.Index<TraitPrototype>("MisfitsStealthBoyJunkie"));

            var device = entities.SpawnEntity("MisfitsStealthBoy", map.GridCoords);
            entities.EventBus.RaiseLocalEvent(device, new UseInHandEvent(uid));

            var cloak = entities.GetComponent<StealthBoyActiveComponent>(uid);
            Assert.Multiple(() =>
            {
                Assert.That(cloak.EndTime - cloak.StartTime, Is.EqualTo(TimeSpan.FromSeconds(seconds)));
                Assert.That(entities.HasComponent<MisfitsParacusiaComponent>(uid), Is.EqualTo(junkie), "the voices");
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task AmbusherHitsHarderOnceAfterTheCloakEnds()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var prototypes = server.ResolveDependency<IPrototypeManager>();
        var melee = entities.System<SharedMeleeWeaponSystem>();

        var plain = EntityUid.Invalid;
        var ambusher = EntityUid.Invalid;
        var fist = 0f;

        float Punch(EntityUid uid) => melee.GetDamage(uid, uid).GetTotal().Float();

        // A cloak that has fully ended: the active component goes away.
        void EndCloak(EntityUid uid)
        {
            entities.AddComponent<StealthBoyActiveComponent>(uid);
            entities.RemoveComponent<StealthBoyActiveComponent>(uid);
        }

        await server.WaitAssertion(() =>
        {
            plain = entities.SpawnEntity(Nightkin, map.GridCoords);
            ambusher = entities.SpawnEntity(Nightkin, map.GridCoords);
            fist = Punch(plain);
            Assert.That(fist, Is.GreaterThan(0f));

            entities.System<TraitSystem>().AddTrait(ambusher, prototypes.Index<TraitPrototype>("MisfitsAmbusher"));
            Assert.That(Punch(ambusher), Is.EqualTo(fist).Within(0.01f), "the bonus is there before any cloak");

            EndCloak(plain);
            EndCloak(ambusher);
            Assert.Multiple(() =>
            {
                Assert.That(Punch(plain), Is.EqualTo(fist).Within(0.01f), "a Nightkin without the perk hits harder");
                Assert.That(Punch(ambusher), Is.EqualTo(fist * 1.5f).Within(0.01f), "no bonus after the cloak ends");
            });

            var swing = new MeleeAttackEvent(ambusher);
            entities.EventBus.RaiseLocalEvent(ambusher, ref swing);
            Assert.That(Punch(ambusher), Is.EqualTo(fist).Within(0.01f), "the bonus outlasts the first swing");

            EndCloak(ambusher);
            Assert.That(Punch(ambusher), Is.EqualTo(fist * 1.5f).Within(0.01f), "no bonus after a second cloak");
        });

        // Left unused, the bonus lapses.
        await pair.RunSeconds(6);
        await server.WaitAssertion(() =>
            Assert.That(Punch(ambusher), Is.EqualTo(fist).Within(0.01f), "the bonus never lapses"));

        await pair.CleanReturnAsync();
    }
}

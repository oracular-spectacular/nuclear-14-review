using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Content.Shared.FixedPoint;
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class Vol1ProtectiveGearTest
{
    [TestCase("N14MobSuperMutant", "Fevric", 86.49f, 84.64f)]
    [TestCase("N14MobNightkinPlayer", "Fevric", 86.49f, 84.64f)]
    [TestCase("N14MobSuperMutant", "MutannedLeather", 90.25f, 88.36f)]
    [TestCase("N14MobNightkinPlayer", "MutannedLeather", 90.25f, 88.36f)]
    [TestCase("N14MobSuperMutant", "Warmwood", 88.36f, 86.49f)]
    [TestCase("N14MobNightkinPlayer", "Warmwood", 88.36f, 86.49f)]
    public async Task WornMaterialsReduceIncomingPoisonAndRadiation(
        string mobId, string material, float poison, float radiation)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = entities.System<InventorySystem>();

        await server.WaitAssertion(() =>
        {
            var wearer = entities.SpawnEntity(mobId, map.GridCoords);
            var gloves = entities.SpawnEntity($"ClothingSupersizeVol1{material}Gloves", map.GridCoords);
            var boots = entities.SpawnEntity($"ClothingSupersizeVol1{material}Boots", map.GridCoords);
            Assert.That(inventory.TryEquip(wearer, gloves, "gloves", force: true), Is.True);
            Assert.That(inventory.TryEquip(wearer, boots, "shoes", force: true), Is.True);

            // Test the worn armour stage. Species radiation immunity and chemicals that
            // bypass resistances are handled elsewhere in the damage system.
            var incoming = new DamageSpecifier();
            incoming.DamageDict["Poison"] = FixedPoint2.New(100);
            incoming.DamageDict["Radiation"] = FixedPoint2.New(100);
            var damage = new DamageModifyEvent(incoming);
            entities.EventBus.RaiseLocalEvent(wearer, damage);

            Assert.That(damage.Damage["Poison"].Float(), Is.EqualTo(poison).Within(0.02f));
            Assert.That(damage.Damage["Radiation"].Float(), Is.EqualTo(radiation).Within(0.02f));
        });

        await pair.CleanReturnAsync();
    }
}

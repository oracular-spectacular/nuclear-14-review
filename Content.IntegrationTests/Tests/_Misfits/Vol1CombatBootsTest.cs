using Content.Shared.Inventory;
using Content.Shared.Slippery;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class Vol1CombatBootsTest
{
    [TestCase("N14MobSuperMutant", "ClothingSupersizeVol1CombatBootsBlack")]
    [TestCase("N14MobSuperMutant", "ClothingSupersizeVol1SuperCombatBootsMk2")]
    [TestCase("N14MobNightkinPlayer", "ClothingSupersizeVol1CombatBootsBlack")]
    [TestCase("N14MobNightkinPlayer", "ClothingSupersizeVol1SuperCombatBootsMk2")]
    [TestCase("N14MobSuperMutant", "ClothingSupersizeVol1FevricBoots")]
    [TestCase("N14MobSuperMutant", "ClothingSupersizeVol1MutannedLeatherBoots")]
    [TestCase("N14MobNightkinPlayer", "ClothingSupersizeVol1FevricBoots")]
    [TestCase("N14MobNightkinPlayer", "ClothingSupersizeVol1MutannedLeatherBoots")]
    public async Task CombatBootsStopSlipAttemptsWhileWorn(string mobId, string bootId)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = entities.System<InventorySystem>();

        await server.WaitAssertion(() =>
        {
            var wearer = entities.SpawnEntity(mobId, map.GridCoords);
            var barefoot = new SlipAttemptEvent();
            entities.EventBus.RaiseLocalEvent(wearer, barefoot);
            Assert.That(barefoot.Cancelled, Is.False);

            var boots = entities.SpawnEntity(bootId, map.GridCoords);
            Assert.That(inventory.TryEquip(wearer, boots, "shoes", force: true), Is.True);
            var wearingBoots = new SlipAttemptEvent();
            entities.EventBus.RaiseLocalEvent(wearer, wearingBoots);
            Assert.That(wearingBoots.Cancelled, Is.True);
        });

        await pair.CleanReturnAsync();
    }
}

// #Misfits Add - Mutant outerwear opens suit storage; with nothing worn over the torso the slot stays shut.
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class MutantSuitStorageTest
{
    [TestCase("N14MobSuperMutant", "ClothingSuperMutantOutfitC")]
    [TestCase("N14MobSuperMutant", "ClothingSuperMutantOuterClothing")]
    [TestCase("N14MobNightkinPlayer", "ClothingSuperMutantOutfitC")]
    [TestCase("N14MobNightkinPlayer", "ClothingSuperMutantOuterClothing")]
    public async Task OuterwearOpensSuitStorage(string mob, string outerwear)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = entities.System<InventorySystem>();

        await server.WaitAssertion(() =>
        {
            var uid = entities.SpawnEntity(mob, map.GridCoords);
            var hammer = entities.SpawnEntity("N14SledgeHammer", map.GridCoords);

            Assert.Multiple(() =>
            {
                Assert.That(inventory.CanEquip(uid, hammer, "suitstorage", out _), Is.False,
                    "suit storage is open with nothing worn over the torso");
                Assert.That(inventory.TryEquip(uid, entities.SpawnEntity(outerwear, map.GridCoords), "outerClothing"), Is.True,
                    $"{outerwear} does not fit");
                Assert.That(inventory.TryEquip(uid, hammer, "suitstorage"), Is.True,
                    $"suit storage stays shut under {outerwear}");
            });
        });

        await pair.CleanReturnAsync();
    }
}

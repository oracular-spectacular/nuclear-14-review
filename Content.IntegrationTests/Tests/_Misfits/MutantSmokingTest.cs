// #Misfits Add - Super Mutants and Nightkin can smoke; masks made for humans still do not fit them.
using Content.Shared.Inventory;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class MutantSmokingTest
{
    [TestCase("N14MobSuperMutant")]
    [TestCase("N14MobNightkinPlayer")]
    public async Task MutantsSmokeButWearNoHumanMask(string mob)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = entities.System<InventorySystem>();

        await server.WaitAssertion(() =>
        {
            var uid = entities.SpawnEntity(mob, map.GridCoords);

            Assert.Multiple(() =>
            {
                Assert.That(inventory.CanEquip(uid, entities.SpawnEntity("ClothingMaskGas", map.GridCoords), "mask", out _), Is.False,
                    "a human gas mask fits");

                foreach (var smoke in new[] { "Cigarette", "Cigar", "SmokingPipe", "Joint" })
                {
                    var item = entities.SpawnEntity(smoke, map.GridCoords);
                    Assert.That(inventory.TryEquip(uid, item, "mask"), Is.True, $"{smoke} does not fit");
                    Assert.That(inventory.TryUnequip(uid, "mask"), Is.True, $"{smoke} does not come off");
                }
            });
        });

        await pair.CleanReturnAsync();
    }
}

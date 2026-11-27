// #Misfits Add - a loadout bag is worn on the back, not in the hidden power armour slot.
using System.Collections.Generic;
using Content.Shared.Clothing.Loadouts.Systems;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class LoadoutBagSlotTest
{
    private const string Bag = "N14ClothingBackpackMilitary";
    private const string Loadout = "LoadoutBagSlotTestBag";

    [TestPrototypes]
    private const string Prototypes = @"
- type: loadout
  id: LoadoutBagSlotTestBag
  cost: 0
  items:
  - N14ClothingBackpackMilitary
";

    // The base Super Mutant and Nightkin jobs start with no bag, so the only bag is the player's loadout pick.
    // Each species and its base job share an id.
    [TestCase("N14MobSuperMutant", "SuperMutant")]
    [TestCase("N14MobNightkinPlayer", "Nightkin")]
    public async Task LoadoutBagIsWornOnTheBack(string mob, string id)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var inventory = entities.System<InventorySystem>();
        var loadouts = entities.System<SharedLoadoutSystem>();

        await server.WaitAssertion(() =>
        {
            var uid = entities.SpawnEntity(mob, map.GridCoords);
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(id).WithLoadoutPreference(Loadout, true);

            loadouts.ApplyCharacterLoadout(uid, id, profile, new Dictionary<string, TimeSpan>(), false, out _);

            Assert.Multiple(() =>
            {
                Assert.That(inventory.TryGetSlotEntity(uid, "back", out var worn), Is.True, "nothing in the back slot");
                Assert.That(worn is { } bag ? entities.GetComponent<MetaDataComponent>(bag).EntityPrototype?.ID : null,
                    Is.EqualTo(Bag));
                Assert.That(inventory.TryGetSlotEntity(uid, "back2", out _), Is.False, "the bag is in the hidden extra back slot");
            });
        });

        await pair.CleanReturnAsync();
    }
}

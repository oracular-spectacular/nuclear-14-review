// #Misfits Add - Integration test: a Super Mutant's clothing tabs show only its own clothes, each with the prefix.
// Items, Weapons, Belt and Bags stay open, and other species keep their lists.

using System.Linq;
using Content.Shared._Misfits.Clothing.Loadouts;
using Content.Shared.Clothing.Loadouts.Prototypes;
using Content.Shared.Humanoid.Prototypes;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class LoadoutSpeciesClothingTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: entity
  id: LoadoutSpeciesTestMutantCoat
  name: mutant test coat
  components:
  - type: Item
  - type: Clothing
    slots: [OUTERCLOTHING]
  - type: Tag
    tags: [SuperMutantWearable]

- type: entity
  parent: LoadoutSpeciesTestMutantCoat
  id: LoadoutSpeciesTestMutantCoatChild

- type: entity
  id: LoadoutSpeciesTestCoat
  components:
  - type: Item
  - type: Clothing
    slots: [OUTERCLOTHING]

- type: loadout
  id: LoadoutSpeciesTestLoadoutMutantCoat
  category: Outer
  cost: 0
  items: [LoadoutSpeciesTestMutantCoat]

- type: loadout
  id: LoadoutSpeciesTestLoadoutMutantCoatChild
  category: Outer
  cost: 0
  items: [LoadoutSpeciesTestMutantCoatChild]

- type: loadout
  id: LoadoutSpeciesTestLoadoutCoat
  category: Outer
  cost: 0
  items: [LoadoutSpeciesTestCoat]

- type: entity
  id: LoadoutSpeciesTestMutantUniform
  name: Supersize test uniform
  components:
  - type: Item
  - type: Clothing
    slots: [INNERCLOTHING]
  - type: Tag
    tags: [SuperMutantWearable]

- type: entity
  id: LoadoutSpeciesTestHumanUniform
  components:
  - type: Item
  - type: Clothing
    slots: [INNERCLOTHING]

- type: loadout
  id: LoadoutSpeciesTestLoadoutMutantUniform
  category: Uniform
  cost: 0
  items: [LoadoutSpeciesTestMutantUniform]

- type: loadout
  id: LoadoutSpeciesTestLoadoutHumanUniform
  category: Uniform
  cost: 0
  items: [LoadoutSpeciesTestHumanUniform]

- type: loadout
  id: LoadoutSpeciesTestLoadoutCoatAsItem
  category: Items
  cost: 0
  items: [LoadoutSpeciesTestCoat]

- type: loadout
  id: LoadoutSpeciesTestLoadoutCoatAsBelt
  category: Belt
  cost: 0
  items: [LoadoutSpeciesTestCoat]
";

    [TestCase("SuperMutant", "LoadoutSpeciesTestLoadoutMutantCoat", true)]
    [TestCase("SuperMutant", "LoadoutSpeciesTestLoadoutMutantCoatChild", true)]
    [TestCase("SuperMutant", "LoadoutSpeciesTestLoadoutCoat", false)]
    [TestCase("SuperMutant", "N14LoadoutOuterZealotDuster", false)]
    [TestCase("Nightkin", "LoadoutSpeciesTestLoadoutCoat", false)]
    [TestCase("Nightkin", "LoadoutSpeciesTestLoadoutMutantCoat", true)]
    [TestCase("SuperMutant", "LoadoutSpeciesTestLoadoutHumanUniform", false)]
    [TestCase("Nightkin", "LoadoutSpeciesTestLoadoutHumanUniform", false)]
    [TestCase("Human", "LoadoutSpeciesTestLoadoutHumanUniform", true)]
    [TestCase("SuperMutant", "LoadoutSpeciesTestLoadoutMutantUniform", true)]
    [TestCase("Nightkin", "LoadoutSpeciesTestLoadoutMutantUniform", true)]
    [TestCase("SuperMutant", "LoadoutSpeciesTestLoadoutCoatAsItem", true)]
    [TestCase("SuperMutant", "LoadoutSpeciesTestLoadoutCoatAsBelt", true)]
    [TestCase("Human", "LoadoutSpeciesTestLoadoutCoat", true)]
    [TestCase("Human", "N14LoadoutOuterZealotDuster", true)]
    public async Task ClothingTabsShowOnlyTheSpeciesOwnClothes(string species, string loadout, bool shown)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var protoMan = server.ResolveDependency<IPrototypeManager>();
            var factory = server.ResolveDependency<IComponentFactory>();
            Assert.That(LoadoutWearSlots.ShownFor(
                protoMan.Index<SpeciesPrototype>(species), protoMan.Index<LoadoutPrototype>(loadout), protoMan, factory),
                Is.EqualTo(shown));
        });
        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task EveryRealMutantClothingRowCarriesThePrefix_HumanNamesUnchanged()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var protoMan = server.ResolveDependency<IPrototypeManager>();
            var factory = server.ResolveDependency<IComponentFactory>();
            var mutant = protoMan.Index<SpeciesPrototype>("SuperMutant");
            var human = protoMan.Index<SpeciesPrototype>("Human");
            var coat = protoMan.Index<LoadoutPrototype>("LoadoutSpeciesTestLoadoutMutantCoat");
            var item = protoMan.Index<LoadoutPrototype>("LoadoutSpeciesTestLoadoutCoatAsItem");

            Assert.Multiple(() =>
            {
                Assert.That(LoadoutWearSlots.RowName(mutant, coat, "leaf crown"), Is.EqualTo("supermutant leaf crown"));
                Assert.That(LoadoutWearSlots.RowName(mutant, coat, "Super Mutant loincloth"), Is.EqualTo("Super Mutant loincloth"), "never twice");
                Assert.That(LoadoutWearSlots.RowName(mutant, coat, "supermutant cap"), Is.EqualTo("supermutant cap"), "never twice");
                Assert.That(LoadoutWearSlots.RowName(mutant, coat, "Supersize Vault 13 CMO Coat"), Is.EqualTo("Supersize Vault 13 CMO Coat"));
                Assert.That(LoadoutWearSlots.RowName(mutant, item, "lantern"), Is.EqualTo("lantern"), "Items are not prefixed");
                Assert.That(LoadoutWearSlots.RowName(human, coat, "leaf crown"), Is.EqualTo("leaf crown"));
            });

            var rows = protoMan.EnumeratePrototypes<LoadoutPrototype>()
                .Where(l => LoadoutWearSlots.IsOnePickTab(l.Category.Id) && LoadoutWearSlots.TabSlot(l) == Content.Shared.Inventory.SlotFlags.NONE)
                .Where(l => LoadoutWearSlots.ShownFor(mutant, l, protoMan, factory))
                .ToList();
            Assert.That(rows, Is.Not.Empty);
            Assert.That(rows.Where(l => LoadoutWearSlots.RowName(mutant, l, "robe") != "supermutant robe").Select(l => l.ID), Is.Empty);
        });
        await pair.CleanReturnAsync();
    }
}

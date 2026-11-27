// #Misfits Add - Integration test: a loadout pick replaces the job's item in that wear slot,
// at most one pick lands per wear slot, and no extra outfit gets stashed in the backpack or hands.
// one pick per Belt and Bags tab too, and such a pick takes its slot from the job's item.

using System;
using System.Collections.Generic;
using System.Linq;
using Content.Server.Clothing.Systems;
using Content.Shared._Misfits.Clothing.Loadouts;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Storage;
using NUnit.Framework;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class LoadoutOnePerSlotTest
{
    [TestPrototypes]
    private const string Prototypes = @"
- type: playTimeTracker
  id: LoadoutSlotTestTracker

- type: job
  id: LoadoutSlotTestJob
  playTimeTracker: LoadoutSlotTestTracker

- type: entity
  id: LoadoutSlotTestJobCoat
  components:
  - type: Item
  - type: Clothing
    slots: [OUTERCLOTHING]

- type: entity
  id: LoadoutSlotTestCoatA
  components:
  - type: Item
  - type: Clothing
    slots: [OUTERCLOTHING]

- type: entity
  id: LoadoutSlotTestCoatB
  components:
  - type: Item
  - type: Clothing
    slots: [OUTERCLOTHING]

- type: entity
  id: LoadoutSlotTestJobSuit
  components:
  - type: Item
  - type: Clothing
    slots: [INNERCLOTHING]

- type: entity
  id: LoadoutSlotTestSuit
  components:
  - type: Item
  - type: Clothing
    slots: [INNERCLOTHING]

- type: entity
  id: LoadoutSlotTestPocketItem
  components:
  - type: Item
    size: Tiny

- type: loadout
  id: LoadoutSlotTestLoadoutCoatA
  cost: 0
  items: [LoadoutSlotTestCoatA]

- type: loadout
  id: LoadoutSlotTestLoadoutCoatB
  cost: 0
  items: [LoadoutSlotTestCoatB]

- type: loadout
  id: LoadoutSlotTestLoadoutTwoCoats
  cost: 0
  items: [LoadoutSlotTestCoatA, LoadoutSlotTestCoatB]

- type: loadout
  id: LoadoutSlotTestLoadoutSuit
  cost: 0
  items: [LoadoutSlotTestSuit]

- type: entity
  parent: ClothingBackpack
  id: LoadoutSlotTestBagA

- type: entity
  parent: ClothingBackpack
  id: LoadoutSlotTestBagB

- type: entity
  id: LoadoutSlotTestBackGuitar
  components:
  - type: Item
    size: Huge
  - type: Clothing
    slots: [BACK]

- type: loadout
  id: LoadoutSlotTestLoadoutBagA
  category: Backpacks
  cost: 0
  items: [LoadoutSlotTestBagA]

- type: loadout
  id: LoadoutSlotTestLoadoutBagB
  category: Duffel
  cost: 0
  items: [LoadoutSlotTestBagB]

- type: loadout
  id: LoadoutSlotTestLoadoutGuitar
  category: Items
  cost: 0
  items: [LoadoutSlotTestBackGuitar]

- type: characterItemGroup
  id: LoadoutSlotTestCoatGroup
  items:
    - type: loadout
      id: LoadoutSlotTestLoadoutGroupCoatA
    - type: loadout
      id: LoadoutSlotTestLoadoutGroupCoatB

- type: loadout
  id: LoadoutSlotTestLoadoutGroupCoatA
  category: Outer
  cost: 0
  items: [LoadoutSlotTestCoatA]
  requirements:
    - !type:CharacterItemGroupRequirement
      group: LoadoutSlotTestCoatGroup

- type: loadout
  id: LoadoutSlotTestLoadoutGroupCoatB
  category: Outer
  cost: 0
  items: [LoadoutSlotTestCoatB]
  requirements:
    - !type:CharacterItemGroupRequirement
      group: LoadoutSlotTestCoatGroup

- type: entity
  id: LoadoutSlotTestTrinketA
  components:
  - type: Item

- type: entity
  id: LoadoutSlotTestTrinketB
  components:
  - type: Item

- type: loadout
  id: LoadoutSlotTestLoadoutEyesA
  category: Eyes
  cost: 0
  items: [LoadoutSlotTestTrinketA]

- type: loadout
  id: LoadoutSlotTestLoadoutEyesB
  category: Eyes
  cost: 0
  items: [LoadoutSlotTestTrinketB]

- type: loadout
  id: LoadoutSlotTestLoadoutItemA
  category: Items
  cost: 0
  items: [LoadoutSlotTestTrinketA]

- type: loadout
  id: LoadoutSlotTestLoadoutItemB
  category: Items
  cost: 0
  items: [LoadoutSlotTestTrinketB]
";

    private static readonly string[] PickedCoats = { "LoadoutSlotTestCoatA", "LoadoutSlotTestCoatB" };

    /// Spawns a human wearing the job's suit, coat, backpack and a pocket item, applies the profile's
    /// loadout, and hands back what ended up where.
    private static async Task<(string? outer, string? suit, string? pocket, List<string> stashed, int coatsAlive, string? back, int bagsAlive)> Apply(
        params string[] loadouts)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Dirty = true });
        var server = pair.Server;
        var entMan = server.EntMan;
        var map = await pair.CreateTestMap();

        (string?, string?, string?, List<string>, int, string?, int) result = default;
        await server.WaitPost(() =>
        {
            var inv = entMan.System<InventorySystem>();
            var hands = entMan.System<SharedHandsSystem>();

            var mob = entMan.SpawnEntity("MobHuman", map.GridCoords);
            foreach (var (proto, slot) in new[]
                     {
                         ("LoadoutSlotTestJobSuit", "jumpsuit"), ("LoadoutSlotTestJobCoat", "outerClothing"),
                         ("ClothingBackpack", "back"), ("LoadoutSlotTestPocketItem", "pocket1"),
                     })
                Assert.That(inv.TryEquip(mob, entMan.SpawnEntity(proto, map.GridCoords), slot, true, true), proto);

            var profile = new HumanoidCharacterProfile();
            foreach (var id in loadouts)
                profile = profile.WithLoadoutPreference(id, true);

            entMan.System<LoadoutSystem>().ApplyCharacterLoadout(
                mob, "LoadoutSlotTestJob", profile, new Dictionary<string, TimeSpan>(), true);

            string? Proto(string slot) =>
                inv.TryGetSlotEntity(mob, slot, out var e) ? entMan.GetComponent<MetaDataComponent>(e.Value).EntityPrototype?.ID : null;

            // Everything the mob carries outside its worn slots: backpack contents, the spare back slot and hands.
            var stashed = new List<string>();
            if (inv.TryGetSlotEntity(mob, "back", out var pack) && entMan.TryGetComponent<StorageComponent>(pack.Value, out var packStorage))
                foreach (var e in packStorage.Container.ContainedEntities)
                    stashed.Add(entMan.GetComponent<MetaDataComponent>(e).EntityPrototype?.ID ?? "");
            if (inv.TryGetSlotEntity(mob, "back2", out var spare))
                stashed.Add(entMan.GetComponent<MetaDataComponent>(spare.Value).EntityPrototype?.ID ?? "");
            foreach (var e in hands.EnumerateHeld(mob))
                stashed.Add(entMan.GetComponent<MetaDataComponent>(e).EntityPrototype?.ID ?? "");

            var coatsAlive = entMan.EntityQuery<MetaDataComponent>()
                .Count(m => m.EntityPrototype?.ID is { } id && PickedCoats.Contains(id));

            var bagsAlive = entMan.EntityQuery<MetaDataComponent>()
                .Count(m => m.EntityPrototype?.ID is "LoadoutSlotTestBagA" or "LoadoutSlotTestBagB");

            result = (Proto("outerClothing"), Proto("jumpsuit"), Proto("pocket1"), stashed, coatsAlive, Proto("back"), bagsAlive);
        });

        await pair.CleanReturnAsync();
        return result;
    }

    [Test]
    public async Task NoPick_KeepsJobGear()
    {
        var (outer, suit, pocket, stashed, _, _, _) = await Apply();
        Assert.Multiple(() =>
        {
            Assert.That(outer, Is.EqualTo("LoadoutSlotTestJobCoat"));
            Assert.That(suit, Is.EqualTo("LoadoutSlotTestJobSuit"));
            Assert.That(pocket, Is.EqualTo("LoadoutSlotTestPocketItem"));
            Assert.That(stashed, Is.Empty);
        });
    }

    [Test]
    public async Task NonExclusivePick_ReplacesJobItemInSlot()
    {
        var (outer, suit, pocket, stashed, _, _, _) = await Apply("LoadoutSlotTestLoadoutCoatA", "LoadoutSlotTestLoadoutSuit");
        Assert.Multiple(() =>
        {
            Assert.That(outer, Is.EqualTo("LoadoutSlotTestCoatA"));
            Assert.That(suit, Is.EqualTo("LoadoutSlotTestSuit"));
            Assert.That(pocket, Is.EqualTo("LoadoutSlotTestPocketItem"), "swapping the jumpsuit keeps pocket items");
            Assert.That(stashed, Has.None.StartsWith("LoadoutSlotTest"), "no outfit stashed in backpack or hands");
        });
    }

    [Test]
    public async Task TwoPicksForOneSlot_OnlyOneLands()
    {
        var (outer, _, _, stashed, coatsAlive, _, _) = await Apply("LoadoutSlotTestLoadoutCoatA", "LoadoutSlotTestLoadoutCoatB");
        Assert.Multiple(() =>
        {
            Assert.That(outer, Is.AnyOf(PickedCoats));
            Assert.That(coatsAlive, Is.EqualTo(1), "the second coat pick is not spawned anywhere");
            Assert.That(stashed, Has.None.StartsWith("LoadoutSlotTest"), "no outfit stashed in backpack or hands");
        });
    }

    [Test]
    public async Task OneLoadoutTwoItemsForOneSlot_KeepsTheFirst()
    {
        var (outer, _, _, stashed, _, _, _) = await Apply("LoadoutSlotTestLoadoutTwoCoats");
        Assert.Multiple(() =>
        {
            Assert.That(outer, Is.EqualTo("LoadoutSlotTestCoatA"), "a loadout's second item never deletes its first");
            Assert.That(stashed, Has.None.StartsWith("LoadoutSlotTest"), "no outfit stashed in backpack or hands");
        });
    }

    // The selected bag takes the back slot and the character keeps the job bag.
    [Test]
    public async Task BagPick_TakesTheBackSlot_JobBagKept()
    {
        var (_, _, _, stashed, _, back, _) = await Apply("LoadoutSlotTestLoadoutBagA");
        Assert.Multiple(() =>
        {
            Assert.That(back, Is.EqualTo("LoadoutSlotTestBagA"), "the picked bag is worn");
            Assert.That(stashed, Does.Contain("ClothingBackpack"), "the job's bag is carried, not deleted");
        });
    }

    [Test]
    public async Task TwoBagsTabPicks_OnlyOneLands()
    {
        var (_, _, _, _, _, back, bagsAlive) = await Apply("LoadoutSlotTestLoadoutBagA", "LoadoutSlotTestLoadoutBagB");
        Assert.Multiple(() =>
        {
            Assert.That(back, Is.AnyOf("LoadoutSlotTestBagA", "LoadoutSlotTestBagB"));
            Assert.That(bagsAlive, Is.EqualTo(1), "Backpacks and Duffel share the Bags tab: one pick");
        });
    }

    [Test]
    public async Task BackItemFromItems_NeitherTakesTheSlotNorClashes()
    {
        var (_, _, _, stashed, _, back, _) = await Apply("LoadoutSlotTestLoadoutBagA", "LoadoutSlotTestLoadoutGuitar");
        Assert.Multiple(() =>
        {
            Assert.That(back, Is.EqualTo("LoadoutSlotTestBagA"));
            Assert.That(stashed, Does.Contain("LoadoutSlotTestBackGuitar"), "an Items pick never takes a bag's slot");
        });
    }

    // Conflicting saved choices must still leave one coat equipped.
    [Test]
    public async Task TwoPicksInALimitedGroup_OneLandsNothingVanishes()
    {
        var (outer, _, _, _, coatsAlive, _, _) = await Apply("LoadoutSlotTestLoadoutGroupCoatA", "LoadoutSlotTestLoadoutGroupCoatB");
        Assert.Multiple(() =>
        {
            Assert.That(outer, Is.AnyOf(PickedCoats), "one pick is worn, the job's coat is not left in its place");
            Assert.That(coatsAlive, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task Lobby_OnePickTabSwapsEvenWithoutASharedSlot_ItemsTabDoesNot()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var protoMan = server.ResolveDependency<Robust.Shared.Prototypes.IPrototypeManager>();
            var factory = server.ResolveDependency<IComponentFactory>();
            var profile = new HumanoidCharacterProfile()
                .WithLoadoutPreference("LoadoutSlotTestLoadoutEyesA", true)
                .WithLoadoutPreference("LoadoutSlotTestLoadoutItemA", true);
            profile = LoadoutWearSlots.DeselectClashing(profile, "LoadoutSlotTestLoadoutEyesB", protoMan, factory, out _);
            profile = LoadoutWearSlots.DeselectClashing(profile, "LoadoutSlotTestLoadoutItemB", protoMan, factory, out _);
            bool Picked(string id) => profile.LoadoutPreferences.Any(p => p.LoadoutName == id && p.Selected);
            Assert.That(Picked("LoadoutSlotTestLoadoutEyesA"), Is.False, "Eyes takes one pick");
            Assert.That(Picked("LoadoutSlotTestLoadoutItemA"), Is.True, "Items takes many");
        });
        await pair.CleanReturnAsync();
    }

    // The "select one" cue shows on exactly these tabs.
    [TestCase("Belt", true)]
    [TestCase("Backpacks", true)]
    [TestCase("Duffel", true)]
    [TestCase("Satchel", true)]
    [TestCase("Eyes", true)]
    [TestCase("Hands", true)]
    [TestCase("Head", true)]
    [TestCase("Mask", true)]
    [TestCase("Neck", true)]
    [TestCase("Outer", true)]
    [TestCase("Shoes", true)]
    [TestCase("Uniform", true)]
    [TestCase("Items", false)]
    [TestCase("Weapons", false)]
    public void OnePickTabs_AreTheSlotTabs(string tab, bool onePick)
    {
        Assert.That(LoadoutWearSlots.IsOnePickTab(tab), Is.EqualTo(onePick));
    }

    [Test]
    public async Task Lobby_ABagsTabPickSwapsOutTheOtherOnly()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var protoMan = server.ResolveDependency<Robust.Shared.Prototypes.IPrototypeManager>();
            var factory = server.ResolveDependency<IComponentFactory>();
            var profile = new HumanoidCharacterProfile()
                .WithLoadoutPreference("LoadoutSlotTestLoadoutBagA", true)
                .WithLoadoutPreference("LoadoutSlotTestLoadoutGuitar", true);
            profile = LoadoutWearSlots.DeselectClashing(
                profile, "LoadoutSlotTestLoadoutBagB", protoMan, factory, out _);
            bool Picked(string id) => profile.LoadoutPreferences.Any(p => p.LoadoutName == id && p.Selected);
            Assert.That(Picked("LoadoutSlotTestLoadoutBagA"), Is.False, "same tab: swapped out");
            Assert.That(Picked("LoadoutSlotTestLoadoutGuitar"), Is.True, "Items is not the Bags tab");
        });
        await pair.CleanReturnAsync();
    }
}

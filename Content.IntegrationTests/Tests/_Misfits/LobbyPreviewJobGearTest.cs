// #Misfits Add - the lobby preview shows only job gear the character can really spawn in (misfits-server#232).
using System.Collections.Generic;
using Content.Client.Lobby;
using Content.Shared._Misfits.PowerArmor;
using Content.Shared.GameTicking;
using Content.Shared.Inventory;
using Content.Shared.Preferences;
using Content.Shared.Roles;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
[TestOf(typeof(LobbyUIController))]
public sealed class LobbyPreviewJobGearTest
{
    // Nightkin may only take the Nightkin job; with it on High the preview shows its vault suit.
    // A SuperMutant whose High job survived a species switch (NCRSoldier) gets no job gear;
    // its own SuperMutant job still shows mutant gear.
    [TestCase("Nightkin", null, null, ExpectedResult = null)]
    [TestCase("Nightkin", "Nightkin", JobPriority.Medium, ExpectedResult = null)]
    [TestCase("Nightkin", "Nightkin", JobPriority.High, ExpectedResult = "ClothingSuperMutantVaultSuit")]
    [TestCase("Human", null, null, ExpectedResult = "N14ClothingUniformJumpsuitRags")]
    [TestCase("SuperMutant", "NCRSoldier", JobPriority.High, ExpectedResult = null)]
    [TestCase("SuperMutant", "SuperMutant", JobPriority.High, ExpectedResult = "ClothingSuperMutantJumpsuit")]
    public async Task<string> PreviewJumpsuit(string species, string job, JobPriority? priority)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { InLobby = true });
        var client = pair.Client;
        var entMan = client.ResolveDependency<IEntityManager>();
        var lobby = client.ResolveDependency<IUserInterfaceManager>().GetUIController<LobbyUIController>();
        string worn = null;

        await client.WaitAssertion(() =>
        {
            // The default profile puts the fallback job, Wastelander, on High.
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(species);
            if (job != null)
                profile = profile.WithJobPriorities(new Dictionary<string, JobPriority> { [job] = priority.Value });
            Assert.That(lobby.GetPreferredJob(profile).ID, Is.EqualTo(priority == JobPriority.High ? job : SharedGameTicker.FallbackOverflowJob));

            var dummy = lobby.LoadProfileEntity(profile, jobClothes: true, loadouts: false);
            if (entMan.System<InventorySystem>().TryGetSlotEntity(dummy, "jumpsuit", out var item))
                worn = entMan.GetComponent<MetaDataComponent>(item.Value).EntityPrototype?.ID;
            entMan.DeleteEntity(dummy);
        });

        await pair.CleanReturnAsync();
        return worn;
    }

    // the loadout path must not grant power armour proficiency from a job the species cannot take.
    [TestCase("Nightkin", ExpectedResult = false)]
    [TestCase("SuperMutant", ExpectedResult = true)]
    public async Task<bool> PreviewPowerArmourFromEnclaveJob(string species)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { InLobby = true });
        var client = pair.Client;
        var entMan = client.ResolveDependency<IEntityManager>();
        var lobby = client.ResolveDependency<IUserInterfaceManager>().GetUIController<LobbyUIController>();
        var proficient = false;

        await client.WaitAssertion(() =>
        {
            var profile = HumanoidCharacterProfile.DefaultWithSpecies(species)
                .WithJobPriorities(new Dictionary<string, JobPriority> { ["SuperMutantEnclave"] = JobPriority.High });
            var dummy = lobby.LoadProfileEntity(profile, jobClothes: true, loadouts: true);
            proficient = entMan.HasComponent<PowerArmorProficiencyComponent>(dummy);
            entMan.DeleteEntity(dummy);
        });

        await pair.CleanReturnAsync();
        return proficient;
    }
}

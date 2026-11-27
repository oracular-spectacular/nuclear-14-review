// #Misfits Add - Integration test: the character editor itself. A click in a one-pick tab swaps the pick, the tab says
// "Select one", and a Super Mutant's clothing rows hide and take the prefix.

using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Content.Client.Lobby;
using Content.Client.Lobby.UI;
using Content.Client.Players.PlayTimeTracking;
using Content.Client.UserInterface.Controls;
using Content.Shared.Clothing.Loadouts.Systems;
using Content.Shared.Preferences;
using Content.Shared.Players.JobWhitelist;
using Robust.Shared.Network;
using Robust.Client.GameObjects;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;
using Robust.Shared.GameObjects;
using Robust.Shared.IoC;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class LoadoutOnePickEditorTest
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    private const string CoatA = "LoadoutSlotTestLoadoutGroupCoatA";
    private const string CoatB = "LoadoutSlotTestLoadoutGroupCoatB";

    private static async Task InEditor(Action<HumanoidProfileEditor, Func<string, LoadoutPreferenceSelector>> act)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings { Connected = true, InLobby = true, DummyTicker = false, Dirty = true });
        var client = pair.Client;
        var state = client.ResolveDependency<IStateManager>();
        var prefs = client.ResolveDependency<IClientPreferencesManager>();

        await pair.RunTicksSync(5);
        await PoolManager.WaitUntil(client, () => state.CurrentState is LobbyState && prefs.ServerDataLoaded, 600);

        var server = pair.Server;
        await server.WaitAssertion(() =>
        {
            var player = server.ResolveDependency<Robust.Server.Player.IPlayerManager>().Sessions.Single();
            server.ResolveDependency<INetManager>().ServerSendMessage(new MsgJobWhitelist
            {
                Whitelist = new HashSet<string> { "SuperMutant", "Nightkin" },
            }, player.Channel);
        });
        var requirements = client.ResolveDependency<JobRequirementsManager>();
        await PoolManager.WaitUntil(client, () => requirements.IsJobWhitelisted("SuperMutant")
            && requirements.IsJobWhitelisted("Nightkin"), 600);

        await client.WaitAssertion(() =>
        {
            var controller = client.ResolveDependency<IUserInterfaceManager>().GetUIController<LobbyUIController>();
            controller.ReloadCharacterSetup();
            var editor = (HumanoidProfileEditor) typeof(LobbyUIController).GetField("_profileEditor", Any)!.GetValue(controller)!;
            SetSpecies(editor, "Human");
            var selectors = (HashSet<LoadoutPreferenceSelector>) typeof(HumanoidProfileEditor).GetField("_loadoutPreferences", Any)!.GetValue(editor)!;
            act(editor, id => selectors.First(s => s.Loadout.ID == id));
        });

        await pair.CleanReturnAsync();
    }

    private static void SetSpecies(HumanoidProfileEditor editor, string species) =>
        editor.SetProfile(HumanoidCharacterProfile.DefaultWithSpecies(species), 0);

    // The same call the row's button makes: PreferenceButton.OnToggled -> PreferenceChanged.
    private static void Click(LoadoutPreferenceSelector selector)
    {
        var changed = (Action<LoadoutPreference>) typeof(LoadoutPreferenceSelector).GetField("PreferenceChanged", Any)!.GetValue(selector)!;
        changed(new LoadoutPreference(selector.Loadout.ID) { Selected = true });
    }

    private static bool Picked(HumanoidProfileEditor editor, string id) =>
        editor.Profile!.LoadoutPreferences.Any(l => l.LoadoutName == id && l.Selected);

    private static string RowText(LoadoutPreferenceSelector selector) =>
        ((Label) typeof(LoadoutPreferenceSelector).GetField("_nameLabel", Any)!.GetValue(selector)!).Text!;

    [Test]
    public async Task ClickingARivalRowSwapsThePick() => await InEditor((editor, row) =>
    {
        Click(row(CoatA));
        Assert.That(Picked(editor, CoatA), "first pick landed");
        Assert.That(row(CoatB).Valid, "the rival row stays on show after a pick, so a click can swap");

        Click(row(CoatB));
        Assert.Multiple(() =>
        {
            Assert.That(Picked(editor, CoatB), "second pick landed");
            Assert.That(Picked(editor, CoatA), Is.False, "first pick swapped out");
            Assert.That(row(CoatA).Valid, "the swapped-out row stays on show");
            Assert.That(row(CoatB).Valid, "the picked row stays valid");
        });
    });

    [TestCase("Outer", true)]
    [TestCase("Shoes", true)]
    [TestCase("Items", false)]
    public async Task OnePickTabsShowTheCue(string tab, bool cue) => await InEditor((editor, _) =>
    {
        var tabs = editor.FindControl<NeoTabContainer>("LoadoutsTabs");
        var box = (BoxContainer) typeof(HumanoidProfileEditor).GetMethod("FindCategory", Any)!.Invoke(editor, new object[] { tab, tabs })!;
        Assert.That(box.Children.OfType<Label>().Any(l => l.Text == "Select one"), Is.EqualTo(cue));
    });

    [Test]
    public async Task ClothingRowsFollowBothMutantSpecies() => await InEditor((editor, row) =>
    {
        var humanUniform = row("LoadoutSpeciesTestLoadoutHumanUniform");
        var mutantUniform = row("LoadoutSpeciesTestLoadoutMutantUniform");
        var mutantCoat = row("LoadoutSpeciesTestLoadoutMutantCoat");
        var coat = row("LoadoutSpeciesTestLoadoutCoat");
        Assert.That(RowText(mutantCoat), Is.EqualTo(mutantCoat.BaseName), "a human sees the plain name");
        Assert.That(coat.SpeciesHidden, Is.False, "a human sees the row");

        Assert.That(humanUniform.SpeciesHidden, Is.False, "a human sees the uniform row");
        var stockClothing = new[]
        {
            "MisfitsLoadoutSuperMutantVaultSuit",
            "MisfitsLoadoutSuperMutantGladiatorLoincloth",
            "MisfitsLoadoutSuperMutantTribalLoincloth",
            "ClothingSuperMutantZootSuit",
            "ClothingSuperMutantSkullHelmetTribal",
            "ClothingSuperMutantZootHat",
            "MisfitsLoadoutSuperMutantGladiatorHelmet",
            "MisfitsLoadoutSuperMutantScavengedHelmet",
            "MisfitsLoadoutSupersizeVol1CowboyHatBlack",
            "MisfitsLoadoutSupersizeVol1CowboyHatBrown",
            "MisfitsLoadoutSupersizeVol1GoldChains",
            "MisfitsLoadoutSupersizeVol1SteelChainsHeavy",
            "MisfitsLoadoutSupersizeVol1BoneNecklace",
            "MisfitsLoadoutSupersizeVol1ScrapNecklace",
            "MisfitsLoadoutSupersizeVol1PearlNecklace",
            "MisfitsLoadoutSupersizeVol1FevricBloomNecklace",
            "MisfitsLoadoutSupersizeVol1MutantDaisyNecklace",
            "MisfitsLoadoutSupersizeVol1RoseAndThornNecklace",
            "MisfitsLoadoutSuperMutantNeckTrinket",
            "MisfitsLoadoutSupersizeVol1GardenerRobeBuckskinFringed",
            "MisfitsLoadoutSupersizeVol1GardenerRobeDappledBlueAndGreen",
            "MisfitsLoadoutSupersizeVol1GardenerRobeLinen",
            "MisfitsLoadoutSupersizeVol1GardenerRobeMossEmbroidered",
            "MisfitsLoadoutSupersizeVol1GardenerRobeWhiteLinenFloral",
            "MisfitsLoadoutSupersizeVol1ArmyHelmet",
            "MisfitsLoadoutSupersizeVol1BowlerHat",
            "MisfitsLoadoutSupersizeVol1CampaignHat",
            "MisfitsLoadoutSupersizeVol1CowboyHatBrownWithFlower",
            "MisfitsLoadoutSupersizeVol1SaucepanHelmet",
            "MisfitsLoadoutSupersizeVol1ScrapHelmet",
            "MisfitsLoadoutSupersizeVol1SunHatWithRibbon",
            "MisfitsLoadoutSupersizeVol1TinfoilHat",
            "MisfitsLoadoutSupersizeVol1TopHat",
            "MisfitsLoadoutSupersizeVol1TurbanSaffron",
            "MisfitsLoadoutSupersizeVol1TurbanWhite",
            "MisfitsLoadoutSupersizeVol1ChefToque",
            "MisfitsLoadoutSupersizeVol1Fez",
            "MisfitsLoadoutSupersizeVol1GardenerFlowerCrown",
            "MisfitsLoadoutSupersizeVol1LeafCrown",
            "MisfitsLoadoutSupersizeVol1SwingDressGinghamWithApron",
            "MisfitsLoadoutSupersizeVol1BallGownRose",
            "MisfitsLoadoutSupersizeVol1SwingDressPolkaDot",
            "MisfitsLoadoutSupersizeVol1ShirtwaistDressPeterPanCollar",
            "MisfitsLoadoutSupersizeVol1RivetedSkullCapWithRedLensEyepiece",
            "MisfitsLoadoutSupersizeVol1LeatherSkullCapWithRedLensEyepiece",
            "MisfitsLoadoutSupersizeVol1GarlandHat",
            "MisfitsLoadoutSupersizeVol1FirefighterHelmet",
        };
        var rangerHat = row("MisfitsLoadoutSuperMutantRangerHatAlt");
        var humanScarf = row("MisfitsNeckHospitallerShemagh");
        foreach (var species in new[] { "SuperMutant", "Nightkin" })
        {
            SetSpecies(editor, species);
            Assert.That(editor.Profile!.Species, Is.EqualTo(species));
            editor.UpdateLoadouts(showUnusable: false);
            Assert.Multiple(() =>
            {
                foreach (var id in stockClothing)
                {
                    var selector = row(id);
                    Assert.That(selector.Valid, Is.True, $"{species}: {id} is available with no high-priority job");
                    Assert.That(selector.Wearable, Is.True, $"{species}: can equip {id}");
                    Assert.That(selector.Visible, Is.True, $"{species}: can see {id} in its tab");
                }

                Assert.That(rangerHat.Visible, Is.False, "ranger gear still needs a ranger job");
                humanScarf.ShowUnusable = true;
                Assert.That(humanScarf.Visible, Is.False, "the stock human scarf stays out of mutant Neck");
            });

            coat.ShowUnusable = true;
            humanUniform.ShowUnusable = true;
            Assert.Multiple(() =>
            {
                Assert.That(coat.Visible, Is.False, "show-unusable never brings the row back");
                Assert.That(mutantCoat.SpeciesHidden, Is.False);
                Assert.That(humanUniform.Visible, Is.False, "show-unusable never reveals the human uniform");
                Assert.That(mutantUniform.SpeciesHidden, Is.False);
                Assert.That(RowText(mutantUniform), Is.EqualTo("Supersize test uniform"));
                Assert.That(RowText(mutantCoat), Is.EqualTo($"supermutant {mutantCoat.BaseName}"));
            });
        }

        foreach (var (species, mannequin) in new[]
        {
            ("SuperMutant", "N14MobSuperMutantDummy"),
            ("Nightkin", "N14MobNightkinDummy"),
        })
        {
            SetSpecies(editor, "Human");
            typeof(HumanoidProfileEditor).GetMethod("SetSpecies", Any)!.Invoke(editor, new object[] { species });
            var entities = IoCManager.Resolve<IEntityManager>();
            Assert.That(entities.GetComponent<MetaDataComponent>(editor.PreviewDummy).EntityPrototype!.ID,
                Is.EqualTo(mannequin), "the first species click uses the species mannequin");
            var sprite = entities.GetComponent<SpriteComponent>(editor.PreviewDummy);
            Assert.That(sprite.LayerMapTryGet("shoes", out var shoes), Is.True);
            Assert.That(sprite.LayerMapTryGet("jumpsuit", out var uniform), Is.True);
            Assert.That(shoes, Is.LessThan(uniform), "the uniform hem draws over boots");
        }

        var regular = row("MisfitsLoadoutSuperMutantVaultSuit");
        var dress = row("MisfitsLoadoutSupersizeVol1BallGownRose");
        var available = new Vector2(800, 500);
        regular.Measure(available);
        dress.Measure(available);
        Assert.That(regular.DesiredSize.Y, Is.EqualTo(dress.DesiredSize.Y).Within(1f),
            "collapsed rows have equal height even when their sprites differ");

        SetSpecies(editor, "Human");
        Assert.That(RowText(mutantCoat), Is.EqualTo(mutantCoat.BaseName), "the prefix goes when the species changes back");
        Assert.That(coat.SpeciesHidden, Is.False);
        Assert.That(humanUniform.SpeciesHidden, Is.False);
    });
}

using System.Collections.Generic;
using System.Numerics;
using System.Reflection;
using Content.Client.Lobby;
using Content.Client.Lobby.UI;
using Content.Client.Players.PlayTimeTracking;
using Content.Shared.Humanoid;
using Content.Shared.Players.JobWhitelist;
using Content.Shared.Preferences;
using Robust.Client.GameObjects;
using Robust.Client.State;
using Robust.Client.UserInterface;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class MutantEyesEditorTest
{
    [TestCase("SuperMutant", "N14MobSuperMutantDummy")]
    [TestCase("Nightkin", "N14MobNightkinDummy")]
    public async Task FirstSpeciesClickUsesMutantEyes(string species, string dummy)
    {
        await using var pair = await PoolManager.GetServerClient(new PoolSettings
        {
            Connected = true,
            InLobby = true,
            DummyTicker = false,
            Dirty = true,
        });
        var client = pair.Client;
        var server = pair.Server;
        var state = client.ResolveDependency<IStateManager>();
        var prefs = client.ResolveDependency<IClientPreferencesManager>();
        await pair.RunTicksSync(5);
        await PoolManager.WaitUntil(client, () => state.CurrentState is LobbyState && prefs.ServerDataLoaded, 600);

        await server.WaitAssertion(() =>
        {
            var player = server.ResolveDependency<Robust.Server.Player.IPlayerManager>().Sessions.Single();
            server.ResolveDependency<INetManager>().ServerSendMessage(new MsgJobWhitelist
            {
                Whitelist = new HashSet<string> { species },
            }, player.Channel);
        });
        var requirements = client.ResolveDependency<JobRequirementsManager>();
        await PoolManager.WaitUntil(client, () => requirements.IsJobWhitelisted(species), 600);

        await client.WaitAssertion(() =>
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var lobby = client.ResolveDependency<IUserInterfaceManager>().GetUIController<LobbyUIController>();
            lobby.ReloadCharacterSetup();
            var editor = (HumanoidProfileEditor) typeof(LobbyUIController).GetField("_profileEditor", flags)!.GetValue(lobby)!;
            editor.SetProfile(HumanoidCharacterProfile.DefaultWithSpecies("Human"), 0);

            // Invoke the species picker's handler target once, without refreshing the profile or toggling clothing.
            typeof(HumanoidProfileEditor).GetMethod("SetSpecies", flags)!.Invoke(editor, new object[] { species });

            var entities = client.ResolveDependency<IEntityManager>();
            Assert.That(editor.Profile!.Species, Is.EqualTo(species));
            Assert.That(entities.GetComponent<MetaDataComponent>(editor.PreviewDummy).EntityPrototype!.ID, Is.EqualTo(dummy));
            var sprite = entities.GetComponent<SpriteComponent>(editor.PreviewDummy);
            Assert.That(sprite.LayerMapTryGet(HumanoidVisualLayers.Head, out var head), Is.True);
            Assert.That(sprite.LayerMapTryGet(HumanoidVisualLayers.Eyes, out var eyes), Is.True);
            Assert.That(sprite[eyes].Visible, Is.True);
            Assert.That(sprite[eyes].Scale, Is.EqualTo(new Vector2(1f / 3)));
            Assert.That(((SpriteComponent.Layer) sprite[eyes]).Offset, Is.EqualTo(((SpriteComponent.Layer) sprite[head]).Offset));
            Assert.That(eyes, Is.GreaterThan(head));
        });

        await pair.CleanReturnAsync();
    }
}

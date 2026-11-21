// #Misfits Add: Robobrains and Assaultrons get the syndicate borg emote sounds, whatever sex the character has.
#nullable enable

using Content.Shared.Humanoid;
using Content.Shared.Speech.Components;
using NUnit.Framework;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class RobotVoicesTest
{
    [Test]
    [TestCase("N14PlayerSyntheticRobobrain")]
    [TestCase("N14PlayerSyntheticAssaultron")]
    [TestCase("N14MobPlayerRobobrain")]
    public async Task SyndicateEmoteSounds(string proto)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var map = await pair.CreateTestMap();

        await server.WaitAssertion(() =>
        {
            var uid = entMan.SpawnEntity(proto, map.MapCoords);
            // A player robot from the character editor is Male or Female (the robot species set no sexes).
            var sexes = entMan.HasComponent<HumanoidAppearanceComponent>(uid)
                ? new[] { Sex.Male, Sex.Female, Sex.Unsexed }
                : new[] { Sex.Unsexed };
            foreach (var sex in sexes)
            {
                if (entMan.HasComponent<HumanoidAppearanceComponent>(uid))
                    entMan.System<SharedHumanoidAppearanceSystem>().SetSex(uid, sex);
                Assert.That(entMan.GetComponent<VocalComponent>(uid).EmoteSounds?.ID, Is.EqualTo("UnisexSiliconSyndicate"), $"{proto} {sex}");
            }
            entMan.DeleteEntity(uid);
        });

        await pair.CleanReturnAsync();
    }
}

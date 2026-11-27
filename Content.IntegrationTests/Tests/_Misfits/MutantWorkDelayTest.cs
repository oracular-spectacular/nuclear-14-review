// #Misfits Add - Super Mutants and Nightkin take 30% longer over timed medical work.
using Content.Shared._Misfits.Special;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class MutantWorkDelayTest
{
    [TestCase("MobHuman", 10d)]
    [TestCase("N14MobSuperMutant", 13d)]
    [TestCase("N14MobNightkinPlayer", 13d)]
    public async Task MedicalActionDelay(string mob, double seconds)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var map = await pair.CreateTestMap();
        var entities = server.ResolveDependency<IEntityManager>();
        var special = entities.System<SharedSpecialSystem>();

        await server.WaitAssertion(() =>
        {
            var uid = entities.SpawnEntity(mob, map.GridCoords);
            var delay = special.GetIntelligenceMedicalActionDelay(uid, TimeSpan.FromSeconds(10));
            Assert.That(delay.TotalSeconds, Is.EqualTo(seconds).Within(0.001));
        });

        await pair.CleanReturnAsync();
    }
}

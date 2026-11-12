// #Misfits Add: Sourdough Jargon (trait N14ScottishAccent) word list and letter shifts.
#nullable enable

using Content.Server._Misfits.Speech.EntitySystems;
using NUnit.Framework;
using Robust.Shared.GameObjects;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class SourdoughJargonAccentTest
{
    [Test]
    public async Task WordListThenLetterShifts()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entityManager = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var accent = entityManager.System<SourdoughJargonAccentSystem>();

            // StartsWith: each word has a 1% chance of a trailing tag word.
            Assert.That(accent.Accentuate("water"), Does.StartWith("chuck"));
            Assert.That(accent.Accentuate("Friend"), Does.StartWith("Tillicum"));
            // The contraction must win over its stem "you".
            Assert.That(accent.Accentuate("you're"), Does.StartWith("yer"));
            // Unlisted words get the letter shifts.
            Assert.That(accent.Accentuate("check"), Does.StartWith("tsh'eck"));
            // "shch" shifts before "ch", or "ch" eats it first.
            Assert.That(accent.Accentuate("borshch"), Does.StartWith("borsh").And.Not.StartWith("borshtsh"));
        });

        await pair.CleanReturnAsync();
    }
}

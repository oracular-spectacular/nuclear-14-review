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
    // The word list.
    [TestCase("water", "chuck")]
    [TestCase("Friend", "Tillicum")]
    // A contraction wins over its stem "you", with either apostrophe.
    [TestCase("you're", "yer")]
    [TestCase("you’re", "yer")]
    // Unlisted words get the letter shifts, and keep their case.
    [TestCase("check", "tsh'eck")]
    [TestCase("Check", "Tsh'eck")]
    [TestCase("CHECK", "TSH'ECK")]
    // "shch" shifts before "ch", or "ch" eats it first.
    [TestCase("borshch", "borsh")]
    // Punctuation and new lines split words like spaces do.
    [TestCase("water,check", "chuck,tsh'eck")]
    [TestCase("water\ncheck", "chuck\ntsh'eck")]
    [TestCase("water  check", "chuck  tsh'eck")]
    public async Task WordListThenLetterShifts(string input, string expected)
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entityManager = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var accent = entityManager.System<SourdoughJargonAccentSystem>();
            Assert.That(accent.Accentuate(input), Is.EqualTo(expected));
        });

        await pair.CleanReturnAsync();
    }
}

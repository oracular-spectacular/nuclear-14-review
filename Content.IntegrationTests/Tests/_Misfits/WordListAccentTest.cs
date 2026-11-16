// #Misfits Add: the big word-list accents (Simple Tongue, its cockney, Wasteland Tribal) say the same as
// ReplacementAccentSystem, only faster.
#nullable enable

using System.Diagnostics;
using System.Linq;
using Content.Server._Misfits.Speech.EntitySystems;
using Content.Server.Speech.Components;
using Content.Server.Speech.EntitySystems;
using NUnit.Framework;
using Robust.Shared.GameObjects;
using Robust.Shared.Localization;
using Robust.Shared.Prototypes;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class WordListAccentTest
{
    private static readonly string[] Accents = { "n14SimpleTongue", "n14SimpleTongueCockney", "n14WastelandTribal" };

    private const string Sample = "I think the raiders are going to attack the town tonight, and I don't know what we can do about it.";

    [Test]
    public async Task SameOutputAsReplacementAccent()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();
        var proto = server.ResolveDependency<IPrototypeManager>();
        var loc = server.ResolveDependency<ILocalizationManager>();

        await server.WaitAssertion(() =>
        {
            var fast = entMan.System<WordListAccentSystem>();
            var slow = entMan.System<ReplacementAccentSystem>();
            foreach (var accent in Accents)
            {
                // Every source word of the accent, in rule order and reversed, in runs of 12, in three cases:
                // overlapping rules meet each other in both orders.
                var sources = proto.Index<ReplacementAccentPrototype>(accent).WordReplacements!.Keys
                    .Select(k => loc.GetString(k)).ToList();
                var reversed = Enumerable.Reverse(sources).ToList();
                var messages = new[] { sources, reversed }
                    .SelectMany(list => list.Chunk(12).Select(c => string.Join(" ", c)))
                    .SelectMany(m => new[] { m, m.ToUpperInvariant(), char.ToUpperInvariant(m[0]) + m[1..] + "." })
                    .Append(Sample);
                foreach (var message in messages)
                    Assert.That(fast.Apply(message, accent), Is.EqualTo(slow.ApplyReplacements(message, accent)), $"{accent}: {message}");
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task FastEnoughForChat()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var fast = entMan.System<WordListAccentSystem>();
            foreach (var accent in Accents)
            {
                fast.Apply(Sample, accent); // first use builds the index
                var watch = Stopwatch.StartNew();
                for (var i = 0; i < 100; i++)
                    fast.Apply(Sample, accent);
                // ReplacementAccentSystem took about 33 ms per message here (review, 2026-11-16).
                Assert.That(watch.Elapsed.TotalMilliseconds / 100, Is.LessThan(3), accent);
            }
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task WomanStaysOne()
    {
        await using var pair = await PoolManager.GetServerClient();
        var server = pair.Server;
        var entMan = server.ResolveDependency<IEntityManager>();

        await server.WaitAssertion(() =>
        {
            var fast = entMan.System<WordListAccentSystem>();
            foreach (var accent in new[] { "n14SimpleTongue", "n14SimpleTongueCockney" })
                Assert.That(fast.Apply("a woman", accent), Does.EndWith("wumman"), accent);
        });

        await pair.CleanReturnAsync();
    }
}

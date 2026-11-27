// #Misfits Add - The three Super Mutant and Nightkin abilities: the roar, the braced stance and the headbutt.
using Content.IntegrationTests.Pair;
using Content.Server.Abilities.Oni;
using Content.Server.Gravity;
using Content.Shared._Misfits.StealthBoy;
using Content.Shared.Actions;
using Content.Shared.Buckle;
using Content.Shared._Misfits.MutantAbilities;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Content.Shared.Gravity;
using Content.Shared.Hands.EntitySystems;
using Content.Shared.Interaction.Events;
using Content.Shared.Mobs;
using Content.Shared.Mobs.Systems;
using Content.Shared.Movement.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Nutrition.EntitySystems;
using Content.Shared.Stunnable;
using Robust.Shared.GameObjects;
using Robust.Shared.Map;
using Robust.Shared.Maths;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.IntegrationTests.Tests._Misfits;

[TestFixture]
public sealed class MutantAbilitiesTest
{
    private const string SuperMutant = "N14MobSuperMutant";
    private const string Nightkin = "N14MobNightkinPlayer";
    private const string Human = "MobHuman";
    private const string Roar = "MisfitsActionMutantRoar";
    private const string Stance = "MisfitsActionMutantStance";
    private const string Headbutt = "MisfitsActionMutantHeadbutt";

    /// <summary>
    /// A lit strip of floor with gravity, running east from the origin, and the few moves the tests make on it.
    /// Everything but <see cref="Make"/> runs on the server thread.
    /// </summary>
    private sealed class Rig
    {
        public IEntityManager Entities = default!;
        public IPrototypeManager Prototypes = default!;
        public IGameTiming Timing = default!;
        public TestMapData Map = default!;

        public static async Task<Rig> Make(TestPair pair)
        {
            var server = pair.Server;
            var rig = new Rig
            {
                Map = await pair.CreateTestMap(),
                Entities = server.ResolveDependency<IEntityManager>(),
                Prototypes = server.ResolveDependency<IPrototypeManager>(),
                Timing = server.ResolveDependency<IGameTiming>(),
            };

            await server.WaitPost(() =>
            {
                var maps = rig.Entities.System<SharedMapSystem>();
                for (var x = -2; x <= 12; x++)
                {
                    for (var y = -1; y <= 1; y++)
                    {
                        maps.SetTile(rig.Map.Grid, new Vector2i(x, y), rig.Map.Tile.Tile);
                    }
                }

                var gravity = rig.Entities.EnsureComponent<GravityComponent>(rig.Map.Grid);
                rig.Entities.System<GravitySystem>().EnableGravity(rig.Map.Grid, gravity);
            });

            return rig;
        }

        public EntityUid Spawn(string prototype, float x, float y = 0.5f)
        {
            return Entities.SpawnEntity(prototype, new MapCoordinates(x, y, Map.MapId));
        }

        public EntityUid Mutant(string prototype, float x, float hunger = 100f)
        {
            var uid = Spawn(prototype, x);
            Entities.System<HungerSystem>().SetHunger(uid, hunger);
            return uid;
        }

        public EntityCoordinates Spot(float x) => new(Map.MapUid, x, 0.5f);

        public float X(EntityUid uid) => Entities.System<SharedTransformSystem>().GetWorldPosition(uid).X;

        public float Hunger(EntityUid uid) => Entities.GetComponent<HungerComponent>(uid).CurrentHunger;

        public float Damage(EntityUid uid) => Entities.GetComponent<DamageableComponent>(uid).TotalDamage.Float();

        /// <summary>Blunt damage alone, so that thin air or hunger over a few seconds does not count.</summary>
        public float Blunt(EntityUid uid)
        {
            var dealt = Entities.GetComponent<DamageableComponent>(uid).Damage.DamageDict;
            return dealt.TryGetValue("Blunt", out var blunt) ? blunt.Float() : 0f;
        }

        /// <summary>How much damage one hit of this type adds.</summary>
        public float Hit(EntityUid uid, string type = "Blunt", int amount = 10)
        {
            var before = Damage(uid);
            var hit = new DamageSpecifier(Prototypes.Index<DamageTypePrototype>(type), amount);
            Entities.System<DamageableSystem>().TryChangeDamage(uid, hit, doPartDamage: false);
            return Damage(uid) - before;
        }

        public BaseActionComponent Ability(EntityUid uid, string action) => Find(uid, action).Comp;

        public BaseActionComponent Use(EntityUid uid, string action, EntityCoordinates? aim = null)
        {
            var (id, comp) = Find(uid, action);
            var performed = comp.BaseEvent;
            if (performed is WorldTargetActionEvent aimed && aim is { } spot)
                aimed.Target = spot;

            // Straight to the action: no cooldown gate, so a test can use one twice in a row.
            Entities.System<SharedActionsSystem>().PerformAction(uid, null, id, comp, performed, Timing.CurTime, false);
            return comp;
        }

        private (EntityUid Id, BaseActionComponent Comp) Find(EntityUid uid, string action)
        {
            foreach (var (id, comp) in Entities.System<SharedActionsSystem>().GetActions(uid))
            {
                if (Entities.GetComponent<MetaDataComponent>(id).EntityPrototype?.ID == action)
                    return (id, comp);
            }

            Assert.Fail($"{Entities.ToPrettyString(uid)} has no {action}");
            return default;
        }

        public static double CooldownSeconds(BaseActionComponent action)
        {
            return action.Cooldown is { } cooldown ? (cooldown.End - cooldown.Start).TotalSeconds : 0;
        }

        public bool Cloaked(EntityUid uid) => Entities.HasComponent<StealthBoyActiveComponent>(uid);

        public void UseStealthBoy(EntityUid uid)
        {
            Entities.EventBus.RaiseLocalEvent(Spawn("MisfitsStealthBoy", X(uid)), new UseInHandEvent(uid));
        }

        public bool Has<T>(EntityUid uid) where T : IComponent => Entities.HasComponent<T>(uid);
    }

    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task RoarShieldsTheCasterAndMutantsInRange(string caster)
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var other = caster == SuperMutant ? Nightkin : SuperMutant;

        await pair.Server.WaitAssertion(() =>
        {
            var roarer = rig.Mutant(caster, 0.5f);
            var near = rig.Spawn(other, 19.5f);
            var far = rig.Spawn(other, 21.5f);
            var human = rig.Spawn(Human, 2.5f);

            var before = rig.Hit(roarer);
            var unshielded = rig.Hit(far);
            var humanBefore = rig.Hit(human);
            Assert.That(before, Is.GreaterThan(0f));

            var roar = rig.Use(roarer, Roar);
            Assert.Multiple(() =>
            {
                Assert.That(rig.Hit(roarer), Is.EqualTo(before * 0.9f).Within(0.02f), "the caster");
                Assert.That(rig.Hit(near), Is.EqualTo(unshielded * 0.9f).Within(0.02f), "the other kind of mutant, 19 tiles away");
                Assert.That(rig.Hit(far), Is.EqualTo(unshielded).Within(0.02f), "a mutant 21 tiles away");
                Assert.That(rig.Hit(human), Is.EqualTo(humanBefore).Within(0.02f), "a human beside the caster");
                Assert.That(rig.Hunger(roarer), Is.EqualTo(96f).Within(0.5f), "2% of a full stomach");
                Assert.That(Rig.CooldownSeconds(roar), Is.EqualTo(60));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task RoarsStackByCasterAndExpireApart()
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;

        var first = EntityUid.Invalid;
        var second = EntityUid.Invalid;
        var shielded = EntityUid.Invalid;
        var unshielded = EntityUid.Invalid;

        float Factor() => rig.Hit(shielded) / rig.Hit(unshielded);

        await server.WaitAssertion(() =>
        {
            first = rig.Mutant(SuperMutant, 0.5f);
            second = rig.Mutant(Nightkin, 2.5f);
            shielded = rig.Spawn(SuperMutant, 4.5f);
            unshielded = rig.Spawn(SuperMutant, 60.5f);

            rig.Use(first, Roar);
            Assert.That(Factor(), Is.EqualTo(0.9f).Within(0.005f));

            rig.Use(first, Roar);
            Assert.That(Factor(), Is.EqualTo(0.9f).Within(0.005f), "one caster stacked with itself");
        });

        await pair.RunSeconds(6);
        await server.WaitAssertion(() =>
        {
            rig.Use(second, Roar);
            Assert.That(Factor(), Is.EqualTo(0.81f).Within(0.005f), "two casters");
        });

        await pair.RunSeconds(5);
        await server.WaitAssertion(() =>
            Assert.That(Factor(), Is.EqualTo(0.9f).Within(0.005f), "the first roar is 11 seconds old, the second 5"));

        await pair.RunSeconds(6);
        await server.WaitAssertion(() =>
            Assert.That(Factor(), Is.EqualTo(1f).Within(0.005f), "both roars are over"));

        await pair.CleanReturnAsync();
    }

    [TestCase(Roar)]
    [TestCase(Stance)]
    [TestCase(Headbutt)]
    public async Task TooHungryMutantsAreRefused(string action)
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;

        var mutant = EntityUid.Invalid;
        var plain = 0f;

        await server.WaitAssertion(() =>
        {
            mutant = rig.Mutant(SuperMutant, 0.5f, hunger: 1f);
            plain = rig.Hit(mutant);

            var used = rig.Use(mutant, action, rig.Spot(5.5f));
            Assert.Multiple(() =>
            {
                Assert.That(rig.Hunger(mutant), Is.EqualTo(1f).Within(0.5f));
                Assert.That(used.Cooldown, Is.Null);
                Assert.That(used.Toggled, Is.False);
            });
        });

        await pair.RunSeconds(1.5f);
        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(rig.X(mutant), Is.EqualTo(0.5f).Within(0.05f));
                Assert.That(rig.Hit(mutant), Is.EqualTo(plain).Within(0.02f));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task NightkinDropTheCloakAndCannotCloakWhileBraced()
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;
        var kin = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            kin = rig.Mutant(Nightkin, 0.5f);
            Assert.That(rig.Use(kin, Stance).Toggled);

            rig.Use(kin, "ActionToggleNightkinStealth");
            Assert.That(rig.Cloaked(kin), Is.False, "a braced Nightkin cloaked at will");

            rig.UseStealthBoy(kin);
            Assert.That(rig.Cloaked(kin), Is.False, "a Stealth Boy cloaked a braced Nightkin");

            rig.Use(kin, Stance);
            rig.UseStealthBoy(kin);
            Assert.That(rig.Cloaked(kin), "no cloak after the stance ended");

            rig.Use(kin, Roar);
            Assert.That(rig.Cloaked(kin), Is.False, "still cloaked after roaring");
        });

        // A dropped cloak takes a moment to clear.
        await pair.RunSeconds(1);
        await server.WaitAssertion(() =>
        {
            rig.UseStealthBoy(kin);
            Assert.That(rig.Cloaked(kin), "no second cloak");

            rig.Use(kin, Stance);
            Assert.That(rig.Cloaked(kin), Is.False, "still cloaked after bracing");
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task BracedMutantsWalkSlowlyAndShrugOffKnockdowns(string prototype)
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;
        var stun = rig.Entities.System<SharedStunSystem>();

        var mutant = EntityUid.Invalid;
        var plain = EntityUid.Invalid;
        var walk = 0f;
        var sprint = 0f;
        MovementSpeedModifierComponent speed = default!;

        await server.WaitAssertion(() =>
        {
            mutant = rig.Mutant(prototype, 0.5f);
            plain = rig.Spawn(prototype, 60.5f);
            speed = rig.Entities.GetComponent<MovementSpeedModifierComponent>(mutant);
            walk = speed.CurrentWalkSpeed;
            sprint = speed.CurrentSprintSpeed;
            Assert.That(sprint, Is.GreaterThan(walk));

            var stance = rig.Use(mutant, Stance);
            Assert.Multiple(() =>
            {
                Assert.That(stance.Toggled);
                Assert.That(stance.Cooldown, Is.Null);
                Assert.That(rig.Hunger(mutant), Is.EqualTo(96f).Within(0.5f), "2% of a full stomach");
                Assert.That(speed.CurrentWalkSpeed, Is.EqualTo(walk * 0.5f).Within(0.01f), "half the walking speed");
                Assert.That(speed.CurrentSprintSpeed, Is.EqualTo(walk * 0.5f).Within(0.01f), "no sprinting");
                Assert.That(rig.Hit(mutant), Is.EqualTo(rig.Hit(plain)).Within(0.02f), "protected before the pose is set");
            });
        });

        await pair.RunSeconds(1);
        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(rig.Hit(mutant), Is.EqualTo(rig.Hit(plain) * 0.85f).Within(0.02f), "combat damage");
                Assert.That(rig.Hit(mutant, "Poison"), Is.EqualTo(rig.Hit(plain, "Poison")).Within(0.02f), "poison");
                Assert.That(rig.Hit(mutant, "Blunt", -5), Is.EqualTo(-5f).Within(0.02f), "healing");

                Assert.That(stun.TryKnockdown(mutant, TimeSpan.FromSeconds(2), true), Is.False);
                Assert.That(stun.TryParalyze(mutant, TimeSpan.FromSeconds(2), true), "a braced mutant can still be stunned");
                Assert.That(rig.Has<StunnedComponent>(mutant));
                Assert.That(rig.Has<KnockedDownComponent>(mutant), Is.False);
            });

            var stance = rig.Use(mutant, Stance);
            Assert.Multiple(() =>
            {
                Assert.That(stance.Toggled, Is.False);
                Assert.That(stance.Cooldown, Is.Null);
                Assert.That(rig.Hunger(mutant), Is.EqualTo(96f).Within(0.5f), "ending the stance is free");
                Assert.That(speed.CurrentWalkSpeed, Is.EqualTo(walk).Within(0.01f));
                Assert.That(speed.CurrentSprintSpeed, Is.EqualTo(sprint).Within(0.01f));
                Assert.That(rig.Hit(mutant), Is.EqualTo(rig.Hit(plain)).Within(0.02f), "still protected after the stance");
                Assert.That(stun.TryKnockdown(mutant, TimeSpan.FromSeconds(2), true), "still immune after the stance");
            });
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(100f, true)]
    [TestCase(5f, false)]
    public async Task StanceUpkeepCostsHungerAndEndsUnpaid(float hunger, bool lasts)
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;
        var mutant = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            mutant = rig.Mutant(SuperMutant, 0.5f, hunger);
            Assert.That(rig.Use(mutant, Stance).Toggled);
        });

        // Activation is 2% of a full stomach of 200; upkeep is 1% every 5 seconds.
        await pair.RunSeconds(6);
        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(rig.Ability(mutant, Stance).Toggled, Is.EqualTo(lasts));
                Assert.That(rig.Hunger(mutant), Is.EqualTo(lasts ? hunger - 6f : hunger - 4f).Within(0.5f));
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task StanceEndsOnDeath()
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);

        await pair.Server.WaitAssertion(() =>
        {
            var mutant = rig.Mutant(SuperMutant, 0.5f);
            var stance = rig.Use(mutant, Stance);
            Assert.That(stance.Toggled);

            rig.Entities.System<MobStateSystem>().ChangeMobState(mutant, MobState.Dead);
            Assert.That(stance.Toggled, Is.False);
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(SuperMutant, false)]
    [TestCase(Nightkin, true)]
    public async Task HeadbuttHitsTheFirstCharacterOnly(string prototype, bool armed)
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;

        var charger = EntityUid.Invalid;
        var first = EntityUid.Invalid;
        var second = EntityUid.Invalid;
        var blow = 0f;

        await server.WaitAssertion(() =>
        {
            charger = rig.Mutant(prototype, 0.5f);
            first = rig.Spawn(Human, 2f);
            second = rig.Spawn(Human, 3f);
            if (armed)
            {
                var hammer = rig.Spawn("N14SledgeHammer", 0.5f);
                Assert.That(rig.Entities.System<SharedHandsSystem>().TryPickupAnyHand(charger, hammer, checkActionBlocker: false));
            }

            // What 8 Blunt through the mutant's own melee modifier does to a human, whatever is held.
            var measure = rig.Spawn(Human, 60.5f);
            var fixedBlow = DamageSpecifier.ApplyModifierSet(
                new DamageSpecifier(rig.Prototypes.Index<DamageTypePrototype>("Blunt"), 8),
                rig.Entities.GetComponent<OniComponent>(charger).MeleeModifiers);
            rig.Entities.System<DamageableSystem>().TryChangeDamage(measure, fixedBlow);
            blow = rig.Blunt(measure);
            Assert.That(blow, Is.GreaterThan(0f));

            var headbutt = rig.Use(charger, Headbutt, rig.Spot(5.5f));
            Assert.Multiple(() =>
            {
                Assert.That(Rig.CooldownSeconds(headbutt), Is.EqualTo(12));
                Assert.That(rig.Hunger(charger), Is.EqualTo(96f).Within(0.5f), "2% of a full stomach");
            });
        });

        await pair.RunSeconds(0.3f);
        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(rig.X(charger), Is.EqualTo(0.5f).Within(0.05f), "moved during the wind-up");
                Assert.That(rig.Entities.GetComponent<InputMoverComponent>(charger).CanMove, Is.False, "free to walk during the wind-up");
                Assert.That(rig.Blunt(first), Is.Zero);
            });
        });

        await pair.RunSeconds(1.2f);
        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(rig.Blunt(first), Is.EqualTo(blow).Within(0.05f), "the fixed blow, once");
                Assert.That(rig.Blunt(second), Is.Zero, "the character behind");
                Assert.That(rig.X(first) - 2f, Is.InRange(0.5f, 1.4f), "knocked back about a tile");
                Assert.That(rig.X(charger), Is.InRange(0.8f, 2f), "stops at the character");
                Assert.That(rig.Has<StunnedComponent>(first) || rig.Has<KnockedDownComponent>(first) || rig.Has<SlowedDownComponent>(first), Is.False);
                Assert.That(rig.Has<SlowedDownComponent>(charger), Is.False, "slowed after a hit");
                Assert.That(rig.Entities.GetComponent<InputMoverComponent>(charger).CanMove);
            });
        });

        await pair.CleanReturnAsync();
    }

    [TestCase(false)]
    [TestCase(true)]
    public async Task HeadbuttWindupInterrupted(bool buckle)
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var charger = EntityUid.Invalid;
        await pair.Server.WaitAssertion(() =>
        {
            charger = rig.Mutant(SuperMutant, 0.5f);
            rig.Use(charger, Headbutt, rig.Spot(5.5f));
            Assert.That(rig.Has<MutantHeadbuttComponent>(charger));
            if (buckle)
                Assert.That(rig.Entities.System<SharedBuckleSystem>().TryBuckle(charger, null, rig.Spawn("Chair", 0.5f)));
            else
                Assert.That(rig.Entities.System<SharedStunSystem>().TryParalyze(charger, TimeSpan.FromSeconds(2), true));
        });
        await pair.RunSeconds(1.3f);
        await pair.Server.WaitAssertion(() =>
        {
            Assert.That(rig.X(charger), Is.EqualTo(0.5f).Within(0.1f));
            Assert.That(rig.Has<MutantHeadbuttComponent>(charger), Is.False);
            Assert.That(rig.Has<SlowedDownComponent>(charger), Is.False);
        });
        await pair.CleanReturnAsync();
    }

    [TestCase(SuperMutant)]
    [TestCase(Nightkin)]
    public async Task HeadbuttThatMissesSlowsTheMutant(string prototype)
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;
        var charger = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            charger = rig.Mutant(prototype, 0.5f);
            rig.Use(charger, Headbutt, rig.Spot(5.5f));
        });

        await pair.RunSeconds(1.3f);
        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(rig.X(charger) - 0.5f, Is.InRange(2.3f, 3.3f), "about 3 tiles, short of the 5 aimed at");
                Assert.That(rig.Has<SlowedDownComponent>(charger));
                Assert.That(rig.Entities.GetComponent<InputMoverComponent>(charger).CanMove);
            });
        });

        await pair.RunSeconds(1.5f);
        await server.WaitAssertion(() => Assert.That(rig.Has<SlowedDownComponent>(charger), Is.False));

        await pair.CleanReturnAsync();
    }

    [TestCase("WallSolid")]
    [TestCase("Window")]
    public async Task HeadbuttStopsAtWhatBlocksTheWay(string obstacle)
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;

        var charger = EntityUid.Invalid;
        var blocker = EntityUid.Invalid;
        var behind = EntityUid.Invalid;

        await server.WaitAssertion(() =>
        {
            charger = rig.Mutant(SuperMutant, 0.5f);
            blocker = rig.Spawn(obstacle, 2.5f);
            behind = rig.Spawn(Human, 3.6f);
            rig.Use(charger, Headbutt, rig.Spot(5.5f));
        });

        await pair.RunSeconds(1.3f);
        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(rig.X(charger), Is.InRange(0.8f, 1.9f));
                Assert.That(rig.Blunt(behind), Is.Zero, "whoever stands behind it");
                Assert.That(rig.Damage(blocker), Is.Zero, "no structural damage");
                Assert.That(rig.Has<SlowedDownComponent>(charger), "nobody was hit");
            });
        });

        await pair.CleanReturnAsync();
    }

    [Test]
    public async Task SecondHeadbuttSoonAfterHurtsButDoesNotPush()
    {
        await using var pair = await PoolManager.GetServerClient();
        var rig = await Rig.Make(pair);
        var server = pair.Server;

        var charger = EntityUid.Invalid;
        var target = EntityUid.Invalid;
        var blow = 0f;
        var pushedTo = 0f;

        await server.WaitAssertion(() =>
        {
            charger = rig.Mutant(SuperMutant, 0.5f);
            target = rig.Spawn(Human, 2f);
            rig.Use(charger, Headbutt, rig.Spot(5.5f));
        });

        await pair.RunSeconds(1.2f);
        await server.WaitAssertion(() =>
        {
            blow = rig.Blunt(target);
            pushedTo = rig.X(target);
            Assert.That(blow, Is.GreaterThan(0f));
            Assert.That(pushedTo, Is.GreaterThan(2.5f));

            rig.Use(charger, Headbutt, rig.Spot(5.5f));
        });

        // The second blow lands about 2 seconds after the first, inside the 2 seconds its push is ignored.
        await pair.RunSeconds(1.2f);
        await server.WaitAssertion(() =>
        {
            Assert.Multiple(() =>
            {
                Assert.That(rig.Blunt(target), Is.EqualTo(blow * 2f).Within(0.05f), "the second blow");
                Assert.That(rig.X(target), Is.EqualTo(pushedTo).Within(0.1f), "pushed a second time");
            });
        });

        await pair.CleanReturnAsync();
    }
}

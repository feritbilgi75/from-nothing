using System.Linq;
using FromNothing.Gameplay;
using FromNothing.Items;
using FromNothing.Simulation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace FromNothing.Tests
{
    /// <summary>Night survival: sleep window and clock maths, multiplayer coordination, burning lights, bounded catch-up.</summary>
    public class NightSurvivalTests
    {
        private const double Day = 1200.0, Offset = 0.32;
        private ItemDatabase _db;

        [SetUp]
        public void Load() { _db = AssetDatabase.LoadAssetAtPath<ItemDatabase>("Assets/_Game/Data/ItemDatabase.asset"); Assert.NotNull(_db); }

        private int Id(string s) => _db.GetId(s);
        /// <summary>World time (seconds) of the given hour on the given 1-based day, matching GameContext.TimeOfDay.</summary>
        private static double At(int day, double hour)
        {
            double frac = hour / 24.0 - Offset;
            if (frac < 0) frac += 1.0;
            return (day - 1) * Day + frac * Day;
        }

        [Test]
        public void SleepWindow_CrossesMidnight()
        {
            var r = new SleepRules(Day, Offset);
            foreach (double h in new[] { 19.0, 22.0, 23.99, 0.0, 3.0, 4.99 }) Assert.IsTrue(r.CanSleepAt(At(2, h)), $"{h}:00 should allow sleep");
            foreach (double h in new[] { 5.0, 6.0, 12.0, 18.99 }) Assert.IsFalse(r.CanSleepAt(At(2, h)), $"{h}:00 should not allow sleep");
        }

        [Test]
        public void SleepSkip_AdvancesToNextMorning_AndDayRollsOverOnce()
        {
            var r = new SleepRules(Day, Offset);
            foreach (double h in new[] { 19.0, 22.0, 0.0, 3.0, 4.5 })
            {
                double t = At(3, h);
                double dt = r.SecondsUntilWake(t);
                Assert.Greater(dt, 0, "never negative or zero");
                Assert.Less(dt, Day * 0.5, "never more than half a day");
                Assert.AreEqual(6.0, r.Hour(t + dt), 1e-6, $"wake at 06:00 from {h}:00");
                double expectedHours = h >= 19 ? 24 - h + 6 : 6 - h;
                Assert.AreEqual(expectedHours * Day / 24.0, dt, 1e-6);
            }
            // HUD day number: GameContext counts whole day lengths of world time; sleeping always moves it forward by at most one.
            double night = At(3, 22.0);
            int d0 = r.Day(night), d1 = r.Day(night + r.SecondsUntilWake(night));
            Assert.AreEqual(1, d1 - d0, "the day counter changes at midnight: a night's sleep moves it forward exactly once");
            double early = At(4, 3.0) ; // 03:00: already the new day, waking at 06:00 the same day
            Assert.AreEqual(r.Day(early), r.Day(early + r.SecondsUntilWake(early)));
            Assert.IsFalse(r.CanSleepAt(night + r.SecondsUntilWake(night)), "a duplicate request after waking is refused (06:00 is outside the window)");
        }

        [Test]
        public void Coordinator_AllMustSleep_SkipsExactlyOnce_CancelAndLeaveWork()
        {
            var c = new SleepCoordinator();
            c.Join("a"); c.Join("b");
            Assert.AreEqual(SleepResult.Ok, c.LieDown("a", 10));
            Assert.AreEqual(SleepResult.AlreadySleeping, c.LieDown("a", 10), "duplicate message");
            Assert.IsFalse(c.TryConsumeSkip(out _), "1/2 asleep: no skip");
            Assert.AreEqual(SleepResult.BedTaken, c.LieDown("b", 10));
            Assert.AreEqual(SleepResult.Ok, c.GetUp("a"), "cancel while waiting");
            Assert.AreEqual(0, c.SleepingCount);
            c.LieDown("a", 10); c.LieDown("b", 11);
            Assert.IsTrue(c.TryConsumeSkip(out var sleepers));
            Assert.AreEqual(2, sleepers.Count);
            Assert.IsFalse(c.TryConsumeSkip(out _), "the skip happens exactly once");
            Assert.AreEqual(1, c.SkipsPerformed);
            // a player joins during coordination: must sleep too; one leaves: the rest can skip
            c.LieDown("a", 10); c.Join("c");
            Assert.IsFalse(c.AllReady);
            c.Leave("b"); c.Leave("c");
            Assert.IsTrue(c.AllReady, "disconnected players no longer block the night");
            c.RequiredFraction = 0.5f; c.Join("x"); c.Join("y"); c.Join("z");
            Assert.AreEqual(2, c.Required, "optional threshold: half of 4");
        }

        [Test]
        public void SleepEffects_DrainButNeverKill_AndNoHealing()
        {
            var (h, t) = SleepEffects.After(80f, 70f, 2.2f, 3.2f, 550.0);
            Assert.Less(h, 80f); Assert.Less(t, 70f);
            Assert.Greater(h, 60f, "reduced drain while asleep");
            var (h2, t2) = SleepEffects.After(21f, 21f, 2.2f, 3.2f, 1200.0);
            Assert.GreaterOrEqual(h2, SleepEffects.Floor); Assert.GreaterOrEqual(t2, SleepEffects.Floor);
            var (h3, _) = SleepEffects.After(5f, 5f, 2.2f, 3.2f, 550.0);
            Assert.AreEqual(5f, h3, "already below the floor: not pushed further, not raised");
        }

        private Factory NewFactory() => new Factory(_db, new FakeEnv { WaterBelowX = 10f, Height = 0f });
        private Entity Place(Factory f, string id, int x, int z)
        {
            Assert.AreEqual(PlaceResult.Ok, f.TryPlace(_db.GetBuildable(id), new Vector3Int(x, 0, z), 0, out var e), id);
            return e;
        }
        private static void Run(Factory f, float seconds, float step) { int n = Mathf.CeilToInt(seconds / step); for (int i = 0; i < n; i++) f.Tick(seconds / n); }

        [Test]
        public void StandingTorch_BurnsLogs_AtLightRate_GoesOut_AndCanBePutOut()
        {
            var f = NewFactory();
            var t = Place(f, "standing_torch", 20, 0);
            Assert.IsTrue(t.Def.EmitsLight);
            f.Tick(0.1f);
            Assert.IsFalse(t.Lit, "no fuel: dark");
            Assert.IsTrue(t.Input.TryAdd(Id("log"), 1));
            f.Tick(0.1f);
            Assert.IsTrue(t.Lit, "log inside: burning");
            Assert.AreEqual(0, t.Input.CountOf(Id("log")), "the log was taken as fuel");
            Run(f, 100f, 0.5f);
            Assert.IsTrue(t.Lit, "a 20 s log at FuelRate 0.1 burns 200 s");
            Run(f, 110f, 0.5f);
            Assert.IsFalse(t.Lit, "burned out");
            // put out: no fuel consumed while switched off
            t.Input.TryAdd(Id("log"), 1);
            t.Enabled = false;
            Run(f, 50f, 0.5f);
            Assert.IsFalse(t.Lit); Assert.AreEqual(1, t.Input.CountOf(Id("log")), "nothing burns while put out");
            t.Enabled = true; f.Tick(0.1f);
            Assert.IsTrue(t.Lit, "relit");
        }

        [Test]
        public void Campfire_Lit_WhileFuelled_CookingDoesNotDoubleBurn()
        {
            var f = NewFactory();
            var c = Place(f, "campfire", 20, 0);
            c.Input.TryAdd(Id("log"), 1);
            f.Tick(0.1f);
            Assert.IsTrue(c.Lit, "campfire with fuel gives light even when not cooking");
            float before = c.FuelRemaining;
            c.Input.TryAdd(Id("raw_fish"), 1);
            Run(f, 2f, 0.1f);
            float used = before - c.FuelRemaining;
            Assert.AreEqual(2f, used, 0.25f, "while cooking fuel burns at the recipe rate (1/s), not recipe + light");
        }

        [Test]
        public void BoundedCatchUp_ConservesItems_AndRespectsInputsAndFuel()
        {
            // the same night (550 s) stepped at the live 0.1 s and the sleep catch-up 0.5 s gives the same products
            foreach (float step in new[] { 0.1f, 0.5f })
            {
                var f = NewFactory();
                var crop = Place(f, "crop_plot", 11, 0);
                crop.Input.TryAdd(Id("wheat_seeds"), 1);
                var furnace = Place(f, "furnace", 30, 0);
                furnace.Input.TryAdd(Id("iron_ore"), 4); // no fuel
                var kiln = Place(f, "kiln", 40, 0);
                kiln.SelectedRecipe = _db.Recipes.ToList().FindIndex(r => r.Id == "brick");
                kiln.Input.TryAdd(Id("clay"), 4); kiln.Input.TryAdd(Id("log"), 2);
                var torch = Place(f, "standing_torch", 50, 0);
                torch.Input.TryAdd(Id("stick"), 3);
                Run(f, 550f, step);
                Assert.AreEqual(3, crop.Output.CountOf(Id("wheat")), $"step {step}: one seed = exactly one harvest");
                Assert.AreEqual(2, crop.Output.CountOf(Id("wheat_seeds")));
                Assert.AreEqual(0, crop.Input.CountOf(Id("wheat_seeds")));
                Assert.AreEqual(0, furnace.Output == null ? 0 : furnace.Output.CountOf(Id("iron_ingot")), "no fuel, no ingots");
                Assert.AreEqual(4, furnace.Input.CountOf(Id("iron_ore")), "ore untouched");
                int bricks = kiln.Output.CountOf(Id("brick")), clay = kiln.Input.CountOf(Id("clay"));
                Assert.AreEqual(4, bricks + clay, "clay conserved as bricks");
                Assert.IsFalse(torch.Lit, "3 sticks (3 x 40 s of light) are long gone after 550 s");
                Assert.AreEqual(0, torch.Input.CountOf(Id("stick")));
                TestContext.WriteLine($"step {step}: bricks {bricks}");
            }
        }

        [Test]
        public void NightItems_ExistInTheFirstAge_WithObtainableIngredients()
        {
            var torch = _db.Recipes.First(r => r.Id == "torch");
            Assert.IsTrue(torch.Inputs.All(a => a.Item.Id == "stick" || a.Item.Id == "plant_fiber"));
            foreach (var b in new[] { "standing_torch", "bedroll", "campfire" })
            {
                var d = _db.GetBuildable(b);
                Assert.NotNull(d, b);
                Assert.AreEqual(1, _db.GetTech(d.RequiredTech).Age, b + " is first-age");
                Assert.IsTrue(d.Cost.All(a => a.Item.Id == "stick" || a.Item.Id == "plant_fiber" || a.Item.Id == "stone"), b + " uses gatherable materials");
            }
            Assert.IsTrue(_db.GetBuildable("bedroll").IsBed);
            Assert.IsTrue(_db.GetBuildable("campfire").EmitsLight && _db.GetBuildable("standing_torch").EmitsLight);
            Assert.Greater(_db.GetMaxDurability(Id("torch")), 0, "torch burn time is its durability (saved with the inventory)");
        }
    }
}

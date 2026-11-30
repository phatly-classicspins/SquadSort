using Game.Application;
using NUnit.Framework;

namespace SqadSort.SkuHeadlessTests.Meta
{
    /// <summary>Retry with Booster (Squad Sort GDD §7.4): a free Remove for an ad when a level restarts with none left.</summary>
    public class RestartBoosterTests
    {
        private TestStore store;
        private LevelProgressService service;
        private int removeLevel;

        [SetUp] public void SetUp()
        {
            store = new TestStore();
            var tuning = new EconomyTuning();
            removeLevel = tuning.RemoveUnlockLevel;
            service = new LevelProgressService(store, new TestWallet(), tuning, new TestFacts());
        }

        [Test] public void Offered_on_any_restart_once_Remove_is_unlocked_and_none_is_left()
        {
            Assert.That(service.CanOfferRetryBooster(removeLevel), Is.False, "Remove not unlocked yet");
            service.UnlockBoostersFor(removeLevel);
            while (service.Boosters(Booster.Remove) > 0) service.TryUseBooster(Booster.Remove);   // the unlock gift used up
            Assert.That(service.CanOfferRetryBooster(removeLevel), Is.True, "no losing streak needed");
            Assert.That(service.CanOfferRetryBooster(removeLevel), Is.True, "and not just once per level");
        }

        [Test] public void Not_offered_while_a_Remove_is_owned()
        {
            service.UnlockBoostersFor(removeLevel);
            Assert.That(service.Boosters(Booster.Remove), Is.GreaterThan(0));
            Assert.That(service.CanOfferRetryBooster(removeLevel), Is.False);
        }

        [Test] public void Never_in_the_first_three_levels()
        {
            var tuning = new EconomyTuning { RemoveUnlockLevel = 1 };
            service = new LevelProgressService(store, new TestWallet(), tuning, new TestFacts());
            service.UnlockBoostersFor(1);
            while (service.Boosters(Booster.Remove) > 0) service.TryUseBooster(Booster.Remove);
            Assert.That(service.CanOfferRetryBooster(3), Is.False);
            Assert.That(service.CanOfferRetryBooster(4), Is.True);
        }

        [Test] public void The_daily_limit_stops_the_offer()
        {
            service.UnlockBoostersFor(removeLevel);
            while (service.Boosters(Booster.Remove) > 0) service.TryUseBooster(Booster.Remove);
            for (int i = 0; i < new EconomyTuning().RetryBoosterMaxPerDay; i++) Assert.That(service.UseRetryBooster(), Is.True);
            Assert.That(service.CanOfferRetryBooster(removeLevel), Is.False);
        }

        [Test] public void The_free_Remove_never_enters_the_inventory()
        {
            Assert.That(service.UseRetryBooster(), Is.True);
            Assert.That(service.Boosters(Booster.Remove), Is.Zero);
            Assert.That(service.Boosters(Booster.Undo), Is.Zero);
            Assert.That(service.Boosters(Booster.Shuffle), Is.Zero);
        }

        [Test] public void A_failed_save_counts_nothing_and_gives_no_free_Remove()
        {
            store.Fail = true;
            Assert.That(service.UseRetryBooster(), Is.False);
            store.Fail = false;
            Assert.That(service.RetryBoostersLeft(default), Is.EqualTo(new EconomyTuning().RetryBoosterMaxPerDay));
        }
    }
}

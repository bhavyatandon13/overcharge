using NUnit.Framework;
using UnityEngine;

namespace Overcharge.Tests
{
    public class GameRulesTests
    {
        [Test]
        public void PositionPoints_FollowTheRules()
        {
            Assert.AreEqual(1000, ScoreCalculator.PositionPoints(1));
            Assert.AreEqual(700, ScoreCalculator.PositionPoints(2));
            Assert.AreEqual(500, ScoreCalculator.PositionPoints(3));
            Assert.AreEqual(0, ScoreCalculator.PositionPoints(4));
        }

        [Test]
        public void Score_AddsEveryBonus()
        {
            // 2nd (700) + 3 overtakes (150) + 2 item hits (200) + 4 drift boosts (100) + challenge (300) + 10 s under par (100)
            var lines = ScoreCalculator.Compute(2, 3, 2, 4, true, 115f, 125f);
            Assert.AreEqual(700 + 150 + 200 + 100 + 300 + 100, ScoreCalculator.Total(lines));
        }

        [Test]
        public void Score_NoTimeBonusWhenOverPar()
        {
            var lines = ScoreCalculator.Compute(1, 0, 0, 0, false, 140f, 125f);
            Assert.AreEqual(1000, ScoreCalculator.Total(lines));
        }

        [Test]
        public void Coins_AddSpeed_CapAtTen_AndAreLostOnHits()
        {
            Assert.AreEqual(1f, KartCoins.SpeedBonus(0), 1e-5);
            Assert.AreEqual(1.05f, KartCoins.SpeedBonus(10), 1e-5);
            Assert.AreEqual(1.10f, KartCoins.SpeedBonus(20), 1e-5);
            Assert.AreEqual(1.10f, KartCoins.SpeedBonus(35), 1e-5, "bonus stops at 20 coins");
            Assert.AreEqual(10, KartCoins.SuperEvery, "Super Boost every 10 coins");
            Assert.AreEqual(4, KartCoins.AfterHit(7, 3));
            Assert.AreEqual(0, KartCoins.AfterHit(2, 3), "never below zero");
            var lines = ScoreCalculator.Compute(2, 0, 0, 0, false, 200f, 125f, 7);
            Assert.AreEqual(700 + 70, ScoreCalculator.Total(lines), "10 points per coin");
        }

        [Test]
        public void OnlyTopThreeWin()
        {
            Assert.IsTrue(ScoreCalculator.IsWin(3));
            Assert.IsFalse(ScoreCalculator.IsWin(4));
        }

        [Test]
        public void Session_LoseLifeOutsideTopThree_AndGameOverAtZero()
        {
            PlayerPrefs.DeleteAll();
            GameSession.NewRun();
            var r1 = GameSession.Finish(5, 130f, 45f, 0, 0, 0, false, 125f);
            Assert.AreEqual(GameSession.Outcome.LostLife, r1.outcome);
            Assert.AreEqual(2, GameSession.Lives);
            GameSession.Finish(6, 130f, 45f, 0, 0, 0, false, 125f);
            var r3 = GameSession.Finish(4, 130f, 45f, 0, 0, 0, false, 125f);
            Assert.AreEqual(GameSession.Outcome.GameOver, r3.outcome);
            Assert.AreEqual(0, GameSession.Lives);
            GameSession.NewRun();
            PlayerPrefs.DeleteAll();
        }

        [Test]
        public void Session_WinBanksScoreAndSavesBest()
        {
            PlayerPrefs.DeleteAll();
            GameSession.NewRun();
            var r = GameSession.Finish(1, 120f, 40f, 2, 1, 3, false, 125f);
            Assert.AreEqual(GameSession.Outcome.Win, r.outcome);
            Assert.AreEqual(r.total, GameSession.Score);
            Assert.AreEqual(GameSession.Score, GameSession.BestScore);
            Assert.AreEqual(3, GameSession.Lives);
            GameSession.NewRun();
            PlayerPrefs.DeleteAll();
        }

        [Test]
        public void ItemRoll_LeadersNeverGetEmp_BackMarkersGetHelp()
        {
            for (int i = 0; i < 400; i++) Assert.AreNotEqual(ItemType.Emp, ItemRoll.Roll(1, 6));
            int boostOrEmp = 0;
            for (int i = 0; i < 400; i++) { var t = ItemRoll.Roll(6, 6); if (t == ItemType.Boost || t == ItemType.Emp) boostOrEmp++; }
            Assert.Greater(boostOrEmp, 280, "last place mostly gets Boost or EMP");
        }

        [Test]
        public void Garage_SparkAndBrickFree_ViperLockedUntilBought()
        {
            PlayerPrefs.DeleteAll();
            Assert.IsTrue(GameSession.IsUnlocked(0));
            Assert.IsTrue(GameSession.IsUnlocked(1));
            Assert.IsFalse(GameSession.IsUnlocked(2));
            Assert.IsFalse(GameSession.TryBuy(2), "no coins yet");
            GameSession.NewRun();
            for (int i = 0; i < 4; i++) GameSession.Finish(1, 120f, 40f, 0, 0, 0, false, 125f); // wins earn coins
            int before = GameSession.Coins;
            Assert.GreaterOrEqual(before, 250);
            Assert.IsTrue(GameSession.TryBuy(2));
            Assert.AreEqual(before - 250, GameSession.Coins);
            Assert.IsTrue(GameSession.IsUnlocked(2));
            GameSession.SelectedCar = 2;
            Assert.AreEqual(2, GameSession.SelectedCar);
            GameSession.NewRun();
            PlayerPrefs.DeleteAll();
        }

        [Test]
        public void Cars_HaveTheirIntendedCharacter()
        {
            var spark = CarCatalog.Cars[0]; var brick = CarCatalog.Cars[1]; var viper = CarCatalog.Cars[2];
            Assert.Greater(viper.maxSpeed, spark.maxSpeed);
            Assert.Greater(spark.maxSpeed, brick.maxSpeed);
            Assert.Greater(brick.mass, spark.mass);
            Assert.Greater(spark.mass, viper.mass);
            Assert.Less(viper.gripNormal, spark.gripNormal, "Viper is the slippery one");
            Assert.AreEqual(250, viper.price);
            foreach (var c in CarCatalog.Cars)
            {
                Assert.That(c.speedBar, Is.InRange(0f, 1f)); Assert.That(c.weightBar, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Challenge_Types_AreTheAllowedOnes()
        {
            var rng = new System.Random(1);
            for (int i = 0; i < 50; i++)
            {
                var c = Challenge.Pick(rng);
                Assert.IsTrue(System.Enum.IsDefined(typeof(ChallengeType), c.type));
                Assert.IsNotEmpty(c.text);
            }
        }
    }
}

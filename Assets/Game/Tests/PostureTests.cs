using System;
using System.Linq;
using NUnit.Framework;

namespace DAO.Rules.Tests
{
    /// <summary>Hocke, Liegen, Aufstehen und die Deckung.</summary>
    public class PostureTests
    {
        static Combatant Fighter(int x, int z = 0, Side side = Side.Helden, Weapon weapon = null) => new Combatant
        {
            Name = side == Side.Helden ? "H" : "B", Side = side, Weapon = weapon ?? Weapon.Sword(),
            Position = new Cell(x, z), WeaponSkill = 6, Agility = 12, Evasion = 3
        };

        static Battle Row(IDice dice, params Combatant[] units)
        {
            var battle = new Battle(new Grid(new string('.', 20)), dice);
            battle.Units.AddRange(units);
            return battle;
        }

        [TestCase(Posture.Stehen, Posture.Hocke, 6)]
        [TestCase(Posture.Stehen, Posture.Liegen, 6)]
        [TestCase(Posture.Hocke, Posture.Liegen, 6)]
        [TestCase(Posture.Hocke, Posture.Stehen, 6)]
        [TestCase(Posture.Liegen, Posture.Hocke, 12)]
        [TestCase(Posture.Liegen, Posture.Stehen, 12)]
        public void EveryChangeHasItsDelayAndNeedsNoProbe(Posture from, Posture to, int delay)
        {
            var hero = Fighter(0);
            hero.Posture = from;
            // FixedDice ohne Werte: jeder Wurf wäre ein Fehler.
            var battle = Row(new FixedDice(), hero);

            battle.ChangePosture(hero, to);

            Assert.AreEqual(to, hero.Posture);
            Assert.AreEqual(delay, hero.Initiative);
        }

        [Test]
        public void YellowDiceOnAgilityOnlyBuyTime()
        {
            var hero = Fighter(0);
            // Zielwert 12 + 3 = 15. W20 2 und zwei Würfel: gelungen.
            var battle = Row(new FixedDice(2, 1, 1), hero);
            Assert.IsTrue(battle.ChangePosture(hero, Posture.Liegen, 2).Value.Passed);
            Assert.AreEqual(4, hero.Initiative);

            battle = Row(new FixedDice(18, 1, 1), hero);
            Assert.IsFalse(battle.ChangePosture(hero, Posture.Stehen, 2).Value.Passed);
            Assert.AreEqual(Posture.Stehen, hero.Posture, "Aufstehen gelingt trotzdem.");
            Assert.AreEqual(4 + 12, hero.Initiative);
            Assert.AreEqual(2, hero.PenaltyDice);
        }

        [Test]
        public void WhoCrouchesOrLiesCannotWalk()
        {
            foreach (var posture in new[] { Posture.Hocke, Posture.Liegen })
            {
                var hero = Fighter(5);
                var foe = Fighter(7, 0, Side.Gegner);
                var battle = Row(new FixedDice(), hero, foe);
                hero.Posture = posture;
                hero.MayStep = true;

                Assert.AreEqual(1, battle.Reachable(hero).Count, "Nur das eigene Feld.");
                Assert.Throws<InvalidOperationException>(() => battle.Move(hero, new Cell(4, 0)));
                Assert.IsFalse(battle.CanStep(hero));
                Assert.AreEqual(0, battle.PlanAttack(hero, foe).Meters, "Zuschlagen geht von hier.");
                Assert.Throws<InvalidOperationException>(() => battle.ChangePosture(hero, posture));
            }
        }

        [Test]
        public void MeleeGainsAgainstLowTargets()
        {
            var hero = Fighter(0);
            var foe = Fighter(2, 0, Side.Gegner);
            var battle = Row(new FixedDice(), hero, foe);

            foreach (var expected in new[] { (Posture.Stehen, 0), (Posture.Hocke, 1), (Posture.Liegen, 2) })
            {
                foe.Posture = expected.Item1;
                Assert.AreEqual(expected.Item2, battle.PlanAttack(hero, foe).Net(default), expected.Item1.ToString());
            }
        }

        [Test]
        public void ShotsSufferOnlyBeyondThreeMeters()
        {
            var archer = Fighter(0, 0, Side.Helden, Weapon.ShortBow());
            archer.Loaded = true;
            var foe = Fighter(8, 0, Side.Gegner);
            var battle = Row(new FixedDice(), archer, foe);
            int Modifier() => battle.PlanAttack(archer, foe).PostureModifier;

            Assert.AreEqual(0, Modifier());
            foe.Posture = Posture.Hocke;
            Assert.AreEqual(-1, Modifier());
            Assert.AreEqual(1, battle.PlanAttack(archer, foe).Net(default), "Hockt (-1), aber still (+2).");
            foe.Posture = Posture.Liegen;
            Assert.AreEqual(-2, Modifier());

            foe.Position = new Cell(4, 0);
            Assert.AreEqual(-2, Modifier(), "Vier Meter sind weit genug.");
            foe.Position = new Cell(3, 0);
            Assert.AreEqual(0, Modifier(), "Vor die Füße geworfen.");
        }

        [Test]
        public void ALyingFigureDoesNotTakeAwayRoom()
        {
            var hero = Fighter(0);
            var friend = Fighter(1);
            var foe = Fighter(2, 0, Side.Gegner);
            var battle = Row(new FixedDice(), hero, friend, foe);
            int Room() => battle.SpacePenalty(hero, hero.Position, foe, foe.Position);

            friend.Posture = Posture.Hocke;
            Assert.AreEqual(1, Room());
            friend.Posture = Posture.Liegen;
            Assert.AreEqual(0, Room());
        }

        [Test]
        public void ALedgeTwoLevelsAboveTheTargetLeavesAQuarter()
        {
            var left = new Cell(0, 0);
            var right = new Cell(4, 0);
            Assert.AreEqual(2, new Grid("1..2.").Cover(left, right), "Von einer Ebene knapp darüber hinweg.");
            Assert.AreEqual(2, new Grid("2..2.").Cover(left, right));
            Assert.AreEqual(1, new Grid("1..1.").Cover(left, right), "Eine Ebene: halb.");
            Assert.AreEqual(1, new Grid("1..o.").Cover(left, right), "Kiste: halb.");
            Assert.IsNull(new Grid("...2.").Cover(left, right), "Von unten ist nichts zu sehen.");
        }

        [Test]
        public void TheLogShowsEnemiesChangingWithoutDice()
        {
            var foe = Fighter(0, 0, Side.Gegner);
            var battle = Row(new FixedDice(2, 1), foe);

            battle.ChangePosture(foe, Posture.Hocke, 1);

            Assert.AreEqual("B geht in die Hocke.", battle.Log.Last());
        }
    }
}

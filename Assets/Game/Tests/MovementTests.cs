using System;
using System.Linq;
using NUnit.Framework;

namespace DAO.Rules.Tests
{
    /// <summary>Kombinierte Bewegung bei Laden, Ziehen und Zielen und der freie Schritt von 1 m.</summary>
    public class MovementTests
    {
        static Combatant Archer(Cell at) => new Combatant
        {
            Name = "A", Side = Side.Helden, Weapon = Weapon.ShortBow(), Reserve = Weapon.ShortSword(),
            Loaded = true, Position = at, RangedSkill = 6, WeaponSkill = 6, SleightOfHand = 4
        };

        static Combatant Fighter(Cell at, Side side = Side.Gegner) => new Combatant
        {
            Name = side == Side.Helden ? "H" : "B", Side = side, Weapon = Weapon.Sword(), Position = at,
            WeaponSkill = 6
        };

        /// <summary>Freie Fläche, drei Reihen hoch.</summary>
        static Battle Field(IDice dice, params Combatant[] units)
        {
            var row = new string('.', 20);
            var battle = new Battle(new Grid(row, row, row), dice);
            battle.Units.AddRange(units);
            return battle;
        }

        [Test]
        public void LoadingOnTheMoveTakesTheHigherDelayAndNoProbe()
        {
            var archer = Archer(new Cell(0, 0));
            archer.Loaded = false;
            // FixedDice ohne Werte: jeder Wurf wäre ein Fehler.
            var battle = Field(new FixedDice(), archer);

            battle.Load(archer, 0, new Cell(3, 0));

            Assert.IsTrue(archer.Loaded);
            Assert.AreEqual(new Cell(3, 0), archer.Position);
            Assert.AreEqual(12, archer.Initiative, "Der höhere Wert: Laden 12 oder Bewegung 6.");
        }

        [Test]
        public void ADrawOnTheMoveTakesAtLeastAsLongAsTheMove()
        {
            var archer = Archer(new Cell(0, 0));
            var battle = Field(new FixedDice(), archer);
            Assert.AreEqual(5, Battle.SwitchDelay(archer, true), "Fallen lassen 1, Kurzschwert ziehen 4.");

            battle.SwitchWeapon(archer, true, 0, new Cell(1, 0));

            Assert.AreEqual("Kurzschwert", archer.Weapon.Name);
            Assert.AreEqual(new Cell(1, 0), archer.Position);
            Assert.AreEqual(6, archer.Initiative);
        }

        [Test]
        public void RunningMakesTheProbeHarder()
        {
            var archer = Archer(new Cell(0, 0));
            Assert.AreEqual(0, Battle.HandlingNet(archer, 0, 1), "Der erste Meter ist frei.");
            Assert.AreEqual(-4, Battle.HandlingNet(archer, 2, 3), "Zwei gelbe Würfel, zwei Meter zu viel.");

            // Zielwert Wille 10 + Fernkampf 6 = 16. W20 15 reicht im Stehen, nach 3 m nicht mehr.
            var battle = Field(new FixedDice(15, 1, 1), archer);
            Assert.IsFalse(battle.Aim(archer, 0, new Cell(3, 0)));
            Assert.AreEqual(new Cell(3, 0), archer.Position);
            Assert.AreEqual(8, archer.Initiative);
        }

        [Test]
        public void NothingHappensBeyondTheSpeed()
        {
            var archer = Archer(new Cell(0, 0));
            archer.Loaded = false;
            var battle = Field(new FixedDice(), archer);

            Assert.Throws<InvalidOperationException>(() => battle.Load(archer, 0, new Cell(9, 0)));

            Assert.IsFalse(archer.Loaded);
            Assert.AreEqual(0, archer.Initiative);
            Assert.AreEqual(new Cell(0, 0), archer.Position);
        }

        [Test]
        public void AStandingAttackLeavesOneStep()
        {
            var hero = Fighter(new Cell(0, 0), Side.Helden);
            var foe = Fighter(new Cell(2, 0));
            // W20 20: daneben.
            var battle = Field(new FixedDice(20), hero, foe);
            battle.Resolve(battle.PlanAttack(hero, foe, hero.Position), default, Reaction.None);
            var after = hero.Initiative;

            Assert.IsTrue(battle.CanStep(hero));
            Assert.IsFalse(battle.CanStep(foe), "Ohne Abwehr kein Schritt.");
            battle.Step(hero, new Cell(0, 1));

            Assert.AreEqual(new Cell(0, 1), hero.Position);
            Assert.AreEqual(after, hero.Initiative, "Der Schritt kostet keine Zeit.");
            Assert.IsFalse(battle.CanStep(hero), "Nur einer.");
        }

        [Test]
        public void MovingBeforeTheAttackUsesUpTheStep()
        {
            foreach (var meters in new[] { 1, 2 })
            {
                var hero = Fighter(new Cell(0, 0), Side.Helden);
                var foe = Fighter(new Cell(meters + 2, 0));
                // W20 20 und für den zweiten Meter ein Nachteilswürfel.
                var battle = Field(new FixedDice(20, 1), hero, foe);
                var plan = battle.PlanAttack(hero, foe, new Cell(meters, 0));

                battle.Resolve(plan, default, Reaction.None);

                Assert.AreEqual(meters, plan.Meters);
                Assert.IsFalse(battle.CanStep(hero), $"Nach {meters} m kein Schritt mehr.");
                Assert.Throws<InvalidOperationException>(() => battle.Step(hero, new Cell(meters, 1)));
            }
        }

        [Test]
        public void TheDefenderStepsOnlyAfterDefending()
        {
            foreach (var kind in new[] { ReactionKind.Parade, ReactionKind.Ausweichen, ReactionKind.Nichts })
            {
                var hero = Fighter(new Cell(0, 0), Side.Helden);
                var foe = Fighter(new Cell(2, 0));
                var battle = Field(new FixedDice(20), hero, foe);

                battle.Resolve(battle.PlanAttack(foe, hero), default, new Reaction { Kind = kind });

                Assert.AreEqual(kind != ReactionKind.Nichts, battle.CanStep(hero), kind.ToString());
            }
        }

        [Test]
        public void TheStepIsOneMeterOntoAFreeCell()
        {
            var hero = Fighter(new Cell(1, 1), Side.Helden);
            var friend = Fighter(new Cell(2, 1), Side.Helden);
            var battle = Field(new FixedDice(), hero, friend);
            hero.MayStep = true;

            var cells = battle.StepCells(hero).ToList();

            Assert.AreEqual(7, cells.Count, "Acht Nachbarn, einer ist besetzt.");
            Assert.IsTrue(cells.All(c => c.DistanceTo(hero.Position) == 1));
            Assert.Throws<InvalidOperationException>(() => battle.Step(hero, new Cell(3, 1)));
            Assert.Throws<InvalidOperationException>(() => battle.Step(hero, friend.Position));
        }

        [Test]
        public void TheNextActionEndsTheStep()
        {
            var hero = Fighter(new Cell(0, 0), Side.Helden);
            var foe = Fighter(new Cell(9, 0));
            var battle = Field(new FixedDice(), hero, foe);
            hero.MayStep = true;

            battle.Move(foe, new Cell(8, 0));

            Assert.IsFalse(battle.CanStep(hero));
        }

        [Test]
        public void AShooterUsesTheStepToGetOutOfReach()
        {
            var hero = Fighter(new Cell(1, 1), Side.Helden);
            var slinger = Fighter(new Cell(3, 1));
            slinger.Weapon = Weapon.Sling();
            var battle = Field(new FixedDice(), hero, slinger);
            Assert.IsNull(BattleAi.ChooseStep(battle, slinger, hero), "Ohne Anlass kein Schritt.");
            slinger.MayStep = true;

            var cell = BattleAi.ChooseStep(battle, slinger, hero);

            Assert.IsTrue(cell.HasValue);
            Assert.Greater(cell.Value.DistanceTo(hero.Position), 2, "Das Schwert reicht zwei Meter weit.");
        }

        /// <summary>Der Schritt eines Kämpfers bei x = 5, sein Gegenüber steht so viele Meter links davon.</summary>
        static int? DistanceAfterStep(Weapon own, Weapon theirs, int distance)
        {
            var unit = Fighter(new Cell(5, 1));
            unit.Weapon = own;
            var opponent = Fighter(new Cell(5 - distance, 1), Side.Helden);
            opponent.Weapon = theirs;
            var battle = Field(new FixedDice(), unit, opponent);
            unit.MayStep = true;
            var cell = BattleAi.ChooseStep(battle, unit, opponent);
            return cell?.DistanceTo(opponent.Position);
        }

        static Weapon Lance() => new Weapon { Name = "Lanze", Delay = 10, DiceSides = 10, Reach = Reach.Hoch };

        [Test]
        public void MeleeFightersStepIntoTheBetterCombatZone()
        {
            Assert.AreEqual(2, DistanceAfterStep(Weapon.BanditClub(), Weapon.ShortSword(), 1),
                "Zurück: Die Keule braucht Abstand, das Kurzschwert mag ihn nicht.");
            Assert.AreEqual(1, DistanceAfterStep(Weapon.ShortSword(), Weapon.Sword(), 2),
                "Heran: Das Kurzschwert trifft besser, das Schwert ist in Bedrängnis.");
            Assert.AreEqual(1, DistanceAfterStep(Weapon.Sword(), Lance(), 2), "Unter der Lanze hindurch.");
            Assert.AreEqual(2, DistanceAfterStep(Weapon.BanditClub(), Weapon.ShortBow(), 1),
                "Gegen den Bogen zählt nur der eigene Bereich.");
            Assert.AreEqual(2, DistanceAfterStep(Weapon.Sword(), Weapon.ShortSword(), 3),
                "Außer Reichweite: näher heran.");
        }

        [Test]
        public void MeleeFightersStayWithoutAnythingToGain()
        {
            Assert.IsNull(DistanceAfterStep(Weapon.BanditClub(), Weapon.ShortSword(), 2), "Schon am besten Platz.");
            Assert.IsNull(DistanceAfterStep(Weapon.BanditClub(), Weapon.Sword(), 1), "Gleiche Bereiche.");
            Assert.IsNull(DistanceAfterStep(Weapon.BanditClub(), Weapon.Sword(), 2), "Gleiche Bereiche.");
        }
    }
}

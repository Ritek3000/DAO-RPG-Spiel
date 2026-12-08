using System.Linq;
using NUnit.Framework;

namespace DAO.Rules.Tests
{
    /// <summary>Die Zahlen stammen aus den Beispielen im Wiki.</summary>
    public class RulesTests
    {
        [Test]
        public void SimpleProbe()
        {
            var result = Probe.Roll(new FixedDice(11), 16);
            Assert.AreEqual(5, result.Success);
            Assert.IsTrue(result.Passed);
        }

        [Test]
        public void DisadvantageAndAdvantageDice()
        {
            Assert.AreEqual(-2, Probe.Roll(new FixedDice(10, 4, 4), 16, -2).Success);
            Assert.AreEqual(18, Probe.Roll(new FixedDice(4, 5), 17, 1).Success);
        }

        [Test]
        public void ZeroIsANarrowSuccess() => Assert.IsTrue(Probe.Roll(new FixedDice(12, 3, 3), 18, -2).Passed);

        [Test]
        public void OneAlwaysSucceedsTwentyAlwaysFails()
        {
            Assert.IsTrue(Probe.Roll(new FixedDice(1, 6, 6), 2, -2).Passed);
            Assert.IsFalse(Probe.Roll(new FixedDice(20), 30).Passed);
        }

        [TestCase(14, 4)]
        [TestCase(6, 2)]
        [TestCase(-2, -1)]
        [TestCase(-6, -2)]
        [TestCase(1, 0)]
        public void SuccessGrades(int success, int grade) => Assert.AreEqual(grade, Probe.Grade(success));

        [Test]
        public void InitiativeExamples()
        {
            Assert.AreEqual(-2, CombatRules.RollInitiative(new FixedDice(9, 2, 2), 11, 2));
            Assert.AreEqual(1, CombatRules.RollInitiative(new FixedDice(19, 5), 12, 1));
            Assert.AreEqual(0, CombatRules.CreatureInitiative(12));
            Assert.AreEqual(-3, CombatRules.CreatureInitiative(24));
        }

        [Test]
        public void ChanceWithoutDice() => Assert.AreEqual(0.5, Probe.Chance(10), 1e-9);

        [Test]
        public void AttributeBase()
        {
            Assert.AreEqual(11, Weapon.Sword().AttributeBase(9, 10, 15));
            var axe = new Weapon { AgilityShare = 0.25, DexterityShare = 0.25, StrengthShare = 0.5 };
            Assert.AreEqual(12, axe.AttributeBase(9, 10, 15));
        }

        [Test]
        public void WoundsFromDamage()
        {
            Assert.AreEqual(2, CombatRules.WoundCount(7, 0, 3));
            Assert.AreEqual(1, CombatRules.WoundCount(7, 0, 4));
            Assert.AreEqual(0, CombatRules.WoundCount(4, 3, 3));
        }

        [Test]
        public void YellowDiceLimits()
        {
            Assert.AreEqual(4, CombatRules.ReducedDelay(7, 10));
            Assert.AreEqual(3, CombatRules.ReducedDelay(5, 10));
            Assert.AreEqual(7, CombatRules.ReducedDelay(8, 1));
        }

        [Test]
        public void ReactionTiming()
        {
            // Silja steht auf 12, nach der Parade auf 20.
            Assert.IsTrue(CombatRules.ReactsInTime(12, 9 + 8));
            Assert.IsFalse(CombatRules.ReactsInTime(20, 11 + 8));
        }

        [Test]
        public void InjuriesOverwriteExhaustion()
        {
            var wounds = new WoundTrack();
            wounds.AddExhaustions(Area.Koerper, 2);
            wounds.AddInjuries(Area.Koerper, 2);
            Assert.AreEqual(2, wounds.Injuries(Area.Koerper));
            Assert.AreEqual(0, wounds.Exhaustions(Area.Koerper));
        }

        [Test]
        public void SixthExhaustionBecomesInjury()
        {
            var wounds = new WoundTrack();
            wounds.AddExhaustions(Area.Koerper, 4);
            wounds.AddExhaustions(Area.Koerper, 3);
            Assert.AreEqual(2, wounds.Injuries(Area.Koerper));
            Assert.IsTrue(wounds.Incapacitated);
        }

        [Test]
        public void FiveWoundsIncapacitateSixInjuriesKill()
        {
            var wounds = new WoundTrack();
            wounds.AddInjuries(Area.Koerper, 3);
            wounds.AddExhaustions(Area.Geist, 1);
            Assert.IsFalse(wounds.Incapacitated);
            wounds.AddInjuries(Area.Koerper, 3);
            Assert.IsTrue(wounds.Exitus);
        }

        [Test]
        public void MediumFighterWithSwordIsCrowdedUpClose()
        {
            Assert.AreEqual(1, CombatRules.ReachPenalty(0, Reach.Mittel, 1));
            Assert.AreEqual(0, CombatRules.ReachPenalty(0, Reach.Mittel, 2));
            Assert.IsNull(CombatRules.ReachPenalty(0, Reach.Mittel, 3));
            Assert.AreEqual(0, CombatRules.Crowding(0, Reach.Kurz, 1));
        }

        /// <summary>Zwei Schwertkämpfer in idealem Abstand, ohne Rüstung.</summary>
        static AttackPlan Duel(IDice dice)
        {
            var battle = new Battle(new Grid("..."), dice);
            var attacker = new Combatant { Name = "A", Side = Side.Helden, Weapon = Weapon.Sword(), Position = new Cell(0, 0) };
            var target = new Combatant { Name = "B", Side = Side.Gegner, Weapon = Weapon.Sword(), Position = new Cell(2, 0) };
            battle.Units.Add(attacker);
            battle.Units.Add(target);
            return battle.PlanAttack(attacker, target);
        }

        static AttackResult Strike(AttackPlan plan, IDice dice, CombatDice combatDice)
        {
            var battle = new Battle(new Grid("..."), dice);
            battle.Units.Add(plan.Attacker);
            battle.Units.Add(plan.Target);
            return battle.Resolve(plan, combatDice, Reaction.None);
        }

        [Test]
        public void BlackDieResultFromTheAttackIsAddedToDamage()
        {
            // W20 5, schwarzer W6 4, danach nur noch der Waffenwürfel 6. Schwert: 1W10+2.
            var dice = new FixedDice(5, 4, 6);
            var result = Strike(Duel(dice), dice, new CombatDice { Black = 1 });
            Assert.AreEqual(4, result.BlackDamage);
            Assert.AreEqual(12, result.Damage);
        }

        [Test]
        public void FreeBlackDieIsRolledWithTheDamage()
        {
            // Kein Nachteil in der Probe: W20 5, Waffenwürfel 6, freier schwarzer W6 3.
            var dice = new FixedDice(5, 6, 3);
            var plan = Duel(dice);
            plan.Attacker.FreeDice = 1;
            var result = Strike(plan, dice, new CombatDice { Black = 1 });
            Assert.AreEqual(3, result.BlackDamage);
            Assert.AreEqual(11, result.Damage);
        }

        [Test]
        public void OtherDisadvantagesDoNotAddDamage()
        {
            // Ein blauer und ein schwarzer Würfel: nur einer der beiden Würfe zählt als Schaden.
            var dice = new FixedDice(2, 5, 1, 6);
            var result = Strike(Duel(dice), dice, new CombatDice { Black = 1, Blue = 1 });
            Assert.AreEqual(5, result.BlackDamage);
            Assert.AreEqual(13, result.Damage);
        }

        [Test]
        public void EveryStepIsOneMeterAlsoDiagonalAndUphill()
        {
            var open = new Grid(".....", ".....", ".....", ".....", ".....");
            var paths = open.Paths(new Cell(0, 0), 4, _ => false);
            Assert.AreEqual(4, paths[new Cell(4, 4)].Cost);
            // Geradeaus wird nicht im Zickzack gelaufen.
            Assert.AreEqual(0, paths[new Cell(4, 0)].Diagonals);

            var hill = new Grid(".12");
            Assert.AreEqual(2, hill.Paths(new Cell(0, 0), 4, _ => false)[new Cell(2, 0)].Cost);
        }

        [Test]
        public void LogDoesNotRevealEnemyInitiative()
        {
            var battle = Encounters.Ambush(new RandomDice(1));
            battle.Start();
            var enemies = battle.Units.Where(u => u.Side == Side.Gegner).Select(u => u.Name).ToList();
            Assert.IsFalse(battle.Log.Any(line => line.Contains("INI") && enemies.Any(line.StartsWith)));
        }

        [Test]
        public void LogDoesNotRevealEnemyRollsOrValues()
        {
            var enemyLines = 0;
            for (var seed = 0; seed < 20; seed++)
            {
                var battle = Encounters.Ambush(new RandomDice(seed));
                battle.Start();
                for (var actions = 0; battle.Winner == null && actions < 600; actions++)
                    Act(battle, battle.Active);

                var enemies = battle.Units.Where(u => u.Side == Side.Gegner).Select(u => u.Name).ToList();
                var heroes = battle.Units.Where(u => u.Side == Side.Helden).Select(u => u.Name).ToList();
                foreach (var line in battle.Log)
                {
                    if (enemies.Any(line.StartsWith))
                    {
                        enemyLines++;
                        StringAssert.DoesNotContain("Zielwert", line);
                        StringAssert.DoesNotContain("W20", line);
                    }
                    StringAssert.DoesNotContain("Schutz", line);
                    // Schadenszahlen gibt es nur für Treffer der Helden, Wunden nur bei Helden.
                    if (line.Contains("Schaden")) Assert.IsTrue(heroes.Any(line.StartsWith), line);
                    if (line.Contains("Wunde"))
                        Assert.IsTrue(heroes.Any(hero => line.EndsWith($"bei {hero}.")), line);
                }
            }
            Assert.Greater(enemyLines, 0);
        }

        static void Act(Battle battle, Combatant unit)
        {
            var choice = BattleAi.Choose(battle, unit);
            if (choice.Attack != null)
                battle.Resolve(choice.Attack, choice.Dice,
                    BattleAi.ChooseReaction(battle, choice.Attack, choice.Dice));
            else if (choice.MoveTo.HasValue) battle.Move(unit, choice.MoveTo.Value);
            else if (choice.Load) battle.Load(unit);
            else if (choice.DropAndDraw) battle.SwitchWeapon(unit, true);
            else battle.Collect(unit);
        }

        /// <summary>Ein Schwertkämpfer (idealer Abstand 2) und sein Ziel auf einer kleinen Karte.</summary>
        static Battle Arena(Cell attackerAt, Cell targetAt, params string[] rows)
        {
            var battle = new Battle(new Grid(rows), new FixedDice());
            battle.Units.Add(new Combatant { Name = "A", Side = Side.Helden, Weapon = Weapon.Sword(), Position = attackerAt });
            battle.Units.Add(new Combatant { Name = "B", Side = Side.Gegner, Weapon = Weapon.Sword(), Position = targetAt });
            return battle;
        }

        [Test]
        public void NoAttackThroughAWall()
        {
            var battle = Arena(new Cell(0, 0), new Cell(2, 0), ".#.");
            Assert.IsNull(battle.PlanAttack(battle.Units[0], battle.Units[1]));
        }

        [Test]
        public void StrikesPassCratesButNoWallCornersOrHighLedges()
        {
            var left = new Cell(0, 0);
            var right = new Cell(2, 0);
            Assert.IsTrue(new Grid("...").CanStrike(left, right));
            Assert.IsTrue(new Grid(".o.").CanStrike(left, right), "Über die Kiste.");
            Assert.IsTrue(new Grid(".1.").CanStrike(left, right), "Eine Stufe dazwischen.");
            Assert.IsFalse(new Grid(".2.").CanStrike(left, right), "Zwei Ebenen hoch dazwischen.");
            // Schräg an einer Mauerecke vorbei, in beide Richtungen.
            var corner = new Grid("..", ".#");
            Assert.IsFalse(corner.CanStrike(new Cell(0, 0), new Cell(1, 1)));
            Assert.IsFalse(corner.CanStrike(new Cell(1, 1), new Cell(0, 0)));
            // Schräg versetzt, die Linie schneidet das Mauerfeld.
            Assert.IsFalse(new Grid("...", ".#.").CanStrike(new Cell(0, 0), new Cell(2, 1)));
            Assert.IsFalse(new Grid("...", ".#.").CanStrike(new Cell(2, 1), new Cell(0, 0)));
        }

        [Test]
        public void AiWalksAroundAWallInsteadOfStrikingThroughIt()
        {
            var battle = Arena(new Cell(0, 0), new Cell(0, 2),
                ".........",
                "########.",
                ".........");
            var choice = BattleAi.Choose(battle, battle.Units[0]);
            Assert.IsNull(choice.Attack);
            Assert.Greater(choice.MoveTo.Value.X, 0, "Läuft zum Ende der Mauer.");
        }

        [Test]
        public void AttackPathMayCrossAnAlly()
        {
            // Ein Gang von einem Feld Breite: der Weg führt zwingend durch den Verbündeten.
            var battle = new Battle(new Grid("#######", ".......", "#######"), new FixedDice());
            var attacker = new Combatant { Name = "A", Side = Side.Helden, Weapon = Weapon.Sword(), Position = new Cell(0, 1) };
            var ally = new Combatant { Name = "B", Side = Side.Helden, Weapon = Weapon.Sword(), Position = new Cell(1, 1) };
            var enemy = new Combatant { Name = "C", Side = Side.Gegner, Weapon = Weapon.Sword(), Position = new Cell(6, 1) };
            battle.Units.Add(attacker);
            battle.Units.Add(ally);
            battle.Units.Add(enemy);

            var plan = battle.PlanAttack(attacker, enemy);

            Assert.AreEqual(new Cell(4, 1), plan.From);
            Assert.AreEqual(5, plan.Path.Count);
            Assert.AreEqual(plan.Path, battle.Route(attacker, plan.From));
        }

        [Test]
        public void AiBattlesAlwaysFinish()
        {
            for (var seed = 0; seed < 200; seed++)
            {
                var battle = Encounters.Ambush(new RandomDice(seed));
                battle.Start();
                var actions = 0;
                while (battle.Winner == null && actions++ < 600)
                {
                    var unit = battle.Active;
                    var before = unit.Initiative;
                    Act(battle, unit);
                    Assert.Greater(unit.Initiative, before, "Jede Handlung kostet Zeit.");

                    var positions = battle.Units.Where(u => u.Able).Select(u => u.Position).ToList();
                    Assert.AreEqual(positions.Count, positions.Distinct().Count(), "Zwei Figuren auf einem Feld.");
                }
                Assert.NotNull(battle.Winner, $"Seed {seed} endet nicht.");
            }
        }
    }
}

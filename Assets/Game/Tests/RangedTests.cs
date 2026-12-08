using System.Linq;
using NUnit.Framework;

namespace DAO.Rules.Tests
{
    /// <summary>Fernkampf. Die Zahlen stammen aus den Beispielen im Wiki.</summary>
    public class RangedTests
    {
        // Größe, Deckung, Entfernung, Reichweite, Bewegung, Sicht, Ergebnis
        [TestCase(0, 0, 20, 12, 2, 1, 0, TestName = "Wiki: Standardschuss")]
        [TestCase(0, 0, 30, 16, 0, 3, -4, TestName = "Wiki: Nachtwache am Feuer")]
        [TestCase(1, 2, 25, 8, 2, 2, -4, TestName = "Wiki: Der Späher im Gras")]
        [TestCase(1, 0, 10, 4, -1, 1, -3, TestName = "Wiki: Der Reiter")]
        [TestCase(1, 0, 60, 20, 0, 3, -5, TestName = "Wiki: Der Oger im Nebel")]
        [TestCase(-2, 0, 8, 12, -2, 3, -7, TestName = "Wiki: Aus dem Keller")]
        [TestCase(0, 0, 3, 20, 2, 0, 2, TestName = "Wiki: Vor die Füße geworfen")]
        public void WikiExamples(int size, int cover, int distance, int range, int motion, int sight, int expected) =>
            Assert.AreEqual(expected, CombatRules.RangedModifier(size, cover, distance, range, motion, sight));

        static Combatant Archer(Cell at) => new Combatant
        {
            Name = "A", Side = Side.Helden, Weapon = Weapon.ShortBow(), Reserve = Weapon.ShortSword(),
            Loaded = true, Position = at, RangedSkill = 6, WeaponSkill = 6, SleightOfHand = 4
        };

        static Combatant Foe(Cell at, Weapon weapon = null) => new Combatant
        {
            Name = "B", Side = Side.Gegner, Weapon = weapon ?? Weapon.Sword(), Position = at
        };

        /// <summary>Das Ziel kam bei seiner letzten Handlung auf den Schützen zu: Bewegung ±0.</summary>
        static Combatant Coming(Combatant unit)
        {
            unit.LastMove = new Cell(-1, 0);
            return unit;
        }

        static Battle Field(IDice dice, Combatant first, Combatant second, params string[] rows)
        {
            var battle = new Battle(new Grid(rows.Length > 0 ? rows : new[] { new string('.', 40) }), dice);
            battle.Units.Add(first);
            battle.Units.Add(second);
            return battle;
        }

        [Test]
        public void ShotComesFromTheSpotWithDistanceAndLight()
        {
            var archer = Archer(new Cell(0, 0));
            var battle = Field(new FixedDice(), archer, Coming(Foe(new Cell(20, 0))));
            battle.SightPenalty = 1;

            var plan = battle.PlanAttack(archer, battle.Units[1]);

            Assert.AreEqual(0, plan.Meters);
            Assert.AreEqual(archer.Position, plan.From);
            Assert.AreEqual(-2, plan.Net(default), "Ein Nachteil für 20 m bei fern (12), einer für das Licht.");
            Assert.AreEqual(8, plan.BaseDelay);
        }

        [Test]
        public void NoShotThroughWallsButOverCratesWithCover()
        {
            var left = new Cell(0, 0);
            var right = new Cell(4, 0);
            Assert.AreEqual(0, new Grid(".....").Cover(left, right));
            Assert.IsNull(new Grid("..#..").Cover(left, right));
            Assert.AreEqual(1, new Grid("...o.").Cover(left, right), "Kiste direkt vor dem Ziel.");
            Assert.AreEqual(0, new Grid(".o...").Cover(left, right), "Kiste vor dem Schützen.");
            Assert.AreEqual(1, new Grid("...1.").Cover(left, right), "Kante direkt vor dem Ziel.");
            Assert.AreEqual(0, new Grid("2..o.").Cover(left, right), "Von oben über die Kiste.");
            Assert.IsNull(new Grid("..2..").Cover(left, right));
            Assert.IsNull(new Grid("..", ".#").Cover(new Cell(0, 0), new Cell(1, 1)), "Mauerecke.");
        }

        [Test]
        public void ShootingAfterRunningCostsOnePerMeterAfterTheFirst()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Coming(Foe(new Cell(8, 0)));
            // W20 2, zwei Nachteilswürfel, Waffenwürfel 7.
            var battle = Field(new FixedDice(2, 1, 1, 7), archer, target);
            Assert.AreEqual(0, battle.PlanAttack(archer, target, new Cell(1, 0)).Net(default), "Der erste Meter ist frei.");
            Assert.IsNull(battle.PlanAttack(archer, target, new Cell(5, 0)), "Weiter als die Geschwindigkeit.");

            var plan = battle.PlanAttack(archer, target, new Cell(3, 0));
            Assert.AreEqual(3, plan.Meters);
            Assert.AreEqual(-2, plan.Net(default));
            battle.Resolve(plan, default, Reaction.None);

            Assert.AreEqual(new Cell(3, 0), archer.Position);
            Assert.AreEqual(8, archer.Initiative, "Der höhere Wert: Schuss 8 oder Bewegung 6.");
        }

        [Test]
        public void ShooterStaysIfPossibleAndOtherwiseRunsForASightLine()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Foe(new Cell(4, 0));
            var battle = Field(new FixedDice(), archer, target, ".....", "...o.");
            Assert.AreEqual(0, battle.PlanAttack(archer, target).Meters, "Trotz Deckung bleibt er stehen.");

            archer = Archer(new Cell(0, 1));
            target = Foe(new Cell(4, 1));
            battle = Field(new FixedDice(), archer, target, "......", "..#...", "......");
            Assert.IsNull(battle.PlanAttack(archer, target, archer.Position), "Von hier steht die Mauer im Weg.");

            var plan = battle.PlanAttack(archer, target);
            Assert.Greater(plan.Meters, 0);
            Assert.IsTrue(battle.Grid.Cover(plan.From, target.Position).HasValue);
            Assert.IsNotNull(BattleAi.Choose(battle, archer).Attack, "Die KI läuft und schießt in einem Zug.");
        }

        [Test]
        public void MeleeCanBeAimedFromAChosenCell()
        {
            var swordsman = Foe(new Cell(0, 0));
            var target = Archer(new Cell(5, 0));
            var battle = Field(new FixedDice(), swordsman, target);

            // Wiki: drei Meter laufen und zuschlagen gibt Nachteil II.
            var best = battle.PlanAttack(swordsman, target);
            Assert.AreEqual(3, best.Meters);
            Assert.AreEqual(-2, best.Net(default));

            var close = battle.PlanAttack(swordsman, target, new Cell(4, 0));
            Assert.AreEqual(new Cell(4, 0), close.From);
            Assert.AreEqual(-4, close.Net(default), "Vier Meter, dazu zu nah für das Schwert.");
            Assert.IsNull(battle.PlanAttack(swordsman, target, new Cell(2, 0)), "Von dort zu weit weg.");
        }

        [Test]
        public void CoverLowersTheShot()
        {
            var archer = Archer(new Cell(0, 0));
            var battle = Field(new FixedDice(), archer, Coming(Foe(new Cell(4, 0))), "...o.");
            Assert.AreEqual(-1, battle.PlanAttack(archer, battle.Units[1]).Net(default));
        }

        [Test]
        public void ShootingNeedsALoadedWeapon()
        {
            var archer = Archer(new Cell(0, 0));
            archer.Loaded = false;
            var battle = Field(new FixedDice(), archer, Foe(new Cell(5, 0)));
            Assert.IsNull(battle.PlanAttack(archer, battle.Units[1]));

            battle.Load(archer);
            Assert.AreEqual(12, archer.Initiative);
            Assert.IsNotNull(battle.PlanAttack(archer, battle.Units[1]));
        }

        [Test]
        public void LoadingAndSwitchingNeedNoProbe()
        {
            var archer = Archer(new Cell(0, 0));
            archer.Loaded = false;
            archer.PenaltyDice = 1;
            archer.Wounds.AddInjuries(Area.Koerper, 2);
            // FixedDice ohne Werte: jeder Wurf wäre ein Fehler.
            var battle = Field(new FixedDice(), archer, Foe(new Cell(5, 0)));

            battle.Load(archer);
            Assert.IsTrue(archer.Loaded);
            Assert.AreEqual(12, archer.Initiative);
            battle.SwitchWeapon(archer, true);

            Assert.AreEqual("Kurzschwert", archer.Weapon.Name);
            Assert.AreEqual(1, archer.PenaltyDice, "Der Nachteil wartet auf die nächste Probe.");
        }

        [Test]
        public void AShotEmptiesTheBowAndTakesBlackDice()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Coming(Foe(new Cell(5, 0)));
            // W20 2, zwei schwarze W6 (4 und 3, zählen als Schaden), Waffenwürfel 7.
            var battle = Field(new FixedDice(2, 4, 3, 7), archer, target);
            var result = battle.Resolve(battle.PlanAttack(archer, target), new CombatDice { Black = 2 }, Reaction.None);

            Assert.IsTrue(result.Hit);
            Assert.AreEqual(14, result.Damage);
            Assert.AreEqual(7, result.BlackDamage);
            Assert.IsFalse(archer.Loaded);
            Assert.AreEqual(8, archer.Initiative);
        }

        [Test]
        public void ThrowingCostsDrawingTheNextOneAndAllowsBlackDice()
        {
            var thrower = Archer(new Cell(0, 0));
            thrower.Weapon = Weapon.ThrowingAxe();
            var target = Coming(Foe(new Cell(3, 0)));
            // W20 2, schwarzer W6 4 (zählt als Schaden), 2W4 Waffenschaden.
            var battle = Field(new FixedDice(2, 4, 3, 1), thrower, target);
            var plan = battle.PlanAttack(thrower, target);
            Assert.AreEqual(8, plan.EndsAt(default));

            var result = battle.Resolve(plan, new CombatDice { Black = 1 }, Reaction.None);

            Assert.AreEqual(4, result.BlackDamage);
            Assert.AreEqual(10, result.Damage);
            Assert.AreEqual(8 + 4, thrower.Initiative);
        }

        [Test]
        public void ShotsCannotBeParriedOnlyDodged()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Foe(new Cell(5, 0));
            target.Side = Side.Gegner;
            var battle = Field(new FixedDice(), archer, target);
            var plan = battle.PlanAttack(archer, target);

            Assert.IsFalse(battle.CanDefend(plan, ReactionKind.Parade));
            Assert.IsTrue(battle.CanDefend(plan, ReactionKind.Ausweichen));
            Assert.AreEqual(ReactionKind.Ausweichen, BattleAi.ChooseReaction(battle, plan, default).Kind);

            target.FixedAttack = 16; // Kreatur ohne Ausweichen-Wert
            Assert.AreEqual(ReactionKind.Nichts, BattleAi.ChooseReaction(battle, plan, default).Kind);

            target.FixedDodge = 15;
            Assert.AreEqual(ReactionKind.Ausweichen, BattleAi.ChooseReaction(battle, plan, default).Kind);
            Assert.AreEqual(15, battle.DefenseTarget(plan, ReactionKind.Ausweichen));
        }

        [Test]
        public void DodgingAShotWikiExample()
        {
            // Bogen mit 12 m Reichweite, Schütze 30 m entfernt: -VI + II = -IV.
            var archer = Archer(new Cell(0, 1));
            var target = Foe(new Cell(30, 1));
            target.Intuition = 14;
            target.Agility = 8;
            target.Evasion = 2;
            var row = new string('.', 40);
            var battle = Field(new FixedDice(), archer, target, row, row, row);
            var plan = battle.PlanAttack(archer, target);

            Assert.AreEqual(-4, battle.DefenseNet(plan, new Reaction { Kind = ReactionKind.Ausweichen }));
            Assert.AreEqual(16, battle.DefenseTarget(plan, ReactionKind.Ausweichen), "Intuition + Gewandtheit.");
        }

        [Test]
        public void DodgePenaltyByWeaponKind()
        {
            Assert.AreEqual(4, CombatRules.RangedDodgePenalty(RangedKind.Wurf));
            Assert.AreEqual(5, CombatRules.RangedDodgePenalty(RangedKind.Schleuder));
            Assert.AreEqual(6, CombatRules.RangedDodgePenalty(RangedKind.Schuss));
            Assert.AreEqual(8, CombatRules.RangedDodgePenalty(RangedKind.Feuer));
        }

        [Test]
        public void AimingGivesOneAdvantageUntilTheShot()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Coming(Foe(new Cell(5, 0)));
            // Zielen: W20 3. Schuss: W20 2, Vorteilswürfel 1, Waffenwürfel 5.
            var battle = Field(new FixedDice(3, 2, 1, 5), archer, target);
            Assert.IsTrue(battle.Aim(archer));
            Assert.AreEqual(8, archer.Initiative);
            Assert.IsFalse(battle.CanAim(archer), "Zielen stapelt sich nicht.");

            var plan = battle.PlanAttack(archer, target);
            Assert.AreEqual(1, plan.Net(default));
            battle.Resolve(plan, default, Reaction.None);
            Assert.IsFalse(archer.Aimed);
        }

        [Test]
        public void AimingIsLostByReactingOrBeingHurt()
        {
            var archer = Archer(new Cell(1, 0));
            var swordsman = Foe(new Cell(3, 0));
            archer.Aimed = true;
            // Attacke misslingt, die angesagte Reaktion unterbricht trotzdem.
            var battle = Field(new FixedDice(20), swordsman, archer);
            battle.Resolve(battle.PlanAttack(swordsman, archer), default, new Reaction { Kind = ReactionKind.Ausweichen });
            Assert.IsFalse(archer.Aimed);

            archer.Aimed = true;
            swordsman.Initiative = 0;
            // Treffer ohne Reaktion: W20 2, Waffenwürfel 8.
            battle = Field(new FixedDice(2, 8), swordsman, archer);
            battle.Resolve(battle.PlanAttack(swordsman, archer), default, Reaction.None);
            Assert.IsFalse(archer.Aimed);
        }

        [Test]
        public void BanditsDodgeWithFifteen()
        {
            var bandits = Encounters.Ambush(new FixedDice()).Units.Where(u => u.Side == Side.Gegner).ToList();
            Assert.AreEqual(3, bandits.Count);
            foreach (var bandit in bandits)
            {
                Assert.IsTrue(bandit.CanDodge);
                Assert.AreEqual(15, bandit.DodgeValue);
                Assert.AreEqual(15, bandit.RangedDodgeValue);
            }
        }

        [Test]
        public void SwitchingWeaponsUsesTheWikiTimes()
        {
            var archer = Archer(new Cell(0, 0));
            // Bogen ohne Scheide: wegstecken 2×8, Kurzschwert ziehen 4. Fallen lassen dauert 1.
            Assert.AreEqual(20, Battle.SwitchDelay(archer, false));
            Assert.AreEqual(5, Battle.SwitchDelay(archer, true));

            var battle = Field(new FixedDice(), archer, Foe(new Cell(5, 0)));
            battle.SwitchWeapon(archer, true);
            Assert.AreEqual("Kurzschwert", archer.Weapon.Name);
            Assert.IsNull(archer.Reserve);
            Assert.AreEqual(5, archer.Initiative);
        }

        [Test]
        public void StowedBowComesBackUnloaded()
        {
            var archer = Archer(new Cell(0, 0));
            var battle = Field(new FixedDice(), archer, Foe(new Cell(5, 0)));
            battle.SwitchWeapon(archer, false);
            Assert.AreEqual("Kurzbogen", archer.Reserve.Name);
            battle.SwitchWeapon(archer, false);
            Assert.AreEqual("Kurzbogen", archer.Weapon.Name);
            Assert.IsFalse(archer.Loaded);
            // Kurzschwert wegstecken 7, Bogen ohne Scheide ziehen 2×4.
            Assert.AreEqual(20 + 7 + 8, archer.Initiative);
        }

        [Test]
        public void FreeDiceFromWhiteHurryWithoutMalus()
        {
            var archer = Archer(new Cell(0, 0));
            archer.Loaded = false;
            archer.FreeDice = 2;
            // Zwei freie gelbe Würfel: nur der W20, kein Nachteil.
            var battle = Field(new FixedDice(5), archer, Foe(new Cell(5, 0)));
            battle.Load(archer, 2);
            Assert.AreEqual(10, archer.Initiative);
            Assert.AreEqual(0, archer.FreeDice);
        }

        // Zielwert beim Laden und Ziehen: Geschick 10 + Fingerfertigkeit 4 = 14.
        [Test]
        public void HurriedLoadingIsFasterWhenTheProbePasses()
        {
            var archer = Archer(new Cell(0, 0));
            archer.Loaded = false;
            var battle = Field(new FixedDice(2, 1, 1, 1), archer, Foe(new Cell(5, 0)));

            Assert.IsTrue(battle.Load(archer, 3).Value.Passed);

            Assert.IsTrue(archer.Loaded);
            Assert.AreEqual(9, archer.Initiative);
            Assert.AreEqual(0, archer.PenaltyDice);
        }

        [Test]
        public void FailedHurryStillLoadsAtNormalSpeedAndCarriesTheDice()
        {
            var archer = Archer(new Cell(0, 0));
            archer.Loaded = false;
            archer.PenaltyDice = 1;
            // Drei gelbe und ein alter Nachteil: vier Würfel, W20 15.
            var battle = Field(new FixedDice(15, 1, 1, 1, 1), archer, Foe(new Cell(5, 0)));

            Assert.IsFalse(battle.Load(archer, 3).Value.Passed);

            Assert.IsTrue(archer.Loaded);
            Assert.AreEqual(12, archer.Initiative);
            Assert.AreEqual(3, archer.PenaltyDice, "Nur die neuen Würfel, der alte ist abgegolten.");
        }

        [Test]
        public void SwitchingCanBeHurriedToo()
        {
            var archer = Archer(new Cell(0, 0));
            var battle = Field(new FixedDice(2, 1, 1, 1, 1), archer, Foe(new Cell(5, 0)));

            battle.SwitchWeapon(archer, false, 4);

            Assert.AreEqual("Kurzschwert", archer.Weapon.Name);
            Assert.AreEqual(20 - 4, archer.Initiative);
        }

        [Test]
        public void HurriedAimingNeedsOneProbeForBoth()
        {
            var archer = Archer(new Cell(0, 0));
            // Zielwert Wille 10 + Fernkampf 6 = 16.
            var battle = Field(new FixedDice(3, 1, 1), archer, Foe(new Cell(5, 0)));
            Assert.IsTrue(battle.Aim(archer, 2));
            Assert.AreEqual(6, archer.Initiative);

            archer.Aimed = false;
            battle = Field(new FixedDice(18, 1, 1), archer, Foe(new Cell(5, 0)));
            Assert.IsFalse(battle.Aim(archer, 2));
            Assert.AreEqual(6 + 8, archer.Initiative);
            Assert.AreEqual(2, archer.PenaltyDice);
        }

        [Test]
        public void ABowCannotStrikeUpClose()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Foe(new Cell(1, 0));
            archer.Loaded = false;
            var battle = Field(new FixedDice(), archer, target);
            Assert.IsNull(battle.PlanAttack(archer, target));
            Assert.IsNull(CombatRules.ReachPenalty(0, Reach.Fern, 1));
        }

        [Test]
        public void AiLoadsShootsAndDrawsSteelUpClose()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Foe(new Cell(8, 0));
            var battle = Field(new FixedDice(), archer, target);
            Assert.IsNotNull(BattleAi.Choose(battle, archer).Attack);

            archer.Loaded = false;
            Assert.IsTrue(BattleAi.Choose(battle, archer).Load);

            target.Position = new Cell(1, 0);
            Assert.IsTrue(BattleAi.Choose(battle, archer).DropAndDraw);
        }

        [Test]
        public void EnemyShotsStayHiddenInTheLog()
        {
            var slinger = Foe(new Cell(0, 0), Weapon.Sling());
            slinger.Name = "Schleuderer";
            slinger.FixedAttack = 16;
            var hero = Coming(Archer(new Cell(6, 0)));
            hero.Name = "Held";
            // Treffer: W20 2, Waffenwürfel 8. Nachladen braucht keinen Wurf.
            var battle = Field(new FixedDice(2, 8), slinger, hero);
            slinger.Loaded = true;
            battle.Resolve(battle.PlanAttack(slinger, hero), default, Reaction.None);
            battle.Load(slinger);

            Assert.IsTrue(battle.Log.Any(l => l.StartsWith("Schleuderer schießt auf Held.")));
            foreach (var line in battle.Log.Where(l => l.StartsWith("Schleuderer")))
            {
                StringAssert.DoesNotContain("W20", line);
                StringAssert.DoesNotContain("Zielwert", line);
                StringAssert.DoesNotContain("VZ", line);
                StringAssert.DoesNotContain("Schaden", line);
            }
        }

        [Test]
        public void TargetMotionByDirection()
        {
            var line = new Cell(5, 0); // vom Schützen zum Ziel
            Assert.AreEqual(2, CombatRules.TargetMotion(false, default, line), "Steht.");
            Assert.AreEqual(0, CombatRules.TargetMotion(false, new Cell(-3, 0), line), "Auf den Schützen zu.");
            Assert.AreEqual(0, CombatRules.TargetMotion(false, new Cell(3, 0), line), "Von ihm weg.");
            Assert.AreEqual(0, CombatRules.TargetMotion(false, new Cell(2, 2), line), "Genau 45 Grad.");
            Assert.AreEqual(-1, CombatRules.TargetMotion(false, new Cell(0, 3), line), "Quer.");
            Assert.AreEqual(-1, CombatRules.TargetMotion(false, new Cell(1, 2), line), "Mehr quer als längs.");
            Assert.AreEqual(0, CombatRules.TargetMotion(true, new Cell(0, 3), line), "Im Nahkampf.");
        }

        [Test]
        public void TheLastActionDecidesHowTheTargetMoves()
        {
            var archer = Archer(new Cell(0, 1));
            var target = Foe(new Cell(8, 1));
            var row = new string('.', 20);
            // W20 1 fürs Sammeln.
            var battle = Field(new FixedDice(1), archer, target, row, row, row, row, row);
            int Motion() => battle.PlanAttack(archer, target).TargetMotion;
            Assert.AreEqual(2, Motion(), "Noch nicht gerührt.");

            battle.Move(target, new Cell(8, 4));
            Assert.AreEqual(-1, Motion(), "Quer gelaufen.");
            battle.Collect(target);
            Assert.AreEqual(2, Motion(), "Beim Sammeln steht er.");
            battle.Move(target, new Cell(5, 4));
            Assert.AreEqual(0, Motion(), "Auf den Schützen zu.");
        }

        [Test]
        public void ATargetInMeleeGivesNeitherBonusNorPenalty()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Foe(new Cell(8, 0));
            var friend = Foe(new Cell(9, 0));
            friend.Side = Side.Helden;
            var battle = Field(new FixedDice(), archer, target);
            battle.Units.Add(friend);
            Assert.AreEqual(0, battle.PlanAttack(archer, target).TargetMotion, "Kämpft mit einem Helden.");

            friend.Position = new Cell(30, 0);
            Assert.AreEqual(2, battle.PlanAttack(archer, target).TargetMotion);

            archer.Position = new Cell(7, 0);
            Assert.AreEqual(0, battle.PlanAttack(archer, target, archer.Position).TargetMotion,
                "Das Schwert erreicht den Schützen.");
            Assert.AreEqual(2, battle.PlanAttack(archer, target, new Cell(4, 0)).TargetMotion,
                "Es zählt, wo der Schütze schießt.");
        }

        [Test]
        public void MovingWhileLoadingCountsButTheFreeStepDoesNot()
        {
            var archer = Archer(new Cell(0, 0));
            archer.Loaded = false;
            var battle = Field(new FixedDice(), archer, Foe(new Cell(8, 0)));

            battle.Load(archer, 0, new Cell(2, 0));
            Assert.AreEqual(new Cell(2, 0), archer.LastMove);
            battle.SwitchWeapon(archer, true);
            Assert.AreEqual(default(Cell), archer.LastMove);

            archer.MayStep = true;
            battle.Step(archer, new Cell(3, 0));
            Assert.AreEqual(default(Cell), archer.LastMove);
        }

        [Test]
        public void SizeAndCoverChangeTheShot()
        {
            var archer = Archer(new Cell(0, 0));
            var target = Coming(Foe(new Cell(4, 0)));
            var battle = Field(new FixedDice(), archer, target, "...o.");
            int Net() => battle.PlanAttack(archer, target).Net(default);

            target.SizeClass = -2;
            Assert.AreEqual(-3, Net(), "Zwei Klassen kleiner und halb verdeckt.");
            archer.SizeClass = -1;
            Assert.AreEqual(-2, Net(), "Es zählt der Unterschied.");
            archer.SizeClass = 0;
            target.SizeClass = 1;
            Assert.AreEqual(0, Net(), "Größer, aber halb verdeckt.");
        }
    }
}

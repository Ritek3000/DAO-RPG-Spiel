using NUnit.Framework;

namespace DAO.Rules.Tests
{
    /// <summary>Platzbedarf der Waffen im Nahkampf.</summary>
    public class SpaceTests
    {
        static Combatant Fighter(int x, int z, Side side = Side.Gegner, Weapon weapon = null) => new Combatant
        {
            Name = side == Side.Helden ? "H" : "B", Side = side, Weapon = weapon ?? Weapon.Sword(),
            Position = new Cell(x, z), WeaponSkill = 6
        };

        static Weapon Lance() => new Weapon
        {
            Name = "Lanze", Delay = 10, DiceSides = 10, Reach = Reach.Hoch, ParryBonus = 0
        };

        /// <summary>Die erste Zeile liegt hinten, also beim größten z.</summary>
        static Battle On(string[] rows, params Combatant[] units)
        {
            var battle = new Battle(new Grid(rows), new FixedDice());
            battle.Units.AddRange(units);
            return battle;
        }

        static int Penalty(Battle battle, Combatant fighter, Combatant opponent) =>
            battle.SpacePenalty(fighter, fighter.Position, opponent, opponent.Position);

        [Test]
        public void AMediumWeaponMayUseWhicheverSideIsFree()
        {
            var hero = Fighter(1, 1, Side.Helden);
            var foe = Fighter(2, 1);

            Assert.AreEqual(0, Penalty(On(new[] { ".....", ".....", "....." }, hero, foe), hero, foe),
                "Das Gegenüber zählt nicht.");
            Assert.AreEqual(0, Penalty(On(new[] { ".#...", ".....", "....." }, hero, foe), hero, foe),
                "Eine Seite bleibt frei.");
            Assert.AreEqual(1, Penalty(On(new[] { ".#...", ".....", ".#..." }, hero, foe), hero, foe),
                "Beide Seiten versperrt.");
            Assert.AreEqual(1, Penalty(On(new[] { ".##..", ".....", ".##.." }, hero, foe), hero, foe),
                "Mehr Hindernisse zählen nicht doppelt.");
        }

        [Test]
        public void AcrossACornerBothNeighboursMustBeFree()
        {
            var hero = Fighter(1, 1, Side.Helden);
            var foe = Fighter(2, 2);

            Assert.AreEqual(1, Penalty(On(new[] { "....", "..#.", "...." }, hero, foe), hero, foe));
            Assert.AreEqual(0, Penalty(On(new[] { "....", "#...", "...." }, hero, foe), hero, foe),
                "Hinter dem Kämpfer stört nichts.");
        }

        [Test]
        public void AFigureBetweenHinders()
        {
            var hero = Fighter(0, 1, Side.Helden);
            var friend = Fighter(1, 1, Side.Helden);
            var foe = Fighter(2, 1);
            var battle = On(new[] { "...", "...", "..." }, hero, friend, foe);

            Assert.AreEqual(1, Penalty(battle, hero, foe));
            friend.Wounds.AddInjuries(Area.Koerper, 5);
            Assert.AreEqual(0, Penalty(battle, hero, foe), "Wer am Boden liegt, stört nicht.");
        }

        [Test]
        public void ShortAndRangedWeaponsNeverNeedRoom()
        {
            var rows = new[] { "###", "#..", "###" };
            var foe = Fighter(2, 1);
            foreach (var weapon in new[] { Weapon.ShortSword(), Weapon.ShortBow(), Weapon.Sling() })
            {
                var hero = Fighter(1, 1, Side.Helden, weapon);
                Assert.AreEqual(0, Penalty(On(rows, hero, foe), hero, foe), weapon.Name);
            }
        }

        [Test]
        public void ALongWeaponNeedsRoomAllAround()
        {
            var foe = Fighter(2, 1);
            int With(string behind, string own = "....")
            {
                var hero = Fighter(1, 1, Side.Helden, Lance());
                return Penalty(On(new[] { "....", own, behind }, hero, foe), hero, foe);
            }

            Assert.AreEqual(0, With("...."));
            Assert.AreEqual(1, With("#..."), "Mauer");
            Assert.AreEqual(1, With("o..."), "Kiste");
            Assert.AreEqual(1, With("2..."), "Zwei Ebenen höher");
            Assert.AreEqual(0, With("1..."), "Eine Stufe stört nicht.");
            Assert.AreEqual(0, With("o...", ".1.."), "Von oben ragt die Kiste nicht in den Weg.");
        }

        [Test]
        public void ItCountsForAttackAndParryButNotForDodging()
        {
            var hero = Fighter(0, 1, Side.Helden);
            var foe = Fighter(2, 1);
            var battle = On(new[] { "#.#", "...", "#.#" }, hero, foe);

            var plan = battle.PlanAttack(hero, foe, hero.Position);

            Assert.AreEqual(1, plan.SpacePenalty);
            Assert.AreEqual(-1, plan.Net(default));
            Assert.AreEqual(-1, battle.DefenseNet(plan, new Reaction { Kind = ReactionKind.Parade }));
            Assert.AreEqual(0, battle.DefenseNet(plan, new Reaction { Kind = ReactionKind.Ausweichen }));
        }

        [Test]
        public void TheAttackStartsWhereThereIsRoom()
        {
            var hero = Fighter(1, 1, Side.Helden);
            var foe = Fighter(3, 2);
            var battle = On(new[] { ".....", ".....", "..o..", "....." }, hero, foe);
            Assert.AreEqual(1, battle.PlanAttack(hero, foe, hero.Position).SpacePenalty);

            var plan = battle.PlanAttack(hero, foe);

            Assert.AreEqual(new Cell(1, 2), plan.From);
            Assert.AreEqual(0, plan.SpacePenalty);
        }

        [Test]
        public void EnemiesStepOutOfANarrowSpot()
        {
            var unit = Fighter(3, 1);
            var opponent = Fighter(1, 1, Side.Helden);
            var battle = On(new[] { "...#.", ".....", "...#." }, unit, opponent);
            Assert.AreEqual(1, Penalty(battle, unit, opponent));
            unit.MayStep = true;

            var cell = BattleAi.ChooseStep(battle, unit, opponent);

            Assert.IsTrue(cell.HasValue);
            Assert.AreEqual(0, battle.SpacePenalty(unit, cell.Value, opponent, opponent.Position));
        }
    }
}

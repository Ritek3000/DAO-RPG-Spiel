namespace DAO.Rules
{
    /// <summary>
    /// Testkampf. Die Wegelagerer stammen aus dem Wiki, die Werte der Helden sind
    /// Platzhalter, bis es die Charaktererschaffung gibt. Das Kreaturenblatt kennt keine
    /// Fernwaffe: Der Schleuderer ist eine eigene Ergänzung mit denselben Werten.
    /// Auch einen Ausweichwert nennt das Blatt nicht, 15 ist eine Setzung.
    /// </summary>
    public static class Encounters
    {
        public static Battle Ambush(IDice dice)
        {
            var grid = new Grid(
                "##############",
                "#......1122..#",
                "#..o...1122..#",
                "#......11....#",
                "#............#",
                "#....##......#",
                "#.........o..#",
                "#..o.........#",
                "#............#",
                "##############");

            // Grauer Tag auf der Landstraße.
            var battle = new Battle(grid, dice) { SightPenalty = 1 };

            battle.Units.Add(new Combatant
            {
                Name = "Jarl", Side = Side.Helden, Weapon = Weapon.Sword(), Reserve = Weapon.ThrowingAxe(),
                Agility = 9, Dexterity = 10, Strength = 15, Constitution = 13, Perception = 11,
                Intuition = 10, Will = 12, RangedSkill = 4, SleightOfHand = 4,
                WeaponSkill = 6, Evasion = 3, InitiativeAdvantage = 2, Protection = 3,
                Position = new Cell(2, 2)
            });
            battle.Units.Add(new Combatant
            {
                Name = "Silja", Side = Side.Helden, Weapon = Weapon.ShortBow(), Reserve = Weapon.ShortSword(),
                Loaded = true,
                Agility = 14, Dexterity = 12, Strength = 10, Constitution = 12, Perception = 12,
                Intuition = 12, Will = 11, RangedSkill = 6, SleightOfHand = 6,
                WeaponSkill = 6, Evasion = 6, InitiativeAdvantage = 1, Protection = 2,
                Position = new Cell(2, 4)
            });

            AddBandit(battle, "Wegelagerer A", new Cell(9, 3));
            AddBandit(battle, "Wegelagerer B", new Cell(11, 5));
            var slinger = AddBandit(battle, "Schleuderer", new Cell(9, 8));
            slinger.Weapon = Weapon.Sling();
            slinger.Reserve = Weapon.BanditClub();
            slinger.Loaded = true;
            return battle;
        }

        static Combatant AddBandit(Battle battle, string name, Cell cell)
        {
            var bandit = new Combatant
            {
                Name = name, Side = Side.Gegner, Weapon = Weapon.BanditClub(), Position = cell,
                FixedAttack = 16, FixedParry = 16, FixedDodge = 15, FixedInitiativeTarget = 12, FixedBodyStrength = 3,
                Protection = 3, Speed = 4, Perception = 10
            };
            battle.Units.Add(bandit);
            return bandit;
        }
    }
}

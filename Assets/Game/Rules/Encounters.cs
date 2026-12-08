namespace DAO.Rules
{
    /// <summary>
    /// Testkampf. Die Wegelagerer stammen aus dem Wiki, die Werte der Helden sind
    /// Platzhalter, bis es die Charaktererschaffung gibt.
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

            var battle = new Battle(grid, dice);

            battle.Units.Add(new Combatant
            {
                Name = "Jarl", Side = Side.Helden, Weapon = Weapon.Sword(),
                Agility = 9, Dexterity = 10, Strength = 15, Constitution = 13, Perception = 11,
                WeaponSkill = 6, Evasion = 3, InitiativeAdvantage = 2, Protection = 3,
                Position = new Cell(2, 2)
            });
            battle.Units.Add(new Combatant
            {
                Name = "Silja", Side = Side.Helden, Weapon = Weapon.ShortSword(),
                Agility = 14, Dexterity = 12, Strength = 10, Constitution = 12, Perception = 12,
                WeaponSkill = 6, Evasion = 6, InitiativeAdvantage = 1, Protection = 2,
                Position = new Cell(2, 4)
            });

            AddBandit(battle, "Wegelagerer A", new Cell(9, 3));
            AddBandit(battle, "Wegelagerer B", new Cell(11, 5));
            AddBandit(battle, "Wegelagerer C", new Cell(9, 8));
            return battle;
        }

        static void AddBandit(Battle battle, string name, Cell cell)
        {
            battle.Units.Add(new Combatant
            {
                Name = name, Side = Side.Gegner, Weapon = Weapon.BanditClub(), Position = cell,
                FixedAttack = 16, FixedParry = 16, FixedInitiativeTarget = 12, FixedBodyStrength = 3,
                Protection = 3, Speed = 4, Perception = 10
            });
        }
    }
}

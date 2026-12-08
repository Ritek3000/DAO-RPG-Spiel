using System.Collections.Generic;
using System.Linq;

namespace DAO.Rules
{
    public sealed class AiChoice
    {
        public AttackPlan Attack;      // gesetzt: angreifen
        public CombatDice Dice;
        public Cell? MoveTo;           // sonst: bewegen
        public bool Load;              // sonst: nachladen
        public bool DropAndDraw;       // sonst: Fernwaffe fallen lassen, Nahwaffe ziehen
    }                                  // sonst: sich sammeln

    public static class BattleAi
    {
        public static AiChoice Choose(Battle battle, Combatant unit)
        {
            var enemies = battle.Units.Where(u => u.Able && u.Side != unit.Side).ToList();
            if (unit.Weapon.IsRanged) return ChooseRanged(battle, unit, enemies);

            var attack = BestAttack(battle, unit, enemies);
            if (attack != null) return attack;

            // Außer Reichweite: so nah wie möglich an den nächsten Gegner heran.
            var all = battle.PathsFor(unit, int.MaxValue);
            var reachable = battle.Reachable(unit);
            var goals = all.Keys
                .Where(c => battle.UnitAt(c) == null)
                .Where(c => enemies.Any(e =>
                    CombatRules.ReachPenalty(unit.SizeClass, unit.Weapon.Reach, c.DistanceTo(e.Position)).HasValue &&
                    battle.Grid.CanStrike(c, e.Position)))
                .OrderBy(c => all[c].Cost)
                .ToList();
            if (goals.Count > 0)
            {
                var path = Grid.Trace(all, goals[0]);
                for (var i = path.Count - 1; i > 0; i--)
                    if (reachable.ContainsKey(path[i]))
                        return new AiChoice { MoveTo = path[i] };
            }
            return new AiChoice();
        }

        static AiChoice BestAttack(Battle battle, Combatant unit, List<Combatant> enemies)
        {
            var plan = enemies
                .Select(e => battle.PlanAttack(unit, e))
                .Where(p => p != null)
                .OrderByDescending(p => p.Net(default))
                .ThenByDescending(p => p.Target.Wounds.Total)
                .FirstOrDefault();
            if (plan == null) return null;

            var dice = new CombatDice();
            if (Probe.Chance(unit.AttackValue, plan.Net(default)) >= 0.85) dice.Black = 1;
            return new AiChoice { Attack = plan, Dice = dice };
        }

        static AiChoice ChooseRanged(Battle battle, Combatant unit, List<Combatant> enemies)
        {
            // Kommt ein Nahkämpfer auf Schlagweite heran, wird zur Nahkampfwaffe gewechselt.
            if (unit.Reserve != null && !unit.Reserve.IsRanged &&
                enemies.Any(e => e.Position.DistanceTo(unit.Position) <= 2 && !e.Weapon.IsRanged))
                return new AiChoice { DropAndDraw = true };
            if (battle.CanLoad(unit)) return new AiChoice { Load = true };

            var shot = BestAttack(battle, unit, enemies);
            if (shot != null) return shot;

            // Niemand zu sehen: auf das nächste Feld mit Sicht, sonst näher heran.
            var spot = battle.Reachable(unit)
                .Where(p => !p.Key.Equals(unit.Position))
                .OrderBy(p => enemies.Any(e => battle.Grid.Cover(p.Key, e.Position).HasValue) ? 0 : 1)
                .ThenBy(p => enemies.Min(e => p.Key.DistanceTo(e.Position)))
                .ThenBy(p => p.Value.Cost)
                .Select(p => (Cell?)p.Key)
                .FirstOrDefault();
            return new AiChoice { MoveTo = spot };
        }

        /// <summary>
        /// Der freie Schritt nach der Abwehr: Nahkämpfer suchen gegen den Angreifer das Feld mit dem
        /// günstigsten Kampfbereich und genug Platz, Fernkämpfer gehen aus der Schlagweite.
        /// Null: stehen bleiben.
        /// </summary>
        public static Cell? ChooseStep(Battle battle, Combatant unit, Combatant opponent)
        {
            if (!battle.CanStep(unit)) return null;
            var enemies = battle.Units.Where(u => u.Able && u.Side != unit.Side).ToList();
            if (unit.Weapon.IsRanged) return Retreat(battle, unit, enemies);
            if (!opponent.Able) return null;

            var here = ZoneAdvantage(battle, unit, opponent, unit.Position);
            return battle.StepCells(unit)
                .Select(c => (cell: c, value: ZoneAdvantage(battle, unit, opponent, c)))
                .Where(x => x.value > here)
                .OrderByDescending(x => x.value)
                .ThenBy(x => enemies.Count(e => e != opponent && e.Position.DistanceTo(x.cell) <= 1))
                .Select(x => (Cell?)x.cell)
                .FirstOrDefault();
        }

        /// <summary>
        /// Wie gut ein Feld ist: Nachteile des Gegenübers (Kampfbereich, Bedrängnis, Platzbedarf)
        /// abzüglich der eigenen. Wo man selbst nicht hinreicht, lohnt nie.
        /// </summary>
        static int ZoneAdvantage(Battle battle, Combatant unit, Combatant opponent, Cell cell)
        {
            var distance = cell.DistanceTo(opponent.Position);
            var reach = CombatRules.ReachPenalty(unit.SizeClass, unit.Weapon.Reach, distance);
            if (!reach.HasValue || !battle.Grid.CanStrike(cell, opponent.Position)) return int.MinValue;
            var own = reach.Value + CombatRules.Crowding(unit.SizeClass, unit.Weapon.Reach, distance) +
                      battle.SpacePenalty(unit, cell, opponent, opponent.Position);
            var theirs =
                (CombatRules.ReachPenalty(opponent.SizeClass, opponent.Weapon.Reach, distance) ?? 0) +
                CombatRules.Crowding(opponent.SizeClass, opponent.Weapon.Reach, distance) +
                battle.SpacePenalty(opponent, opponent.Position, unit, cell);
            return theirs - own;
        }

        static Cell? Retreat(Battle battle, Combatant unit, List<Combatant> enemies)
        {
            bool InReach(Cell cell) => enemies.Any(e =>
                CombatRules.ReachPenalty(e.SizeClass, e.Weapon.Reach, cell.DistanceTo(e.Position)).HasValue &&
                battle.Grid.CanStrike(e.Position, cell));
            if (!InReach(unit.Position)) return null;
            return battle.StepCells(unit)
                .Where(c => !InReach(c))
                .OrderBy(c => enemies.Any(e => battle.Grid.Cover(c, e.Position).HasValue) ? 0 : 1)
                .Select(c => (Cell?)c)
                .FirstOrDefault();
        }

        public static Reaction ChooseReaction(Battle battle, AttackPlan plan, CombatDice attackDice)
        {
            if (!battle.CanReact(plan, attackDice)) return Reaction.None;
            var defender = plan.Target;
            var parry = battle.CanDefend(plan, ReactionKind.Parade);
            if (parry && (!defender.CanDodge || defender.ParryValue >= defender.DodgeValue))
                return new Reaction { Kind = ReactionKind.Parade };
            return defender.CanDodge ? new Reaction { Kind = ReactionKind.Ausweichen } : Reaction.None;
        }
    }
}

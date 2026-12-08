using System.Linq;

namespace DAO.Rules
{
    public sealed class AiChoice
    {
        public AttackPlan Attack;      // gesetzt: angreifen
        public CombatDice Dice;
        public Cell? MoveTo;           // sonst: bewegen, sonst sich sammeln
    }

    public static class BattleAi
    {
        public static AiChoice Choose(Battle battle, Combatant unit)
        {
            var enemies = battle.Units.Where(u => u.Able && u.Side != unit.Side).ToList();

            var plan = enemies
                .Select(e => battle.PlanAttack(unit, e))
                .Where(p => p != null)
                .OrderByDescending(p => p.Net(default))
                .ThenByDescending(p => p.Target.Wounds.Total)
                .FirstOrDefault();
            if (plan != null)
            {
                var dice = new CombatDice();
                var chance = Probe.Chance(unit.AttackValue, plan.Net(default));
                if (chance >= 0.85) dice.Black = 1;
                return new AiChoice { Attack = plan, Dice = dice };
            }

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

        public static Reaction ChooseReaction(Battle battle, AttackPlan plan, CombatDice attackDice)
        {
            if (!battle.CanReact(plan, attackDice)) return Reaction.None;
            var defender = plan.Target;
            if (defender.CanParry && (!defender.CanDodge || defender.ParryValue >= defender.DodgeValue))
                return new Reaction { Kind = ReactionKind.Parade };
            return defender.CanDodge ? new Reaction { Kind = ReactionKind.Ausweichen } : Reaction.None;
        }
    }
}

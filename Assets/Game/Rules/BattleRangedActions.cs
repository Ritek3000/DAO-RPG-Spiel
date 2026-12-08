using System;

namespace DAO.Rules
{
    /// <summary>
    /// Laden, Zielen und Waffe wechseln. Quelle: spielregeln/kampf_bewegung/aktionen_reaktionen.md
    /// Kreaturen haben keine Attribute, ihnen gelingt der Handgriff immer.
    /// Gegner verraten im Protokoll nur, was man sieht: keine Würfe und keine VZ.
    /// </summary>
    public sealed partial class Battle
    {
        /// <summary>
        /// Probe auf eine Handlung ohne eigene Kampfwürfel, verbraucht offene Nachteile. Freie Würfel
        /// aus Weiß kosten nichts und beschleunigen die direkt folgende Handlung, wenn sie gelingt.
        /// </summary>
        ProbeResult? Handle(Combatant unit, int target, int delay)
        {
            ProbeResult? probe = null;
            if (!unit.IsCreature)
            {
                probe = Probe.Roll(dice, target, HandlingNet(unit));
                unit.PenaltyDice = 0;
            }
            var success = !probe.HasValue || probe.Value.Passed;
            unit.Initiative += success ? HandlingDelay(unit, delay) : delay;
            unit.FreeDice = 0;
            return probe;
        }

        public static int HandlingNet(Combatant unit) => -unit.Wounds.Total - unit.PenaltyDice;
        public static int HandlingDelay(Combatant unit, int delay) => CombatRules.ReducedDelay(delay, unit.FreeDice);

        static string Outcome(ProbeResult? probe) =>
            !probe.HasValue ? "" : probe.Value.Passed ? $" gelungen. {probe}." : $" misslungen. {probe}.";

        public bool CanLoad(Combatant unit) => unit.Weapon.NeedsLoading && !unit.Loaded;

        /// <summary>Misslingt die Probe, ist die Zeit um und die Waffe nicht geladen.</summary>
        public bool Load(Combatant unit)
        {
            if (!CanLoad(unit)) throw new InvalidOperationException($"{unit.Name} hat nichts zu laden.");
            var probe = Handle(unit, unit.HandlingValue, unit.Weapon.LoadDelay);
            unit.Loaded = !probe.HasValue || probe.Value.Passed;
            Log.Add(Hidden(unit)
                ? $"{unit.Name} lädt nach."
                : $"{unit.Name} lädt ({unit.Weapon.Name}):{Outcome(probe)}");
            return unit.Loaded;
        }

        public bool CanAim(Combatant unit) => unit.Weapon.IsRanged && unit.Ready && !unit.Aimed;

        public bool Aim(Combatant unit)
        {
            if (!CanAim(unit)) throw new InvalidOperationException($"{unit.Name} kann nicht zielen.");
            var probe = Handle(unit, unit.AimValue, CombatRules.AimDelay);
            unit.Aimed = !probe.HasValue || probe.Value.Passed;
            Log.Add(Hidden(unit) ? $"{unit.Name} zielt." : $"{unit.Name} zielt:{Outcome(probe)}");
            return unit.Aimed;
        }

        /// <summary>
        /// Wegstecken (ganze VZ) oder fallen lassen, dann die andere Waffe ziehen (halbe VZ).
        /// </summary>
        public static int SwitchDelay(Combatant unit, bool drop) =>
            (drop ? CombatRules.DropDelay : unit.Weapon.StowDelay) + unit.Reserve.DrawDelay;

        /// <summary>
        /// Eine fallen gelassene Waffe bleibt für den Rest des Kampfes liegen. Misslingt die Probe,
        /// ist die Zeit um und alles wie vorher.
        /// </summary>
        public bool SwitchWeapon(Combatant unit, bool drop)
        {
            if (unit.Reserve == null) throw new InvalidOperationException($"{unit.Name} hat keine zweite Waffe.");
            var probe = Handle(unit, unit.HandlingValue, SwitchDelay(unit, drop));
            var success = !probe.HasValue || probe.Value.Passed;
            var old = unit.Weapon;
            var next = unit.Reserve;
            if (success)
            {
                unit.Weapon = next;
                unit.Reserve = drop ? null : old;
                unit.Loaded = false;
                unit.Aimed = false;
            }
            var how = drop ? "fallen lassen" : "wegstecken";
            Log.Add(Hidden(unit)
                ? $"{unit.Name} greift zu einer anderen Waffe: {next.Name}."
                : $"{unit.Name}: {old.Name} {how}, {next.Name} ziehen:{Outcome(probe)}");
            return success;
        }
    }
}

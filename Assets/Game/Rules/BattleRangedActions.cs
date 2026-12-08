using System;

namespace DAO.Rules
{
    /// <summary>
    /// Laden, Zielen und Waffe wechseln. Quelle: spielregeln/kampf_bewegung/aktionen_reaktionen.md
    /// Laden, Ziehen und Wegstecken brauchen keine Probe (anders als dort in den Tabellen).
    /// Gegner verraten im Protokoll nur, was man sieht: keine Würfe und keine VZ.
    /// </summary>
    public sealed partial class Battle
    {
        /// <summary>Freie Würfel aus Weiß kosten nichts und beschleunigen die direkt folgende Handlung.</summary>
        public static int HandlingDelay(Combatant unit, int delay) => CombatRules.ReducedDelay(delay, unit.FreeDice);

        /// <summary>Handgriff ohne Probe. Offene Nachteile bleiben bis zur nächsten Probe stehen.</summary>
        static void Handle(Combatant unit, int delay)
        {
            unit.Initiative += HandlingDelay(unit, delay);
            unit.FreeDice = 0;
        }

        public bool CanLoad(Combatant unit) => unit.Weapon.NeedsLoading && !unit.Loaded;

        public void Load(Combatant unit)
        {
            if (!CanLoad(unit)) throw new InvalidOperationException($"{unit.Name} hat nichts zu laden.");
            Handle(unit, unit.Weapon.LoadDelay);
            unit.Loaded = true;
            Log.Add(Hidden(unit) ? $"{unit.Name} lädt nach." : $"{unit.Name} lädt ({unit.Weapon.Name}).");
        }

        public bool CanAim(Combatant unit) => unit.Weapon.IsRanged && unit.Ready && !unit.Aimed;

        public static int AimNet(Combatant unit) => -unit.Wounds.Total - unit.PenaltyDice;

        /// <summary>Probe ohne eigene Kampfwürfel, verbraucht offene Nachteile. Kreaturen würfeln nicht.</summary>
        public bool Aim(Combatant unit)
        {
            if (!CanAim(unit)) throw new InvalidOperationException($"{unit.Name} kann nicht zielen.");
            ProbeResult? probe = null;
            if (!unit.IsCreature)
            {
                probe = Probe.Roll(dice, unit.AimValue, AimNet(unit));
                unit.PenaltyDice = 0;
            }
            unit.Aimed = !probe.HasValue || probe.Value.Passed;
            // Freie Würfel verkürzen nur, was gelingt.
            unit.Initiative += unit.Aimed ? HandlingDelay(unit, CombatRules.AimDelay) : CombatRules.AimDelay;
            unit.FreeDice = 0;
            var outcome = !probe.HasValue ? "" : $" {(unit.Aimed ? "gelungen" : "misslungen")}. {probe}.";
            Log.Add(Hidden(unit) ? $"{unit.Name} zielt." : $"{unit.Name} zielt:{outcome}");
            return unit.Aimed;
        }

        /// <summary>
        /// Wegstecken (ganze VZ) oder fallen lassen, dann die andere Waffe ziehen (halbe VZ).
        /// </summary>
        public static int SwitchDelay(Combatant unit, bool drop) =>
            (drop ? CombatRules.DropDelay : unit.Weapon.StowDelay) + unit.Reserve.DrawDelay;

        /// <summary>Eine fallen gelassene Waffe bleibt für den Rest des Kampfes liegen.</summary>
        public void SwitchWeapon(Combatant unit, bool drop)
        {
            if (unit.Reserve == null) throw new InvalidOperationException($"{unit.Name} hat keine zweite Waffe.");
            Handle(unit, SwitchDelay(unit, drop));
            var old = unit.Weapon;
            var next = unit.Reserve;
            unit.Weapon = next;
            unit.Reserve = drop ? null : old;
            unit.Loaded = false;
            unit.Aimed = false;
            var how = drop ? "fallen lassen" : "wegstecken";
            Log.Add(Hidden(unit)
                ? $"{unit.Name} greift zu einer anderen Waffe: {next.Name}."
                : $"{unit.Name}: {old.Name} {how}, {next.Name} ziehen.");
        }
    }
}

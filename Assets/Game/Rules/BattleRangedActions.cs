using System;

namespace DAO.Rules
{
    /// <summary>
    /// Laden, Zielen und Waffe wechseln. Quelle: spielregeln/kampf_bewegung/aktionen_reaktionen.md
    /// Laden, Ziehen und Wegstecken gelingen immer, ihre Probe dient nur dem Tempo: Mit gelben
    /// Würfeln sinkt die VZ, wenn sie gelingt (Abschnitt "Verzögerung senken").
    /// Kreaturen haben keine Attribute und würfeln dabei nicht.
    /// Alle drei gehen auch in der Bewegung (kombinierte Bewegung): höhere VZ, und ab dem zweiten
    /// Meter ein Nachteil je Meter auf die Probe, falls gewürfelt wird. Armbrüste und Feuerwaffen
    /// dürften beim Laden nicht bewegt werden, beide gibt es noch nicht.
    /// Gegner verraten im Protokoll nur, was man sieht: keine Würfe und keine VZ.
    /// </summary>
    public sealed partial class Battle
    {
        /// <summary>
        /// Vor- oder Nachteil auf die Probe mit so vielen gelben Würfeln. Freie (aus Weiß) kosten nichts.
        /// </summary>
        public static int HandlingNet(Combatant unit, int yellow, int meters = 0) =>
            -unit.Wounds.Total - unit.PenaltyDice - CombatRules.RunPenalty(meters)
            - new CombatDice { Yellow = yellow }.Disadvantage(unit.FreeDice);

        /// <summary>
        /// Probe mit gelben Würfeln, rechnet auch die Zeit ab. Gelingt sie, sinkt die VZ. Misslingt
        /// sie, gilt die volle VZ und die Würfel gehen als Nachteil in die nächste Handlung.
        /// </summary>
        ProbeResult Roll(Combatant unit, int target, int delay, int yellow, int meters)
        {
            var probe = Probe.Roll(dice, target, HandlingNet(unit, yellow, meters));
            unit.PenaltyDice = probe.Passed ? 0 : yellow;
            unit.Initiative += probe.Passed ? CombatRules.ReducedDelay(delay, yellow) : delay;
            return probe;
        }

        /// <summary>
        /// Handgriff, der immer gelingt. Gewürfelt wird nur, wer schneller sein will, sonst bleiben
        /// offene Nachteile bis zur nächsten Probe stehen.
        /// </summary>
        ProbeResult? Handle(Combatant unit, int delay, int yellow, int meters, int? target = null)
        {
            ProbeResult? probe = null;
            if (yellow > 0 && !unit.IsCreature)
                probe = Roll(unit, target ?? unit.HandlingValue, delay, yellow, meters);
            else unit.Initiative += delay;
            unit.FreeDice = 0;
            return probe;
        }

        void Arrive(Combatant unit, Cell? to, int meters)
        {
            unit.LastMove = meters == 0 ? default : to.Value - unit.Position;
            if (meters == 0) return;
            unit.Position = to.Value;
            Log.Add($"{unit.Name} bewegt sich dabei {meters} m.");
        }

        static string Haste(ProbeResult? probe) =>
            !probe.HasValue ? "" : $" {(probe.Value.Passed ? "Schneller geschafft" : "Nicht schneller")}. {probe}.";

        /// <summary>
        /// In die Hocke gehen, sich zu Boden werfen, aufstehen. Das gelingt immer, die Probe auf
        /// [Beweglichkeit + Gewandtheit] dient nur dem Tempo.
        /// </summary>
        public ProbeResult? ChangePosture(Combatant unit, Posture posture, int yellow = 0)
        {
            if (unit.Posture == posture)
                throw new InvalidOperationException($"{unit.Name} ist schon in dieser Haltung.");
            ForgetSteps();
            var probe = Handle(unit, CombatRules.PostureDelay(unit.Posture), yellow, 0, unit.PostureValue);
            unit.Posture = posture;
            unit.LastMove = default;
            var what = posture == Posture.Liegen ? "wirft sich zu Boden"
                : posture == Posture.Hocke ? "geht in die Hocke" : "steht auf";
            Log.Add(Hidden(unit) ? $"{unit.Name} {what}." : $"{unit.Name} {what}.{Haste(probe)}");
            return probe;
        }

        public bool CanLoad(Combatant unit) => unit.Weapon.NeedsLoading && !unit.Loaded;

        /// <summary>Gibt die Probe aufs Tempo zurück, null ohne gelbe Würfel.</summary>
        public ProbeResult? Load(Combatant unit, int yellow = 0, Cell? to = null)
        {
            if (!CanLoad(unit)) throw new InvalidOperationException($"{unit.Name} hat nichts zu laden.");
            var meters = MetersTo(unit, to);
            ForgetSteps();
            var probe = Handle(unit, CombatRules.CombinedDelay(unit.Weapon.LoadDelay, meters), yellow, meters);
            unit.Loaded = true;
            Log.Add(Hidden(unit)
                ? $"{unit.Name} lädt nach."
                : $"{unit.Name} lädt ({unit.Weapon.Name}).{Haste(probe)}");
            Arrive(unit, to, meters);
            return probe;
        }

        public bool CanAim(Combatant unit) => unit.Weapon.IsRanged && unit.Ready && !unit.Aimed;

        /// <summary>Zielen braucht die Probe immer, gelbe Würfel machen es zusätzlich schneller.</summary>
        public bool Aim(Combatant unit, int yellow = 0, Cell? to = null)
        {
            if (!CanAim(unit)) throw new InvalidOperationException($"{unit.Name} kann nicht zielen.");
            var meters = MetersTo(unit, to);
            ForgetSteps();
            var delay = CombatRules.CombinedDelay(CombatRules.AimDelay, meters);
            ProbeResult? probe = null;
            if (unit.IsCreature) unit.Initiative += delay;
            else probe = Roll(unit, unit.AimValue, delay, yellow, meters);
            unit.FreeDice = 0;
            unit.Aimed = !probe.HasValue || probe.Value.Passed;
            var outcome = !probe.HasValue ? "" : $" {(unit.Aimed ? "gelungen" : "misslungen")}. {probe}.";
            Log.Add(Hidden(unit) ? $"{unit.Name} zielt." : $"{unit.Name} zielt:{outcome}");
            Arrive(unit, to, meters);
            return unit.Aimed;
        }

        /// <summary>
        /// Wegstecken (ganze VZ) oder fallen lassen, dann die andere Waffe ziehen (halbe VZ).
        /// </summary>
        public static int SwitchDelay(Combatant unit, bool drop) =>
            (drop ? CombatRules.DropDelay : unit.Weapon.StowDelay) + unit.Reserve.DrawDelay;

        /// <summary>Eine fallen gelassene Waffe bleibt für den Rest des Kampfes liegen.</summary>
        public ProbeResult? SwitchWeapon(Combatant unit, bool drop, int yellow = 0, Cell? to = null)
        {
            if (unit.Reserve == null) throw new InvalidOperationException($"{unit.Name} hat keine zweite Waffe.");
            var meters = MetersTo(unit, to);
            ForgetSteps();
            var probe = Handle(unit, CombatRules.CombinedDelay(SwitchDelay(unit, drop), meters), yellow, meters);
            var old = unit.Weapon;
            var next = unit.Reserve;
            unit.Weapon = next;
            unit.Reserve = drop ? null : old;
            unit.Loaded = false;
            unit.Aimed = false;
            var how = drop ? "fallen lassen" : "wegstecken";
            Log.Add(Hidden(unit)
                ? $"{unit.Name} greift zu einer anderen Waffe: {next.Name}."
                : $"{unit.Name}: {old.Name} {how}, {next.Name} ziehen.{Haste(probe)}");
            Arrive(unit, to, meters);
            return probe;
        }
    }
}

using System;

namespace DAO.Rules
{
    /// <summary>Quelle: spielregeln/kampf_bewegung/aktionen_reaktionen.md</summary>
    public struct CombatDice
    {
        public int Blue;    // Verteidigung des Gegners erschweren
        public int Black;   // mehr Schaden
        public int Yellow;  // Verzögerung senken
        public int White;   // Vorteil für die nächste eigene Aktion
        public int Orange;  // Nachteil für die nächste Aktion des Gegners

        public int Total => Blue + Black + Yellow + White + Orange;

        /// <summary>Freie Würfel (aus Weiß) kosten nichts, dürfen aber kein neues Weiß werden.</summary>
        public int FreeUsed(int free) => Math.Min(free, Total - White);
        public int Disadvantage(int free) => Total - FreeUsed(free);
    }

    public static class CombatRules
    {
        public const int MoveDelay = 6;
        public const int DodgeDelay = 6;
        public const int CollectDelay = 6;
        public const int AimDelay = 8;
        public const int DropDelay = 1;      // Gegenstand fallen lassen

        /// <summary>
        /// Vor- (positiv) oder Nachteil auf die Fernkampfprobe: Größe abzüglich Deckung, ein
        /// Nachteil je volle Reichweite, Bewegung des Ziels und Sicht. Quelle: fernkampf.md
        /// </summary>
        public static int RangedModifier(int sizeDelta, int cover, int distance, int range,
            int targetMotion, int sight) =>
            sizeDelta - cover - distance / Math.Max(1, range) + targetMotion - sight;

        /// <summary>Nachteil beim Ausweichen vor Fernkampf, ohne den Vorteil durch Entfernung.</summary>
        public static int RangedDodgePenalty(RangedKind kind)
        {
            switch (kind)
            {
                case RangedKind.Wurf: return 4;
                case RangedKind.Schleuder: return 5;
                case RangedKind.Schuss: return 6;
                case RangedKind.Feuer: return 8;
                default: return 0;
            }
        }

        /// <summary>Kombinierte Bewegung: ab dem zweiten Meter ein Nachteil je Meter.</summary>
        public static int RunPenalty(int meters) => Math.Max(0, meters - 1);

        /// <summary>Kombinierte Bewegung: als VZ gilt der höhere Wert, Handlung oder Bewegung.</summary>
        public static int CombinedDelay(int delay, int meters) => meters > 0 ? Math.Max(MoveDelay, delay) : delay;

        /// <summary>Höchstens auf die Hälfte und nie unter 3.</summary>
        public static int ReducedDelay(int delay, int yellow)
        {
            var minimum = Math.Max(3, (delay + 1) / 2);
            return Math.Max(Math.Min(delay, minimum), delay - yellow);
        }

        /// <summary>
        /// Nachteil beim Angriff je nach Abstand, null = außer Reichweite.
        /// Quelle: spielregeln/kampf_bewegung/reichweiten_kampfbereich.md
        /// </summary>
        public static int? ReachPenalty(int sizeClass, Reach reach, int distance)
        {
            var row = Zones(sizeClass, reach);
            if (distance < 1 || distance > row.Length) return null;
            return row[distance - 1];
        }

        /// <summary>Bedrängnis: der Gegner steht näher, als die Waffe es mag.</summary>
        public static int Crowding(int sizeClass, Reach reach, int distance)
        {
            var row = Zones(sizeClass, reach);
            if (distance != 1 || row.Length < 2 || row[0] <= row[1]) return 0;
            return row[0];
        }

        static int[] Zones(int sizeClass, Reach reach)
        {
            var size = Math.Max(-1, Math.Min(1, sizeClass));
            switch (reach)
            {
                case Reach.Fern: // kein Nahkampf
                    return new int[0];
                case Reach.Kurz:
                    return size < 0 ? new[] { 0 } : size == 0 ? new[] { 0, 1 } : new[] { 1, 0 };
                case Reach.Mittel:
                    return size < 0 ? new[] { 0, 1 } : size == 0 ? new[] { 1, 0 } : new[] { 2, 0, 0 };
                default:
                    return size < 0 ? new[] { 1, 0 } : size == 0 ? new[] { 2, 0, 0 } : new[] { 2, 0, 0, 1 };
            }
        }

        /// <summary>Anzahl Wunden = Schaden nach Schutz, geteilt durch die Kraft, abgerundet.</summary>
        public static int WoundCount(int damage, int protection, int strength) =>
            Math.Max(0, damage - protection) / Math.Max(1, strength);

        /// <summary>Reagieren geht nur, wenn die Aktion nicht vorher beendet ist.</summary>
        public static bool ReactsInTime(int defenderInitiative, int actionEndsAt) =>
            defenderInitiative <= actionEndsAt;

        /// <summary>Der Erfolgsgrad der Wahrnehmungsprobe mit umgekehrtem Vorzeichen.</summary>
        public static int RollInitiative(IDice dice, int perception, int advantage) =>
            -Probe.Roll(dice, perception, advantage).Grade;

        /// <summary>Feste Initiative für Kreaturen, Quelle: kreaturenregeln.md</summary>
        public static int CreatureInitiative(int target)
        {
            if (target < 9) return 1;
            if (target <= 12) return 0;
            return -((target - 9) / 4);
        }
    }
}

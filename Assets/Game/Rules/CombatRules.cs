using System;
using System.Collections.Generic;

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
        /// <summary>Bis hierhin zählt im Fernkampf nicht, dass das Ziel hockt oder liegt.</summary>
        public const int CloseRange = 3;

        /// <summary>Aus dem Liegen hochzukommen dauert doppelt so lange wie jeder andere Wechsel.</summary>
        public static int PostureDelay(Posture from) => from == Posture.Liegen ? 12 : 6;

        /// <summary>
        /// Gegen ein Ziel in der Hocke (1) oder im Liegen (2): im Nahkampf Vorteil, im Fernkampf auf
        /// ausreichende Entfernung Nachteil. Quelle: aktionen_reaktionen.md, fernkampf.md
        /// </summary>
        public static int PostureModifier(Posture target, bool ranged, int distance)
        {
            var steps = target == Posture.Liegen ? 2 : target == Posture.Hocke ? 1 : 0;
            if (!ranged) return steps;
            return distance > CloseRange ? -steps : 0;
        }

        /// <summary>
        /// Vor- (positiv) oder Nachteil auf die Fernkampfprobe: Größe abzüglich Deckung, ein
        /// Nachteil je volle Reichweite, Bewegung des Ziels und Sicht. Quelle: fernkampf.md
        /// </summary>
        public static int RangedModifier(int sizeDelta, int cover, int distance, int range,
            int targetMotion, int sight) =>
            sizeDelta - cover - distance / Math.Max(1, range) + targetMotion - sight;

        /// <summary>
        /// Vor- oder Nachteil durch die Bewegung des Ziels: im Nahkampf keiner, sonst +2, wenn es bei
        /// seiner letzten Handlung stand. Lief es dabei auf den Schützen zu oder weg (bis 45 Grad),
        /// keiner, quer dazu -1. "moved" ist sein Weg, "line" die Richtung vom Schützen zum Ziel.
        /// </summary>
        public static int TargetMotion(bool engaged, Cell moved, Cell line)
        {
            if (engaged) return 0;
            if (moved.X == 0 && moved.Z == 0) return 2;
            var along = Math.Abs(moved.X * line.X + moved.Z * line.Z);
            var across = Math.Abs(moved.X * line.Z - moved.Z * line.X);
            return along >= across ? 0 : -1;
        }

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

        /// <summary>
        /// Platzbedarf: Bereiche, die eine Waffe braucht, als Versatz zum Feld des Kämpfers, der
        /// Gegner steht bei (dx, dz). Ist einer der Bereiche frei, reicht der Platz. Kein Bereich:
        /// Die Waffe braucht keinen. Quelle: Regelkarten "Platzbedarf", noch nicht im Wiki.
        /// </summary>
        public static List<Cell[]> SpaceAreas(Reach reach, int dx, int dz)
        {
            var areas = new List<Cell[]>();
            if (reach == Reach.Hoch)
            {
                // Alle acht Felder rundum.
                areas.Add(new[]
                {
                    new Cell(-1, -1), new Cell(-1, 0), new Cell(-1, 1), new Cell(0, -1),
                    new Cell(0, 1), new Cell(1, -1), new Cell(1, 0), new Cell(1, 1)
                });
            }
            if (reach != Reach.Mittel) return areas;

            // Die nächste der acht Richtungen zum Gegner, Grenze bei 22,5 Grad.
            int ax = Math.Abs(dx), az = Math.Abs(dz);
            var x = ax * 1000 > az * 414 ? Math.Sign(dx) : 0;
            var z = az * 1000 > ax * 414 ? Math.Sign(dz) : 0;
            if (x != 0 && z != 0)
            {
                // Schräg: das Quadrat mit dem Gegner in der Ecke gegenüber.
                areas.Add(new[] { new Cell(x, 0), new Cell(0, z), new Cell(x, z) });
                return areas;
            }
            // Gerade: vorn und dazu eine Seite nach Wahl.
            foreach (var side in new[] { 1, -1 })
            {
                var beside = new Cell(z * side, x * side);
                areas.Add(new[] { new Cell(x, z), beside, new Cell(x + beside.X, z + beside.Z) });
            }
            return areas;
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

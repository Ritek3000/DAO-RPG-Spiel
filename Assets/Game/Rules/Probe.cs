using System;
using System.Collections.Generic;

namespace DAO.Rules
{
    public interface IDice
    {
        int Roll(int sides);
    }

    public sealed class RandomDice : IDice
    {
        readonly Random random;
        public RandomDice() { random = new Random(); }
        public RandomDice(int seed) { random = new Random(seed); }
        public int Roll(int sides) => random.Next(1, sides + 1);
    }

    /// <summary>Liefert eine feste Würfelfolge, für Tests gegen die Beispiele aus dem Wiki.</summary>
    public sealed class FixedDice : IDice
    {
        readonly Queue<int> results;
        public FixedDice(params int[] values) { results = new Queue<int>(values); }
        public int Roll(int sides) => results.Dequeue();
    }

    public struct ProbeResult
    {
        public int Target;
        public int W20;
        public int Net;        // > 0 Vorteile, < 0 Nachteile
        public int BonusSum;
        public int MalusSum;
        public int[] MalusDice; // die einzelnen Nachteilswürfel, für schwarze Kampfwürfel
        public int Success;    // Erfolg = Zielwert - Würfel
        public bool Passed;

        public int Grade => Probe.Grade(Success);

        public override string ToString()
        {
            var text = $"Zielwert {Target}, W20 {W20}";
            if (Net < 0) text += $", Nachteil {-Net} ({MalusSum})";
            if (Net > 0) text += $", Vorteil {Net} ({BonusSum})";
            text += $": Erfolg {Success}";
            if (W20 == 1) text += " (Glück)";
            if (W20 == 20) text += " (Pech)";
            return text;
        }
    }

    /// <summary>Quelle: spielregeln/grundregeln/proben.md</summary>
    public static class Probe
    {
        public static ProbeResult Roll(IDice dice, int target, int net = 0)
        {
            var result = new ProbeResult { Target = target, Net = net, W20 = dice.Roll(20) };
            for (var i = 0; i < net; i++) result.BonusSum += dice.Roll(6);
            result.MalusDice = new int[Math.Max(0, -net)];
            for (var i = 0; i < result.MalusDice.Length; i++) result.MalusSum += result.MalusDice[i] = dice.Roll(6);
            result.Success = target - result.W20 - result.MalusSum + result.BonusSum;
            // 1 gelingt immer, 20 misslingt immer, Erfolg 0 gilt als knapper Erfolg.
            result.Passed = result.W20 == 1 || (result.W20 != 20 && result.Success >= 0);
            return result;
        }

        public static int Grade(int success) =>
            (int)Math.Round(success / 4.0, MidpointRounding.AwayFromZero);

        /// <summary>Exakte Erfolgswahrscheinlichkeit, für die Anzeige im Spiel.</summary>
        public static double Chance(int target, int net = 0)
        {
            var sums = new Dictionary<int, double> { { 0, 1.0 } };
            for (var i = 0; i < Math.Abs(net); i++)
            {
                var next = new Dictionary<int, double>();
                foreach (var pair in sums)
                    for (var face = 1; face <= 6; face++)
                    {
                        next.TryGetValue(pair.Key + face, out var p);
                        next[pair.Key + face] = p + pair.Value / 6.0;
                    }
                sums = next;
            }

            var sign = net >= 0 ? 1 : -1;
            var chance = 1.0 / 20.0; // die 1
            for (var w20 = 2; w20 <= 19; w20++)
                foreach (var pair in sums)
                    if (target - w20 + sign * pair.Key >= 0)
                        chance += pair.Value / 20.0;
            return chance;
        }
    }
}

using System;
using System.Collections.Generic;
using System.Linq;

namespace DAO.Rules
{
    public enum ReactionKind { Nichts, Parade, Ausweichen }

    public struct Reaction
    {
        public ReactionKind Kind;
        public CombatDice Dice;
        public static Reaction None => new Reaction { Kind = ReactionKind.Nichts };
    }

    public sealed class AttackPlan
    {
        public Combatant Attacker;
        public Combatant Target;
        public List<Cell> Path;        // erstes Element = jetziges Feld
        public int Meters;
        public int ReachPenalty;
        public int SpacePenalty;       // Platzbedarf, nur im Nahkampf

        // Nur im Fernkampf gesetzt
        public int Distance;
        public int Cover;
        public int SightPenalty;
        public int AimBonus;
        public int TargetMotion;       // +2 steht still, -1 läuft quer

        public int PostureModifier;    // Ziel hockt oder liegt: Nahkampf plus, Fernkampf minus

        public bool IsRanged => Attacker.Weapon.IsRanged;
        public int RangePenalty => IsRanged ? Distance / Math.Max(1, Attacker.Weapon.Range) : 0;
        public Cell From => Path[Path.Count - 1];
        public int RunPenalty => CombatRules.RunPenalty(Meters);
        /// <summary>Alle Nachteile, die am Standort hängen.</summary>
        public int PositionPenalty =>
            ReachPenalty + SpacePenalty + RunPenalty + Cover + RangePenalty - TargetMotion - PostureModifier;
        public int BaseDelay => Meters > 1
            ? Math.Max(CombatRules.MoveDelay, Attacker.Weapon.Delay)
            : Attacker.Weapon.Delay;
        public int SizeModifier => Target.SizeClass - Attacker.SizeClass;

        /// <summary>Alles am Ziel und an der Umgebung.</summary>
        int Situation => PostureModifier + (IsRanged
            ? CombatRules.RangedModifier(SizeModifier, Cover, Distance, Attacker.Weapon.Range,
                  TargetMotion, SightPenalty) + AimBonus
            : SizeModifier);

        public int Net(CombatDice dice) =>
            Situation
            - Attacker.Wounds.Total
            - Attacker.PenaltyDice
            - ReachPenalty
            - SpacePenalty
            - RunPenalty
            - dice.Disadvantage(Attacker.FreeDice);

        public int EndsAt(CombatDice dice) =>
            Attacker.Initiative + CombatRules.ReducedDelay(BaseDelay, dice.Yellow);

        /// <summary>Nach jedem Wurf muss die nächste Waffe gezogen werden.</summary>
        public int FollowUpDelay => Attacker.Weapon.Kind == RangedKind.Wurf ? Attacker.Weapon.DrawDelay : 0;

        /// <summary>
        /// So viele schwarze Würfel liegen in der Attacke-Probe, ihr Ergebnis zählt als Schaden.
        /// Freie (aus Weiß) oder durch Vorteile aufgehobene schwarze Würfel werden dort nicht
        /// gewürfelt, sie fallen erst beim Schaden.
        /// </summary>
        public int BlackInProbe(CombatDice dice)
        {
            var free = Math.Min(dice.FreeUsed(Attacker.FreeDice), dice.Black);
            return Math.Min(dice.Black - free, Math.Max(0, -Net(dice)));
        }
    }

    public sealed class AttackResult
    {
        public ProbeResult Attack;
        public ProbeResult? Defense;
        public ReactionKind Reaction;
        public int Damage;
        public int BlackDamage;        // Anteil der schwarzen Würfel am Schaden
        public int Wounds;
        public bool Hit;               // getroffen und nicht abgewehrt
    }

    public sealed partial class Battle
    {
        public readonly Grid Grid;
        /// <summary>Nachteil durch Licht und Wetter, wirkt bisher nur im Fernkampf.</summary>
        public int SightPenalty;
        public readonly List<Combatant> Units = new List<Combatant>();
        public readonly List<string> Log = new List<string>();
        readonly IDice dice;

        public Battle(Grid grid, IDice dice)
        {
            Grid = grid;
            this.dice = dice;
        }

        public void Start()
        {
            foreach (var unit in Units)
            {
                unit.Initiative = unit.FixedInitiativeTarget.HasValue
                    ? CombatRules.CreatureInitiative(unit.FixedInitiativeTarget.Value)
                    : CombatRules.RollInitiative(dice, unit.Perception, unit.InitiativeAdvantage);
                // Die INI der Gegner bleibt für den Spieler verdeckt.
                Log.Add(unit.Side == Side.Helden
                    ? $"{unit.Name} startet bei INI {unit.Initiative}."
                    : $"{unit.Name} macht sich kampfbereit.");
            }
        }

        /// <summary>Wer den niedrigsten INI hat, ist dran, bei Gleichstand der größere Vorteil.</summary>
        public IEnumerable<Combatant> Timeline() =>
            Units.Where(u => u.Able).OrderBy(u => u.Initiative).ThenByDescending(u => u.InitiativeAdvantage);

        public Combatant Active => Timeline().FirstOrDefault();

        public Side? Winner
        {
            get
            {
                if (!Units.Any(u => u.Side == Side.Gegner && u.Able)) return Side.Helden;
                if (!Units.Any(u => u.Side == Side.Helden && u.Able)) return Side.Gegner;
                return null;
            }
        }

        public Combatant UnitAt(Cell cell) => Units.FirstOrDefault(u => u.Able && u.Position.Equals(cell));

        /// <summary>
        /// Alle Wege eines Kämpfers. Durch Verbündete darf man hindurch, durch Gegner nicht. Wer hockt
        /// oder liegt, muss erst aufstehen.
        /// </summary>
        public Dictionary<Cell, PathNode> PathsFor(Combatant unit, int maxCost) =>
            Grid.Paths(unit.Position, unit.Posture == Posture.Stehen ? maxCost : 0, c =>
            {
                var other = UnitAt(c);
                return other != null && other.Side != unit.Side;
            });

        /// <summary>Felder, auf denen eine Bewegung enden darf.</summary>
        public Dictionary<Cell, PathNode> Reachable(Combatant unit)
        {
            var paths = PathsFor(unit, unit.Speed);
            return paths
                .Where(p => UnitAt(p.Key) == null || UnitAt(p.Key) == unit)
                .ToDictionary(p => p.Key, p => p.Value);
        }

        /// <summary>Der Weg zu einem erreichbaren Feld, erstes Element ist das jetzige.</summary>
        public List<Cell> Route(Combatant unit, Cell target) =>
            Grid.Trace(PathsFor(unit, unit.Speed), target);

        /// <summary>Meter bis zum Zielfeld einer kombinierten Bewegung, ohne Ziel 0.</summary>
        public int MetersTo(Combatant unit, Cell? to)
        {
            if (!to.HasValue || to.Value.Equals(unit.Position)) return 0;
            if (!Reachable(unit).TryGetValue(to.Value, out var node))
                throw new InvalidOperationException($"{unit.Name} kann {to.Value} nicht erreichen.");
            return node.Cost;
        }

        /// <summary>
        /// Der freie Schritt: 1 m nach der eigenen Abwehr, er kostet keine Zeit. Wer angreift, bewegt
        /// sich nur davor. Das Wiki (aktionen_reaktionen.md) erlaubt den Schritt noch nach der Attacke.
        /// </summary>
        public IEnumerable<Cell> StepCells(Combatant unit) =>
            PathsFor(unit, 1).Keys.Where(c => UnitAt(c) == null);

        public bool CanStep(Combatant unit) => unit.MayStep && unit.Able && StepCells(unit).Any();

        public void Step(Combatant unit, Cell target)
        {
            if (!CanStep(unit) || !StepCells(unit).Contains(target))
                throw new InvalidOperationException($"{unit.Name} kann keinen Schritt nach {target} machen.");
            unit.Position = target;
            unit.MayStep = false;
            Log.Add($"{unit.Name} macht einen Schritt.");
        }

        /// <summary>Mit der nächsten Handlung verfällt ein nicht genutzter Schritt.</summary>
        void ForgetSteps()
        {
            foreach (var unit in Units) unit.MayStep = false;
        }

        public void Move(Combatant unit, Cell target)
        {
            if (target.Equals(unit.Position) || !Reachable(unit).ContainsKey(target))
                throw new InvalidOperationException($"{unit.Name} kann {target} nicht erreichen.");
            ForgetSteps();
            unit.LastMove = target - unit.Position;
            unit.Position = target;
            unit.Initiative += CombatRules.MoveDelay;
            unit.FreeDice = 0; // gilt nur für die direkt folgende Aktion
            Log.Add($"{unit.Name} bewegt sich (VZ {CombatRules.MoveDelay}).");
        }

        /// <summary>Sich sammeln: Nachteile aus misslungenen Aktionen abschütteln.</summary>
        public void Collect(Combatant unit)
        {
            ForgetSteps();
            var probe = Probe.Roll(dice, unit.Perception, unit.InitiativeAdvantage - unit.Wounds.Total);
            if (probe.Passed) unit.PenaltyDice = 0;
            unit.FreeDice = 0;
            unit.LastMove = default;
            unit.Initiative += CombatRules.CollectDelay;
            Log.Add($"{unit.Name} sammelt sich: {(probe.Passed ? "gelungen" : "misslungen")}.");
        }

        /// <summary>
        /// Angriff in diesem Zug, auch mit Bewegung davor (kombinierte Bewegung). Mit Zielfeld wird
        /// von dort angegriffen. Ohne sucht der Nahkampf das Feld mit den wenigsten Nachteilen, der
        /// Fernkampf bleibt stehen und läuft nur, wenn es von hier nicht geht. Null, wenn keines geht.
        /// </summary>
        public AttackPlan PlanAttack(Combatant attacker, Combatant target, Cell? from = null)
        {
            if (!target.Able || target.Side == attacker.Side || !attacker.Ready) return null;
            // Alle Wege, weil ein Weg durch Verbündete hindurchführen darf.
            var paths = PathsFor(attacker, attacker.Speed);
            if (!from.HasValue && attacker.Weapon.IsRanged)
            {
                var standing = PlanFrom(attacker, target, attacker.Position, paths);
                if (standing != null) return standing;
            }

            AttackPlan best = null;
            var bestScore = int.MaxValue;
            foreach (var pair in paths)
            {
                if (from.HasValue && !pair.Key.Equals(from.Value)) continue;
                var occupant = UnitAt(pair.Key);
                if (occupant != null && occupant != attacker) continue;

                var plan = PlanFrom(attacker, target, pair.Key, paths);
                if (plan == null) continue;
                var score = plan.PositionPenalty * 10000 + pair.Value.Cost * 100 + pair.Value.Diagonals;
                if (score >= bestScore) continue;
                bestScore = score;
                best = plan;
            }
            return best;
        }

        AttackPlan PlanFrom(Combatant attacker, Combatant target, Cell cell, Dictionary<Cell, PathNode> paths)
        {
            var distance = cell.DistanceTo(target.Position);
            var plan = new AttackPlan { Attacker = attacker, Target = target, Meters = paths[cell].Cost };
            plan.PostureModifier = CombatRules.PostureModifier(target.Posture, attacker.Weapon.IsRanged, distance);
            if (attacker.Weapon.IsRanged)
            {
                var cover = Grid.Cover(cell, target.Position);
                if (!cover.HasValue) return null;
                plan.Distance = distance;
                plan.Cover = cover.Value;
                plan.SightPenalty = SightPenalty;
                plan.AimBonus = attacker.Aimed ? 1 : 0;
                plan.TargetMotion = CombatRules.TargetMotion(
                    Engaged(target, attacker, cell), target.LastMove, target.Position - cell);
            }
            else
            {
                var penalty = CombatRules.ReachPenalty(attacker.SizeClass, attacker.Weapon.Reach, distance);
                if (!penalty.HasValue || !Grid.CanStrike(cell, target.Position)) return null;
                plan.ReachPenalty = penalty.Value;
                plan.SpacePenalty = SpacePenalty(attacker, cell, target, target.Position);
            }
            plan.Path = Grid.Trace(paths, cell);
            return plan;
        }

        /// <summary>
        /// Steckt der Kämpfer im Nahkampf: Er erreicht mit seiner Waffe einen Gegner oder wird von einem
        /// erreicht. Der Schütze zählt dort, wo er schießt.
        /// </summary>
        bool Engaged(Combatant unit, Combatant shooter, Cell shooterAt)
        {
            bool Reaches(Combatant fighter, Cell from, Cell to) =>
                CombatRules.ReachPenalty(fighter.SizeClass, fighter.Weapon.Reach, from.DistanceTo(to)).HasValue &&
                Grid.CanStrike(from, to);
            return Units.Any(other =>
            {
                if (!other.Able || other.Side == unit.Side) return false;
                var at = other == shooter ? shooterAt : other.Position;
                return Reaches(other, at, unit.Position) || Reaches(unit, unit.Position, at);
            });
        }

        /// <summary>
        /// Platzbedarf: 1, wenn die Waffe auf diesem Feld nicht genug Raum hat, sonst 0. Es stören
        /// Mauern, Kisten, hohe Stufen und jede Figur, die nicht am Boden liegt, außer dem Gegenüber. Mehrere
        /// Hindernisse zählen nur einmal. Gilt für Attacke und Parade, nicht für das Ausweichen.
        /// </summary>
        public int SpacePenalty(Combatant fighter, Cell at, Combatant opponent, Cell opponentAt)
        {
            var areas = CombatRules.SpaceAreas(fighter.Weapon.Reach, opponentAt.X - at.X, opponentAt.Z - at.Z);
            bool Obstructed(Cell offset)
            {
                var cell = new Cell(at.X + offset.X, at.Z + offset.Z);
                if (cell.Equals(opponentAt)) return false;
                if (Grid.Obstructs(at, cell)) return true;
                var other = UnitAt(cell);
                // Wer zwei Ebenen tiefer steht, ist der Waffe nicht im Weg.
                return other != null && other != fighter && other != opponent &&
                       other.Posture != Posture.Liegen && Grid.Height(at) - Grid.Height(cell) < 2;
            }
            return areas.Count > 0 && areas.All(area => area.Any(Obstructed)) ? 1 : 0;
        }

        public bool CanReact(AttackPlan plan, CombatDice attackDice) =>
            plan.Target.Able && CombatRules.ReactsInTime(plan.Target.Initiative, plan.EndsAt(attackDice));

        /// <summary>Fernkampf lässt sich nicht parieren.</summary>
        public bool CanDefend(AttackPlan plan, ReactionKind kind)
        {
            if (kind == ReactionKind.Parade) return !plan.IsRanged && plan.Target.CanParry;
            return kind != ReactionKind.Ausweichen || plan.Target.CanDodge;
        }

        public int DefenseTarget(AttackPlan plan, ReactionKind kind)
        {
            if (kind != ReactionKind.Ausweichen) return plan.Target.ParryValue;
            return plan.IsRanged ? plan.Target.RangedDodgeValue : plan.Target.DodgeValue;
        }

        /// <summary>Nachteile der Verteidigung ohne die blauen Würfel des Angreifers (die sind verdeckt).</summary>
        public int DefenseNet(AttackPlan plan, Reaction reaction)
        {
            var defender = plan.Target;
            var net = -defender.Wounds.Total - defender.PenaltyDice - reaction.Dice.Disadvantage(defender.FreeDice);
            if (reaction.Kind == ReactionKind.Parade)
                return net
                    - CombatRules.Crowding(defender.SizeClass, defender.Weapon.Reach,
                        plan.From.DistanceTo(defender.Position))
                    - SpacePenalty(defender, defender.Position, plan.Attacker, plan.From);

            // Je weiter der Schütze entfernt ist, desto leichter das Ausweichen.
            if (plan.IsRanged)
                net += plan.RangePenalty - CombatRules.RangedDodgePenalty(plan.Attacker.Weapon.Kind);
            // Kein Platz zum Ausweichen. Das Startfeld des Angreifers wird frei, sein Zielfeld nicht.
            if (!Grid.Neighbours(defender.Position).Any(c =>
                    !c.Equals(plan.From) && (UnitAt(c) == null || UnitAt(c) == plan.Attacker)))
                net -= 2;
            return net;
        }

        /// <summary>Würfe und Werte der Gegner kommen nicht ins Protokoll, nur was man sieht.</summary>
        static bool Hidden(Combatant unit) => unit.Side == Side.Gegner;

        public AttackResult Resolve(AttackPlan plan, CombatDice attackDice, Reaction reaction)
        {
            var attacker = plan.Attacker;
            var defender = plan.Target;
            if (reaction.Kind != ReactionKind.Nichts && !CanReact(plan, attackDice)) reaction = Reaction.None;
            if (!CanDefend(plan, reaction.Kind)) reaction = Reaction.None;

            ForgetSteps();
            // Wer angreift, bewegt sich nur davor, wer abwehrt, nur danach.
            defender.MayStep = reaction.Kind != ReactionKind.Nichts;

            var result = new AttackResult { Reaction = reaction.Kind };
            result.Attack = Probe.Roll(dice, attacker.AttackValue, plan.Net(attackDice));
            var blackInProbe = plan.BlackInProbe(attackDice); // vor dem Verbrauch der freien Würfel
            var defenseNet = reaction.Kind == ReactionKind.Nichts ? 0 : DefenseNet(plan, reaction);

            attacker.LastMove = plan.From - attacker.Position;
            attacker.Position = plan.From;
            attacker.PenaltyDice = 0;
            attacker.FreeDice = 0;
            var hit = result.Attack.Passed;
            attacker.Initiative += (hit
                ? CombatRules.ReducedDelay(plan.BaseDelay, attackDice.Yellow)
                : plan.BaseDelay) + plan.FollowUpDelay;
            if (plan.IsRanged)
            {
                attacker.Loaded = false;
                attacker.Aimed = false;
            }
            var verb = !plan.IsRanged ? "attackiert"
                : attacker.Weapon.Kind == RangedKind.Wurf ? "wirft auf" : "schießt auf";
            var rolls = Hidden(attacker) ? "" : $" {result.Attack}.";
            Log.Add($"{attacker.Name} {verb} {defender.Name}.{rolls}");

            if (hit) attacker.FreeDice = attackDice.White;
            else attacker.PenaltyDice = attackDice.Total;

            if (reaction.Kind != ReactionKind.Nichts)
            {
                defender.Aimed = false; // eine eigene Reaktion unterbricht das Zielen
                var delay = reaction.Kind == ReactionKind.Ausweichen ? CombatRules.DodgeDelay : defender.Weapon.Delay;
                var defended = false;
                // Die Reaktion ist angesagt und kostet Zeit, gewürfelt wird nur bei einem Treffer.
                if (hit)
                {
                    var probe = Probe.Roll(dice, DefenseTarget(plan, reaction.Kind), defenseNet - attackDice.Blue);
                    result.Defense = probe;
                    defender.PenaltyDice = 0;
                    defender.FreeDice = 0;
                    defended = probe.Passed;
                    Log.Add(Hidden(defender)
                        ? $"{defender.Name}: {reaction.Kind} {(defended ? "gelungen" : "misslungen")}."
                        : $"{defender.Name}: {reaction.Kind}. {probe}.");
                    if (defended)
                    {
                        delay = CombatRules.ReducedDelay(delay, reaction.Dice.Yellow);
                        defender.FreeDice = reaction.Dice.White;
                        attacker.PenaltyDice += reaction.Dice.Orange;
                    }
                    else
                    {
                        defender.PenaltyDice = reaction.Dice.Total;
                    }
                    // Orange wirkt nur, wenn der Gegner reagiert.
                    defender.PenaltyDice += attackDice.Orange;
                }
                defender.Initiative += delay;
                if (defended)
                {
                    Log.Add($"{defender.Name} wehrt den Angriff ab.");
                    return result;
                }
            }

            if (!hit)
            {
                Log.Add($"{attacker.Name} verfehlt.");
                return result;
            }

            result.Hit = true;
            for (var i = 0; i < attacker.Weapon.DiceCount; i++) result.Damage += dice.Roll(attacker.Weapon.DiceSides);
            // Schwarze Würfel: das Ergebnis aus der Attacke-Probe übernehmen.
            for (var i = 0; i < blackInProbe; i++) result.BlackDamage += result.Attack.MalusDice[i];
            for (var i = blackInProbe; i < attackDice.Black; i++) result.BlackDamage += dice.Roll(6);
            result.Damage += result.BlackDamage + attacker.Weapon.DamageBonus;
            result.Wounds = CombatRules.WoundCount(result.Damage, defender.Protection, defender.BodyStrength);
            defender.Wounds.AddInjuries(Area.Koerper, result.Wounds);
            if (result.Damage > defender.Protection) defender.Aimed = false;

            var black = attackDice.Black > 0 ? $" (davon {result.BlackDamage} durch schwarze Würfel)" : "";
            // Angreifer und Ziel stehen immer auf verschiedenen Seiten: Gegner zeigen nicht, was sie
            // würfeln, und auch nicht, was Rüstung und Wunden aus dem Schaden der Helden machen.
            Log.Add(Hidden(attacker)
                ? $"{attacker.Name} trifft: {result.Wounds} Wunde(n) bei {defender.Name}."
                : $"{attacker.Name} trifft {defender.Name}: {result.Damage} Schaden{black}.");
            if (!defender.Able)
                Log.Add(defender.Wounds.Exitus ? $"{defender.Name} ist tot." : $"{defender.Name} ist handlungsunfähig.");
            return result;
        }
    }
}

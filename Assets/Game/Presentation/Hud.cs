using System;
using System.Collections.Generic;
using System.Linq;
using DAO.Rules;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static DAO.Game.UiKit;

namespace DAO.Game
{
    /// <summary>Die Oberfläche: Zeitstrahl, Werte, Protokoll, Angriffs- und Reaktionsdialog.</summary>
    sealed class Hud
    {
        const int MaxDice = 4;

        static readonly Color BlueDie = Palette.Hex("#4C7FC0");
        static readonly Color BlackDie = Palette.Hex("#0C0C0C");
        static readonly Color YellowDie = Palette.Hex("#D9B93A");
        static readonly Color WhiteDie = Palette.Hex("#EDEAE2");
        static readonly Color OrangeDie = Palette.Hex("#D8762F");

        readonly Transform canvas;
        readonly RectTransform timeline, cardBox, actions, dialog;
        readonly TextMeshProUGUI banner, card, log, hint;

        public Hud(Transform parent)
        {
            var root = new GameObject("Oberflaeche", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            root.transform.SetParent(parent, false);
            root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvas = root.transform;

            var title = Label(canvas,
                "<b>Hinterhalt an der Landstraße</b>\n<size=70%><color=#A89C88>WASD schwenken · Q/E drehen · Mausrad zoomen</color></size>",
                25, Palette.Text);
            Place(title.rectTransform, new Vector2(0, 1), new Vector2(20, -18), new Vector2(480, 80));

            timeline = Node("Zeitstrahl", canvas);
            Place(timeline, new Vector2(0.5f, 1), new Vector2(0, -16), new Vector2(920, 68));
            Row(timeline, 8);

            banner = Label(canvas, "", 28, Palette.Accent, TextAlignmentOptions.Top);
            banner.fontStyle = FontStyles.Bold;
            Place(banner.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -94), new Vector2(760, 40));

            cardBox = Box("Werte", canvas, Palette.Panel);
            Place(cardBox, Vector2.zero, new Vector2(20, 20), new Vector2(430, 100));
            Column(cardBox, 16, 4);
            card = Label(cardBox, "", 19, Palette.Text);

            var logBox = Box("Protokoll", canvas, Palette.Panel);
            Place(logBox, new Vector2(1, 0), new Vector2(-20, 20), new Vector2(500, 230));
            logBox.gameObject.AddComponent<RectMask2D>();
            log = Label(logBox, "", 16, Palette.Muted, TextAlignmentOptions.BottomLeft);
            Fill(log.rectTransform, 12);

            actions = Box("Aktionen", canvas, Palette.Panel);
            Place(actions, new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(620, 100));
            Column(actions, 14, 8);
            hint = Label(actions, "", 19, Palette.Text, TextAlignmentOptions.Center);
            actions.gameObject.SetActive(false);

            dialog = Box("Dialog", canvas, Palette.Panel);
            Place(dialog, new Vector2(1, 1), new Vector2(-20, -100), new Vector2(470, 100));
            Column(dialog, 18, 8);
            dialog.gameObject.SetActive(false);
        }

        /// <summary>
        /// Links die Helden in Reihenfolge ihrer INI, rechts die Gegner in fester Reihenfolge:
        /// Ihre INI ist verdeckt, auch die Position der Kacheln darf sie nicht verraten.
        /// </summary>
        public void ShowTimeline(Battle battle, Combatant active)
        {
            Empty(timeline);
            foreach (var unit in battle.Timeline().Where(u => u.Side == Side.Helden))
                Chip(unit, unit == active, Palette.Hero);
            Size(Node("Trenner", timeline), 24, 66);
            foreach (var unit in battle.Units.Where(u => u.Able && u.Side == Side.Gegner))
                Chip(unit, unit == active, Palette.Enemy);
        }

        void Chip(Combatant unit, bool isActive, Color side)
        {
            var chip = Box(unit.Name, timeline, isActive ? Palette.Accent : Color.Lerp(side, Color.black, 0.4f), false);
            Size(chip, 165, 66);
            var text = Label(chip, $"{unit.Name}\n<b>{Initiative(unit)}</b>", 19,
                isActive ? Palette.Background : Palette.Text, TextAlignmentOptions.Center);
            Fill(text.rectTransform, 4);
        }

        static string Initiative(Combatant unit) =>
            unit.Side == Side.Helden ? $"INI {unit.Initiative}" : "INI ?";

        public void ShowBanner(string text) => banner.text = text;

        public void ShowLog(IList<string> lines) =>
            log.text = string.Join("\n", lines.Skip(Math.Max(0, lines.Count - 14)));

        public void ShowCard(Combatant unit)
        {
            cardBox.gameObject.SetActive(unit != null);
            if (unit == null) return;

            var lines = new List<string> { $"<b><size=125%>{unit.Name}</size></b>" };
            if (unit.Side == Side.Helden)
            {
                var weapon = unit.Weapon;
                var line = $"{weapon.Name}: {weapon.DamageText} Schaden, VZ {weapon.Delay}";
                if (weapon.IsRanged)
                {
                    line += weapon.NeedsLoading ? $", laden {weapon.LoadDelay}" : $", ziehen {weapon.DrawDelay}";
                    lines.Add(line);
                    lines.Add($"fern ({weapon.Range} m) · Fernkampf {unit.AttackValue}");
                    lines.Add($"Ausweichen {unit.DodgeValue}, gegen Fernkampf {unit.RangedDodgeValue}");
                    var state = !weapon.NeedsLoading ? "" : unit.Loaded ? "Geladen" : "<color=#E2654B>Nicht geladen</color>";
                    if (unit.Aimed) state += (state.Length > 0 ? " · " : "") + "<color=#E0A84A>Gezielt (Vorteil 1)</color>";
                    if (state.Length > 0) lines.Add(state);
                }
                else
                {
                    lines.Add(line);
                    lines.Add($"Attacke {unit.AttackValue}" + (unit.CanParry ? $" · Parade {unit.ParryValue}" : "") +
                              (unit.CanDodge ? $" · Ausweichen {unit.DodgeValue}" : ""));
                }
                if (unit.Reserve != null) lines.Add($"<color=#A89C88>Zweite Waffe: {unit.Reserve.Name}</color>");
                lines.Add($"Schutz {unit.Protection} · Körperkraft {unit.BodyStrength} · GS {unit.Speed} m");
                lines.Add($"{Initiative(unit)} · Wunden <b>{unit.Wounds.Total}</b> von 5");
                if (unit.PenaltyDice > 0) lines.Add($"<color=#E2654B>Nachteile auf die nächste Probe: {unit.PenaltyDice}</color>");
                if (unit.FreeDice > 0) lines.Add($"<color=#E0A84A>Freie Kampfwürfel: {unit.FreeDice}</color>");
            }
            // Von Gegnern erfährt der Spieler keine Werte.
            else lines.Add("<color=#A89C88>Werte unbekannt</color>");

            // Die Haltung sieht jeder.
            if (unit.Able && unit.Posture == Posture.Hocke) lines.Add("In der Hocke");
            if (unit.Able && unit.Posture == Posture.Liegen) lines.Add("Liegt am Boden");

            if (!unit.Able) lines.Add(unit.Wounds.Exitus ? "Tot" : "Handlungsunfähig");
            card.text = string.Join("\n", lines);
        }

        /// <summary>
        /// Die Handlungen, die außer Bewegen und Angreifen gerade möglich sind, "side" nebeneinander
        /// in einer Zeile.
        /// </summary>
        public void ShowActions(IList<(string label, Action run)> options,
            IList<(string label, Action run)> side = null)
        {
            // Alles außer dem Hinweistext neu aufbauen.
            foreach (Transform child in actions)
            {
                if (child == hint.transform) continue;
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
            foreach (var option in options)
            {
                var run = option.run;
                MakeButton(actions, option.label, () => run(), 40, 18);
            }
            if (side != null && side.Count > 0)
            {
                var row = Node("Zeile", actions);
                Row(row, 8).childForceExpandWidth = true;
                foreach (var option in side)
                {
                    var run = option.run;
                    MakeButton(row, option.label, () => run(), 40, 18);
                }
            }
            actions.gameObject.SetActive(true);
        }

        public void ShowHint(string text) => hint.text = text;

        public void HideActions() => actions.gameObject.SetActive(false);

        public void CloseDialog() => dialog.gameObject.SetActive(false);

        public void ShowAttack(AttackPlan plan, Action<CombatDice> confirm, Action cancel)
        {
            var attacker = plan.Attacker;
            var thrown = attacker.Weapon.Kind == RangedKind.Wurf;
            OpenDialog($"{attacker.Name} {Verb(plan)} {plan.Target.Name}");
            var dice = new CombatDice();
            TextMeshProUGUI summary = null;

            void Refresh()
            {
                var net = plan.Net(dice);
                var reasons = new List<string>();
                if (plan.SizeModifier != 0) reasons.Add($"Größe {plan.SizeModifier:+0;-0}");
                if (plan.TargetMotion > 0) reasons.Add($"Ziel steht still +{plan.TargetMotion}");
                if (plan.TargetMotion < 0) reasons.Add($"Ziel läuft quer {plan.TargetMotion}");
                if (plan.PostureModifier != 0)
                    reasons.Add($"Ziel {(plan.Target.Posture == Posture.Liegen ? "liegt" : "hockt")} {plan.PostureModifier:+0;-0}");
                if (plan.Cover > 0) reasons.Add($"Deckung -{plan.Cover}");
                if (plan.RangePenalty > 0) reasons.Add($"{plan.Distance} m weit -{plan.RangePenalty}");
                if (plan.SightPenalty > 0) reasons.Add($"Licht -{plan.SightPenalty}");
                if (plan.AimBonus > 0) reasons.Add($"Gezielt +{plan.AimBonus}");
                if (attacker.Wounds.Total > 0) reasons.Add($"Wunden -{attacker.Wounds.Total}");
                if (attacker.PenaltyDice > 0) reasons.Add($"Fehlschlag zuvor -{attacker.PenaltyDice}");
                if (plan.ReachPenalty > 0) reasons.Add($"Reichweite -{plan.ReachPenalty}");
                if (plan.SpacePenalty > 0) reasons.Add($"Wenig Platz -{plan.SpacePenalty}");
                if (plan.RunPenalty > 0) reasons.Add($"Anlauf -{plan.RunPenalty}");
                var fromDice = dice.Disadvantage(attacker.FreeDice);
                if (fromDice > 0) reasons.Add($"Kampfwürfel -{fromDice}");

                var text = $"Zielwert {attacker.AttackValue}, {Modifier(net)}";
                if (reasons.Count > 0) text += $"\n<color=#A89C88><size=85%>{string.Join(", ", reasons)}</size></color>";
                text += $"\nTrefferchance <b>{Percent(Probe.Chance(attacker.AttackValue, net))}</b>";
                text += $"\nVZ {CombatRules.ReducedDelay(plan.BaseDelay, dice.Yellow)}, fertig bei INI {plan.EndsAt(dice)}";
                if (plan.FollowUpDelay > 0) text += $", danach +{plan.FollowUpDelay} zum Ziehen";
                text += $"\nSchaden {attacker.Weapon.DamageText}" + (dice.Black > 0 ? $" + {dice.Black}W6" : "");
                var inProbe = plan.BlackInProbe(dice);
                if (dice.Black > 0)
                {
                    var source = inProbe == dice.Black ? "Wurf aus der Attacke"
                        : inProbe == 0 ? "neu beim Schaden gewürfelt"
                        : $"{inProbe}W6 aus der Attacke, {dice.Black - inProbe}W6 neu";
                    text += $"\n<color=#A89C88><size=85%>Schwarz: {source}</size></color>";
                }
                if (plan.Meters > 0) text += $"\nLäuft vorher {plan.Meters} m";
                // Ob das Ziel noch reagieren kann, hängt an seiner verdeckten INI.
                summary.text = text;
            }

            Note("Kampfwürfel: jeder ist ein Nachteil (W6) auf die Probe." +
                 (attacker.FreeDice > 0 ? $" Davon frei: {attacker.FreeDice} (nicht für Weiß)." : ""));
            DiceRow(BlueDie, "Blau: Abwehr erschweren", () => dice.Blue, v => dice.Blue = v, MaxDice, Refresh);
            DiceRow(BlackDie, "Schwarz: Wurf als Schaden", () => dice.Black, v => dice.Black = v, MaxDice, Refresh);
            DiceRow(YellowDie, "Gelb: VZ -1", () => dice.Yellow, v => dice.Yellow = v,
                plan.BaseDelay - CombatRules.ReducedDelay(plan.BaseDelay, 99), Refresh);
            DiceRow(WhiteDie, "Weiß: freier Würfel danach", () => dice.White, v => dice.White = v, MaxDice, Refresh);
            DiceRow(OrangeDie, "Orange: stört seine Abwehr", () => dice.Orange, v => dice.Orange = v, MaxDice, Refresh);

            summary = Label(dialog, "", 19, Palette.Text);
            MakeButton(dialog, !plan.IsRanged ? "Attacke!" : thrown ? "Werfen!" : "Schuss!", () => confirm(dice), 54, 25);
            MakeButton(dialog, "Abbrechen (Esc)", () => cancel(), 40, 18);
            Refresh();
        }

        /// <summary>
        /// Laden, Zielen und Waffe wechseln mit gelben Würfeln. Beim Zielen wird immer gewürfelt,
        /// sonst dient die Probe allein dem Tempo.
        /// </summary>
        public void ShowHandling(Combatant unit, string heading, string verb, int target, int delay, bool aiming,
            int meters, Action<int> confirm, Action cancel)
        {
            OpenDialog(heading);
            var yellow = 0;
            TextMeshProUGUI summary = null;

            string Time(int vz) => $"VZ {vz}, fertig bei INI {unit.Initiative + vz}";

            void Refresh()
            {
                if (!aiming && yellow == 0)
                {
                    summary.text = $"Keine Probe nötig\n{Time(delay)}";
                    return;
                }
                var net = Battle.HandlingNet(unit, yellow, meters);
                var fast = CombatRules.ReducedDelay(delay, yellow);
                var run = CombatRules.RunPenalty(meters);
                var text = $"Zielwert {target}, {Modifier(net)}";
                if (run > 0) text += $"\n<color=#A89C88><size=85%>Anlauf -{run}</size></color>";
                text += $"\nChance <b>{Percent(Probe.Chance(target, net))}</b>";
                text += $"\nGelingt: {(aiming ? "Vorteil 1, " : "")}{Time(fast)}";
                text += $"\nMisslingt: {(aiming ? "kein Vorteil, " : "")}{Time(delay)}";
                if (yellow > 0)
                    text += $"\n<color=#A89C88><size=85%>Dann zählen {yellow} Würfel als Nachteil auf die nächste Handlung.</size></color>";
                summary.text = text;
            }

            Note(aiming
                ? "Gelingt die Probe, gibt es Vorteil 1 auf den nächsten Schuss."
                : "Das gelingt immer. Würfeln muss nur, wer schneller sein will.");
            if (meters > 0) Note($"Dabei {meters} m laufen: Es gilt die höhere VZ, mindestens {CombatRules.MoveDelay}.");
            if (unit.FreeDice > 0) Note($"Freie Kampfwürfel: {unit.FreeDice}");
            DiceRow(YellowDie, "Gelb: VZ -1", () => yellow, v => yellow = v,
                delay - CombatRules.ReducedDelay(delay, 99), Refresh);
            summary = Label(dialog, "", 19, Palette.Text);
            MakeButton(dialog, verb, () => confirm(yellow), 54, 25);
            MakeButton(dialog, "Abbrechen (Esc)", () => cancel(), 40, 18);
            Refresh();
        }

        public void ShowReaction(Battle battle, AttackPlan plan, Action<Reaction> done)
        {
            var defender = plan.Target;
            OpenDialog($"{plan.Attacker.Name} {Verb(plan)} {defender.Name}!");
            var dice = new CombatDice();
            Button parry = null, dodge = null;
            var canParry = battle.CanDefend(plan, ReactionKind.Parade);

            void Describe(Button button, ReactionKind kind, int delay)
            {
                var net = battle.DefenseNet(plan, new Reaction { Kind = kind, Dice = dice });
                var chance = Probe.Chance(battle.DefenseTarget(plan, kind), net);
                var after = defender.Initiative + CombatRules.ReducedDelay(delay, dice.Yellow);
                button.GetComponentInChildren<TextMeshProUGUI>().text =
                    $"{kind}: {Percent(chance)} · danach INI {after}";
            }

            void Refresh()
            {
                if (canParry) Describe(parry, ReactionKind.Parade, defender.Weapon.Delay);
                Describe(dodge, ReactionKind.Ausweichen, CombatRules.DodgeDelay);
            }

            void Answer(ReactionKind kind) => done(new Reaction { Kind = kind, Dice = dice });

            Note($"{defender.Name} steht bei INI {defender.Initiative}. Reagieren kostet Zeit auf dem Zeitstrahl." +
                 (defender.Posture == Posture.Stehen ? " Nach der Abwehr darfst du 1 m gehen." : ""));
            if (canParry && battle.SpacePenalty(defender, defender.Position, plan.Attacker, plan.From) > 0)
                Note("Wenig Platz für deine Waffe: Nachteil 1 auf die Parade.");
            var longest = canParry ? Math.Max(defender.Weapon.Delay, CombatRules.DodgeDelay) : CombatRules.DodgeDelay;
            DiceRow(YellowDie, "Gelb: VZ -1", () => dice.Yellow, v => dice.Yellow = v,
                longest - CombatRules.ReducedDelay(longest, 99), Refresh);
            DiceRow(WhiteDie, "Weiß: freier Würfel danach", () => dice.White, v => dice.White = v, MaxDice, Refresh);
            DiceRow(OrangeDie, "Orange: stört den Angreifer", () => dice.Orange, v => dice.Orange = v, MaxDice, Refresh);

            parry = MakeButton(dialog, plan.IsRanged ? "Parade: nicht gegen Fernkampf" : "Parade: nicht mit dieser Waffe",
                () => Answer(ReactionKind.Parade), 52);
            parry.interactable = canParry;
            dodge = MakeButton(dialog, "", () => Answer(ReactionKind.Ausweichen), 52);
            dodge.interactable = defender.CanDodge;
            MakeButton(dialog, $"Nichts tun · bleibt bei INI {defender.Initiative}", () => done(Reaction.None), 40, 18);
            Note("Chancen ohne die verdeckten blauen Würfel des Angreifers.");
            Refresh();
        }

        public void ShowEnd(Side winner, Action restart)
        {
            CloseDialog();
            HideActions();
            var shade = Box("Ende", canvas, new Color(0, 0, 0, 0.55f));
            Fill(shade);
            var panel = Box("Tafel", shade, Palette.Panel);
            Place(panel, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560, 100));
            Column(panel, 30, 18);
            var won = winner == Side.Helden;
            Label(panel, won ? "<b>Sieg!</b>" : "<b>Niederlage</b>", 56,
                won ? Palette.Accent : Palette.Danger, TextAlignmentOptions.Center);
            Label(panel, won ? "Die Straße ist wieder frei." : "Die Wegelagerer behalten die Straße.", 22,
                Palette.Text, TextAlignmentOptions.Center);
            MakeButton(panel, "Noch einmal", () => restart(), 56, 26);
        }

        static string Verb(AttackPlan plan) =>
            !plan.IsRanged ? "attackiert"
            : plan.Attacker.Weapon.Kind == RangedKind.Wurf ? "wirft auf" : "schießt auf";

        void OpenDialog(string heading)
        {
            Empty(dialog);
            dialog.gameObject.SetActive(true);
            var label = Label(dialog, heading, 24, Palette.Accent);
            label.fontStyle = FontStyles.Bold;
        }

        void Note(string text) => Label(dialog, text, 16, Palette.Muted);

        void DiceRow(Color color, string text, Func<int> get, Action<int> set, int max, Action changed)
        {
            var row = Node("Wuerfel", dialog);
            Row(row, 8);
            Size(row, -1, 36);
            Size(Box("Farbe", row, color, false), 22, 22);
            var name = Label(row, text, 18, Palette.Text, TextAlignmentOptions.MidlineLeft);
            Size(name, 260, 36, 1);

            TextMeshProUGUI count = null;
            void Change(int by)
            {
                set(Mathf.Clamp(get() + by, 0, max));
                count.text = get().ToString();
                changed();
            }

            Size(MakeButton(row, "-", () => Change(-1), 36, 24), 40, 36);
            count = Label(row, "0", 21, Palette.Text, TextAlignmentOptions.Center);
            Size(count, 30, 36);
            Size(MakeButton(row, "+", () => Change(1), 36, 24), 40, 36);
        }

        static string Percent(double chance) => $"{Mathf.RoundToInt((float)chance * 100)} %";

        static string Modifier(int net) =>
            net == 0 ? "ohne Vor- oder Nachteil" : net < 0 ? $"Nachteil {-net}" : $"Vorteil {net}";

        static void Empty(Transform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.SetActive(false);
                UnityEngine.Object.Destroy(child.gameObject);
            }
        }
    }
}

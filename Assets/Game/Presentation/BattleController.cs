using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using DAO.Rules;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;

namespace DAO.Game
{
    /// <summary>
    /// Führt den Kampf vor: wer auf dem Zeitstrahl vorne liegt, handelt.
    /// Gerechnet wird ausschließlich in DAO.Rules.
    /// </summary>
    public sealed class BattleController : MonoBehaviour
    {
        [Tooltip("0 = jedes Mal neu würfeln")]
        [SerializeField] int seed;
        [SerializeField] float enemyPause = 0.7f;

        readonly Dictionary<Combatant, UnitView> views = new Dictionary<Combatant, UnitView>();
        Camera view;
        TacticsCamera rig;
        Sfx sfx;
        GameObject world;
        Battle battle;
        BoardView board;
        Hud hud;

        // Eingabe des Spielers
        Combatant waitingFor;              // gesetzt, solange auf eine Wahl gewartet wird
        Func<IEnumerator> chosen;          // die gewählte Handlung
        Dictionary<Cell, PathNode> reachable;
        bool dialogOpen;
        Cell? planned;                     // gewähltes Zielfeld vor Angriff, Handlung oder reinem Laufen
        object hovered;

        // Freier Schritt eines Helden nach der Abwehr
        Combatant stepping;                // gesetzt, solange auf den Schritt gewartet wird
        Cell? stepTo;                      // gewähltes Feld, leer: stehen bleiben
        bool stepDone;

        void Start()
        {
            Application.runInBackground = true;
            view = Camera.main;
            rig = view.GetComponent<TacticsCamera>();
            sfx = new Sfx(gameObject.AddComponent<AudioSource>());
            SetAtmosphere();
            EnsureEventSystem();
            NewBattle();
        }

        void NewBattle()
        {
            StopAllCoroutines();
            if (world != null) Destroy(world);
            views.Clear();
            waitingFor = null;
            chosen = null;
            dialogOpen = false;
            hovered = null;
            stepping = null;

            world = new GameObject("Welt");
            world.transform.SetParent(transform, false);
            battle = Encounters.Ambush(seed == 0 ? new RandomDice() : new RandomDice(seed));
            board = new BoardView(battle.Grid, world.transform);
            hud = new Hud(world.transform);
            foreach (var unit in battle.Units)
            {
                var figure = UnitView.Create(unit, world.transform, view);
                figure.transform.position = board.Surface(unit.Position);
                views[unit] = figure;
            }
            rig.Frame(battle.Grid.Width, battle.Grid.Depth);
            battle.Start();
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Refresh(null);
            yield return new WaitForSeconds(0.4f);
            while (battle.Winner == null)
            {
                var unit = battle.Active;
                Refresh(unit);
                if (unit.Side == Side.Helden)
                {
                    hud.ShowBanner($"{unit.Name} ist am Zug");
                    yield return PlayerTurn(unit);
                }
                else
                {
                    hud.ShowBanner($"{unit.Name} handelt");
                    yield return EnemyTurn(unit);
                }
            }

            Refresh(null);
            hud.ShowBanner("");
            sfx.Play(battle.Winner == Side.Helden ? sfx.Win : sfx.Lose);
            hud.ShowEnd(battle.Winner.Value, NewBattle);
        }

        IEnumerator PlayerTurn(Combatant unit)
        {
            chosen = null;
            dialogOpen = false;
            planned = null;
            hovered = null;
            reachable = battle.Reachable(unit);
            waitingFor = unit;
            ShowChoices();
            hud.ShowActions(Options(unit), PostureOptions(unit));
            while (chosen == null) yield return null;

            waitingFor = null;
            dialogOpen = false;
            planned = null;
            hud.HideActions();
            hud.CloseDialog();
            board.Clear();
            Refresh(unit);
            yield return chosen();
        }

        List<(string label, Action run)> Options(Combatant unit)
        {
            var options = Handlings(unit, null);
            options.Add(($"Sich sammeln · VZ {CombatRules.CollectDelay}", () =>
            {
                sfx.Play(sfx.Click);
                chosen = () => Collect(unit);
            }));
            return options;
        }

        /// <summary>Hocken, hinwerfen, aufstehen. Gilt als Bewegung und geht deshalb nicht beim Laufen.</summary>
        List<(string label, Action run)> PostureOptions(Combatant unit)
        {
            var delay = CombatRules.PostureDelay(unit.Posture);
            var options = new List<(string label, Action run)>();
            foreach (var posture in new[] { Posture.Stehen, Posture.Hocke, Posture.Liegen })
            {
                if (posture == unit.Posture) continue;
                var next = posture;
                var verb = next == Posture.Stehen ? "Aufstehen" : next == Posture.Hocke ? "In die Hocke" : "Hinwerfen";
                options.Add(($"{verb} · VZ {delay}", () =>
                {
                    sfx.Play(sfx.Click);
                    OpenHandling(unit, $"{unit.Name}: {verb.ToLowerInvariant()}", $"{verb}!", unit.PostureValue,
                        delay, false, 0, yellow => ChangePosture(unit, next, yellow));
                }));
            }
            return options;
        }

        IEnumerator ChangePosture(Combatant unit, Posture posture, int yellow)
        {
            var haste = battle.ChangePosture(unit, posture, yellow);
            var slow = haste.HasValue && !haste.Value.Passed;
            var message = posture == Posture.Liegen ? "wirft sich hin"
                : posture == Posture.Hocke ? "duckt sich" : "steht auf";
            sfx.Play(sfx.Step);
            yield return Report(unit, slow ? $"{message}, nicht schneller" : message, !slow);
        }

        /// <summary>Laden, Zielen und Waffe wechseln, mit Zielfeld in der Bewegung dorthin.</summary>
        List<(string label, Action run)> Handlings(Combatant unit, Cell? to)
        {
            var options = new List<(string label, Action run)>();
            var meters = battle.MetersTo(unit, to);
            var prefix = meters > 0 ? "Laufen + " : "";
            void Offer(string label, Action run) => options.Add((prefix + label, () =>
            {
                sfx.Play(sfx.Click);
                run();
            }));

            if (battle.CanLoad(unit))
            {
                var delay = CombatRules.CombinedDelay(unit.Weapon.LoadDelay, meters);
                Offer($"{unit.Weapon.Name} laden · VZ {delay}", () => OpenHandling(unit,
                    $"{unit.Name} lädt: {unit.Weapon.Name}", "Laden!", unit.HandlingValue, delay,
                    false, meters, yellow => Load(unit, yellow, to)));
            }
            if (battle.CanAim(unit))
            {
                var delay = CombatRules.CombinedDelay(CombatRules.AimDelay, meters);
                var net = Battle.HandlingNet(unit, 0, meters);
                var chance = Mathf.RoundToInt((float)Probe.Chance(unit.AimValue, net) * 100);
                Offer($"Zielen · VZ {delay} · {chance} % für Vorteil 1", () => OpenHandling(unit,
                    $"{unit.Name} zielt", "Zielen!", unit.AimValue, delay,
                    true, meters, yellow => Aim(unit, yellow, to)));
            }
            if (unit.Reserve != null)
                foreach (var drop in new[] { false, true })
                {
                    var how = drop ? "fallen lassen" : "wegstecken";
                    var dropped = drop;
                    var delay = CombatRules.CombinedDelay(Battle.SwitchDelay(unit, drop), meters);
                    Offer($"{unit.Reserve.Name} ziehen, {unit.Weapon.Name} {how} · VZ {delay}", () => OpenHandling(unit,
                        $"{unit.Name}: {unit.Reserve.Name} ziehen, {unit.Weapon.Name} {how}", "Ziehen!",
                        unit.HandlingValue, delay, false, meters, yellow => Switch(unit, dropped, yellow, to)));
                }
            return options;
        }

        /// <summary>Zielfeld merken (oder verwerfen) und zeigen, was von dort aus geht.</summary>
        void Plan(Cell? cell)
        {
            planned = cell;
            dialogOpen = false;
            hovered = null;
            hud.CloseDialog();
            ShowChoices();
            if (cell.HasValue) hud.ShowActions(PlannedOptions(cell.Value));
            else hud.ShowActions(Options(waitingFor), PostureOptions(waitingFor));
        }

        List<(string label, Action run)> PlannedOptions(Cell cell)
        {
            var options = Handlings(waitingFor, cell);
            options.Add(($"Nur dorthin laufen · {reachable[cell].Cost} m, VZ {CombatRules.MoveDelay}", () => Walk(cell)));
            options.Add(("Anderes Feld (Esc)", () => Plan(null)));
            return options;
        }

        void Walk(Cell cell)
        {
            var mover = waitingFor;
            sfx.Play(sfx.Click);
            chosen = () => Move(mover, cell);
        }

        /// <summary>Laden, Zielen und Wechseln: erst die gelben Würfel wählen.</summary>
        void OpenHandling(Combatant unit, string heading, string verb, int target, int delay, bool aiming,
            int meters, Func<int, IEnumerator> act)
        {
            dialogOpen = true;
            board.Clear();
            if (planned.HasValue)
            {
                foreach (var step in battle.Route(unit, planned.Value).Skip(1)) board.Tint(step, Palette.Route);
                board.Tint(planned.Value, Palette.Accent);
            }
            hud.ShowHandling(unit, heading, verb, target, delay, aiming, meters,
                yellow => chosen = () => act(yellow), CancelPreview);
        }

        /// <summary>Weg einer Handlung in der Bewegung, vor der Regel merken, sonst ist er weg.</summary>
        List<Cell> RouteTo(Combatant unit, Cell? to) => to.HasValue ? battle.Route(unit, to.Value) : null;

        IEnumerator Walking(Combatant unit, List<Cell> route)
        {
            if (route != null)
                yield return views[unit].MoveAlong(route.Select(board.Surface).ToList(), () => sfx.Play(sfx.Step));
        }

        IEnumerator Load(Combatant unit, int yellow = 0, Cell? to = null)
        {
            var route = RouteTo(unit, to);
            var haste = battle.Load(unit, yellow, to);
            yield return Walking(unit, route);
            sfx.Play(sfx.Reload);
            var slow = haste.HasValue && !haste.Value.Passed;
            var message = unit.Side == Side.Gegner ? "lädt nach" : slow ? "geladen, nicht schneller" : "geladen";
            yield return Report(unit, message, !slow);
        }

        IEnumerator Aim(Combatant unit, int yellow, Cell? to = null)
        {
            var route = RouteTo(unit, to);
            var success = battle.Aim(unit, yellow, to);
            yield return Walking(unit, route);
            yield return Report(unit, success ? "zielt" : "Zielen misslungen", success);
        }

        IEnumerator Switch(Combatant unit, bool drop, int yellow = 0, Cell? to = null)
        {
            var route = RouteTo(unit, to);
            var haste = battle.SwitchWeapon(unit, drop, yellow, to);
            yield return Walking(unit, route);
            sfx.Play(sfx.Reload);
            var slow = haste.HasValue && !haste.Value.Passed;
            yield return Report(unit, slow ? $"{unit.Weapon.Name}, nicht schneller" : unit.Weapon.Name, !slow);
        }

        IEnumerator Report(Combatant unit, string message, bool success)
        {
            views[unit].Popup(message, success ? Palette.Muted : Palette.Danger);
            Refresh(unit);
            yield return new WaitForSeconds(0.6f);
        }

        IEnumerator EnemyTurn(Combatant unit)
        {
            yield return new WaitForSeconds(enemyPause);
            var choice = BattleAi.Choose(battle, unit);
            if (choice.Attack != null) yield return Attack(choice.Attack, choice.Dice);
            else if (choice.MoveTo.HasValue) yield return Move(unit, choice.MoveTo.Value);
            else if (choice.Load) yield return Load(unit);
            else if (choice.DropAndDraw) yield return Switch(unit, true);
            else yield return Collect(unit);
        }

        IEnumerator Move(Combatant unit, Cell target)
        {
            var route = battle.Route(unit, target);
            battle.Move(unit, target);
            yield return views[unit].MoveAlong(route.Select(board.Surface).ToList(), () => sfx.Play(sfx.Step));
            Refresh(unit);
        }

        IEnumerator Collect(Combatant unit)
        {
            battle.Collect(unit);
            views[unit].Popup("sammelt sich", Palette.Muted);
            Refresh(unit);
            yield return new WaitForSeconds(0.6f);
        }

        IEnumerator Attack(AttackPlan plan, CombatDice dice)
        {
            var attacker = views[plan.Attacker];
            var defender = views[plan.Target];
            board.Clear();
            if (plan.Path.Count > 1)
                yield return attacker.MoveAlong(plan.Path.Select(board.Surface).ToList(), () => sfx.Play(sfx.Step));
            attacker.Face(defender.transform.position);
            defender.Face(attacker.transform.position);

            var reaction = Reaction.None;
            if (!battle.CanReact(plan, dice))
            {
                // Beim Gegner würde die Meldung seine verdeckte INI verraten.
                if (plan.Target.Side == Side.Helden) defender.Popup("zu langsam", Palette.Muted);
            }
            else if (plan.Target.Side == Side.Gegner)
                reaction = BattleAi.ChooseReaction(battle, plan, dice);
            else
            {
                Reaction? answer = null;
                hud.ShowBanner($"{plan.Target.Name}: wie reagieren?");
                hud.ShowCard(plan.Target);
                hud.ShowReaction(battle, plan, r => answer = r);
                while (answer == null) yield return null;
                hud.CloseDialog();
                reaction = answer.Value;
            }

            var result = battle.Resolve(plan, dice, reaction);
            if (plan.IsRanged)
            {
                var kind = plan.Attacker.Weapon.Kind;
                sfx.Play(kind == RangedKind.Schuss ? sfx.Twang : sfx.Swing);
                if (result.Defense.HasValue && result.Defense.Value.Passed)
                    StartCoroutine(defender.Sidestep(attacker.transform.position));
                yield return Fly(kind, attacker.transform.position, defender.transform.position, result.Hit);
            }
            else
            {
                sfx.Play(sfx.Swing);
                yield return attacker.Lunge(defender.transform.position);
            }

            if (result.Hit)
            {
                sfx.Play(sfx.Hit);
                // Bei Gegnern bleibt offen, ob die Rüstung gehalten hat.
                if (plan.Target.Side == Side.Gegner)
                    defender.Popup("getroffen", Palette.Danger);
                else if (result.Wounds > 0)
                    defender.Popup(result.Wounds == 1 ? "1 Wunde" : $"{result.Wounds} Wunden", Palette.Danger);
                else
                    defender.Popup("Rüstung hält", Palette.Muted);
                yield return defender.Flinch(attacker.transform.position);
            }
            else if (result.Defense.HasValue && result.Defense.Value.Passed)
            {
                sfx.Play(sfx.Block);
                defender.Popup(result.Reaction == ReactionKind.Parade ? "pariert" : "ausgewichen", Palette.Accent);
            }
            else
            {
                attacker.Popup("verfehlt", Palette.Muted);
            }

            Refresh(plan.Attacker);
            if (!plan.Target.Able)
            {
                sfx.Play(sfx.Fall);
                yield return defender.Fall();
            }
            yield return new WaitForSeconds(0.5f);

            if (battle.Winner != null) yield break;
            yield return FreeStep(plan.Target, plan.Attacker, result.Defense.HasValue);
        }

        /// <summary>
        /// Der freie Schritt von 1 m, falls erlaubt. Ohne sichtbare Abwehr bleibt ein Gegner stehen,
        /// sonst verriete der Schritt, dass er noch reagieren konnte.
        /// </summary>
        IEnumerator FreeStep(Combatant unit, Combatant opponent, bool visible)
        {
            if (!battle.CanStep(unit)) yield break;

            Cell? target = null;
            if (unit.Side == Side.Gegner)
            {
                if (visible) target = BattleAi.ChooseStep(battle, unit, opponent);
            }
            else
            {
                stepTo = null;
                stepDone = false;
                hovered = null;
                stepping = unit;
                Refresh(unit);
                hud.ShowBanner($"{unit.Name}: ein Schritt?");
                ShowStepCells();
                hud.ShowActions(new List<(string label, Action run)>
                {
                    ("Stehen bleiben (Leertaste)", () =>
                    {
                        sfx.Play(sfx.Click);
                        stepDone = true;
                    })
                });
                while (!stepDone) yield return null;
                stepping = null;
                hud.HideActions();
                board.Clear();
                target = stepTo;
            }

            if (!target.HasValue) yield break;
            var route = new List<Cell> { unit.Position, target.Value };
            battle.Step(unit, target.Value);
            yield return Walking(unit, route);
            Refresh(unit);
        }

        void ShowStepCells()
        {
            board.Clear();
            foreach (var cell in battle.StepCells(stepping)) board.Tint(cell, Palette.Reachable);
            hud.ShowHint($"{stepping.Name} darf 1 m gehen, ohne Zeit zu verlieren: blaues Feld anklicken.");
        }

        /// <summary>Maus beim freien Schritt: ein blaues Feld anklicken.</summary>
        void PointAtStep(Vector2 screen, bool clicked)
        {
            Cell? cell = null;
            if (Physics.Raycast(view.ScreenPointToRay(screen), out var hit, 100))
            {
                var tile = hit.collider.GetComponent<TileView>();
                if (tile != null && battle.StepCells(stepping).Contains(tile.Cell)) cell = tile.Cell;
            }

            if (!Equals(cell, hovered))
            {
                hovered = cell;
                ShowStepCells();
                if (cell.HasValue) board.Tint(cell.Value, Palette.Accent);
            }

            if (!clicked || !cell.HasValue) return;
            sfx.Play(sfx.Click);
            stepTo = cell;
            stepDone = true;
        }

        /// <summary>Pfeil, Stein oder Beil fliegt zum Ziel, bei einem Fehlschuss daran vorbei.</summary>
        IEnumerator Fly(RangedKind kind, Vector3 from, Vector3 to, bool hit)
        {
            var start = from + Vector3.up * 1.05f;
            var end = to + Vector3.up * 0.95f;
            if (!hit) end += (end - start).normalized * 0.9f + Vector3.up * 0.45f;

            var scale = kind == RangedKind.Wurf ? new Vector3(0.07f, 0.34f, 0.18f)
                : kind == RangedKind.Schleuder ? Vector3.one * 0.14f : new Vector3(0.04f, 0.04f, 0.6f);
            var shot = Palette.Shape(kind == RangedKind.Schleuder ? PrimitiveType.Sphere : PrimitiveType.Cube,
                "Geschoss", world.transform, start, scale,
                kind == RangedKind.Wurf ? Palette.Metal : Palette.Text).transform;
            var arc = kind == RangedKind.Schuss ? 0.15f : 0.5f;
            var speed = 14f / Mathf.Max(1.5f, Vector3.Distance(start, end));

            var previous = start;
            for (var t = 0f; t < 1; t += Time.deltaTime * speed)
            {
                var position = Vector3.Lerp(start, end, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * arc);
                if (kind == RangedKind.Wurf) shot.Rotate(900 * Time.deltaTime, 0, 0);
                else if (position != previous) shot.rotation = Quaternion.LookRotation(position - previous);
                shot.position = previous = position;
                yield return null;
            }
            Destroy(shot.gameObject);
        }

        void Refresh(Combatant active)
        {
            hud.ShowTimeline(battle, active);
            hud.ShowLog(battle.Log);
            hud.ShowCard(active);
            foreach (var pair in views)
            {
                pair.Value.Refresh();
                pair.Value.Highlight(pair.Key == active ? Palette.Accent : (Color?)null);
            }
        }

        /// <summary>Zeigt erreichbare Felder und angreifbare Gegner.</summary>
        void ShowChoices()
        {
            board.Clear();
            foreach (var cell in reachable.Keys)
                if (!cell.Equals(waitingFor.Position)) board.Tint(cell, Palette.Reachable);
            if (planned.HasValue)
            {
                foreach (var step in battle.Route(waitingFor, planned.Value).Skip(1)) board.Tint(step, Palette.Route);
                board.Tint(planned.Value, Palette.Accent);
            }

            var targets = 0;
            foreach (var pair in views)
            {
                if (pair.Key == waitingFor) continue;
                var possible = battle.PlanAttack(waitingFor, pair.Key, planned) != null;
                pair.Value.Highlight(possible ? Palette.Danger : (Color?)null);
                if (possible) targets++;
            }

            if (planned.HasValue)
            {
                var meters = reachable[planned.Value].Cost;
                var cost = meters > 1 ? $", Nachteil {meters - 1}" : "";
                var attack = !waitingFor.Ready ? "Zum Schießen erst laden."
                    : targets > 0 ? "Roter Ring: von dort angreifen."
                    : "Von dort ist kein Angriff möglich.";
                hud.ShowHint($"Feld gewählt: {meters} m{cost}. {attack} Unten: beim Laufen handeln.");
            }
            else
            {
                var attack = !waitingFor.Ready ? "Erst laden, dann schießen." : "Roter Ring: angreifen.";
                var walk = waitingFor.Posture == Posture.Stehen
                    ? "Blaues Feld: Laufziel wählen." : "Zum Laufen erst aufstehen.";
                hud.ShowHint($"{walk} {attack}");
            }
        }

        string Blocked(Combatant target)
        {
            if (!waitingFor.Ready) return "Erst laden, dann schießen.";
            if (waitingFor.Posture != Posture.Stehen)
                return $"{target.Name} ist von hier nicht anzugreifen. Zum Laufen erst aufstehen.";
            if (waitingFor.Weapon.IsRanged)
                return planned.HasValue
                    ? $"{target.Name} ist von dort nicht zu sehen."
                    : $"{target.Name} ist von keinem erreichbaren Feld aus zu sehen.";
            return planned.HasValue
                ? $"{target.Name} ist von dort nicht zu erreichen."
                : $"{target.Name} ist außer Reichweite oder hinter einer Mauer.";
        }

        void Update()
        {
            var keys = Keyboard.current;
            var mouse = Mouse.current;
            if (stepping != null)
            {
                if (keys != null && (keys.spaceKey.wasPressedThisFrame || keys.escapeKey.wasPressedThisFrame))
                    stepDone = true;
                else if (mouse != null && !EventSystem.current.IsPointerOverGameObject())
                    PointAtStep(mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame);
                return;
            }

            if (waitingFor == null) return;
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                if (dialogOpen) CancelPreview();
                else if (planned.HasValue) Plan(null);
            }

            if (mouse == null || EventSystem.current.IsPointerOverGameObject()) return;
            PointAt(mouse.position.ReadValue(), mouse.leftButton.wasPressedThisFrame);
        }

        /// <summary>Maus über dem Spielfeld: zeigen, was ein Klick tun würde, und ihn ausführen.</summary>
        void PointAt(Vector2 screen, bool clicked)
        {
            Combatant unit = null;
            Cell? cell = null;
            if (Physics.Raycast(view.ScreenPointToRay(screen), out var hit, 100))
            {
                var figure = hit.collider.GetComponentInParent<UnitView>();
                var tile = hit.collider.GetComponent<TileView>();
                if (figure != null) unit = figure.Unit;
                else if (tile != null)
                {
                    cell = tile.Cell;
                    unit = battle.UnitAt(tile.Cell);
                }
            }

            var hover = unit != null ? (object)unit : cell;
            if (!Equals(hover, hovered))
            {
                hovered = hover;
                Hover(unit, cell);
            }

            if (!clicked) return;
            if (unit != null && unit.Side != waitingFor.Side) OpenAttack(unit);
            else if (dialogOpen) CancelPreview();
            else if (unit == null && cell.HasValue && !cell.Value.Equals(waitingFor.Position) &&
                     reachable.ContainsKey(cell.Value))
            {
                // Erster Klick wählt das Feld, der zweite auf dasselbe läuft nur dorthin.
                if (planned.HasValue && planned.Value.Equals(cell.Value)) Walk(cell.Value);
                else
                {
                    sfx.Play(sfx.Click);
                    Plan(cell);
                }
            }
            else if (planned.HasValue) Plan(null);
        }

        void Hover(Combatant unit, Cell? cell)
        {
            hud.ShowCard(unit ?? waitingFor);
            if (dialogOpen) return;

            ShowChoices();
            if (unit != null && unit.Side != waitingFor.Side)
            {
                var plan = battle.PlanAttack(waitingFor, unit, planned);
                if (plan == null) hud.ShowHint(Blocked(unit));
                else
                {
                    TintRoute(plan);
                    var chance = Probe.Chance(waitingFor.AttackValue, plan.Net(default));
                    var what = !plan.IsRanged ? $"{unit.Name} angreifen"
                        : waitingFor.Weapon.Kind == RangedKind.Wurf ? $"auf {unit.Name} werfen" : $"auf {unit.Name} schießen";
                    var run = plan.Meters > 0 ? $", {plan.Meters} m laufen" : "";
                    var cover = plan.Cover > 0 ? ", Ziel in Deckung" : "";
                    var narrow = plan.SpacePenalty > 0 ? ", wenig Platz" : "";
                    var motion = plan.TargetMotion > 0 ? ", Ziel steht still"
                        : plan.TargetMotion < 0 ? ", Ziel läuft quer" : "";
                    var posture = plan.PostureModifier == 0 ? ""
                        : unit.Posture == Posture.Liegen ? ", Ziel liegt" : ", Ziel hockt";
                    hud.ShowHint($"Klick: {what} ({Mathf.RoundToInt((float)chance * 100)} % ohne Kampfwürfel{run}{cover}{narrow}{motion}{posture}).");
                }
            }
            else if (unit == null && cell.HasValue && !cell.Value.Equals(waitingFor.Position) &&
                     reachable.TryGetValue(cell.Value, out var node))
            {
                foreach (var step in battle.Route(waitingFor, cell.Value).Skip(1)) board.Tint(step, Palette.Route);
                hud.ShowHint(planned.HasValue && planned.Value.Equals(cell.Value)
                    ? $"Klick: nur dorthin laufen ({node.Cost} m, VZ {CombatRules.MoveDelay})."
                    : $"Klick: Laufziel wählen ({node.Cost} m).");
            }
        }

        void TintRoute(AttackPlan plan)
        {
            if (plan.IsRanged) board.ShowSight(plan.From, plan.Target.Position, Palette.Accent);
            foreach (var step in plan.Path.Skip(1)) board.Tint(step, Palette.Route);
            if (plan.Path.Count > 1) board.Tint(plan.From, Palette.Accent);
        }

        void OpenAttack(Combatant target)
        {
            var plan = battle.PlanAttack(waitingFor, target, planned);
            if (plan == null)
            {
                hud.ShowHint(Blocked(target));
                return;
            }

            dialogOpen = true;
            sfx.Play(sfx.Click);
            board.Clear();
            TintRoute(plan);
            hud.ShowAttack(plan, dice => chosen = () => Attack(plan, dice), CancelPreview);
        }

        void CancelPreview()
        {
            dialogOpen = false;
            hovered = null;
            hud.CloseDialog();
            ShowChoices();
        }

        void SetAtmosphere()
        {
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = Palette.Background;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Palette.Hex("#6E675F");
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Palette.Background;
            RenderSettings.fogStartDistance = 18;
            RenderSettings.fogEndDistance = 38;
        }

        void EnsureEventSystem()
        {
            if (EventSystem.current != null) return;
            var system = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            system.transform.SetParent(transform, false);
            system.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();
        }
    }
}

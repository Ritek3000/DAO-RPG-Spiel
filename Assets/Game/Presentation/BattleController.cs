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
        Cell? planned;                 // gewähltes Zielfeld vor Angriff oder reinem Laufen
        object hovered;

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
            hud.ShowActions(Options(unit));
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
            var options = new List<(string, Action)>();
            void Offer(string label, Action run) => options.Add((label, () =>
            {
                sfx.Play(sfx.Click);
                run();
            }));

            if (battle.CanLoad(unit))
                Offer($"{unit.Weapon.Name} laden · VZ {unit.Weapon.LoadDelay}", () => OpenHandling(unit,
                    $"{unit.Name} lädt: {unit.Weapon.Name}", "Laden!", unit.HandlingValue, unit.Weapon.LoadDelay,
                    false, yellow => Load(unit, yellow)));
            if (battle.CanAim(unit))
            {
                var chance = Mathf.RoundToInt((float)Probe.Chance(unit.AimValue, Battle.HandlingNet(unit, 0)) * 100);
                Offer($"Zielen · VZ {CombatRules.AimDelay} · {chance} % für Vorteil 1", () => OpenHandling(unit,
                    $"{unit.Name} zielt", "Zielen!", unit.AimValue, CombatRules.AimDelay,
                    true, yellow => Aim(unit, yellow)));
            }
            if (unit.Reserve != null)
                foreach (var drop in new[] { false, true })
                {
                    var how = drop ? "fallen lassen" : "wegstecken";
                    var dropped = drop;
                    var delay = Battle.SwitchDelay(unit, drop);
                    Offer($"{unit.Reserve.Name} ziehen, {unit.Weapon.Name} {how} · VZ {delay}", () => OpenHandling(unit,
                        $"{unit.Name}: {unit.Reserve.Name} ziehen, {unit.Weapon.Name} {how}", "Ziehen!",
                        unit.HandlingValue, delay, false, yellow => Switch(unit, dropped, yellow)));
                }
            Offer($"Sich sammeln · VZ {CombatRules.CollectDelay}", () => chosen = () => Collect(unit));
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
            hud.ShowActions(cell.HasValue ? PlannedOptions(cell.Value) : Options(waitingFor));
        }

        List<(string label, Action run)> PlannedOptions(Cell cell) => new List<(string label, Action run)>
        {
            ($"Nur dorthin laufen · {reachable[cell].Cost} m, VZ {CombatRules.MoveDelay}", () => Walk(cell)),
            ("Anderes Feld (Esc)", () => Plan(null))
        };

        void Walk(Cell cell)
        {
            var mover = waitingFor;
            sfx.Play(sfx.Click);
            chosen = () => Move(mover, cell);
        }

        /// <summary>Laden, Zielen und Wechseln: erst die gelben Würfel wählen.</summary>
        void OpenHandling(Combatant unit, string heading, string verb, int target, int delay, bool aiming,
            Func<int, IEnumerator> act)
        {
            dialogOpen = true;
            board.Clear();
            hud.ShowHandling(unit, heading, verb, target, delay, aiming,
                yellow => chosen = () => act(yellow), CancelPreview);
        }

        IEnumerator Load(Combatant unit, int yellow = 0)
        {
            var haste = battle.Load(unit, yellow);
            sfx.Play(sfx.Reload);
            var slow = haste.HasValue && !haste.Value.Passed;
            var message = unit.Side == Side.Gegner ? "lädt nach" : slow ? "geladen, nicht schneller" : "geladen";
            yield return Report(unit, message, !slow);
        }

        IEnumerator Aim(Combatant unit, int yellow)
        {
            var success = battle.Aim(unit, yellow);
            yield return Report(unit, success ? "zielt" : "Zielen misslungen", success);
        }

        IEnumerator Switch(Combatant unit, bool drop, int yellow = 0)
        {
            var haste = battle.SwitchWeapon(unit, drop, yellow);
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
                var cost = meters > 1 ? $", Angriff mit Nachteil {meters - 1}" : "";
                var attack = !waitingFor.Ready ? "Zum Schießen erst laden."
                    : targets > 0 ? "Roter Ring: von dort angreifen."
                    : "Von dort ist kein Angriff möglich.";
                hud.ShowHint($"Feld gewählt: {meters} m{cost}. {attack} Nochmal klicken: nur laufen.");
            }
            else
            {
                var attack = !waitingFor.Ready ? "Erst laden, dann schießen." : "Roter Ring: angreifen.";
                hud.ShowHint($"Blaues Feld: Laufziel wählen. {attack}");
            }
        }

        string Blocked(Combatant target)
        {
            if (!waitingFor.Ready) return "Erst laden, dann schießen.";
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
            if (waitingFor == null) return;
            var keys = Keyboard.current;
            if (keys != null && keys.escapeKey.wasPressedThisFrame)
            {
                if (dialogOpen) CancelPreview();
                else if (planned.HasValue) Plan(null);
            }

            var mouse = Mouse.current;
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
                    hud.ShowHint($"Klick: {what} ({Mathf.RoundToInt((float)chance * 100)} % ohne Kampfwürfel{run}{cover}).");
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

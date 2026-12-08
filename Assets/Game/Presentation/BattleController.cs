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
        AttackPlan preview;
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
            preview = null;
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
            preview = null;
            hovered = null;
            reachable = battle.Reachable(unit);
            waitingFor = unit;
            ShowChoices();
            hud.ShowActions(() => chosen = () => Collect(unit));
            while (chosen == null) yield return null;

            waitingFor = null;
            preview = null;
            hud.HideActions();
            hud.CloseDialog();
            board.Clear();
            Refresh(unit);
            yield return chosen();
        }

        IEnumerator EnemyTurn(Combatant unit)
        {
            yield return new WaitForSeconds(enemyPause);
            var choice = BattleAi.Choose(battle, unit);
            if (choice.Attack != null) yield return Attack(choice.Attack, choice.Dice);
            else if (choice.MoveTo.HasValue) yield return Move(unit, choice.MoveTo.Value);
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
            sfx.Play(sfx.Swing);
            yield return attacker.Lunge(defender.transform.position);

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

            foreach (var pair in views)
                if (pair.Key != waitingFor)
                    pair.Value.Highlight(battle.PlanAttack(waitingFor, pair.Key) != null ? Palette.Danger : (Color?)null);
            hud.ShowHint("Blaues Feld: bewegen (VZ 6). Gegner mit rotem Ring: angreifen.");
        }

        void Update()
        {
            if (waitingFor == null) return;
            var keys = Keyboard.current;
            if (preview != null && keys != null && keys.escapeKey.wasPressedThisFrame) CancelPreview();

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
            else if (preview != null) CancelPreview();
            else if (unit == null && cell.HasValue && reachable.ContainsKey(cell.Value))
            {
                var mover = waitingFor;
                var target = cell.Value;
                sfx.Play(sfx.Click);
                chosen = () => Move(mover, target);
            }
        }

        void Hover(Combatant unit, Cell? cell)
        {
            hud.ShowCard(unit ?? waitingFor);
            if (preview != null) return;

            ShowChoices();
            if (unit != null && unit.Side != waitingFor.Side)
            {
                var plan = battle.PlanAttack(waitingFor, unit);
                if (plan == null) hud.ShowHint($"{unit.Name} ist außer Reichweite oder hinter einer Mauer.");
                else
                {
                    TintRoute(plan);
                    var chance = Probe.Chance(waitingFor.AttackValue, plan.Net(default));
                    hud.ShowHint($"Klick: {unit.Name} angreifen ({Mathf.RoundToInt((float)chance * 100)} % ohne Kampfwürfel).");
                }
            }
            else if (unit == null && cell.HasValue && !cell.Value.Equals(waitingFor.Position) &&
                     reachable.TryGetValue(cell.Value, out var node))
            {
                foreach (var step in battle.Route(waitingFor, cell.Value).Skip(1)) board.Tint(step, Palette.Route);
                hud.ShowHint($"Klick: {node.Cost} m bewegen (VZ {CombatRules.MoveDelay}).");
            }
        }

        void TintRoute(AttackPlan plan)
        {
            foreach (var step in plan.Path.Skip(1)) board.Tint(step, Palette.Route);
            if (plan.Path.Count > 1) board.Tint(plan.From, Palette.Accent);
        }

        void OpenAttack(Combatant target)
        {
            var plan = battle.PlanAttack(waitingFor, target);
            if (plan == null)
            {
                hud.ShowHint($"{target.Name} ist außer Reichweite oder hinter einer Mauer.");
                return;
            }

            preview = plan;
            sfx.Play(sfx.Click);
            board.Clear();
            TintRoute(plan);
            hud.ShowAttack(plan, dice => chosen = () => Attack(plan, dice), CancelPreview);
        }

        void CancelPreview()
        {
            preview = null;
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

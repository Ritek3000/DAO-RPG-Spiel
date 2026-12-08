using System;
using System.Collections;
using System.Collections.Generic;
using DAO.Rules;
using TMPro;
using UnityEngine;

namespace DAO.Game
{
    /// <summary>Figur aus Grundformen mit Namensschild. Später durch echte Modelle ersetzbar.</summary>
    sealed class UnitView : MonoBehaviour
    {
        public Combatant Unit { get; private set; }

        Transform figure;          // alles, was sich dreht und zustößt
        Transform pose;            // darin: Hocken, Liegen und Fallen
        CapsuleCollider body;
        Renderer ring;
        TextMeshPro label;
        Camera view;
        bool fallen;
        Transform hand;            // die Waffe in der Hand
        Weapon shown;

        public static UnitView Create(Combatant unit, Transform parent, Camera view)
        {
            var root = new GameObject(unit.Name);
            root.transform.SetParent(parent, false);
            var self = root.AddComponent<UnitView>();
            self.Build(unit, view);
            return self;
        }

        Color SideColor => Unit.Side == Side.Helden ? Palette.Hero : Palette.Enemy;

        void Build(Combatant unit, Camera camera)
        {
            Unit = unit;
            view = camera;

            ring = Palette.Shape(PrimitiveType.Cylinder, "Ring", transform,
                new Vector3(0, 0.02f, 0), new Vector3(0.84f, 0.015f, 0.84f), SideColor).GetComponent<Renderer>();

            figure = new GameObject("Figur").transform;
            figure.SetParent(transform, false);
            pose = new GameObject("Haltung").transform;
            pose.SetParent(figure, false);
            Part(PrimitiveType.Cylinder, new Vector3(-0.11f, 0.22f, 0), new Vector3(0.15f, 0.22f, 0.15f), Palette.Fallen);
            Part(PrimitiveType.Cylinder, new Vector3(0.11f, 0.22f, 0), new Vector3(0.15f, 0.22f, 0.15f), Palette.Fallen);
            Part(PrimitiveType.Capsule, new Vector3(0, 0.76f, 0), new Vector3(0.46f, 0.38f, 0.34f), SideColor);
            Part(PrimitiveType.Sphere, new Vector3(0, 1.28f, 0), Vector3.one * 0.28f, Palette.Skin);
            Part(PrimitiveType.Sphere, new Vector3(0, 1.35f, -0.03f), new Vector3(0.32f, 0.2f, 0.32f),
                unit.Side == Side.Helden ? Palette.Metal : Palette.Wood);

            body = gameObject.AddComponent<CapsuleCollider>();
            body.center = new Vector3(0, 0.75f, 0);
            body.radius = 0.34f;
            body.height = 1.5f;

            label = NewText("Schild", 2f);
            label.transform.localPosition = new Vector3(0, 1.85f, 0);
            figure.localRotation = Quaternion.Euler(0, unit.Side == Side.Helden ? 90 : -90, 0);
            Refresh();
        }

        Transform Part(PrimitiveType type, Vector3 position, Vector3 scale, Color color) =>
            Palette.Shape(type, "Teil", pose, position, scale, color).transform;

        /// <summary>Baut die Waffe neu, wenn die Figur eine andere in der Hand hält.</summary>
        void ShowWeapon()
        {
            if (shown == Unit.Weapon) return;
            shown = Unit.Weapon;
            if (hand != null) Destroy(hand.gameObject);
            hand = new GameObject("Waffe").transform;
            hand.SetParent(pose, false);
            hand.localPosition = new Vector3(0.32f, 0.82f, 0.18f);

            switch (shown.Kind)
            {
                case RangedKind.Schuss:
                    Held(PrimitiveType.Cube, Vector3.zero, new Vector3(0.06f, 0.34f, 0.07f), Palette.Wood, 0);
                    Held(PrimitiveType.Cube, new Vector3(0, 0.3f, -0.05f), new Vector3(0.045f, 0.34f, 0.05f), Palette.Wood, -22);
                    Held(PrimitiveType.Cube, new Vector3(0, -0.3f, -0.05f), new Vector3(0.045f, 0.34f, 0.05f), Palette.Wood, 22);
                    Held(PrimitiveType.Cube, new Vector3(0, 0, -0.12f), new Vector3(0.012f, 0.9f, 0.012f), Palette.Text, 0);
                    break;
                case RangedKind.Schleuder:
                    Held(PrimitiveType.Cube, new Vector3(0, -0.18f, 0), new Vector3(0.025f, 0.42f, 0.025f), Palette.Text, 0);
                    Held(PrimitiveType.Sphere, new Vector3(0, -0.42f, 0), Vector3.one * 0.13f, Palette.Wall, 0);
                    break;
                case RangedKind.Wurf:
                    Held(PrimitiveType.Cube, Vector3.zero, new Vector3(0.06f, 0.44f, 0.06f), Palette.Wood, 25);
                    Held(PrimitiveType.Cube, new Vector3(0, 0.2f, 0.12f), new Vector3(0.05f, 0.18f, 0.2f), Palette.Metal, 25);
                    break;
                default:
                    var club = shown.Name == "Knüppel";
                    var length = shown.Reach == Reach.Kurz ? 0.5f : 0.8f;
                    var blade = Held(PrimitiveType.Cube, Vector3.zero,
                        new Vector3(club ? 0.12f : 0.07f, length, club ? 0.12f : 0.04f),
                        club ? Palette.Wood : Palette.Metal, 0);
                    blade.localRotation = Quaternion.Euler(38, 0, -8);
                    break;
            }
        }

        Transform Held(PrimitiveType type, Vector3 position, Vector3 scale, Color color, float tilt)
        {
            var part = Palette.Shape(type, "Teil", hand, position, scale, color).transform;
            part.localRotation = Quaternion.Euler(tilt, 0, 0);
            return part;
        }

        TextMeshPro NewText(string name, float size)
        {
            var text = new GameObject(name).AddComponent<TextMeshPro>();
            text.transform.SetParent(transform, false);
            text.rectTransform.sizeDelta = new Vector2(4, 0.9f);
            text.fontSize = size;
            text.alignment = TextAlignmentOptions.Bottom;
            text.color = Palette.Text;
            text.fontStyle = FontStyles.Bold;
            text.outlineWidth = 0.22f;
            text.outlineColor = Color.black;
            return text;
        }

        public void Refresh()
        {
            if (!fallen)
            {
                ShowWeapon();
                ShowPosture();
            }
            // Die Wunden der Gegner bleiben verdeckt, ihre Haltung sieht man.
            var wounds = Unit.Side == Side.Helden ? Unit.Wounds.Total : 0;
            var text = Unit.Name;
            if (Unit.Posture != Posture.Stehen)
                text += $"\n<size=85%>{(Unit.Posture == Posture.Liegen ? "liegt" : "hockt")}</size>";
            if (wounds > 0) text += $"\n<color=#E2654B><size=85%>Wunden {wounds}/5</size></color>";
            label.text = text;
        }

        /// <summary>Gehockt ist die Figur gestaucht, liegend flach nach vorn, mittig auf ihrem Feld.</summary>
        void ShowPosture()
        {
            var lying = Unit.Posture == Posture.Liegen;
            var crouching = Unit.Posture == Posture.Hocke;
            pose.localRotation = lying ? Quaternion.Euler(88, 0, 0) : Quaternion.identity;
            pose.localPosition = lying ? new Vector3(0, 0.2f, -0.7f) : Vector3.zero;
            pose.localScale = new Vector3(1, crouching ? 0.62f : 1, 1);

            var height = lying ? 0.7f : crouching ? 1f : 1.5f;
            body.height = height;
            body.center = new Vector3(0, height / 2, 0);
            label.transform.localPosition = new Vector3(0, lying ? 0.9f : crouching ? 1.35f : 1.85f, 0);
        }

        /// <summary>Hebt den Bodenring hervor, null stellt die Farbe der Seite wieder her.</summary>
        public void Highlight(Color? color)
        {
            if (!fallen) ring.sharedMaterial = Palette.Mat(color ?? SideColor);
        }

        void LateUpdate() => label.transform.rotation = view.transform.rotation;

        public void Face(Vector3 target)
        {
            var direction = target - transform.position;
            direction.y = 0;
            if (direction.sqrMagnitude > 0.001f) figure.rotation = Quaternion.LookRotation(direction);
        }

        public IEnumerator MoveAlong(IList<Vector3> points, Action onStep)
        {
            for (var i = 1; i < points.Count; i++)
            {
                Face(points[i]);
                for (var t = 0f; t < 1; t += Time.deltaTime * 6)
                {
                    var position = Vector3.Lerp(points[i - 1], points[i], t);
                    position.y += Mathf.Sin(t * Mathf.PI) * 0.14f;
                    transform.position = position;
                    yield return null;
                }
                transform.position = points[i];
                onStep?.Invoke();
            }
        }

        public IEnumerator Lunge(Vector3 target)
        {
            Face(target);
            var direction = target - transform.position;
            direction.y = 0;
            yield return Nudge(direction.normalized * 0.42f, 4.5f);
        }

        public IEnumerator Flinch(Vector3 from)
        {
            var direction = transform.position - from;
            direction.y = 0;
            yield return Nudge(direction.normalized * 0.18f, 6);
        }

        /// <summary>Zur Seite, quer zur Richtung des Angriffs.</summary>
        public IEnumerator Sidestep(Vector3 from)
        {
            var direction = transform.position - from;
            direction.y = 0;
            yield return Nudge(Vector3.Cross(Vector3.up, direction.normalized) * 0.45f, 2.5f);
        }

        IEnumerator Nudge(Vector3 offset, float speed)
        {
            for (var t = 0f; t < 1; t += Time.deltaTime * speed)
            {
                figure.position = transform.position + offset * Mathf.Sin(t * Mathf.PI);
                yield return null;
            }
            figure.localPosition = Vector3.zero;
        }

        public IEnumerator Fall()
        {
            // Wer schon liegt, bleibt so liegen.
            if (Unit.Posture != Posture.Liegen)
            {
                pose.localScale = Vector3.one;
                for (var t = 0f; t < 1; t += Time.deltaTime * 2.5f)
                {
                    pose.localRotation = Quaternion.Euler(-88 * t * t, 0, 0);
                    pose.localPosition = new Vector3(0, 0.18f * t, 0);
                    yield return null;
                }
                pose.localRotation = Quaternion.Euler(-88, 0, 0);
            }
            fallen = true;
            foreach (var part in figure.GetComponentsInChildren<Renderer>()) part.sharedMaterial = Palette.Mat(Palette.Fallen);
            ring.enabled = false;
            label.enabled = false;
            GetComponent<Collider>().enabled = false;
        }

        /// <summary>Kurze, aufsteigende Meldung über der Figur.</summary>
        public void Popup(string message, Color color) => StartCoroutine(Rise(message, color));

        IEnumerator Rise(string message, Color color)
        {
            var text = NewText("Meldung", 3.4f);
            text.text = message;
            text.color = color;
            for (var t = 0f; t < 1; t += Time.deltaTime * 0.65f)
            {
                text.transform.localPosition = new Vector3(0, 2.3f + t * 0.8f, 0);
                text.transform.rotation = view.transform.rotation;
                text.alpha = t < 0.7f ? 1 : 1 - (t - 0.7f) / 0.3f;
                yield return null;
            }
            Destroy(text.gameObject);
        }
    }
}

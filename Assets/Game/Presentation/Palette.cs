using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DAO.Game
{
    /// <summary>Farben: staubige Landstraße, warme Akzente, die beiden Seiten klar unterscheidbar.</summary>
    static class Palette
    {
        public static readonly Color Background = Hex("#2B2724");
        public static readonly Color Ground = Hex("#453D33");
        public static readonly Color FloorA = Hex("#6E6252");
        public static readonly Color FloorB = Hex("#655A4B");
        public static readonly Color Wall = Hex("#4A4642");
        public static readonly Color Wood = Hex("#7A5C3E");
        public static readonly Color Hero = Hex("#5C7F9E");
        public static readonly Color Enemy = Hex("#9E4A38");
        public static readonly Color Accent = Hex("#E0A84A");
        public static readonly Color Danger = Hex("#E2654B");
        public static readonly Color Reachable = Hex("#56707F");
        public static readonly Color Route = Hex("#8FB0C4");
        public static readonly Color Text = Hex("#E8DDC8");
        public static readonly Color Muted = Hex("#A89C88");
        public static readonly Color Panel = new Color(0.09f, 0.08f, 0.07f, 0.92f);
        public static readonly Color Button = Hex("#4A4038");
        public static readonly Color ButtonHover = Hex("#6A5B4B");
        public static readonly Color Skin = Hex("#C9A07A");
        public static readonly Color Metal = Hex("#B8B6AF");
        public static readonly Color Fallen = Hex("#57524C");

        static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

        public static Color Hex(string value)
        {
            ColorUtility.TryParseHtmlString(value, out var color);
            return color;
        }

        /// <summary>Ein mattes Material je Farbe, abgeleitet vom Standardmaterial der Renderpipeline.</summary>
        public static Material Mat(Color color)
        {
            if (materials.TryGetValue(color, out var material) && material != null) return material;
            material = new Material(GraphicsSettings.currentRenderPipeline.defaultMaterial);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.12f);
            materials[color] = material;
            return material;
        }

        public static GameObject Shape(PrimitiveType type, string name, Transform parent,
            Vector3 position, Vector3 scale, Color color, bool collider = false)
        {
            var shape = GameObject.CreatePrimitive(type);
            shape.name = name;
            if (!collider) Object.Destroy(shape.GetComponent<Collider>());
            shape.transform.SetParent(parent, false);
            shape.transform.localPosition = position;
            shape.transform.localScale = scale;
            shape.GetComponent<Renderer>().sharedMaterial = Mat(color);
            return shape;
        }
    }
}

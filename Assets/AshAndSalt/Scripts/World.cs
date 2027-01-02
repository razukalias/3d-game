using System;
using UnityEngine;

namespace AshAndSalt
{
    /// <summary>What the player and the enemies need to know about the place they are in.</summary>
    public static class World
    {
        public static Material ShapeMaterial;
        public static Func<Vector3, Vector3> Bounds = p => p;

        static string message = "";
        static float messageUntil;

        public static string Message => Time.time < messageUntil ? message : "";
        public static Vector3 KeepInside(Vector3 p) => Bounds(new Vector3(p.x, 0, p.z));

        public static void Say(string text, float seconds = 2.5f)
        {
            message = text;
            messageUntil = Time.time + seconds;
        }

        public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Color colour)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            Renderer shape = g.GetComponent<Renderer>();
            if (ShapeMaterial != null) shape.sharedMaterial = ShapeMaterial;
            shape.material.color = colour;
            return g;
        }

        /// <summary>A simple stand-in person, until the real model is ready. The root stands on the floor.</summary>
        public static Transform Figure(string name, Transform parent, Color jacket, Color skin, Color legs, bool horns, out Renderer body)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            body = Shape(PrimitiveType.Capsule, root, new Vector3(0, 1.15f, 0), new Vector3(0.48f, 0.42f, 0.30f), jacket).GetComponent<Renderer>();
            Shape(PrimitiveType.Sphere, root, new Vector3(0, 1.66f, 0.02f), new Vector3(0.21f, 0.27f, 0.23f), skin);
            foreach (int s in new[] { -1, 1 })
            {
                Shape(PrimitiveType.Capsule, root, new Vector3(s * 0.12f, 0.42f, 0), new Vector3(0.17f, 0.43f, 0.18f), legs);
                GameObject arm = Shape(PrimitiveType.Capsule, root, new Vector3(s * 0.29f, 1.12f, 0.16f), new Vector3(0.12f, 0.32f, 0.12f), jacket);
                arm.transform.localRotation = Quaternion.Euler(-42, 0, s * 8);
                Shape(PrimitiveType.Sphere, root, new Vector3(s * 0.045f, 1.70f, 0.125f), Vector3.one * 0.035f,
                    horns ? new Color(1, 0.6f, 0.1f) : Color.black);
                if (!horns) continue;
                GameObject horn = Shape(PrimitiveType.Capsule, root, new Vector3(s * 0.13f, 1.92f, 0), new Vector3(0.045f, 0.17f, 0.045f), new Color(0.35f, 0.3f, 0.24f));
                horn.transform.localRotation = Quaternion.Euler(0, 0, -s * 28);
            }
            return root;
        }
    }

    /// <summary>A floor plan made of rectangles: rooms you can stand in, and furniture you cannot.</summary>
    public class FloorPlan
    {
        readonly Rect[] rooms, furniture;
        readonly float radius;

        public FloorPlan(float bodyRadius, Rect[] roomRects, Rect[] furnitureRects)
        {
            radius = bodyRadius;
            rooms = roomRects;
            furniture = furnitureRects;
        }

        public Vector3 Clamp(Vector3 p)
        {
            var q = new Vector2(p.x, p.z);
            foreach (Rect f in furniture)
            {
                float left = q.x - (f.xMin - radius), right = f.xMax + radius - q.x;
                float down = q.y - (f.yMin - radius), up = f.yMax + radius - q.y;
                if (left <= 0 || right <= 0 || down <= 0 || up <= 0) continue;
                float least = Mathf.Min(Mathf.Min(left, right), Mathf.Min(down, up));
                if (least == left) q.x -= left;
                else if (least == right) q.x += right;
                else if (least == down) q.y -= down;
                else q.y += up;
            }

            Vector2 best = q;
            float bestDistance = float.MaxValue;
            foreach (Rect r in rooms)
            {
                var c = new Vector2(Mathf.Clamp(q.x, r.xMin + radius, r.xMax - radius), Mathf.Clamp(q.y, r.yMin + radius, r.yMax - radius));
                float d = (c - q).sqrMagnitude;
                if (d >= bestDistance) continue;
                bestDistance = d;
                best = c;
            }
            return new Vector3(best.x, 0, best.y);
        }
    }
}

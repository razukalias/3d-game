using UnityEngine;

namespace AshAndSalt
{
    /// <summary>Draws everything on top of the 3D picture.</summary>
    public static class Hud
    {
        public static readonly Color Amber = new Color(0.95f, 0.66f, 0.25f);

        public static float H => Screen.height;
        public static float Line => Screen.height * 0.045f;

        public static GUIStyle Text(float size = 0.03f, TextAnchor anchor = TextAnchor.MiddleLeft, FontStyle style = FontStyle.Normal)
        {
            var s = new GUIStyle(GUI.skin.label) { fontSize = Mathf.Max(8, (int)(H * size)), alignment = anchor, fontStyle = style, richText = true, wordWrap = true };
            s.normal.textColor = s.hover.textColor = Color.white;
            return s;
        }

        public static void Fill(Rect r, Color colour)
        {
            Color old = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }

        public static void Picture(Texture2D picture, Vector2 centre, float size, float degrees = 0)
        {
            if (picture == null) return;
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(degrees, centre);
            GUI.DrawTexture(new Rect(centre.x - size / 2, centre.y - size / 2, size, size), picture);
            GUI.matrix = old;
        }

        public static void Stroke(Vector2 a, Vector2 b, float width, Color colour)
        {
            float length = (b - a).magnitude;
            if (length < 0.01f) return;
            Matrix4x4 old = GUI.matrix;
            GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg, a);
            Fill(new Rect(a.x - width * 0.3f, a.y - width / 2, length + width * 0.6f, width), colour);
            GUI.matrix = old;
        }

        static Texture2D dot;

        public static void Dot(Vector2 centre, float size, Color colour)
        {
            if (dot == null)
            {
                dot = new Texture2D(64, 64, TextureFormat.RGBA32, false);
                for (int y = 0; y < 64; y++)
                    for (int x = 0; x < 64; x++)
                        dot.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(31 - new Vector2(x - 31.5f, y - 31.5f).magnitude)));
                dot.Apply();
            }
            Color old = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(new Rect(centre.x - size / 2, centre.y - size / 2, size, size), dot);
            GUI.color = old;
        }

        public static void Bar(float x, float y, float w, float h, float value, Color colour, string label)
        {
            Fill(new Rect(x, y, w, h), new Color(0, 0, 0, 0.6f));
            Fill(new Rect(x, y, w * Mathf.Clamp01(value), h), colour);
            GUI.Label(new Rect(x + h * 0.3f, y, w, h), label, Text());
        }

        public static void PlayerBars(PlayerModel p, string hero)
        {
            float x = Screen.safeArea.x + H * 0.03f, y = H * 0.03f, w = H * 0.45f;
            Bar(x, y, w, Line, p.Health / Tuning.MaxHealth, new Color(0.7f, 0.15f, 0.15f), hero);
            Bar(x, y + Line * 1.1f, w, Line, p.Stamina / Tuning.MaxStamina, new Color(0.2f, 0.55f, 0.3f), "Stamina");
            Bar(x, y + Line * 2.2f, w, Line, p.Oil / Tuning.MaxOil, new Color(0.8f, 0.5f, 0.1f), "Oil");
            GUI.Label(new Rect(x, y + Line * 3.3f, w * 2, Line), p.Reloading ? "Reloading..." : $"Salt {p.Shells}/{Tuning.MaxShells}", Text());
        }

        public static void EnemyBars(EnemyModel e, string host)
        {
            float w = H * 0.45f, x = Screen.safeArea.xMax - w - H * 0.03f, y = H * 0.03f;
            Bar(x, y, w, Line, e.HostLife / Tuning.MaxHostLife, new Color(0.25f, 0.45f, 0.75f), host);
            y += Line * 1.1f;
            if (e.State == EnemyState.Possessed)
                Bar(x, y, w, Line, e.Grip / Tuning.MaxGrip, new Color(0.45f, 0.15f, 0.55f), "Demon's grip");
            else if (e.State == EnemyState.Exposed)
                Bar(x, y, w, Line, e.TimeLeft / Tuning.ExposedTime, Color.grey, $"Exposed {e.TimeLeft:0.0} s");
            else if (e.State == EnemyState.DemonOutside)
            {
                Bar(x, y, w, Line, e.DemonHealth / (e.HostAlive ? Tuning.DemonHealth : Tuning.FreedDemonHealth), new Color(0.8f, 0.3f, 0.1f), "Demon");
                if (e.HostAlive) Bar(x, y + Line * 1.1f, w, Line, e.TimeLeft / Tuning.OutsideTime, Color.grey, $"Returns in {e.TimeLeft:0.0} s");
            }
        }

        public static void Buttons(TouchPad pad, bool chainReady, string use = null)
        {
            bool keys = !Application.isMobilePlatform;
            foreach (TouchPad.PadButton b in pad.Buttons)
            {
                if (b.Id == TouchPad.Button.Use && use == null) continue;
                Vector2 c = pad.Centre(b);
                float u = pad.Unit;
                bool hot = b.Id == TouchPad.Button.Use || b.Id == TouchPad.Button.Chain && chainReady;
                var r = new Rect(c.x - u / 2, H - c.y - u / 2, u, u);
                Fill(r, hot ? new Color(0.9f, 0.65f, 0.1f, 0.85f) : new Color(0, 0, 0, pad.Held(b.Id) ? 0.7f : 0.4f));
                string label = b.Id == TouchPad.Button.Use ? use : b.Label;
                GUI.Label(r, keys ? $"{label}\n<size={(int)(H * 0.022f)}>{b.Key}</size>" : label, Text(0.028f, TextAnchor.MiddleCenter, FontStyle.Bold));
            }
        }

        /// <summary>A mark in the air, with a bar that runs out when the hit lands.</summary>
        public static void Warning(Vector3 worldPoint, float left)
        {
            Vector3 at = Camera.main.WorldToScreenPoint(worldPoint);
            if (at.z <= 0) return;
            float size = H * 0.1f;
            float x = Mathf.Clamp(at.x, size, Screen.width - size), y = Mathf.Clamp(H - at.y, size * 2, H - size);
            GUIStyle mark = Text(0.1f, TextAnchor.LowerCenter, FontStyle.Bold);
            var r = new Rect(x - size, y - size * 1.6f, size * 2, size * 1.5f);
            mark.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + size * 0.05f, r.y + size * 0.05f, r.width, r.height), "!", mark);
            mark.normal.textColor = Color.yellow;
            GUI.Label(r, "!", mark);
            Fill(new Rect(x - size * 0.75f, y, size * 1.5f, size * 0.14f), new Color(0, 0, 0, 0.6f));
            Fill(new Rect(x - size * 0.75f, y, size * 1.5f * left, size * 0.14f), Color.yellow);
        }

        public static void Banner(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            var r = new Rect(Screen.width * 0.2f, H * 0.24f, Screen.width * 0.6f, Line * 1.6f);
            Fill(r, new Color(0, 0, 0, 0.6f));
            GUI.Label(r, text, Text(0.032f, TextAnchor.MiddleCenter));
        }

        public static void Goal(string goal, string count)
        {
            float w = H * 0.62f, x = Screen.safeArea.xMax - w - H * 0.03f;
            GUI.Label(new Rect(x, H * 0.03f, w, Line), goal, Text(0.032f, TextAnchor.MiddleRight, FontStyle.Bold));
            GUIStyle s = Text(0.03f, TextAnchor.MiddleRight);
            s.normal.textColor = Amber;
            GUI.Label(new Rect(x, H * 0.03f + Line, w, Line), count, s);
        }

        public static void Title(string title, string below, float alpha)
        {
            GUIStyle big = Text(0.12f, TextAnchor.LowerCenter, FontStyle.Bold), small = Text(0.035f, TextAnchor.UpperCenter);
            big.normal.textColor = new Color(Amber.r, Amber.g, Amber.b, alpha);
            small.normal.textColor = new Color(1, 1, 1, alpha);
            GUI.Label(new Rect(0, H * 0.28f, Screen.width, H * 0.2f), title, big);
            GUI.Label(new Rect(0, H * 0.5f, Screen.width, H * 0.1f), below, small);
        }

        public static void Subtitles()
        {
            if (Sfx.Subtitle == "") return;
            var r = new Rect(Screen.width * 0.24f, H * 0.86f, Screen.width * 0.44f, H * 0.11f);
            Fill(r, new Color(0, 0, 0, 0.7f));
            string who = Sfx.Speaker == "" ? "" : $"<color=#f2a840><b>{Sfx.Speaker}:</b></color> ";
            GUI.Label(new Rect(r.x + Line * 0.4f, r.y, r.width - Line * 0.8f, r.height), who + Sfx.Subtitle, Text(0.032f, TextAnchor.MiddleCenter));
        }
    }
}

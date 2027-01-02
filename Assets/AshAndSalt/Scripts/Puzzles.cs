using System;
using UnityEngine;

namespace AshAndSalt
{
    /// <summary>One finger, or the mouse. Used while a close-up is open.</summary>
    public static class Finger
    {
        public static Vector2 Position { get; private set; }   // from the top left corner, like the display code
        public static bool Down { get; private set; }
        public static bool Held { get; private set; }
        public static bool Up { get; private set; }

        /// <summary>The self-test puts its own finger here.</summary>
        public static Vector2? Pretend;
        static bool pretended;

        public static void Read()
        {
            Vector2 p;
            if (Pretend != null || pretended)
            {
                Down = Pretend != null && !pretended;
                Up = Pretend == null;
                Held = Pretend != null;
                if (Pretend is Vector2 at) Position = at;
                pretended = Pretend != null;
                return;
            }
            if (Input.touchCount > 0)
            {
                Touch t = Input.GetTouch(0);
                p = t.position;
                Down = t.phase == TouchPhase.Began;
                Up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                Held = !Up;
            }
            else
            {
                p = Input.mousePosition;
                Down = Input.GetMouseButtonDown(0);
                Up = Input.GetMouseButtonUp(0);
                Held = Input.GetMouseButton(0);
            }
            Position = new Vector2(p.x, Screen.height - p.y);
        }

        public static float AngleAround(Vector2 centre)
        {
            Vector2 d = Position - centre;
            return Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
        }
    }

    /// <summary>A close-up the player opens with USE and leaves with BACK.</summary>
    public abstract class Puzzle
    {
        public bool Solved { get; protected set; }
        public bool Closed { get; protected set; }

        /// <summary>Where the camera goes, or null to keep the picture and darken it.</summary>
        public virtual (Vector3 at, Vector3 lookAt, float zoom)? View => null;

        protected static float H => Screen.height;
        protected static float W => Screen.width;
        static Rect BackButton => new Rect(Screen.safeArea.x + H * 0.04f, H * 0.04f, H * 0.24f, H * 0.11f);

        public virtual void Open() => Closed = false;
        protected abstract void Play(float dt);
        protected abstract void Draw();

        public void Update(float dt)
        {
            if (Finger.Down && BackButton.Contains(Finger.Position) || Input.GetKeyDown(KeyCode.Escape)) Closed = true;
            else Play(dt);
        }

        public void Gui()
        {
            if (View == null) Hud.Fill(new Rect(0, 0, W, H), new Color(0.02f, 0.02f, 0.03f, 0.88f));
            Draw();
            Hud.Fill(BackButton, new Color(0, 0, 0, 0.65f));
            GUI.Label(BackButton, "BACK", Hud.Text(0.035f, TextAnchor.MiddleCenter, FontStyle.Bold));
        }

        protected static void Help(string text) =>
            GUI.Label(new Rect(W * 0.25f, H * 0.04f, W * 0.5f, H * 0.11f), text, Hud.Text(0.034f, TextAnchor.MiddleCenter));

        protected static Texture2D Picture(string name) => Resources.Load<Texture2D>("Room14/" + name);
    }

    /// <summary>Looking into the bathroom mirror. One tile is cracked, but only in there.</summary>
    public class MirrorLook : Puzzle
    {
        public override (Vector3, Vector3, float)? View => (new Vector3(-5.95f, 1.60f, -1.0f), new Vector3(-6.1f, 1.48f, 3.3f), 46);
        protected override void Play(float dt) { }
        protected override void Draw() => Help("Look at the wall behind you");
    }

    /// <summary>The real wall. Tap the tile that was cracked in the mirror.</summary>
    public class TileWall : Puzzle
    {
        const float WallZ = -3.5f, Tile = 0.3f, Left = -8;
        const int Column = 4, Row = 4;

        readonly Room14View room;
        readonly Transform mark;
        float markTime;

        public TileWall(Room14View view)
        {
            room = view;
            mark = view.Glow(Vector3.zero, null, new Color(0.5f, 0.35f, 0.2f, 1));
            mark.localRotation = Quaternion.Euler(0, 180, 0);
            mark.localScale = Vector3.one * 0.5f;
            mark.gameObject.SetActive(false);
        }

        public override (Vector3, Vector3, float)? View => (new Vector3(-6.45f, 1.35f, -1.75f), new Vector3(-6.45f, 1.2f, -3.5f), 52);

        protected override void Play(float dt)
        {
            markTime -= dt;
            if (markTime <= 0) mark.gameObject.SetActive(false);
            if (!Finger.Down) return;

            Ray ray = Camera.main.ScreenPointToRay(new Vector3(Finger.Position.x, H - Finger.Position.y));
            if (ray.direction.z >= -0.01f) return;
            Vector3 hit = ray.GetPoint((WallZ - ray.origin.z) / ray.direction.z);
            int column = Mathf.FloorToInt((hit.x - Left) / Tile), row = Mathf.FloorToInt(hit.y / Tile);
            if (row < 0 || row > 5) return;
            if (column == Column && row == Row)
            {
                Sfx.Play("SFX-PUZ-02_Mirror_Break_Inward");
                mark.gameObject.SetActive(false);
                room.OpenTile();
                Solved = true;
                return;
            }
            mark.localPosition = new Vector3(Left + (column + 0.5f) * Tile, (row + 0.5f) * Tile, WallZ + 0.03f);
            mark.gameObject.SetActive(true);
            markTime = 0.5f;
            Sfx.Play("SFX-COM-04_Furniture_Impact", 0.25f);
            World.Say("Solid. Not this one.", 1.2f);
        }

        protected override void Draw() => Help("Tap a tile to break it");
    }

    /// <summary>Two taps, turned to the time on the stopped clock.</summary>
    public class Taps : Puzzle
    {
        const int Hours = 3, Minutes = 14;
        const float HourStep = 30, MinuteStep = 12;

        readonly Texture2D valve = Picture("UiValve");
        readonly float[] angle = new float[2];
        int held = -1;
        float last, right;

        public static Vector2 Centre(int i) => new Vector2(W * (i == 0 ? 0.33f : 0.67f), H * 0.5f);
        static float Size => H * 0.46f;
        int Value(int i) => Mathf.RoundToInt(angle[i] / (i == 0 ? HourStep : MinuteStep));

        protected override void Play(float dt)
        {
            if (Finger.Down)
                for (int i = 0; i < 2; i++)
                    if ((Finger.Position - Centre(i)).magnitude < Size * 0.65f) { held = i; last = Finger.AngleAround(Centre(i)); }

            if (held >= 0 && Finger.Held)
            {
                int before = Value(held);
                float now = Finger.AngleAround(Centre(held));
                float limit = held == 0 ? HourStep * 12 : MinuteStep * 59;
                angle[held] = Mathf.Clamp(angle[held] + Mathf.DeltaAngle(last, now), 0, limit);
                last = now;
                if (Value(held) != before) Sfx.Play("SFX-AUX-01_Lobby_Clock_Tick", 0.8f);
            }
            if (!Finger.Held && held >= 0)
            {
                angle[held] = Value(held) * (held == 0 ? HourStep : MinuteStep); // settle on a whole number
                held = -1;
                Sfx.Play("SFX-PUZ-03_Bathtub_Taps", 0.5f);
            }

            bool correct = held < 0 && Value(0) == Hours && Value(1) == Minutes;
            right = correct ? right + dt : 0;
            if (right < 0.6f) return;
            Sfx.Play("SFX-PUZ-04_Black_Water_Drain");
            Solved = true;
        }

        protected override void Draw()
        {
            Help("Turn the taps. They click like a clock.");
            for (int i = 0; i < 2; i++)
            {
                Vector2 c = Centre(i);
                Hud.Picture(valve, c, Size, angle[i]);
                var r = new Rect(c.x - H * 0.1f, c.y + Size * 0.58f, H * 0.2f, H * 0.1f);
                Hud.Fill(r, new Color(0, 0, 0, 0.8f));
                GUIStyle number = Hud.Text(0.07f, TextAnchor.MiddleCenter, FontStyle.Bold);
                number.normal.textColor = Hud.Amber;
                GUI.Label(r, Value(i).ToString(i == 0 ? "0" : "00"), number);
            }
        }
    }

    /// <summary>Turn the dial until the lullaby is clear, and hold it there.</summary>
    public class RadioDial : Puzzle
    {
        const float Low = 88, High = 108, Station = 101.4f, Clear = 0.35f, HoldTime = 1.5f;

        readonly Texture2D knob = Picture("UiKnob");
        float tuned = 90.5f, turn, last, hold;
        bool held;

        public static Vector2 Centre => new Vector2(W * 0.5f, H * 0.66f);
        static float Size => H * 0.42f;
        float Closeness => Mathf.Clamp01(1 - Mathf.Abs(tuned - Station) / 3);

        public override void Open()
        {
            base.Open();
            Sfx.Play("SFX-PUZ-05_Radio_Tuning", 0.3f);
        }

        protected override void Play(float dt)
        {
            if (Finger.Down && (Finger.Position - Centre).magnitude < Size * 0.75f) { held = true; last = Finger.AngleAround(Centre); }
            if (!Finger.Held) held = false;
            if (held)
            {
                float now = Finger.AngleAround(Centre), delta = Mathf.DeltaAngle(last, now);
                float next = Mathf.Clamp(tuned + delta / 40, Low, High);
                turn += (next - tuned) * 40;
                tuned = next;
                last = now;
            }
            bool clear = Mathf.Abs(tuned - Station) < Clear;
            Sfx.Radio(clear ? 0.03f : 0.35f * (1 - Closeness * 0.7f), clear ? 0.7f : 0.3f * Closeness * Closeness);
            hold = clear ? hold + dt : 0;
            if (hold > HoldTime) Solved = true;
        }

        static float Place(Rect band, float f) => band.x + band.width * (0.05f + 0.9f * (f - Low) / (High - Low));

        protected override void Draw()
        {
            Help("Turn the dial. Listen under the static.");
            var band = new Rect(W * 0.2f, H * 0.2f, W * 0.6f, H * 0.16f);
            bool clear = Mathf.Abs(tuned - Station) < Clear;
            Hud.Fill(band, clear ? new Color(0.75f, 0.5f, 0.16f) : new Color(0.42f, 0.28f, 0.10f));
            for (int f = (int)Low; f <= High; f++)
            {
                float x = Place(band, f);
                bool big = f % 4 == 0;
                Hud.Fill(new Rect(x - 1, band.y, 2, band.height * (big ? 0.35f : 0.2f)), Color.black);
                if (big) GUI.Label(new Rect(x - H * 0.06f, band.y + band.height * 0.36f, H * 0.12f, H * 0.06f), $"<color=#1a1008>{f}</color>", Hud.Text(0.032f, TextAnchor.MiddleCenter, FontStyle.Bold));
            }
            float needle = Place(band, tuned);
            Hud.Fill(new Rect(needle - H * 0.004f, band.y, H * 0.008f, band.height), new Color(0.8f, 0.05f, 0.05f));
            Hud.Picture(knob, Centre, Size, turn);
        }
    }

    /// <summary>Put the bowl together from the heart outward, and turn each ring until the writing runs on.</summary>
    public class BowlTable : Puzzle
    {
        const float Snap = 8;

        readonly Texture2D[] pictures = { Picture("UiBowlHeart"), Picture("UiBowlRing"), Picture("UiBowlRim") };
        readonly string[] names = { "Heart", "Ring", "Rim" };
        readonly float[] radius = { 0.40f, 0.72f, 1 };      // outer edge of each piece, as a part of the whole bowl
        readonly int[] shelf = { 2, 0, 1 };                 // the order they lie beside the table
        readonly float[] angle = { 0, 137, 251 };
        int placed;          // how many pieces are in
        bool turning;        // the newest piece still has to be turned
        bool held;
        float last, flash, done;

        public static Vector2 Centre => new Vector2(W * 0.56f, H * 0.56f);
        static float Size => H * 0.78f;
        public static Vector2 Shelf(int slot) => new Vector2(W * 0.14f, H * (0.34f + 0.235f * slot));

        protected override void Play(float dt)
        {
            flash -= dt;
            if (placed == 3 && !turning)
            {
                done += dt;
                if (done > 1.6f) Solved = true;
                return;
            }
            if (!turning) { Place(); return; }

            int piece = placed - 1;
            if (Finger.Down && (Finger.Position - Centre).magnitude < Size * 0.65f) { held = true; last = Finger.AngleAround(Centre); Sfx.Play("SFX-PUZ-07_Bowl_Rotation", 0.7f); }
            if (held && Finger.Held)
            {
                float now = Finger.AngleAround(Centre);
                angle[piece] += Mathf.DeltaAngle(last, now);
                last = now;
            }
            if (!held || Finger.Held) return;
            held = false;
            if (Mathf.Abs(Mathf.DeltaAngle(angle[piece], 0)) > Snap)
            {
                Sfx.Play("SFX-PUZ-08_Bowl_Alignment_Failure");
                return;
            }
            angle[piece] = 0;
            turning = false;
            flash = 0.5f;
            Sfx.Play("SFX-PUZ-09_Bowl_Alignment_Success");
            if (placed == 3) Sfx.Play("SFX-PUZ-10_Bowl_Resonance");
        }

        void Place()
        {
            if (!Finger.Down) return;
            for (int slot = 0; slot < 3; slot++)
            {
                int piece = shelf[slot];
                if (piece < placed || (Finger.Position - Shelf(slot)).magnitude > H * 0.11f) continue;
                if (piece != placed)
                {
                    Sfx.Play("SFX-PUZ-08_Bowl_Alignment_Failure");
                    World.Say("It will not hold. Something belongs inside it first.", 2);
                    return;
                }
                placed++;
                turning = piece > 0; // the heart has only one way to lie
                Sfx.Play("SFX-PUZ-06_Bowl_Piece_Place");
                return;
            }
        }

        protected override void Draw()
        {
            Help(placed == 3 && !turning ? "" : turning ? "Turn it until the writing and the red lines run on" : "Tap the piece that comes next");
            Color old = GUI.color;
            for (int i = placed - 1; i >= 0; i--)
            {
                bool glow = flash > 0 && i == placed - 1 || placed == 3 && !turning;
                GUI.color = glow ? new Color(1, 0.8f, 0.5f) : Color.white;
                Hud.Picture(pictures[i], Centre, Size, angle[i]);
            }
            GUI.color = old;
            for (int slot = 0; slot < 3; slot++)
            {
                int piece = shelf[slot];
                if (piece < placed) continue;
                Vector2 c = Shelf(slot);
                Hud.Picture(pictures[piece], c, H * 0.19f / radius[piece], angle[piece]);
                GUI.Label(new Rect(c.x + H * 0.11f, c.y - H * 0.03f, H * 0.16f, H * 0.06f), names[piece], Hud.Text(0.03f));
            }
        }
    }
}

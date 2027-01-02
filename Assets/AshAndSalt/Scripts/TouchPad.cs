using System.Collections.Generic;
using UnityEngine;

namespace AshAndSalt
{
    /// <summary>Virtual stick and buttons. The mouse and keyboard work too, for testing in the editor.</summary>
    [DefaultExecutionOrder(-100)]
    public class TouchPad : MonoBehaviour
    {
        public enum Button { Attack, Dodge, Salt, Flame, Chain, Use }

        public class PadButton
        {
            public Button Id;
            public string Label, Key;
            public Vector2 Offset; // from the bottom right corner, in button widths
        }

        enum Role { Stick, Button, Look }

        class Pointer
        {
            public Role Role;
            public Button Button;
            public Vector2 Start, Last;
            public bool Swiped;
        }

        static readonly PadButton[] fight =
        {
            new PadButton { Id = Button.Attack, Label = "HIT", Key = "J", Offset = new Vector2(1.0f, 0.9f) },
            new PadButton { Id = Button.Dodge, Label = "DODGE", Key = "Space", Offset = new Vector2(2.2f, 0.7f) },
            new PadButton { Id = Button.Salt, Label = "SALT", Key = "K", Offset = new Vector2(1.0f, 2.1f) },
            new PadButton { Id = Button.Flame, Label = "FIRE", Key = "hold L", Offset = new Vector2(2.2f, 1.9f) },
            new PadButton { Id = Button.Chain, Label = "CHAIN", Key = "I", Offset = new Vector2(3.4f, 1.3f) },
        };

        static readonly PadButton[] explore =
        {
            new PadButton { Id = Button.Use, Label = "USE", Key = "F", Offset = new Vector2(1.0f, 0.9f) },
            new PadButton { Id = Button.Dodge, Label = "DODGE", Key = "Space", Offset = new Vector2(2.2f, 0.7f) },
            new PadButton { Id = Button.Flame, Label = "LIGHT", Key = "L", Offset = new Vector2(2.2f, 1.9f) },
        };

        static readonly PadButton[] chainOnly =
        {
            new PadButton { Id = Button.Chain, Label = "CHAIN", Key = "I", Offset = new Vector2(1.0f, 0.9f) },
            new PadButton { Id = Button.Dodge, Label = "DODGE", Key = "Space", Offset = new Vector2(2.2f, 0.7f) },
            new PadButton { Id = Button.Flame, Label = "LIGHT", Key = "L", Offset = new Vector2(2.2f, 1.9f) },
        };

        static readonly PadButton[] none = { };

        public enum Layout { Fight, Explore, ChainOnly, Hidden }
        public Layout Mode = Layout.Fight;

        public PadButton[] Buttons => Mode == Layout.Fight ? fight : Mode == Layout.Explore ? explore : Mode == Layout.ChainOnly ? chainOnly : none;

        public Vector2 Move { get; private set; }
        public float Look { get; private set; }
        public Vector2? Swipe { get; private set; }
        public bool PullKey { get; private set; }

        readonly Dictionary<int, Pointer> pointers = new Dictionary<int, Pointer>();
        readonly HashSet<Button> pressed = new HashSet<Button>();
        readonly HashSet<Button> held = new HashSet<Button>();

        public float Unit => Screen.height * 0.16f;
        public bool Pressed(Button b) => pressed.Contains(b);
        public bool Held(Button b) => held.Contains(b);
        public Vector2 Centre(PadButton b) => new Vector2(Screen.width - b.Offset.x * Unit, b.Offset.y * Unit);

        /// <summary>The self-test presses buttons and walks through these.</summary>
        public static Button? PretendPress;
        public static Vector2 PretendMove;

        void Awake() => Input.simulateMouseWithTouches = false;

        void Update()
        {
            Move = Vector2.zero;
            Look = 0;
            Swipe = null;
            PullKey = false;
            pressed.Clear();
            held.Clear();
            if (Mode == Layout.Hidden) { pointers.Clear(); return; }

            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                bool ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
                Track(t.fingerId, t.position, t.phase == TouchPhase.Began, ended);
            }
            if (Input.touchCount == 0)
            {
                if (Input.GetMouseButton(0) || Input.GetMouseButtonUp(0))
                    Track(-1, Input.mousePosition, Input.GetMouseButtonDown(0), Input.GetMouseButtonUp(0));
            }
            ReadKeyboard();
            if (PretendMove != Vector2.zero) Move = PretendMove;
            if (PretendPress is Button b) { pressed.Add(b); held.Add(b); PullKey |= b == Button.Chain; PretendPress = null; }
        }

        void Track(int id, Vector2 pos, bool began, bool ended)
        {
            if (began) pointers[id] = Begin(pos);
            if (!pointers.TryGetValue(id, out Pointer p)) return;

            switch (p.Role)
            {
                case Role.Stick:
                    Move = Vector2.ClampMagnitude((pos - p.Start) / (Unit * 0.6f), 1);
                    break;
                case Role.Button:
                    held.Add(p.Button);
                    break;
                case Role.Look:
                    Look += (pos.x - p.Last.x) / Screen.height * 180;
                    break;
            }
            if (p.Role != Role.Stick && !p.Swiped && (pos - p.Start).magnitude > Screen.height * 0.08f)
            {
                p.Swiped = true;
                Swipe = pos - p.Start;
            }
            p.Last = pos;
            if (ended) pointers.Remove(id);
        }

        Pointer Begin(Vector2 pos)
        {
            var p = new Pointer { Start = pos, Last = pos, Role = Role.Look };
            foreach (PadButton b in Buttons)
            {
                if ((Centre(b) - pos).magnitude > Unit * 0.55f) continue;
                p.Role = Role.Button;
                p.Button = b.Id;
                pressed.Add(b.Id);
                return p;
            }
            if (pos.x < Screen.width * 0.4f) p.Role = Role.Stick;
            return p;
        }

        void ReadKeyboard()
        {
            var keys = new Vector2(
                (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0),
                (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0));
            if (keys != Vector2.zero) Move = keys.normalized;
            Look += ((Input.GetKey(KeyCode.E) ? 1 : 0) - (Input.GetKey(KeyCode.Q) ? 1 : 0)) * 120 * Time.deltaTime;
            Key(KeyCode.F, Button.Use);
            Key(KeyCode.J, Button.Attack);
            Key(KeyCode.Space, Button.Dodge);
            Key(KeyCode.K, Button.Salt);
            Key(KeyCode.L, Button.Flame);
            Key(KeyCode.I, Button.Chain);
            PullKey = Input.GetKeyDown(KeyCode.I); // a second press of I counts as the swipe
        }

        void Key(KeyCode key, Button b)
        {
            if (Input.GetKeyDown(key)) pressed.Add(b);
            if (Input.GetKey(key)) held.Add(b);
        }
    }
}

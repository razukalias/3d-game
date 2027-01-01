using UnityEngine;

namespace AshAndSalt
{
    /// <summary>Put this on one empty GameObject and press Play. It builds the whole test arena.</summary>
    public class Greybox : MonoBehaviour
    {
        const float ArenaHalf = 9;

        [Tooltip("Used for every shape. It also makes sure its shader is included in phone builds.")]
        [SerializeField] Material shapeMaterial = null;

        static Material sharedShapeMaterial;
        public static Material ShapeMaterial => sharedShapeMaterial;

        static string message = "";
        static float messageUntil;

        PlayerController player;
        EnemyController enemy;
        TouchPad pad;
        Transform cameraTransform;
        float endTime;

        public static void Say(string text)
        {
            message = text;
            messageUntil = Time.time + 2.5f;
        }

        public static Vector3 KeepInside(Vector3 p) =>
            new Vector3(Mathf.Clamp(p.x, -ArenaHalf, ArenaHalf), 0, Mathf.Clamp(p.z, -ArenaHalf, ArenaHalf));

        public static GameObject Shape(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Color colour)
        {
            GameObject g = GameObject.CreatePrimitive(type);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = at;
            g.transform.localScale = size;
            Renderer shape = g.GetComponent<Renderer>();
            if (sharedShapeMaterial != null) shape.sharedMaterial = sharedShapeMaterial;
            shape.material.color = colour;
            return g;
        }

        /// <summary>A capsule with a small nose, so you can see which way it faces. The root stands on the floor.</summary>
        public static Transform Body(string name, Transform parent, Color colour, out Renderer renderer)
        {
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            renderer = Shape(PrimitiveType.Capsule, root, new Vector3(0, 1, 0), Vector3.one, colour)
                .GetComponent<Renderer>();
            Shape(PrimitiveType.Cube, root, new Vector3(0, 1.5f, 0.5f), Vector3.one * 0.25f, Color.white);
            return root;
        }

        void Awake()
        {
            sharedShapeMaterial = shapeMaterial;
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.LandscapeLeft;

            Camera cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                cam.gameObject.AddComponent<AudioListener>();
            }
            if (FindAnyObjectByType<Light>() == null)
            {
                Light sun = new GameObject("Light").AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.transform.rotation = Quaternion.Euler(50, -30, 0);
            }

            BuildRoom();

            pad = gameObject.AddComponent<TouchPad>();
            cameraTransform = cam.transform;
            StartRound();
        }

        void StartRound()
        {
            message = "";
            if (player != null) Destroy(player.gameObject);
            if (enemy != null) Destroy(enemy.gameObject);

            Transform mara = Body("Mara", null, Color.grey, out _);
            mara.position = new Vector3(0, 0, -5);
            player = mara.gameObject.AddComponent<PlayerController>();
            enemy = new GameObject("Possessed guest").AddComponent<EnemyController>();
            enemy.Setup(player);
            enemy.transform.GetChild(0).position = new Vector3(0, 0, 4);
            player.Setup(pad, enemy, cameraTransform);
        }

        void BuildRoom()
        {
            Transform room = new GameObject("Room").transform;
            float size = ArenaHalf * 2 + 1;
            var wall = new Color(0.35f, 0.35f, 0.38f);
            Shape(PrimitiveType.Cube, room, new Vector3(0, -0.1f, 0), new Vector3(size, 0.2f, size), new Color(0.5f, 0.5f, 0.5f));
            for (int i = -4; i <= 4; i++)
                Shape(PrimitiveType.Cube, room, new Vector3(i * 2, 0.01f, 0), new Vector3(0.04f, 0.01f, size), wall);
            foreach (int s in new[] { -1, 1 })
            {
                Shape(PrimitiveType.Cube, room, new Vector3(s * size / 2, 0.5f, 0), new Vector3(0.2f, 1, size), wall);
                Shape(PrimitiveType.Cube, room, new Vector3(0, 0.5f, s * size / 2), new Vector3(size, 1, 0.2f), wall);
            }
        }

        bool Finished => !player.Model.Alive || enemy.Model.State == EnemyState.Destroyed;

        void Update()
        {
            if (!Finished) { endTime = Time.time; return; }
            bool tap = Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Return);
            for (int i = 0; i < Input.touchCount; i++) tap |= Input.GetTouch(i).phase == TouchPhase.Began;
            if (tap && Time.time - endTime > 1) StartRound();
        }

        // ---------- Simple on-screen display ----------

        void OnGUI()
        {
            float h = Screen.height, line = h * 0.045f;
            var text = new GUIStyle(GUI.skin.label) { fontSize = (int)(h * 0.03f), alignment = TextAnchor.MiddleLeft };
            var centre = new GUIStyle(text) { alignment = TextAnchor.MiddleCenter };
            text.normal.textColor = centre.normal.textColor = Color.white;

            PlayerModel p = player.Model;
            Rect safe = Screen.safeArea;
            float x = safe.x + h * 0.03f, y = h * 0.03f, w = h * 0.45f;
            Bar(x, y, w, line, p.Health / Tuning.MaxHealth, new Color(0.7f, 0.15f, 0.15f), "Mara", text);
            Bar(x, y + line * 1.1f, w, line, p.Stamina / Tuning.MaxStamina, new Color(0.2f, 0.55f, 0.3f), "Stamina", text);
            Bar(x, y + line * 2.2f, w, line, p.Oil / Tuning.MaxOil, new Color(0.8f, 0.5f, 0.1f), "Oil", text);
            GUI.Label(new Rect(x, y + line * 3.3f, w * 2, line),
                p.Reloading ? "Reloading..." : $"Shells {p.Shells}/{Tuning.MaxShells}", text);

            EnemyModel e = enemy.Model;
            float ex = safe.xMax - w - h * 0.03f;
            Bar(ex, y, w, line, e.HostLife / Tuning.MaxHostLife, new Color(0.25f, 0.45f, 0.75f), "Host life", text);
            if (e.State == EnemyState.Possessed)
                Bar(ex, y + line * 1.1f, w, line, e.Grip / Tuning.MaxGrip, new Color(0.45f, 0.15f, 0.55f), "Demon's grip", text);
            else if (e.State == EnemyState.Exposed)
                Bar(ex, y + line * 1.1f, w, line, e.TimeLeft / Tuning.ExposedTime, Color.grey, $"Exposed {e.TimeLeft:0.0} s", text);
            else if (e.State == EnemyState.DemonOutside)
            {
                float max = e.HostAlive ? Tuning.DemonHealth : Tuning.FreedDemonHealth;
                Bar(ex, y + line * 1.1f, w, line, e.DemonHealth / max, new Color(0.8f, 0.3f, 0.1f), "Demon", text);
                if (e.HostAlive)
                    Bar(ex, y + line * 2.2f, w, line, e.TimeLeft / Tuning.OutsideTime, Color.grey, $"Returns in {e.TimeLeft:0.0} s", text);
            }

            if (enemy.Warning > 0) DrawWarning(h);

            foreach (TouchPad.PadButton b in pad.Buttons)
            {
                Vector2 c = pad.Centre(b);
                float u = pad.Unit;
                bool hot = b.Id == TouchPad.Button.Chain && e.State == EnemyState.Exposed;
                Fill(new Rect(c.x - u / 2, h - c.y - u / 2, u, u),
                    hot ? new Color(0.9f, 0.7f, 0.1f, 0.8f) : new Color(0, 0, 0, pad.Held(b.Id) ? 0.7f : 0.4f));
                GUI.Label(new Rect(c.x - u / 2, h - c.y - u / 2, u, u), b.Label, centre);
            }

            string big = !p.Alive ? "MARA IS DEAD  -  tap to restart"
                : e.HostSaved ? "HOST SAVED  -  tap to restart"
                : e.State == EnemyState.Destroyed ? $"DEMON DESTROYED, HOST LOST (corruption +{p.Corruption:0})  -  tap to restart"
                : Time.time < messageUntil ? message : "";
            if (big != "")
            {
                var r = new Rect(Screen.width * 0.15f, h * 0.27f, Screen.width * 0.7f, line * 1.6f);
                Fill(r, new Color(0, 0, 0, 0.6f));
                GUI.Label(r, big, centre);
            }
        }

        /// <summary>A mark above the enemy's head, with a bar that runs out when the hit lands.</summary>
        void DrawWarning(float h)
        {
            Vector3 at = Camera.main.WorldToScreenPoint(enemy.Position + Vector3.up * 2.3f);
            if (at.z <= 0) return;
            float size = h * 0.1f;
            float x = Mathf.Clamp(at.x, size, Screen.width - size);
            float y = Mathf.Clamp(h - at.y, size * 2, h - size);
            var mark = new GUIStyle(GUI.skin.label)
            {
                fontSize = (int)size, fontStyle = FontStyle.Bold, alignment = TextAnchor.LowerCenter
            };
            var r = new Rect(x - size, y - size * 1.6f, size * 2, size * 1.5f);
            mark.normal.textColor = Color.black;
            GUI.Label(new Rect(r.x + size * 0.05f, r.y + size * 0.05f, r.width, r.height), "!", mark);
            mark.normal.textColor = Color.yellow;
            GUI.Label(r, "!", mark);
            Fill(new Rect(x - size * 0.75f, y, size * 1.5f, size * 0.14f), new Color(0, 0, 0, 0.6f));
            Fill(new Rect(x - size * 0.75f, y, size * 1.5f * enemy.Warning, size * 0.14f), Color.yellow);
        }

        static void Bar(float x, float y, float w, float h, float value, Color colour, string label, GUIStyle style)
        {
            Fill(new Rect(x, y, w, h), new Color(0, 0, 0, 0.6f));
            Fill(new Rect(x, y, w * Mathf.Clamp01(value), h), colour);
            GUI.Label(new Rect(x + h * 0.3f, y, w, h), label, style);
        }

        static void Fill(Rect r, Color colour)
        {
            Color old = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}

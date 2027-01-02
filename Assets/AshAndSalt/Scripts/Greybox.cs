using UnityEngine;

namespace AshAndSalt
{
    /// <summary>The training arena: one plain room and one enemy, for trying out the fight.</summary>
    public class Greybox : MonoBehaviour
    {
        const float ArenaHalf = 9;

        [Tooltip("Used for every shape. It also makes sure its shader is included in phone builds.")]
        [SerializeField] Material shapeMaterial = null;

        PlayerController player;
        EnemyController enemy;
        TouchPad pad;
        Transform cameraTransform;
        float endTime;

        void Awake()
        {
            World.ShapeMaterial = shapeMaterial;
            World.Bounds = p => new Vector3(Mathf.Clamp(p.x, -ArenaHalf, ArenaHalf), 0, Mathf.Clamp(p.z, -ArenaHalf, ArenaHalf));
            Sfx.Create(gameObject);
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
            World.Say("", 0);
            if (player != null) Destroy(player.gameObject);
            if (enemy != null) Destroy(enemy.gameObject);

            Transform mara = World.Figure("Mara", null, Color.grey, Color.grey, Color.grey, false, out _);
            mara.position = new Vector3(0, 0, -5);
            player = mara.gameObject.AddComponent<PlayerController>();
            enemy = new GameObject("Possessed guest").AddComponent<EnemyController>();
            enemy.Setup(player);
            enemy.Place(new Vector3(0, 0, 4));
            player.Setup(pad, enemy, cameraTransform);
        }

        void BuildRoom()
        {
            Transform room = new GameObject("Room").transform;
            float size = ArenaHalf * 2 + 1;
            var wall = new Color(0.35f, 0.35f, 0.38f);
            World.Shape(PrimitiveType.Cube, room, new Vector3(0, -0.1f, 0), new Vector3(size, 0.2f, size), new Color(0.5f, 0.5f, 0.5f));
            for (int i = -4; i <= 4; i++)
                World.Shape(PrimitiveType.Cube, room, new Vector3(i * 2, 0.01f, 0), new Vector3(0.04f, 0.01f, size), wall);
            foreach (int s in new[] { -1, 1 })
            {
                World.Shape(PrimitiveType.Cube, room, new Vector3(s * size / 2, 0.5f, 0), new Vector3(0.2f, 1, size), wall);
                World.Shape(PrimitiveType.Cube, room, new Vector3(0, 0.5f, s * size / 2), new Vector3(size, 1, 0.2f), wall);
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

        void OnGUI()
        {
            EnemyModel e = enemy.Model;
            Hud.PlayerBars(player.Model, "Mara");
            Hud.EnemyBars(e, "Host life");
            if (enemy.Warning > 0) Hud.Warning(enemy.Position + Vector3.up * 2.1f, enemy.Warning);
            Hud.Buttons(pad, e.State == EnemyState.Exposed);
            Hud.Banner(!player.Model.Alive ? "MARA IS DEAD  -  tap to restart"
                : e.HostSaved ? "HOST SAVED  -  tap to restart"
                : e.State == EnemyState.Destroyed ? "DEMON DESTROYED, HOST LOST  -  tap to restart"
                : World.Message);
        }
    }
}

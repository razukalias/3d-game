using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace AshAndSalt
{
    /// <summary>
    /// Everything you see of Room 14: the model, its two light states, the world behind the bathroom mirror, lamps and fire.
    /// The model file and its textures are made in Blender and live in Resources/Room14.
    /// </summary>
    public class Room14View : MonoBehaviour
    {
        const float MirrorZ = -0.1f;

        public static readonly FloorPlan Plan = new FloorPlan(0.3f,
            new[] { Area(-5, 5, -3.5f, 3.5f), Area(-8, -5.12f, -3.5f, -0.1f), Area(-6.1f, -4.3f, -2.5f, -1.3f) },
            new[]
            {
                Area(-4.9f, -2.6f, 0.9f, 2.55f),   // bed
                Area(3.98f, 5, 2.5f, 3.5f),        // radio cabinet
                Area(4.0f, 5, -0.3f, 1.75f),       // desk
                Area(3.4f, 3.9f, 0.5f, 1.0f),      // chair
                Area(-2.83f, -1.77f, -2.36f, -1.56f), // table
                Area(2.5f, 4.36f, -3.5f, -2.88f),  // wardrobe
                Area(-7.9f, -7.0f, -3.2f, -0.7f),  // bath
                Area(-6.3f, -5.7f, -0.45f, -0.1f), // basin
            });

        readonly Dictionary<string, GameObject> parts = new Dictionary<string, GameObject>();
        readonly List<Transform> flames = new List<Transform>();
        readonly Dictionary<Transform, Vector3> flameSizes = new Dictionary<Transform, Vector3>();

        Material atlasA, atlasB, glowBase;
        Texture2D flameTexture, glowTexture, shadowTexture;
        Transform mirrorWorld, reflection, fireRoot;
        Transform[] realBones, mirrorBones;
        Transform realPlayer;
        Light lamp, neon, bathLight, bedLight;
        float waterDrain = -1;

        static Rect Area(float x0, float x1, float z0, float z1) => Rect.MinMaxRect(x0, z0, x1, z1);

        public static bool InBathroom(Vector3 p) => p.x < -5.06f;

        /// <summary>Pulls the camera closer to the player instead of letting it leave the room.</summary>
        public static Vector3 KeepCamera(Vector3 cam, Vector3 player)
        {
            bool bath = InBathroom(player);
            float west = bath ? -7.9f : -4.85f, east = bath ? -5.2f : 4.85f, south = -3.35f, north = bath ? MirrorZ - 0.06f : 3.35f;
            Vector3 head = player + Vector3.up * 1.6f, d = cam - head;
            float t = 1;
            if (d.x > 0.01f) t = Mathf.Min(t, (east - head.x) / d.x);
            if (d.x < -0.01f) t = Mathf.Min(t, (west - head.x) / d.x);
            if (d.z > 0.01f) t = Mathf.Min(t, (north - head.z) / d.z);
            if (d.z < -0.01f) t = Mathf.Min(t, (south - head.z) / d.z);
            if (d.magnitude > 1.15f) t = Mathf.Max(t, 1.15f / d.magnitude); // never inside his head
            cam = head + d * Mathf.Min(t, 1);

            // These two walls have another room behind them, so the camera may not pass them at all.
            if (bath) { cam.x = Mathf.Min(cam.x, east); cam.z = Mathf.Min(cam.z, north); }
            else cam.x = Mathf.Max(cam.x, -4.93f);
            cam.y = Mathf.Min(cam.y, 2.85f);
            return cam;
        }

        /// <summary>The walls are only visible from inside. This also hides furniture that the camera is standing behind.</summary>
        public void ClearView(Vector3 cam)
        {
            bool main = cam.x > -5;
            parts["South"].SetActive(!main || cam.z > -2.75f);
            parts["North"].SetActive(!main || cam.z < 2.95f);
            bool east = cam.x < 3.9f;
            parts["East"].SetActive(east);
            parts["Radio"].SetActive(east);
            parts["RadioKnob"].SetActive(east);
            parts["RadioBack"].SetActive(east);
        }

        public void Build(Material roomMaterial, Material glowMaterial)
        {
            atlasA = new Material(roomMaterial) { mainTexture = Texture("RoomA") };
            atlasB = new Material(roomMaterial) { mainTexture = Texture("RoomB") };
            glowBase = glowMaterial;
            flameTexture = Painted(64, 128, (u, v) =>
            {
                float width = 0.42f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(v, 0.55f)), 0.8f) + 0.001f;
                float d = Mathf.Abs(u - 0.5f - 0.05f * Mathf.Sin(v * 7)) / width;
                float a = Mathf.Clamp01(1.25f - d) * Mathf.Clamp01((1 - v) * 1.6f);
                return new Color(1, Mathf.Lerp(0.25f, 0.8f, a * (1 - v)), 0.12f * a, a);
            });
            glowTexture = Painted(64, 64, (u, v) =>
            {
                float d = Mathf.Clamp01(1 - 2 * new Vector2(u - 0.5f, v - 0.5f).magnitude);
                return new Color(1, 0.75f, 0.35f, d * d);
            });

            LoadMeshes();
            foreach (string hidden in new[] { "TileCracked", "Hole", "WallPatch", "BowlCentre", "BowlRing", "BowlRim" })
                parts[hidden].SetActive(false);

            // Behind the bathroom mirror there is a second, flipped bathroom. The crack exists only there.
            mirrorWorld = new GameObject("Behind the mirror").transform;
            mirrorWorld.SetParent(transform, false);
            mirrorWorld.localPosition = new Vector3(0, 0, 2 * MirrorZ);
            mirrorWorld.localScale = new Vector3(1, 1, -1);
            foreach (string name in new[] { "Bath", "BathProps", "Water", "TapL", "TapR", "Clock", "TileCracked" })
            {
                GameObject copy = Instantiate(parts[name], mirrorWorld, false);
                copy.name = name;
                copy.SetActive(true);
            }

            lamp = Lamp("Desk lamp", new Vector3(4.2f, 1.45f, -0.05f), new Color(1, 0.72f, 0.42f), 6, 2.2f);
            neon = Lamp("Neon sign", new Vector3(0.8f, 1.9f, 2.9f), new Color(1, 0.14f, 0.12f), 7, 2.6f);
            bathLight = Lamp("Bathroom light", new Vector3(-6.5f, 2.6f, -1.9f), new Color(0.72f, 1, 0.84f), 4.5f, 1.6f);
            bedLight = Lamp("Bed light", new Vector3(-3.3f, 2.1f, 0.7f), new Color(1, 0.80f, 0.62f), 3.6f, 1.5f);
            BuildFire();
            SetFire(false);
        }

        Light Lamp(string name, Vector3 at, Color colour, float range, float strength)
        {
            Light l = new GameObject(name).AddComponent<Light>();
            l.transform.SetParent(transform, false);
            l.transform.localPosition = at;
            l.type = LightType.Point;
            l.color = colour;
            l.range = range;
            l.intensity = strength;
            return l;
        }

        static Texture2D Texture(string name) => Resources.Load<Texture2D>("Room14/" + name);

        static Texture2D Painted(int w, int h, System.Func<float, float, Color> paint)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    t.SetPixel(x, y, paint((x + 0.5f) / w, (y + 0.5f) / h));
            t.Apply();
            return t;
        }

        void LoadMeshes()
        {
            using (var r = new BinaryReader(new MemoryStream(Resources.Load<TextAsset>("Room14/Room14").bytes)))
            {
                int count = r.ReadInt32();
                for (int m = 0; m < count; m++)
                {
                    string name = Encoding.ASCII.GetString(r.ReadBytes(r.ReadByte()));
                    bool isA = r.ReadByte() == 'A';
                    int nv = r.ReadInt32(), ni = r.ReadInt32();
                    var v = new Vector3[nv];
                    var n = new Vector3[nv];
                    var uv = new Vector2[nv];
                    for (int i = 0; i < nv; i++)
                    {
                        v[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        n[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                        uv[i] = new Vector2(r.ReadSingle(), r.ReadSingle());
                    }
                    var tri = new int[ni];
                    for (int i = 0; i < ni; i++) tri[i] = r.ReadInt32();

                    if (name != "Props") { AddPart(name, v, n, uv, tri, isA); continue; }

                    // The furniture is one model. Split off what can stand between the camera and the room.
                    string[] groups = { "Props", "South", "North", "East" };
                    var lists = new List<int>[groups.Length];
                    for (int i = 0; i < lists.Length; i++) lists[i] = new List<int>();
                    for (int i = 0; i < ni; i += 3)
                    {
                        Vector3 c = (v[tri[i]] + v[tri[i + 1]] + v[tri[i + 2]]) / 3;
                        int k = c.x > 2.4f && c.z < -2.8f ? 1 : c.x > -1.2f && c.x < 2.9f && c.z > 2.9f && c.y > 0.3f ? 2 : c.x > 3.95f ? 3 : 0;
                        for (int j = 0; j < 3; j++) lists[k].Add(tri[i + j]);
                    }
                    for (int i = 0; i < groups.Length; i++) AddPart(groups[i], v, n, uv, lists[i].ToArray(), isA);
                }
            }
        }

        void AddPart(string name, Vector3[] v, Vector3[] n, Vector2[] uv, int[] triangles, bool isA)
        {
            var mesh = new Mesh { name = name, vertices = v, normals = n, uv = uv, triangles = triangles };
            mesh.RecalculateBounds();
            var g = new GameObject(name);
            g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial = isA ? atlasA : atlasB;
            parts[name] = g;
        }

        // ---------- the mirror ----------

        /// <summary>Gives the player a reflection that copies every movement.</summary>
        public void Reflect(Transform player, CharacterView view)
        {
            if (reflection != null) Destroy(reflection.gameObject);
            realPlayer = player;
            reflection = new GameObject("Reflection").transform;
            reflection.SetParent(mirrorWorld, false);
            realBones = mirrorBones = null;
            CharacterView copy = view == null ? null : CharacterView.Create(PlayerController.Hero, reflection, World.ShapeMaterial, PlayerController.HeroScale);
            if (copy == null) return;
            copy.enabled = false;
            copy.GetComponentInChildren<Animation>().enabled = false;
            realBones = view.GetComponentsInChildren<Transform>();
            mirrorBones = copy.GetComponentsInChildren<Transform>();
        }

        void LateUpdate()
        {
            if (realPlayer == null) return;
            bool near = InBathroom(realPlayer.position);
            if (mirrorWorld.gameObject.activeSelf != near) mirrorWorld.gameObject.SetActive(near);
            if (!near || mirrorBones == null) return;
            reflection.localPosition = realPlayer.position;
            reflection.localRotation = realPlayer.rotation;
            for (int i = 0; i < mirrorBones.Length && i < realBones.Length; i++)
            {
                mirrorBones[i].localPosition = realBones[i].localPosition;
                mirrorBones[i].localRotation = realBones[i].localRotation;
            }
        }

        // ---------- changes during the mission ----------

        public void HideDoor()
        {
            parts["EntryDoor"].SetActive(false);
            parts["WallPatch"].SetActive(true);
        }

        public void OpenTile()
        {
            parts["TileWhole"].SetActive(false);
            parts["Hole"].SetActive(true);
        }

        public void DrainBath() => waterDrain = 0;
        public void OpenRadio()
        {
            Transform back = parts["RadioBack"].transform;
            back.localPosition = new Vector3(-0.10f, -0.60f, 0); // the back panel lies behind the cabinet
        }

        public void ShowBowl(Vector3 at)
        {
            foreach (string name in new[] { "BowlCentre", "BowlRing", "BowlRim" })
            {
                parts[name].SetActive(true);
                parts[name].transform.localPosition = at;
            }
        }

        // ---------- fire ----------

        void BuildFire()
        {
            fireRoot = new GameObject("Fire").transform;
            fireRoot.SetParent(transform, false);
            var random = new System.Random(14);
            float R(float a, float b) => a + (b - a) * (float)random.NextDouble();
            for (int i = 0; i < 30; i++)
            {
                float along = R(-4.7f, 4.7f);
                Vector3 at = i % 3 == 0 ? new Vector3(along, 0, 3.35f) : i % 3 == 1 ? new Vector3(4.85f, 0, along * 0.68f) : new Vector3(-4.85f, 0, along * 0.68f);
                if (i % 3 == 2 && at.z > -2.7f && at.z < -1.1f) at.z = 3.1f; // keep the bathroom door clear
                float h = R(0.8f, 2.1f);
                Transform f = Glow(at + Vector3.up * h * 0.48f, flameTexture, new Color(1.6f, 1.1f, 0.8f, 1));
                f.SetParent(fireRoot, true);
                flames.Add(f);
                flameSizes[f] = new Vector3(h * 0.55f, h, 1);
            }
        }

        public Transform Glow(Vector3 at, Texture2D picture = null, Color? colour = null)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Quad);
            g.name = "Glow";
            Destroy(g.GetComponent<Collider>());
            g.transform.SetParent(transform, false);
            g.transform.localPosition = at;
            g.GetComponent<Renderer>().material = new Material(glowBase) { mainTexture = picture != null ? picture : glowTexture, color = colour ?? Color.white };
            return g.transform;
        }

        /// <summary>One tongue of flame, for the moment the floor bursts open.</summary>
        public Transform Flame(Vector3 at) => Glow(at, flameTexture, new Color(1.8f, 1.1f, 0.7f, 1));

        /// <summary>A dark patch on the floor under somebody. It goes when they go.</summary>
        public void Shadow(Transform owner, float size)
        {
            if (shadowTexture == null)
                shadowTexture = Painted(64, 64, (u, v) => new Color(0, 0, 0, 0.93f * Mathf.SmoothStep(0, 1, 1.7f * (1 - 2 * new Vector2(u - 0.5f, v - 0.5f).magnitude))));
            Transform t = Glow(Vector3.zero, shadowTexture, Color.white);
            t.name = "Shadow";
            Material m = t.GetComponent<Renderer>().material;
            m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha); // darken instead of glow
            m.renderQueue = 2990;
            t.rotation = Quaternion.Euler(90, 24, 0);
            t.localScale = new Vector3(size * 1.7f, size * 3.0f, 1);
            t.gameObject.AddComponent<FloorShadow>().Owner = owner;
        }

        public void SetFire(bool burning)
        {
            string state = burning ? "_Fire" : "_Night";
            foreach (Material m in new[] { atlasA, atlasB }) m.SetColor("_EmissionColor", Color.white * (burning ? 1.5f : 1.9f));
            atlasA.SetTexture("_EmissionMap", Texture("RoomA" + state));
            atlasB.SetTexture("_EmissionMap", Texture("RoomB" + state));
            fireRoot.gameObject.SetActive(burning);
            lamp.transform.localPosition = burning ? new Vector3(3.6f, 1.2f, 1) : new Vector3(4.2f, 1.45f, -0.05f);
            lamp.range = burning ? 9 : 6;
            lamp.color = burning ? new Color(1, 0.5f, 0.18f) : new Color(1, 0.72f, 0.42f);
            neon.color = burning ? new Color(1, 0.42f, 0.12f) : new Color(1, 0.14f, 0.12f);
            neon.transform.localPosition = burning ? new Vector3(-3.2f, 1.6f, 0) : new Vector3(0.8f, 1.9f, 2.9f);
            bedLight.enabled = !burning;
            RenderSettings.ambientLight = burning ? new Color(0.60f, 0.45f, 0.36f) : new Color(0.50f, 0.46f, 0.48f);
        }

        void Update()
        {
            bool burning = fireRoot.gameObject.activeSelf;
            float flicker = Mathf.PerlinNoise(Time.time * 9, 1);
            lamp.intensity = burning ? 3.4f + flicker * 1.8f : 2.2f;
            neon.intensity = burning ? 3.0f + Mathf.PerlinNoise(Time.time * 8, 5) * 1.8f
                : Mathf.PerlinNoise(Time.time * 3, 9) > 0.27f ? 2.6f : 0.5f;

            if (waterDrain >= 0 && waterDrain < 1)
            {
                waterDrain += Time.deltaTime / 6;
                Transform water = parts["Water"].transform;
                water.localPosition = Vector3.down * (0.36f * waterDrain);
                if (waterDrain >= 1) water.gameObject.SetActive(false);
            }

            if (!burning || Camera.main == null) return;
            Vector3 cam = Camera.main.transform.position;
            for (int i = 0; i < flames.Count; i++)
            {
                Transform f = flames[i];
                Vector3 look = f.position - cam;
                look.y = 0;
                if (look.sqrMagnitude > 0.01f) f.rotation = Quaternion.LookRotation(look);
                Vector3 size = flameSizes[f];
                float n = Mathf.PerlinNoise(Time.time * 4 + i * 3.7f, i);
                f.localScale = new Vector3(size.x * (1.25f - 0.4f * n), size.y * (0.65f + 0.7f * n), 1);
                f.localPosition = new Vector3(f.localPosition.x, f.localScale.y * 0.47f, f.localPosition.z);
            }
        }
    }

    /// <summary>Keeps a shadow on the floor under its owner.</summary>
    [DefaultExecutionOrder(50)]
    public class FloorShadow : MonoBehaviour
    {
        public Transform Owner;
        Renderer patch;

        void Awake() => patch = GetComponent<Renderer>();

        void LateUpdate()
        {
            if (Owner == null) { Destroy(gameObject); return; }
            patch.enabled = Owner.gameObject.activeInHierarchy;
            transform.position = new Vector3(Owner.position.x, 0.02f, Owner.position.z) + transform.up * 0.35f * transform.localScale.y * 0.4f;
        }
    }
}

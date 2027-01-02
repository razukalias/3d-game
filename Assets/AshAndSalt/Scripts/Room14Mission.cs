using UnityEngine;
using UnityEngine.SceneManagement;

namespace AshAndSalt
{
    /// <summary>
    /// Mission 1. Put this on one empty GameObject and press Play. It builds Room 14 and runs the mission:
    /// find three pieces of the bowl, put them together, then fight for Viktor in the burning room.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class Room14Mission : MonoBehaviour
    {
        enum Stage { Intro, Search, Turning, Fight, Sealing, Ending, Over }

        /// <summary>A place in the room where the USE button does something.</summary>
        class Spot
        {
            public string Label;
            public Vector3 Stand, Mark;
            public float Reach = 1.1f;
            public Puzzle Opens;
            public System.Action Use;
            public System.Func<bool> Available = () => true;
        }

        class Hint
        {
            public Puzzle Puzzle;
            public Vector3 Mark;
            public string PipText, PipClip, IlieText, IlieClip;
        }

        const float GlowAfter = 60, PipAfter = 120, IlieAfter = 180;
        const float ThrowEvery = 40, ThrowTell = 1.5f, ThrowFlight = 0.7f, ThrowDamage = 15, ThrowRadius = 0.95f;
        static readonly Vector3 Entrance = new Vector3(-0.75f, 0, -2.6f), BedPlace = new Vector3(-3.1f, 0.68f, 1.72f);
        static readonly Vector3 RoomCamera = new Vector3(0.65f, 2.15f, -3.1f), BathCamera = new Vector3(0.45f, 1.95f, -1.75f);

        [Tooltip("Used for people and simple shapes.")]
        [SerializeField] Material shapeMaterial = null;
        [Tooltip("Used for the room itself: painted surfaces with the light already in them.")]
        [SerializeField] Material roomMaterial = null;
        [Tooltip("Used for fire and glowing marks.")]
        [SerializeField] Material glowMaterial = null;

        Room14View room;
        PlayerController player;
        EnemyController viktor;
        TouchPad pad;
        Camera cam;

        Stage stage;
        float stageTime, sinceProgress, fade = 1, fadeTarget, deadTime;
        int cue, pieces, hintLevel;

        MirrorLook mirror;
        TileWall tiles;
        Taps taps;
        RadioDial radio;
        BowlTable bowl;
        Puzzle open, lastOpened;
        Spot[] spots;
        Spot near;
        Hint[] hints;
        Transform hintGlow, spotGlow, landing, thrown;
        GameObject chains;

        float throwTimer = 25, throwTime = -1;
        Vector3 throwTarget;
        bool mirrorSeen, heardViktor, saidStay, saidHelp, saidGotYou, saidRite, saidSalt, usedWeapons;

        // ---------- building ----------

        void Awake()
        {
            World.ShapeMaterial = shapeMaterial;
            World.Bounds = Room14View.Plan.Clamp;
            Application.targetFrameRate = 60;
            Screen.orientation = ScreenOrientation.LandscapeLeft;

            foreach (Light l in FindObjectsByType<Light>()) l.enabled = false; // the template's sun
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.reflectionIntensity = 0;
            RenderSettings.fog = false;

            cam = Camera.main;
            if (cam == null)
            {
                cam = new GameObject("Main Camera") { tag = "MainCamera" }.AddComponent<Camera>();
                cam.gameObject.AddComponent<AudioListener>();
            }
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.black;
            cam.nearClipPlane = 0.08f;
            cam.fieldOfView = 60;

            Sfx.Create(gameObject);
            pad = gameObject.AddComponent<TouchPad>();
            pad.Mode = TouchPad.Layout.Hidden;
            room = new GameObject("Room 14").AddComponent<Room14View>();
            room.Build(roomMaterial, glowMaterial);

            Transform hero = World.Figure("Adrian", null, Color.grey, Color.grey, Color.grey, false, out _);
            hero.position = Entrance;
            player = hero.gameObject.AddComponent<PlayerController>();
            viktor = new GameObject("Viktor").AddComponent<EnemyController>();
            viktor.Setup(player);
            player.Setup(pad, viktor, cam.transform);
            player.Combat = false;
            player.CameraOffset = RoomCamera;
            player.CameraPitch = 15;
            player.CameraLimit = p => Room14View.KeepCamera(p, player.transform.position);
            player.Yaw = 0;
            player.SnapCamera();
            room.Reflect(player.transform, player.View);

            viktor.Bound = true;
            viktor.Lay(BedPlace, Quaternion.LookRotation(Vector3.up, Vector3.left));
            chains = new GameObject("Chains");
            Chain(new Vector3(-3.95f, 0.8f, 1.35f), new Vector3(-4.75f, 0.95f, 1.05f));
            Chain(new Vector3(-3.95f, 0.8f, 2.05f), new Vector3(-4.75f, 0.95f, 2.4f));
            Chain(new Vector3(-3.0f, 0.68f, 1.6f), new Vector3(-2.72f, 0.75f, 1.05f));
            Chain(new Vector3(-3.0f, 0.68f, 1.84f), new Vector3(-2.72f, 0.75f, 2.4f));

            mirror = new MirrorLook();
            tiles = new TileWall(room);
            taps = new Taps();
            radio = new RadioDial();
            bowl = new BowlTable();
            MakeSpots();
            MakeHints();

            hintGlow = room.Glow(Vector3.zero);
            hintGlow.localScale = Vector3.one * 0.9f;
            hintGlow.gameObject.SetActive(false);
            spotGlow = room.Glow(Vector3.zero);
            spotGlow.localScale = Vector3.one * 0.16f;
            landing = room.Glow(Vector3.zero, null, new Color(1.6f, 0.1f, 0.05f, 1));
            landing.localRotation = Quaternion.Euler(90, 0, 0);
            landing.localScale = Vector3.one * ThrowRadius * 2.6f;
            landing.gameObject.SetActive(false);
            thrown = World.Shape(PrimitiveType.Cube, null, Vector3.zero, new Vector3(0.42f, 0.34f, 0.3f), new Color(0.22f, 0.13f, 0.08f)).transform;
            thrown.gameObject.SetActive(false);

            Sfx.Ambience("SFX-AMB-04_Room14_Normal", 0.7f);
            Enter(Stage.Intro);
        }

        void Chain(Vector3 a, Vector3 b)
        {
            Transform t = World.Shape(PrimitiveType.Cube, chains.transform, (a + b) / 2, new Vector3(0.03f, 0.03f, Vector3.Distance(a, b)), new Color(0.35f, 0.33f, 0.3f)).transform;
            t.rotation = Quaternion.LookRotation(b - a);
        }

        void MakeSpots()
        {
            spots = new[]
            {
                new Spot { Label = "LOOK", Stand = new Vector3(-5.9f, 0, -0.8f), Mark = new Vector3(-6, 1.35f, -0.2f), Opens = mirror },
                new Spot { Label = "LOOK", Stand = new Vector3(-6.3f, 0, -3.1f), Mark = new Vector3(-6.2f, 1.2f, -3.4f), Opens = tiles },
                new Spot { Label = "TURN", Stand = new Vector3(-6.7f, 0, -1.5f), Mark = new Vector3(-7.18f, 1.05f, -0.9f), Opens = taps },
                new Spot { Label = "TUNE", Stand = new Vector3(3.6f, 0, 2.9f), Mark = new Vector3(4.2f, 1.1f, 2.95f), Opens = radio },
                new Spot
                {
                    Label = "LOOK", Stand = new Vector3(-2.3f, 0, -1.2f), Mark = new Vector3(-2.3f, 0.95f, -1.96f), Reach = 1.5f,
                    Available = () => pieces < 3, Use = () => World.Say("A ring of old wax. Something round was sealed here.", 3)
                },
                new Spot
                {
                    Label = "PLACE", Stand = new Vector3(-2.3f, 0, -1.2f), Mark = new Vector3(-2.3f, 0.95f, -1.96f), Reach = 1.5f,
                    Available = () => pieces == 3, Opens = bowl
                },
                new Spot
                {
                    Label = "TALK", Stand = new Vector3(-2.2f, 0, 1.7f), Mark = new Vector3(-3.2f, 1.25f, 1.7f), Reach = 1.3f,
                    Available = () => pieces > 0 && !heardViktor,
                    Use = () => { heardViktor = true; Sfx.Say("Viktor", "Adrian… I’m still here.", "REC-043_Viktor"); }
                },
            };
        }

        void MakeHints()
        {
            hints = new[]
            {
                new Hint
                {
                    Puzzle = tiles, Mark = new Vector3(-6, 1.5f, -0.25f),
                    PipText = "The mirror’s wrong. Look where the crack shows up.", PipClip = "REC-012_Pip",
                    IlieText = "Find the tile that’s cracked in the mirror. Break the real one.", IlieClip = null // has to be recorded again
                },
                new Hint
                {
                    Puzzle = taps, Mark = new Vector3(-7.42f, 1.05f, -0.9f),
                    PipText = "Three fourteen. The clock stopped for a reason.", PipClip = "REC-014_Pip",
                    IlieText = "Set the taps to the stopped time. Three fourteen.", IlieClip = "REC-015_Father_Ilie"
                },
                new Hint
                {
                    Puzzle = radio, Mark = new Vector3(4.15f, 1.15f, 2.95f),
                    PipText = "There’s a song under the static!", PipClip = "REC-016_Pip",
                    IlieText = "Keep tuning until Elena’s melody comes through clearly.", IlieClip = "REC-017_Father_Ilie"
                },
                new Hint
                {
                    Puzzle = bowl, Mark = new Vector3(-2.3f, 1, -1.96f),
                    PipText = "Start at the heart. Follow the writing outward.", PipClip = "REC-018_Pip",
                    IlieText = "Place the center first. Read each ring from the inside out, as it is written.", IlieClip = "REC-019_Father_Ilie"
                },
            };
        }

        // ---------- running ----------

        void Enter(Stage next)
        {
            stage = next;
            stageTime = 0;
            cue = 0;
        }

        /// <summary>True once, when the given moment of this stage is reached. Call in order.</summary>
        bool At(int number, float seconds)
        {
            if (cue != number || stageTime < seconds) return false;
            cue++;
            return true;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Finger.Read();
            stageTime += dt;
            fade = Mathf.MoveTowards(fade, fadeTarget, dt / 1.5f);

            switch (stage)
            {
                case Stage.Intro: Intro(); break;
                case Stage.Search: Search(dt); break;
                case Stage.Turning: Turning(); break;
                case Stage.Fight: Fight(); break;
                case Stage.Sealing: Sealing(); break;
                case Stage.Ending: Ending(); break;
                case Stage.Over:
                    if (stageTime > 1.5f && (Finger.Down || Input.GetKeyDown(KeyCode.Return)))
                        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
                    break;
            }
            FaceCamera(hintGlow);
            FaceCamera(spotGlow);
        }

        /// <summary>When the camera is outside the walls, cut away the furniture that stands between it and the room.</summary>
        void LateUpdate()
        {
            float near = 0.08f;
            if (!player.Locked)
            {
                Vector3 at = cam.transform.position, f = cam.transform.forward;
                bool bath = Room14View.InBathroom(player.transform.position);
                float south = bath ? -3.3f : -2.8f, north = 3.1f, west = bath ? -7.9f : -4.7f, east = 4.7f;
                if (at.z < south && f.z > 0.2f) near = Mathf.Max(near, (south - at.z) * f.z);
                if (at.z > north && f.z < -0.2f) near = Mathf.Max(near, (north - at.z) * f.z);
                if (at.x < west && f.x > 0.2f) near = Mathf.Max(near, (west - at.x) * f.x);
                if (at.x > east && f.x < -0.2f) near = Mathf.Max(near, (east - at.x) * f.x);
                float toPlayer = Vector3.Dot(player.transform.position + Vector3.up - at, f);
                near = Mathf.Clamp(near, 0.08f, Mathf.Max(0.08f, toPlayer - 0.6f));
            }
            cam.nearClipPlane = near;
        }

        void FaceCamera(Transform t) => t.rotation = Quaternion.LookRotation(t.position - cam.transform.position);

        void Intro()
        {
            if (At(0, 0))
            {
                // He has just come in, and turns to look at the door behind him.
                player.Locked = true;
                player.transform.SetPositionAndRotation(new Vector3(-0.75f, 0, -1.7f), Quaternion.Euler(0, 180, 0));
                cam.transform.position = new Vector3(0.35f, 1.75f, 1.2f);
                cam.transform.rotation = Quaternion.LookRotation(new Vector3(-0.75f, 1.15f, -3.5f) - cam.transform.position);
                fade = 1;
                fadeTarget = 0;
            }
            if (At(1, 2.5f))
            {
                Sfx.Play("SFX-AUX-03_Vanished_Door");
                room.HideDoor();
            }
            if (At(2, 4)) Sfx.Say("Adrian", "Right. That’s new.", "REC-011_Adrian");
            if (At(3, 7.5f))
            {
                player.transform.rotation = Quaternion.identity;
                player.SnapCamera();
                player.Locked = false;
                pad.Mode = TouchPad.Layout.Explore;
                Sfx.Music("MUS-PUZ-01_Puzzle_Tension", 0.28f);
                Sfx.Say("Father Ilie", "Someone trapped its name in a clay bowl, then broke it. Find the pieces.", "REC-010_Father_Ilie");
                Enter(Stage.Search);
            }
        }

        void Search(float dt)
        {
            if (!player.Model.Alive) { Dead("You wake by the door. The pieces are still with you."); return; }

            player.CameraOffset = Room14View.InBathroom(player.transform.position) ? BathCamera : RoomCamera;
            if (open != null)
            {
                spotGlow.gameObject.SetActive(false);
                open.Update(dt);
                if (open.Solved) Finish(open);
                else if (open.Closed) CloseUp(null);
                GiveHints(dt);
                return;
            }

            near = null;
            float best = float.MaxValue;
            foreach (Spot s in spots)
            {
                if (s.Opens != null && s.Opens.Solved || !s.Available()) continue;
                float d = Vector3.Distance(player.transform.position, s.Stand);
                if (d > s.Reach || d >= best) continue;
                best = d;
                near = s;
            }
            spotGlow.gameObject.SetActive(near != null);
            if (near != null) spotGlow.position = near.Mark;

            if (near != null && pad.Pressed(TouchPad.Button.Use))
            {
                if (near.Opens != null) CloseUp(near.Opens);
                else near.Use();
            }
            ViktorThrows(dt);
            GiveHints(dt);
        }

        void CloseUp(Puzzle next)
        {
            if (open == radio) Sfx.Radio(0, 0);
            Puzzle before = open;
            open = next;
            player.Locked = next != null;
            pad.Mode = next != null ? TouchPad.Layout.Hidden : TouchPad.Layout.Explore;
            CancelThrow();
            if (next == null)
            {
                cam.fieldOfView = 60;
                player.SnapCamera();
                if (before == mirror && !mirrorSeen)
                {
                    mirrorSeen = true;
                    Sfx.Say("Adrian", "That crack isn’t on this side.", "REC-020_Adrian");
                }
                return;
            }
            lastOpened = next == mirror ? tiles : next;
            next.Open();
            if (next == mirror) player.transform.SetPositionAndRotation(new Vector3(-5.45f, 0, -1.0f), Quaternion.identity);
            if (next == tiles) player.transform.position = new Vector3(-6.45f, 0, -0.75f);
            if (next.View is (Vector3, Vector3, float) view)
            {
                cam.transform.position = view.Item1;
                cam.transform.rotation = Quaternion.LookRotation(view.Item2 - view.Item1);
                cam.fieldOfView = view.Item3;
            }
        }

        void Finish(Puzzle puzzle)
        {
            CloseUp(null);
            sinceProgress = 0;
            hintLevel = 0;
            hintGlow.gameObject.SetActive(false);
            if (puzzle == bowl)
            {
                room.ShowBowl(new Vector3(-2.3f, 0.787f, -1.96f));
                Enter(Stage.Turning);
                return;
            }
            pieces++;
            string left = pieces == 3 ? "Take them to the table." : 3 - pieces + " to go.";
            World.Say("You found a piece of the bowl.  " + left, 4);
            if (puzzle == taps)
            {
                room.DrainBath();
                Sfx.Say("Adrian", "Three fourteen. Someone wanted that time remembered.", "REC-021_Adrian");
            }
            if (puzzle == radio)
            {
                room.OpenRadio();
                Sfx.Say("Adrian", "Elena. I hear you.", "REC-022_Adrian");
            }
        }

        // ---------- help for players who are stuck ----------

        void GiveHints(float dt)
        {
            sinceProgress += dt;
            Hint hint = null;
            foreach (Hint h in hints)
            {
                if (h.Puzzle.Solved || h.Puzzle == bowl != (pieces == 3)) continue;
                if (hint == null || h.Puzzle == lastOpened) hint = h;
            }
            if (hint == null) return;
            hintGlow.position = hint.Mark;
            hintGlow.gameObject.SetActive(open == null && (hintLevel >= 1 || pieces == 3));
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * 3);
            hintGlow.localScale = Vector3.one * pulse;

            if (hintLevel == 0 && sinceProgress > GlowAfter) hintLevel = 1;
            else if (hintLevel == 1 && sinceProgress > PipAfter && !Sfx.Speaking)
            {
                hintLevel = 2;
                Sfx.Say("Pip", hint.PipText, hint.PipClip);
            }
            else if (hintLevel == 2 && sinceProgress > IlieAfter && !Sfx.Speaking)
            {
                hintLevel = 1; // and round again, for the next minute
                sinceProgress = GlowAfter;
                Sfx.Say("Father Ilie", hint.IlieText, hint.IlieClip);
            }
        }

        // ---------- Viktor throws things while you search ----------

        void ViktorThrows(float dt)
        {
            if (throwTime < 0)
            {
                if (Room14View.InBathroom(player.transform.position)) return;
                throwTimer -= dt;
                Sfx.Heartbeat(throwTimer < 5 ? 0.9f : 0);
                if (throwTimer > 0) return;
                throwTime = 0;
                Sfx.Play("SFX-AUX-09_Furniture_Brace_Throw_Telegraph");
                Sfx.Play("SFX-AUX-04_Viktor_Chain_Move");
                landing.gameObject.SetActive(true);
                thrown.gameObject.SetActive(true);
            }

            throwTime += dt;
            Vector3 from = new Vector3(-3.6f, 1.9f, 1.7f);
            if (throwTime < ThrowTell)
            {
                // It rises from behind the bed, and the mark follows you until the last half second.
                if (throwTime < ThrowTell - 0.5f) throwTarget = player.transform.position;
                thrown.position = Vector3.Lerp(new Vector3(-3.6f, 0.2f, 2.9f), from, throwTime / ThrowTell);
            }
            else
            {
                float t = (throwTime - ThrowTell) / ThrowFlight;
                thrown.position = Vector3.Lerp(from, throwTarget + Vector3.up * 0.3f, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.5f;
                if (t >= 1)
                {
                    Sfx.Play("SFX-COM-04_Furniture_Impact");
                    if (Vector3.Distance(player.transform.position, throwTarget) < ThrowRadius) player.TakeHit(ThrowDamage);
                    CancelThrow();
                    return;
                }
            }
            thrown.Rotate(190 * dt, 260 * dt, 0);
            landing.position = throwTarget + Vector3.up * 0.03f;
        }

        void CancelThrow()
        {
            if (throwTime >= 0) throwTimer = ThrowEvery;
            throwTime = -1;
            landing.gameObject.SetActive(false);
            thrown.gameObject.SetActive(false);
            Sfx.Heartbeat(0);
        }

        // ---------- the fight ----------

        void Turning()
        {
            if (At(0, 0))
            {
                player.Locked = true;
                pad.Mode = TouchPad.Layout.Hidden;
                spotGlow.gameObject.SetActive(false);
                hintGlow.gameObject.SetActive(false);
                near = null;
                Sfx.StopTalking();
                Sfx.Music(null);
                Sfx.Play("SFX-BOSS-01_Room_Transforms");
            }
            if (At(1, 2))
            {
                room.SetFire(true);
                Sfx.Ambience("SFX-AMB-05_Room14_Burning", 0.8f);
                Sfx.Play("REC-029_Demon_Layer1");
                Sfx.Play("REC-029_Demon_Layer3", 0.8f);
                World.Say("ASHMEDAI", 3.5f);
            }
            if (At(2, 2.3f)) Sfx.Play("REC-029_Demon_Layer2", 0.8f);
            if (At(3, 4)) Sfx.Say("Viktor", "Don’t let it—", "REC-030_Viktor");
            if (At(4, 5.6f)) BeginFight();
        }

        void BeginFight()
        {
            if (viktor != null) Destroy(viktor.gameObject);
            chains.SetActive(false);
            CancelThrow();
            viktor = new GameObject("Viktor").AddComponent<EnemyController>();
            viktor.Setup(player);
            viktor.Place(new Vector3(-1.2f, 0, 1.6f));
            player.SetEnemy(viktor);
            player.Combat = true;
            player.Revive(new Vector3(0.8f, 0, -2.2f));
            player.CameraOffset = new Vector3(0.95f, 2.3f, -3.5f);
            player.Locked = false;
            player.SnapCamera();
            pad.Mode = TouchPad.Layout.Fight;
            usedWeapons = false;
            Sfx.Music("MUS-BOSS-01_War_Drums", 0.5f);
            Enter(Stage.Fight);
        }

        void Fight()
        {
            EnemyModel e = viktor.Model;
            if (!player.Model.Alive) { Dead(null); return; }
            if (e.State == EnemyState.Destroyed)
            {
                if (e.HostAlive) { Enter(Stage.Sealing); return; }
                Dead(null);
                return;
            }
            deadTime = 0;

            usedWeapons |= pad.Pressed(TouchPad.Button.Salt) || pad.Pressed(TouchPad.Button.Chain);
            if (Once(ref saidStay, stageTime > 1.5f)) Sfx.Say("Adrian", "Viktor! Stay with me!", "REC-024_Adrian");
            if (Once(ref saidSalt, stageTime > 25 && !usedWeapons))
                Sfx.Say("Father Ilie", "Salt—knock it down! Use the chain when the shadow shows!", "REC-025_Father_Ilie");
            if (Once(ref saidHelp, e.Grip < 65)) Sfx.Say("Viktor", "Help me…", "REC-023_Viktor");
            if (Once(ref saidGotYou, player.Hooked)) Sfx.Say("Adrian", "I’ve got you.", "REC-031_Adrian");
            if (Once(ref saidRite, e.State == EnemyState.DemonOutside))
            {
                Sfx.Play("SFX-BOSS-04_Ashmedai_Emerges", 0.8f);
                Sfx.Say("Adrian", "Exorcizo te, immunde spiritus!"); // the Latin is not recorded yet
            }
        }

        static bool Once(ref bool done, bool when)
        {
            if (done || !when) return false;
            return done = true;
        }

        void Dead(string afterwards)
        {
            pad.Mode = TouchPad.Layout.Hidden;
            CancelThrow();
            deadTime += Time.deltaTime;
            if (deadTime < 1.2f || !Finger.Down && !Input.GetKeyDown(KeyCode.Return)) return;
            deadTime = 0;
            if (stage == Stage.Fight) { BeginFight(); return; }
            throwTimer = ThrowEvery;
            player.Revive(Entrance);
            player.SnapCamera();
            pad.Mode = TouchPad.Layout.Explore;
            World.Say(afterwards, 4);
        }

        // ---------- the end ----------

        void Sealing()
        {
            if (At(0, 0))
            {
                pad.Mode = TouchPad.Layout.Hidden;
                player.Locked = true;
                Sfx.StopTalking();
                Sfx.Music(null);
                Sfx.Say("Adrian", "Ashmedai!", "REC-035_Adrian");
            }
            if (At(1, 1.5f)) Sfx.Play("SFX-BOSS-07_Wax_Seal");
            if (At(2, 4.5f))
            {
                // Two seconds with no sound at all.
                Sfx.Silence(true);
                room.SetFire(false);
                Sfx.Ambience("SFX-AMB-04_Room14_Normal", 0.7f);
            }
            if (At(3, 6.5f))
            {
                Sfx.Silence(false);
                Sfx.Music("MUS-END-01_Aftermath_Piano", 0.35f);
                Enter(Stage.Ending);
            }
        }

        void Ending()
        {
            if (At(0, 1))
            {
                Sfx.Say("Viktor", "Where… where am I?", "REC-038_Viktor");
                Sfx.Say("Adrian", "You’re safe. Stay still.", "REC-039_Adrian");
                Sfx.Say("Elena", "He wasn’t the only one.", "REC-040_Elena");
            }
            if (At(1, 11)) fadeTarget = 1;
            if (At(2, 13))
            {
                Sfx.Music(null);
                Sfx.Say("Man in grey", "Ashmedai says hello.", "REC-041_Man_in_Grey");
            }
            if (At(3, 16.5f)) Enter(Stage.Over);
        }

        // ---------- display ----------

        void OnGUI()
        {
            if (stage == Stage.Search && open != null)
            {
                open.Gui();
                Hud.Banner(World.Message);
            }
            else if (stage == Stage.Search || stage == Stage.Fight)
            {
                Hud.PlayerBars(player.Model, "Adrian");
                if (stage == Stage.Fight)
                {
                    Hud.EnemyBars(viktor.Model, "Viktor");
                    if (viktor.Warning > 0) Hud.Warning(viktor.Position + Vector3.up * 2.05f, viktor.Warning);
                }
                else
                {
                    Hud.Goal(pieces < 3 ? "Find the demon’s name" : "Put the bowl together on the table", $"Bowl pieces  {pieces} / 3");
                    if (throwTime >= 0) Hud.Warning(thrown.position + Vector3.up * 0.3f, 1 - throwTime / (ThrowTell + ThrowFlight));
                }
                bool chainReady = stage == Stage.Fight && viktor.Model.State == EnemyState.Exposed;
                Hud.Buttons(pad, chainReady, near?.Label);
                Hud.Banner(!player.Model.Alive ? "ADRIAN IS DEAD  -  tap to try again"
                    : stage == Stage.Fight && viktor.Model.State == EnemyState.Destroyed && !viktor.Model.HostAlive ? "VIKTOR IS DEAD  -  tap to try again"
                    : World.Message);
            }
            else if (stage == Stage.Turning) Hud.Banner(World.Message);

            if (fade > 0) Hud.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, fade));
            if (stage == Stage.Intro && stageTime < 3.5f) Hud.Title("ROOM 14", "Mission 1", Mathf.Clamp01(3.5f - stageTime));
            if (stage == Stage.Over) Hud.Title("ASH & SALT", "End of Mission 1  -  tap to play again", 1);
            Hud.Subtitles();
        }
    }
}

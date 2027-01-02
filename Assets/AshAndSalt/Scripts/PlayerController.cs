using UnityEngine;

namespace AshAndSalt
{
    public class PlayerController : MonoBehaviour
    {
        public const string Hero = "Adrian";
        public const float HeroScale = 1.05f;

        enum Act { Free, Dodge, Knuckle, Salt, ChainBounce, ChainHooked }

        const float RunSpeed = 4.5f, DodgeSpeed = 8;
        const float RunClipSpeed = 2.7f; // metres per second at which the run animation's feet do not slide
        const float CameraAngle = 25, CameraFollowDelay = 1.2f, FlameDelay = 0.22f;

        public PlayerModel Model { get; } = new PlayerModel();
        public bool FlameOn { get; private set; }

        /// <summary>False while exploring: no weapons, and the camera does not follow the enemy.</summary>
        public bool Combat = true;
        /// <summary>True while a puzzle or a close-up is open.</summary>
        public bool Locked;
        public bool LightOn { get; private set; }
        public Vector3 CameraOffset = new Vector3(1.1f, 2.7f, -4.6f);
        public float CameraPitch = 17;
        public System.Func<Vector3, Vector3> CameraLimit = p => p;
        /// <summary>Something the camera should keep turning towards, besides an enemy.</summary>
        public Transform Focus;
        /// <summary>Tilts the picture, in degrees.</summary>
        public float CameraRoll;
        public float Yaw { get => yaw; set => yaw = value; }
        public CharacterView View => view;
        public bool Hooked => act == Act.ChainHooked;
        public bool Invulnerable => act == Act.Dodge && actTime < Tuning.DodgeSafeTime;

        TouchPad pad;
        EnemyController enemy;
        Transform cam;
        Renderer body;
        CharacterView view;
        Transform chainHand;
        GameObject flame, chain;
        Light lighter, fill;
        Vector3 offsetNow;
        float pitchNow = 17, flameHeld;
        Act act;
        float actTime, yaw, comboTimer, hurtFlash, sinceLook = 99, chainShown;
        int combo;
        Vector3 dodgeDir;
        Vector3? chainTo;
        string lockedClip = "Idle";
        float roll;

        public void Setup(TouchPad touchPad, EnemyController target, Transform cameraTransform)
        {
            pad = touchPad;
            enemy = target;
            cam = cameraTransform;
            body = GetComponentInChildren<Renderer>();
            var standIn = GetComponentsInChildren<Renderer>();

            view = CharacterView.Create(Hero, transform, World.ShapeMaterial, HeroScale);
            if (view != null)
            {
                foreach (Renderer r in standIn) r.enabled = false;
                chainHand = view.Bone("HandR");
                view.Loop("Idle");
            }
            chain = World.Shape(PrimitiveType.Cube, null, Vector3.zero, Vector3.one, new Color(0.55f, 0.5f, 0.4f));
            chain.name = "Chain";
            chain.SetActive(false);
            yaw = YawToEnemy();

            flame = World.Shape(PrimitiveType.Cube, transform, new Vector3(0, 1.2f, Tuning.FlameRange / 2 + 0.3f),
                new Vector3(0.5f, 0.3f, Tuning.FlameRange), new Color(1, 0.55f, 0.1f));
            flame.SetActive(false);

            lighter = new GameObject("Lighter").AddComponent<Light>();
            lighter.transform.SetParent(transform, false);
            lighter.transform.localPosition = new Vector3(0.1f, 1.45f, 0.65f);
            lighter.type = LightType.Point;
            lighter.color = new Color(1, 0.72f, 0.42f);
            lighter.range = 4.5f;
            lighter.enabled = false;

            fill = new GameObject("Fill light").AddComponent<Light>();
            fill.transform.SetParent(transform, false);
            fill.type = LightType.Point;
            fill.color = new Color(1, 0.94f, 0.86f);
            fill.range = 4;
            fill.intensity = 1.0f;

            offsetNow = CameraOffset;
            Listen();
        }

        public void SetEnemy(EnemyController target)
        {
            enemy = target;
            Listen();
        }

        void Listen() => enemy.Model.HostDied += () => Model.AddCorruption(Tuning.HostDeathCorruption);

        public void Teleport(Vector3 at, float turnedTo)
        {
            transform.SetPositionAndRotation(at, Quaternion.Euler(0, turnedTo, 0));
            Begin(Act.Free);
            yaw = turnedTo;
            SnapCamera();
        }

        /// <summary>Throws the chain at a place, without the rules of the normal fight.</summary>
        public void ThrowChain(Vector3 to, float seconds)
        {
            chainTo = to;
            chainShown = seconds;
            Vector3 f = to - transform.position;
            f.y = 0;
            if (f.sqrMagnitude > 0.01f) transform.forward = f.normalized;
            Sfx.Play("SFX-COM-02_Chain_Cast");
            if (view != null) view.Once("ChainThrow", 0.35f);
        }

        /// <summary>Call every frame to keep the chain tight while locked.</summary>
        public void HoldChain(Vector3 to)
        {
            chainTo = to;
            chainShown = 0.2f;
            lockedClip = "ChainHold";
        }

        public void ReleaseChain()
        {
            chainTo = null;
            chainShown = 0;
            lockedClip = "Idle";
        }

        public void Revive(Vector3 at)
        {
            Model.Heal(Tuning.MaxHealth);
            transform.position = at;
            Begin(Act.Free);
            if (view == null) return;
            view.Release();
            view.Loop("Idle");
        }

        public void SetLight(bool on)
        {
            LightOn = on;
            lighter.enabled = on;
            Sfx.Play("SFX-LOB-04_Lighter_Ignition", on ? 0.7f : 0.15f);
        }

        public void TakeHit(float damage)
        {
            if (Invulnerable || !Model.Alive) return;
            Model.Hurt(damage);
            hurtFlash = 0.2f;
            Sfx.Play("SFX-COM-04_Furniture_Impact", 0.5f);
            if (Hooked) EndChain("The chain broke!");
            if (view == null) return;
            if (!Model.Alive) view.Once("Death", 1.2f, true);
            else if (act == Act.Free) view.Once("Hit", 0.35f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool playing = Model.Alive && !Locked && (!Combat || enemy.Model.State != EnemyState.Destroyed);

            actTime += dt;
            comboTimer += dt;
            hurtFlash -= dt;
            if (playing) Play(dt);
            else
            {
                SetFlame(false);
                if (view != null) view.Loop(lockedClip);
            }

            Model.Tick(dt, FlameOn);
            if (LightOn) lighter.intensity = 2.2f + 0.5f * Mathf.PerlinNoise(Time.time * 7, 0);
            if (view != null)
                view.Tint(hurtFlash > 0 ? new Color(1, 0.35f, 0.3f) : Invulnerable ? new Color(0.6f, 0.9f, 1) : Color.white);
            else
                body.material.color = hurtFlash > 0 ? Color.red : Invulnerable ? Color.cyan : new Color(0.3f, 0.35f, 0.45f);
            chainShown -= dt;
        }

        void Play(float dt)
        {
            sinceLook = Mathf.Abs(pad.Look) > 0.01f ? 0 : sinceLook + dt;
            if (!Hooked) yaw += pad.Look;

            // Dodge interrupts everything except the chain pull.
            bool chainBusy = act == Act.ChainHooked || act == Act.ChainBounce;
            if (pad.Pressed(TouchPad.Button.Dodge) && act != Act.Dodge && !chainBusy
                && Model.SpendStamina(Tuning.DodgeCost))
            {
                Vector3 dir = MoveDirection();
                bool steered = dir.sqrMagnitude > 0.01f;
                dodgeDir = steered ? dir.normalized : -transform.forward;
                if (steered) transform.forward = dodgeDir;
                Begin(Act.Dodge);
                if (view != null) view.Once("Dodge", Tuning.DodgeTime);
            }

            switch (act)
            {
                case Act.Free: FreeUpdate(dt); break;
                case Act.Dodge:
                    transform.position = World.KeepInside(transform.position + dodgeDir * (DodgeSpeed * dt));
                    EndAfter(Tuning.DodgeTime);
                    break;
                case Act.Knuckle: EndAfter(Tuning.KnuckleTime); break;
                case Act.Salt: EndAfter(Tuning.SaltTime); break;
                case Act.ChainBounce: EndAfter(Tuning.ChainBounceTime); break;
                case Act.ChainHooked: PullUpdate(); break;
            }
            if (act != Act.Free) SetFlame(false);
        }

        void FreeUpdate(float dt)
        {
            Vector3 move = MoveDirection();
            transform.position = World.KeepInside(transform.position + move * (RunSpeed * dt));
            bool moving = move.sqrMagnitude > 0.01f;
            if (moving) transform.forward = move.normalized;

            // Tap for light, hold for a flame. While exploring it is only a light.
            bool held = pad.Held(TouchPad.Button.Flame);
            if (!Combat && pad.Pressed(TouchPad.Button.Flame)) SetLight(!LightOn);
            if (Combat && !held && flameHeld > 0 && flameHeld < FlameDelay) SetLight(!LightOn);
            flameHeld = held ? flameHeld + dt : 0;
            bool flameOn = Combat && flameHeld >= FlameDelay && Model.BurnOil(dt);
            SetFlame(flameOn);
            if (flameOn)
            {
                FaceEnemy();
                if (Distance() <= Tuning.FlameRange) enemy.Model.Flame(dt);
            }
            if (view != null)
            {
                if (moving) view.Loop("Run", move.magnitude * RunSpeed / RunClipSpeed);
                else view.Loop(flameOn ? "Flame" : "Idle");
            }

            if (!Combat) return;
            if (pad.Pressed(TouchPad.Button.Attack)) Knuckle();
            else if (pad.Pressed(TouchPad.Button.Salt)) Salt();
            else if (pad.Pressed(TouchPad.Button.Chain)) Chain();
        }

        void Knuckle()
        {
            combo = comboTimer <= Tuning.ComboWindow ? (combo + 1) % 3 : 0;
            comboTimer = 0;
            Begin(Act.Knuckle);
            if (view != null) view.Once("Punch" + (combo + 1), Tuning.KnuckleTime);
            if (Distance() > Tuning.KnuckleRange) return;
            FaceEnemy();
            Sfx.Play("SFX-COM-01_Iron_Knuckle_Impact");
            if (enemy.Model.Knuckle(combo)) enemy.Stagger(Tuning.StaggerTime);
            enemy.Flash();
        }

        void Salt()
        {
            if (!Model.SpendShell()) return;
            Sfx.Play("SFX-COM-03_Salt_Shotgun");
            FaceEnemy();
            Begin(Act.Salt);
            if (view != null) view.Once("Shoot", Tuning.SaltTime);
            float distance = Distance();
            if (distance > Tuning.SaltRange) return;
            enemy.Model.Salt(distance);
            enemy.Push(transform.position, Tuning.SaltPush);
            enemy.Flash();
        }

        void Chain()
        {
            if (Distance() > Tuning.ChainRange) { World.Say("Too far for the chain"); return; }
            if (!Model.SpendStamina(Tuning.ChainCost)) { World.Say("Not enough stamina"); return; }
            FaceEnemy();
            chainShown = 0.35f;
            Sfx.Play("SFX-COM-02_Chain_Cast");
            switch (enemy.Model.ThrowChain())
            {
                case ChainResult.Hooked:
                    Begin(Act.ChainHooked);
                    Sfx.Play("SFX-COM-02_Chain_Catch");
                    if (view != null)
                    {
                        view.Once("ChainThrow", 0.25f);
                        view.Loop("ChainHold");
                    }
                    World.Say("SWIPE AWAY FROM THE ENEMY!" + (Application.isMobilePlatform ? "" : "  (or press I again)"));
                    break;
                case ChainResult.Dragged:
                    enemy.DragTo(transform.position, Tuning.ChainDrag);
                    Begin(Act.Knuckle);
                    if (view != null) view.Once("ChainPull", Tuning.KnuckleTime);
                    break;
                case ChainResult.Bounced:
                    Begin(Act.ChainBounce);
                    if (view != null)
                    {
                        view.Once("ChainThrow", 0.5f);
                        view.Loop("Idle");
                    }
                    World.Say("The grip is too strong. Break it first.");
                    break;
            }
        }

        void PullUpdate()
        {
            bool pulled = pad.PullKey && actTime > 0.05f;
            if (pad.Swipe is Vector2 swipe)
            {
                Camera c = Camera.main;
                Vector2 away = c.WorldToScreenPoint(transform.position) - c.WorldToScreenPoint(enemy.Position);
                pulled |= Vector2.Dot(swipe.normalized, away.normalized) > 0.3f;
            }
            if (pulled && enemy.Model.PullOut())
            {
                Begin(Act.Free);
                chainShown = 0.3f;
                Sfx.Play("SFX-COM-02_Chain_Tension_Peak");
                if (view != null) view.Once("ChainPull", 0.55f);
                World.Say("Demon out! Destroy it before it goes back.");
            }
            else if (actTime > Tuning.ChainPullTime) EndChain("Too slow. Try the chain again.");
        }

        void EndChain(string message)
        {
            enemy.Model.BreakChain();
            Begin(Act.Free);
            World.Say(message);
        }

        void LateUpdate()
        {
            // The camera turns by itself to keep the enemy beside Adrian, unless the player has just turned it.
            if ((Combat || Focus != null) && sinceLook > CameraFollowDelay && Model.Alive && (Focus != null || Distance() > 0.8f))
                yaw = Mathf.LerpAngle(yaw, YawToEnemy(), 1 - Mathf.Exp(-2.5f * Time.deltaTime));

            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            float ease = 1 - Mathf.Exp(-4 * Time.deltaTime);
            offsetNow = Vector3.Lerp(offsetNow, CameraOffset, ease);
            pitchNow = Mathf.Lerp(pitchNow, CameraPitch, ease);
            DrawChain();
            fill.transform.position = CameraLimit(transform.position + turn * new Vector3(0.5f, 2.2f, -0.9f));
            if (Locked) return; // a puzzle may be using the camera
            Vector3 target = CameraLimit(transform.position + turn * offsetNow);
            cam.position = CameraLimit(Vector3.Lerp(cam.position, target, 1 - Mathf.Exp(-12 * Time.deltaTime)));
            roll = Mathf.Lerp(roll, CameraRoll, ease);
            cam.rotation = Quaternion.Euler(pitchNow, yaw, roll);
        }

        /// <summary>Puts the camera behind the player at once, after a close-up or a restart.</summary>
        public void SnapCamera()
        {
            offsetNow = CameraOffset;
            pitchNow = CameraPitch;
            if (Combat || Focus != null) yaw = YawToEnemy();
            cam.position = CameraLimit(transform.position + Quaternion.Euler(0, yaw, 0) * offsetNow);
            cam.rotation = Quaternion.Euler(pitchNow, yaw, 0);
        }

        void OnDestroy()
        {
            if (chain != null) Destroy(chain);
        }

        void DrawChain()
        {
            bool visible = Hooked || chainShown > 0;
            if (!visible) chainTo = null;
            chain.SetActive(visible);
            if (!visible) return;
            Vector3 from = chainHand != null ? chainHand.position : transform.position + Vector3.up * 1.2f;
            Vector3 to = chainTo is Vector3 aimed ? aimed + (aimed.y < 0.5f ? Vector3.up * 1.2f : Vector3.zero) : enemy.Position + Vector3.up * 1.2f;
            chain.transform.position = (from + to) / 2;
            if (to != from) chain.transform.rotation = Quaternion.LookRotation(to - from);
            chain.transform.localScale = new Vector3(0.035f, 0.035f, Vector3.Distance(from, to));
        }

        /// <summary>A little to one side of the enemy, so Adrian never stands in front of it.</summary>
        float YawToEnemy()
        {
            Vector3 to = (Focus != null ? Focus.position : enemy.Position) - transform.position;
            return Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg - CameraAngle;
        }

        Vector3 MoveDirection() => Quaternion.Euler(0, yaw, 0) * new Vector3(pad.Move.x, 0, pad.Move.y);
        float Distance() => Vector3.Distance(transform.position, enemy.Position);

        void FaceEnemy()
        {
            Vector3 to = enemy.Position - transform.position;
            to.y = 0;
            if (to.sqrMagnitude > 0.01f) transform.forward = to.normalized;
        }

        void Begin(Act next) { act = next; actTime = 0; }
        void EndAfter(float time) { if (actTime >= time) Begin(Act.Free); }
        void SetFlame(bool on) { FlameOn = on; flame.SetActive(on); }
    }
}

using UnityEngine;

namespace AshAndSalt
{
    public class PlayerController : MonoBehaviour
    {
        enum Act { Free, Dodge, Knuckle, Salt, ChainBounce, ChainHooked }

        const float RunSpeed = 4.5f, DodgeSpeed = 8;
        const float RunClipSpeed = 2.7f; // metres per second at which the run animation's feet do not slide
        const float CameraAngle = 25, CameraFollowDelay = 1.2f;

        public PlayerModel Model { get; } = new PlayerModel();
        public bool FlameOn { get; private set; }
        public bool Hooked => act == Act.ChainHooked;
        public bool Invulnerable => act == Act.Dodge && actTime < Tuning.DodgeSafeTime;

        TouchPad pad;
        EnemyController enemy;
        Transform cam;
        Renderer body;
        CharacterView view;
        Transform chainHand;
        GameObject flame, chain;
        Act act;
        float actTime, yaw, comboTimer, hurtFlash, sinceLook = 99, chainShown;
        int combo;
        Vector3 dodgeDir;

        public void Setup(TouchPad touchPad, EnemyController target, Transform cameraTransform)
        {
            pad = touchPad;
            enemy = target;
            cam = cameraTransform;
            body = GetComponentInChildren<Renderer>();

            view = CharacterView.Create("Mara", transform, Greybox.ShapeMaterial);
            if (view != null)
            {
                body.gameObject.SetActive(false);
                transform.GetChild(1).gameObject.SetActive(false); // the capsule's nose
                chainHand = view.Bone("HandR");
                view.Loop("Idle");
            }
            chain = Greybox.Shape(PrimitiveType.Cube, null, Vector3.zero, Vector3.one, new Color(0.55f, 0.5f, 0.4f));
            chain.name = "Chain";
            chain.SetActive(false);
            yaw = YawToEnemy();

            flame = Greybox.Shape(PrimitiveType.Cube, transform, new Vector3(0, 1.2f, Tuning.FlameRange / 2 + 0.3f),
                new Vector3(0.5f, 0.3f, Tuning.FlameRange), new Color(1, 0.55f, 0.1f));
            flame.SetActive(false);

            enemy.Model.HostDied += () => Model.AddCorruption(Tuning.HostDeathCorruption);
        }

        public void TakeHit(float damage)
        {
            if (Invulnerable || !Model.Alive) return;
            Model.Hurt(damage);
            hurtFlash = 0.2f;
            if (Hooked) EndChain("The chain broke!");
            if (view == null) return;
            if (!Model.Alive) view.Once("Death", 1.2f, true);
            else if (act == Act.Free) view.Once("Hit", 0.35f);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool playing = Model.Alive && enemy.Model.State != EnemyState.Destroyed;

            actTime += dt;
            comboTimer += dt;
            hurtFlash -= dt;
            if (playing) Play(dt);
            else
            {
                SetFlame(false);
                if (view != null) view.Loop("Idle");
            }

            Model.Tick(dt, FlameOn);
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
                    transform.position = Greybox.KeepInside(transform.position + dodgeDir * (DodgeSpeed * dt));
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
            transform.position = Greybox.KeepInside(transform.position + move * (RunSpeed * dt));
            bool moving = move.sqrMagnitude > 0.01f;
            if (moving) transform.forward = move.normalized;

            bool flameOn = pad.Held(TouchPad.Button.Flame) && Model.BurnOil(dt);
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
            if (enemy.Model.Knuckle(combo)) enemy.Stagger(Tuning.StaggerTime);
            enemy.Flash();
        }

        void Salt()
        {
            if (!Model.SpendShell()) return;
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
            if (Distance() > Tuning.ChainRange) { Greybox.Say("Too far for the chain"); return; }
            if (!Model.SpendStamina(Tuning.ChainCost)) { Greybox.Say("Not enough stamina"); return; }
            FaceEnemy();
            chainShown = 0.35f;
            switch (enemy.Model.ThrowChain())
            {
                case ChainResult.Hooked:
                    Begin(Act.ChainHooked);
                    if (view != null)
                    {
                        view.Once("ChainThrow", 0.25f);
                        view.Loop("ChainHold");
                    }
                    Greybox.Say("SWIPE AWAY FROM THE ENEMY!  (or press I again)");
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
                    Greybox.Say("The grip is too strong. Break it first.");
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
                if (view != null) view.Once("ChainPull", 0.55f);
                Greybox.Say("Demon out! Destroy it before it goes back.");
            }
            else if (actTime > Tuning.ChainPullTime) EndChain("Too slow. Try the chain again.");
        }

        void EndChain(string message)
        {
            enemy.Model.BreakChain();
            Begin(Act.Free);
            Greybox.Say(message);
        }

        void LateUpdate()
        {
            // The camera turns by itself to keep the enemy beside Mara, unless the player has just turned it.
            if (sinceLook > CameraFollowDelay && Model.Alive && Distance() > 0.8f)
                yaw = Mathf.LerpAngle(yaw, YawToEnemy(), 1 - Mathf.Exp(-2.5f * Time.deltaTime));

            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            Vector3 target = transform.position + turn * new Vector3(1.1f, 2.7f, -4.6f);
            cam.position = Vector3.Lerp(cam.position, target, 1 - Mathf.Exp(-12 * Time.deltaTime));
            cam.rotation = Quaternion.Euler(17, yaw, 0);
            DrawChain();
        }

        void OnDestroy()
        {
            if (chain != null) Destroy(chain);
        }

        void DrawChain()
        {
            bool visible = Hooked || chainShown > 0;
            chain.SetActive(visible);
            if (!visible) return;
            Vector3 from = chainHand != null ? chainHand.position : transform.position + Vector3.up * 1.2f;
            Vector3 to = enemy.Position + Vector3.up * 1.2f;
            chain.transform.position = (from + to) / 2;
            if (to != from) chain.transform.rotation = Quaternion.LookRotation(to - from);
            chain.transform.localScale = new Vector3(0.035f, 0.035f, Vector3.Distance(from, to));
        }

        /// <summary>A little to one side of the enemy, so Mara never stands in front of it.</summary>
        float YawToEnemy()
        {
            Vector3 to = enemy.Position - transform.position;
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

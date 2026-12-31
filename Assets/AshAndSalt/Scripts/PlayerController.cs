using UnityEngine;

namespace AshAndSalt
{
    public class PlayerController : MonoBehaviour
    {
        enum Act { Free, Dodge, Knuckle, Salt, ChainBounce, ChainHooked }

        const float RunSpeed = 4.5f, DodgeSpeed = 8;

        public PlayerModel Model { get; } = new PlayerModel();
        public bool FlameOn { get; private set; }
        public bool Hooked => act == Act.ChainHooked;
        public bool Invulnerable => act == Act.Dodge && actTime < Tuning.DodgeSafeTime;

        TouchPad pad;
        EnemyController enemy;
        Transform cam;
        Renderer body;
        GameObject flame;
        Act act;
        float actTime, yaw, comboTimer, hurtFlash;
        int combo;
        Vector3 dodgeDir;

        public void Setup(TouchPad touchPad, EnemyController target, Transform cameraTransform)
        {
            pad = touchPad;
            enemy = target;
            cam = cameraTransform;
            body = GetComponentInChildren<Renderer>();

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
        }

        void Update()
        {
            float dt = Time.deltaTime;
            bool playing = Model.Alive && enemy.Model.State != EnemyState.Destroyed;

            actTime += dt;
            comboTimer += dt;
            hurtFlash -= dt;
            if (playing) Play(dt);
            else SetFlame(false);

            Model.Tick(dt, FlameOn);
            body.material.color = hurtFlash > 0 ? Color.red : Invulnerable ? Color.cyan : new Color(0.3f, 0.35f, 0.45f);
        }

        void Play(float dt)
        {
            if (!Hooked) yaw += pad.Look;

            // Dodge interrupts everything except the chain pull.
            bool chainBusy = act == Act.ChainHooked || act == Act.ChainBounce;
            if (pad.Pressed(TouchPad.Button.Dodge) && act != Act.Dodge && !chainBusy
                && Model.SpendStamina(Tuning.DodgeCost))
            {
                Vector3 dir = MoveDirection();
                dodgeDir = dir.sqrMagnitude > 0.01f ? dir.normalized : -transform.forward;
                Begin(Act.Dodge);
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
            if (move.sqrMagnitude > 0.01f) transform.forward = move.normalized;

            bool flameOn = pad.Held(TouchPad.Button.Flame) && Model.BurnOil(dt);
            SetFlame(flameOn);
            if (flameOn)
            {
                FaceEnemy();
                if (Distance() <= Tuning.FlameRange) enemy.Model.Flame(dt);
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
            switch (enemy.Model.ThrowChain())
            {
                case ChainResult.Hooked:
                    Begin(Act.ChainHooked);
                    Greybox.Say("SWIPE AWAY FROM THE ENEMY!  (or press I again)");
                    break;
                case ChainResult.Dragged:
                    enemy.DragTo(transform.position, Tuning.ChainDrag);
                    Begin(Act.Knuckle);
                    break;
                case ChainResult.Bounced:
                    Begin(Act.ChainBounce);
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
            // Over the right shoulder, as in the mission document.
            Quaternion turn = Quaternion.Euler(0, yaw, 0);
            Vector3 target = transform.position + turn * new Vector3(0.9f, 2.6f, -5);
            cam.position = Vector3.Lerp(cam.position, target, 1 - Mathf.Exp(-12 * Time.deltaTime));
            cam.rotation = Quaternion.Euler(14, yaw, 0);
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

using UnityEngine;

namespace AshAndSalt
{
    /// <summary>A possessed person, and the demon that stands beside him once it is pulled out.</summary>
    public class EnemyController : MonoBehaviour
    {
        const float HostSpeed = 2.4f, DemonSpeed = 3.4f;
        const float AttackRange = 2, HitRange = 2.6f, AttackPause = 1.7f;
        const float LungeWarning = 1.0f, LungeDamage = 15;
        const float SlashWarning = 0.8f, SlashDamage = 20;

        const float WalkClipSpeed = 1.4f, DemonClipSpeed = 2.0f, DemonScale = 1.2f; // speeds at which the feet do not slide

        static readonly Color HostColour = new Color(0.6f, 0.12f, 0.15f);
        static readonly Color DemonColour = new Color(0.08f, 0.05f, 0.08f);

        public EnemyModel Model { get; } = new EnemyModel();
        public Vector3 Position => Active.position;

        /// <summary>While scripted, the boss fight moves him. He can still be hurt.</summary>
        public bool Scripted;
        public event System.Action Salted;
        public Transform Host => host;
        public void Animate(string clip, float speed) { if (hostView != null) hostView.Loop(clip, speed); }

        /// <summary>While bound, he neither moves nor attacks, and cannot be hurt.</summary>
        public bool Bound;
        public string BoundClip = "Bound";

        public void Place(Vector3 at) => host.position = at;
        public void Lay(Vector3 at, Quaternion turned) => host.SetPositionAndRotation(at, turned);

        /// <summary>1 when an attack warning starts, falling to 0 when the hit lands. 0 when there is no warning.</summary>
        public float Warning => warned ? Mathf.Clamp01(warning / (DemonActive ? SlashWarning : LungeWarning)) : 0;

        PlayerController player;
        Transform host, demon;
        Renderer hostBody, demonBody;
        CharacterView hostView, demonView;
        float demonAge, demonGone;
        EnemyState lastState = EnemyState.Possessed;
        float stagger, pause = 1.5f, warning, flash;
        bool warned;

        bool DemonActive => Model.State == EnemyState.DemonOutside;
        Transform Active => DemonActive ? demon : host;

        public void Setup(PlayerController target)
        {
            player = target;
            host = World.Figure("Host", transform, HostColour, new Color(0.55f, 0.57f, 0.54f), new Color(0.12f, 0.12f, 0.13f), false, out hostBody);
            demon = World.Figure("Demon", transform, DemonColour, DemonColour, DemonColour, true, out demonBody);
            hostView = Dress("Viktor", host, 1);
            demonView = Dress("Ashmedai", demon, DemonScale);
            demon.gameObject.SetActive(false);
        }

        static CharacterView Dress(string model, Transform figure, float scale)
        {
            var standIn = figure.GetComponentsInChildren<Renderer>();
            CharacterView view = CharacterView.Create(model, figure, World.ShapeMaterial, scale);
            if (view == null) return null;
            foreach (Renderer r in standIn) r.enabled = false;
            view.Loop("Idle");
            return view;
        }

        CharacterView ActiveView => DemonActive ? demonView : hostView;

        /// <summary>Where a warning mark belongs: just above the head.</summary>
        public Vector3 Overhead => Position + Vector3.up * (DemonActive ? 2.45f : 2.05f);

        public void Flash() => flash = 0.1f;

        public void Stagger(float time)
        {
            stagger = Mathf.Max(stagger, time);
            CancelAttack();
            if (ActiveView != null) ActiveView.Once("Hit", 0.5f);
        }

        public void Push(Vector3 from, float distance)
        {
            if (Scripted) { Salted?.Invoke(); return; }
            SyncState(); // the hit may just have changed who is active
            Vector3 dir = Position - from;
            dir.y = 0;
            Active.position = World.KeepInside(Position + dir.normalized * distance);
            CancelAttack();
        }

        public void DragTo(Vector3 to, float distance)
        {
            float room = Mathf.Max(0, Vector3.Distance(Position, to) - 1.2f);
            Active.position = Vector3.MoveTowards(Position, to, Mathf.Min(distance, room));
            CancelAttack();
        }

        void Update()
        {
            if (Bound)
            {
                if (hostView != null) hostView.Loop(BoundClip);
                return;
            }
            float dt = Time.deltaTime;
            if (Scripted)
            {
                flash -= dt;
                Paint();
                return;
            }
            if (player.Model.Alive) Model.Tick(dt);
            SyncState();
            flash -= dt;
            stagger -= dt;

            bool canAct = player.Model.Alive && stagger <= 0
                && (Model.State == EnemyState.Possessed || DemonActive);
            if (canAct) Fight(dt);
            else if (ActiveView != null && Model.State != EnemyState.Exposed && Model.State != EnemyState.Destroyed) ActiveView.Loop("Idle");
            ShowDemon(dt);
            Paint();
        }

        void SyncState()
        {
            if (Model.State == lastState) return;
            EnemyState before = lastState;
            lastState = Model.State;
            CancelAttack();

            if (Model.State == EnemyState.Exposed)
            {
                if (hostView != null) hostView.Loop("Exposed");
                World.Say("EXPOSED! Use the chain.");
            }

            if (Model.State == EnemyState.DemonOutside)
            {
                Vector3 toPlayer = (player.transform.position - host.position).normalized;
                demon.position = World.KeepInside(host.position + toPlayer * (Model.HostAlive ? 1.5f : 0));
                demon.gameObject.SetActive(true);
                demonAge = demonGone = 0;
                if (demonView != null) { demonView.Loop("Idle"); demonView.Release(); }
                if (hostView != null) hostView.Once("Collapse", 1.1f, true);
                else host.localRotation *= Quaternion.Euler(-80, 0, 0);
                Sfx.Play("SFX-AUX-07_Shadow_Reversed_Breath");
                stagger = 0.6f;
                if (!Model.HostAlive) World.Say("The host died. The demon is stronger now.");
            }
            else if (before == EnemyState.DemonOutside)
            {
                if (Model.State == EnemyState.Destroyed && demonView != null)
                {
                    demonView.Once("Collapse", 1.0f, true);
                    demonGone = 0.01f;
                }
                else demon.gameObject.SetActive(false);

                if (Model.State == EnemyState.Possessed)
                {
                    StandUp();
                    World.Say("Too slow. It went back into the host.");
                }
                else if (Model.HostAlive) StandUp();
            }
            else if (before == EnemyState.Exposed)
                World.Say("Too slow. The grip is back.");
        }

        void StandUp()
        {
            Vector3 f = host.forward;
            f.y = 0;
            host.rotation = f.sqrMagnitude > 0.01f ? Quaternion.LookRotation(f) : Quaternion.identity;
            if (hostView == null) return;
            hostView.Loop(Model.State == EnemyState.Destroyed ? "Saved" : "Idle");
            hostView.Release();
        }

        /// <summary>It grows out of the host, and sinks into the floor when it is destroyed.</summary>
        void ShowDemon(float dt)
        {
            demonAge += dt;
            if (demonGone > 0) demonGone += dt;
            float sink = Mathf.Clamp01((demonGone - 1) / 1.2f);
            demon.localScale = Vector3.one * Mathf.SmoothStep(0.25f, 1, demonAge / 0.5f);
            demon.position = new Vector3(demon.position.x, -0.7f * sink, demon.position.z);
            if (sink >= 1) demon.gameObject.SetActive(false);
        }

        void Fight(float dt)
        {
            Vector3 to = player.transform.position - Position;
            to.y = 0;
            if (to.sqrMagnitude > 0.01f) Active.forward = to.normalized;

            if (warned)
            {
                warning -= dt;
                if (warning > 0) return;
                Sfx.Play("SFX-COR-04_Guest_Lunge_Impact", 0.7f);
                CharacterView striking = ActiveView;
                if (to.magnitude <= HitRange) player.TakeHit(DemonActive ? SlashDamage : LungeDamage);
                CancelAttack();
                if (striking != null) striking.Once("Strike", 0.5f);
                return;
            }

            pause -= dt;
            if (to.magnitude > AttackRange)
            {
                float step = (DemonActive ? DemonSpeed : HostSpeed) * dt;
                Active.position = World.KeepInside(Position + to.normalized * step);
                if (ActiveView != null) ActiveView.Loop("Run", DemonActive ? DemonSpeed / DemonClipSpeed / DemonScale : HostSpeed / WalkClipSpeed);
            }
            else if (pause > 0)
            {
                if (ActiveView != null) ActiveView.Loop("Idle");
            }
            else
            {
                warned = true;
                Sfx.Play("SFX-COR-04_Guest_Lunge_Warning");
                warning = DemonActive ? SlashWarning : LungeWarning;
                if (ActiveView != null) ActiveView.Once("Windup", warning, true);
            }
        }

        void CancelAttack()
        {
            if (warned)
            {
                if (hostView != null) hostView.Release();
                if (demonView != null && demon.gameObject.activeSelf) demonView.Release();
            }
            warned = false;
            pause = AttackPause;
        }

        void Paint()
        {
            float pulse = Mathf.PingPong(Time.time * 4, 1);
            if (hostView != null && demonView != null)
            {
                var white = new Color(2.2f, 2.1f, 2.0f);
                var amber = new Color(1.7f, 1.25f, 0.6f);
                Color h = Model.State == EnemyState.Exposed ? Color.Lerp(Color.white, white, pulse) : Model.HostAlive ? Color.white : new Color(0.55f, 0.55f, 0.6f);
                Color d = Model.HostAlive && Model.TimeLeft < 3 && DemonActive ? Color.Lerp(Color.white, white, pulse) : new Color(1.3f, 1.25f, 1.25f);
                if (warned) { if (DemonActive) d = amber; else h = amber; }
                if (flash > 0) { if (DemonActive) d = white; else h = white; }
                hostView.Tint(h);
                demonView.Tint(d);
                return;
            }
            Color hostColour = Model.State switch
            {
                EnemyState.Exposed => Color.Lerp(HostColour, Color.white, pulse),
                EnemyState.Destroyed when Model.HostAlive => new Color(0.85f, 0.65f, 0.5f),
                _ => Model.HostAlive ? HostColour : Color.grey
            };
            Color demonColour = Model.HostAlive && Model.TimeLeft < 3
                ? Color.Lerp(DemonColour, Color.white, pulse) : DemonColour;

            if (warned) { if (DemonActive) demonColour = Color.yellow; else hostColour = Color.yellow; }
            if (flash > 0) { if (DemonActive) demonColour = Color.white; else hostColour = Color.white; }
            hostBody.material.color = hostColour;
            demonBody.material.color = demonColour;
        }
    }
}

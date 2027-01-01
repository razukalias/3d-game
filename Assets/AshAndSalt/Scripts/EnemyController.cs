using UnityEngine;

namespace AshAndSalt
{
    /// <summary>One possessed guest: a red host capsule, and a black demon capsule once it is pulled out.</summary>
    public class EnemyController : MonoBehaviour
    {
        const float HostSpeed = 2.4f, DemonSpeed = 3.4f;
        const float AttackRange = 2, HitRange = 2.6f, AttackPause = 1.7f;
        const float LungeWarning = 1.0f, LungeDamage = 15;
        const float SlashWarning = 0.8f, SlashDamage = 20;

        static readonly Color HostColour = new Color(0.6f, 0.12f, 0.15f);
        static readonly Color DemonColour = new Color(0.08f, 0.05f, 0.08f);

        public EnemyModel Model { get; } = new EnemyModel();
        public Vector3 Position => Active.position;

        /// <summary>1 when an attack warning starts, falling to 0 when the hit lands. 0 when there is no warning.</summary>
        public float Warning => warned ? Mathf.Clamp01(warning / (DemonActive ? SlashWarning : LungeWarning)) : 0;

        PlayerController player;
        Transform host, demon;
        Renderer hostBody, demonBody;
        EnemyState lastState = EnemyState.Possessed;
        float stagger, pause = 1.5f, warning, flash;
        bool warned;

        bool DemonActive => Model.State == EnemyState.DemonOutside;
        Transform Active => DemonActive ? demon : host;

        public void Setup(PlayerController target)
        {
            player = target;
            host = Greybox.Body("Host", transform, HostColour, out hostBody);
            demon = Greybox.Body("Demon", transform, DemonColour, out demonBody);
            demon.gameObject.SetActive(false);
        }

        public void Flash() => flash = 0.1f;

        public void Stagger(float time)
        {
            stagger = Mathf.Max(stagger, time);
            CancelAttack();
        }

        public void Push(Vector3 from, float distance)
        {
            SyncState(); // the hit may just have changed who is active
            Vector3 dir = Position - from;
            dir.y = 0;
            Active.position = Greybox.KeepInside(Position + dir.normalized * distance);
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
            float dt = Time.deltaTime;
            if (player.Model.Alive) Model.Tick(dt);
            SyncState();
            flash -= dt;
            stagger -= dt;

            bool canAct = player.Model.Alive && stagger <= 0
                && (Model.State == EnemyState.Possessed || DemonActive);
            if (canAct) Fight(dt);
            Paint();
        }

        void SyncState()
        {
            if (Model.State == lastState) return;
            EnemyState before = lastState;
            lastState = Model.State;
            CancelAttack();

            if (Model.State == EnemyState.Exposed)
                Greybox.Say("EXPOSED! Use the chain.");

            if (Model.State == EnemyState.DemonOutside)
            {
                Vector3 toPlayer = (player.transform.position - host.position).normalized;
                demon.position = Greybox.KeepInside(host.position + toPlayer * (Model.HostAlive ? 1.5f : 0));
                demon.gameObject.SetActive(true);
                host.localScale = new Vector3(1, 0.45f, 1); // the host collapses
                stagger = 0.6f;
                if (!Model.HostAlive) Greybox.Say("The host died. The demon is stronger now.");
            }
            else if (before == EnemyState.DemonOutside)
            {
                demon.gameObject.SetActive(false);
                if (Model.State == EnemyState.Possessed)
                {
                    host.localScale = Vector3.one;
                    Greybox.Say("Too slow. It went back into the host.");
                }
                else if (Model.HostAlive) host.localScale = Vector3.one;
            }
            else if (before == EnemyState.Exposed)
                Greybox.Say("Too slow. The grip is back.");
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
                if (to.magnitude <= HitRange) player.TakeHit(DemonActive ? SlashDamage : LungeDamage);
                CancelAttack();
                return;
            }

            pause -= dt;
            if (to.magnitude > AttackRange)
            {
                float step = (DemonActive ? DemonSpeed : HostSpeed) * dt;
                Active.position = Greybox.KeepInside(Position + to.normalized * step);
            }
            else if (pause <= 0)
            {
                warned = true;
                warning = DemonActive ? SlashWarning : LungeWarning;
            }
        }

        void CancelAttack()
        {
            warned = false;
            pause = AttackPause;
        }

        void Paint()
        {
            float pulse = Mathf.PingPong(Time.time * 4, 1);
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

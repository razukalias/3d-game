// Combat rules from the gameplay spec. No UnityEngine here, so the rules can be tested on their own.
using System;

namespace AshAndSalt
{
    /// <summary>Every number you will want to change while playtesting.</summary>
    public static class Tuning
    {
        // Adrian
        public const float MaxHealth = 100, MaxStamina = 100, MaxOil = 100;
        public const int MaxShells = 6;
        public const float StaminaRegen = 25, StaminaRegenDelay = 1;
        public const float OilRegen = 5, ReloadTime = 2;
        public const float DodgeCost = 25, DodgeTime = 0.5f, DodgeSafeTime = 0.25f;
        public const float ChainCost = 30, ChainPullTime = 1.2f, ChainBounceTime = 0.8f;
        public const float KnuckleTime = 0.4f, ComboWindow = 0.8f, SaltTime = 0.7f;

        // Weapons against a possessed host
        public static readonly float[] KnuckleGrip = { 8, 8, 14 };
        public const float StaggerTime = 1;
        public const float SaltGrip = 20, SaltPush = 3, SaltCloseRange = 1.5f, SaltCloseHostDamage = 5;
        public const float FlameHostDamage = 10, FlameOilCost = 20;

        // Weapons against a demon outside its host
        public const float KnuckleDemon = 4, SaltDemon = 20, FlameDemon = 15, ChainDrag = 3;

        // Enemy
        public const float MaxGrip = 100, MaxHostLife = 100, DemonHealth = 60, FreedDemonHealth = 120;
        public const float GripRegen = 5, GripRegenDelay = 4, GripAfterReturn = 50;
        public const float ExposedTime = 4, OutsideTime = 10;
        public const float HostDeathCorruption = 10;

        // Reach in metres
        public const float KnuckleRange = 2, SaltRange = 8, FlameRange = 3.5f, ChainRange = 6;
    }

    public enum EnemyState { Possessed, Exposed, DemonOutside, Destroyed }
    public enum ChainResult { Bounced, Hooked, Dragged, NoTarget }

    public class EnemyModel
    {
        public EnemyState State { get; private set; } = EnemyState.Possessed;
        public float Grip { get; private set; } = Tuning.MaxGrip;
        public float HostLife { get; private set; } = Tuning.MaxHostLife;
        public float DemonHealth { get; private set; } = Tuning.DemonHealth;
        public float TimeLeft { get; private set; }
        public bool Hooked { get; private set; }
        public bool HostAlive => HostLife > 0;
        public bool HostSaved => State == EnemyState.Destroyed && HostAlive;

        public event Action HostDied;
        float sinceGripHit;

        public void Tick(float dt)
        {
            switch (State)
            {
                case EnemyState.Possessed:
                    sinceGripHit += dt;
                    if (sinceGripHit > Tuning.GripRegenDelay)
                        Grip = Math.Min(Tuning.MaxGrip, Grip + Tuning.GripRegen * dt);
                    break;
                case EnemyState.Exposed:
                    if (Hooked) break; // the clock waits while Adrian is pulling
                    TimeLeft -= dt;
                    if (TimeLeft <= 0) ReturnToHost();
                    break;
                case EnemyState.DemonOutside:
                    if (!HostAlive) break; // no host left to return to
                    TimeLeft -= dt;
                    if (TimeLeft <= 0) ReturnToHost();
                    break;
            }
        }

        /// <param name="step">0, 1 or 2: position in the three-hit combo.</param>
        /// <returns>True if the enemy is staggered.</returns>
        public bool Knuckle(int step)
        {
            if (State == EnemyState.Possessed)
            {
                HitGrip(Tuning.KnuckleGrip[step]);
                return step == 2;
            }
            if (State == EnemyState.DemonOutside) HitDemon(Tuning.KnuckleDemon);
            return false;
        }

        /// <summary>A heavy fall loosens the grip at once.</summary>
        public void Shock(float amount) { if (State == EnemyState.Possessed) HitGrip(amount); }

        public void Salt(float distance)
        {
            if (State == EnemyState.Possessed)
            {
                if (distance <= Tuning.SaltCloseRange) HitHost(Tuning.SaltCloseHostDamage);
                if (State == EnemyState.Possessed) HitGrip(Tuning.SaltGrip);
            }
            else if (State == EnemyState.DemonOutside) HitDemon(Tuning.SaltDemon);
        }

        public void Flame(float dt)
        {
            if (State == EnemyState.Possessed || State == EnemyState.Exposed) HitHost(Tuning.FlameHostDamage * dt);
            else if (State == EnemyState.DemonOutside) HitDemon(Tuning.FlameDemon * dt);
        }

        public ChainResult ThrowChain()
        {
            switch (State)
            {
                case EnemyState.Possessed: return ChainResult.Bounced;
                case EnemyState.Exposed: Hooked = true; return ChainResult.Hooked;
                case EnemyState.DemonOutside: return ChainResult.Dragged;
                default: return ChainResult.NoTarget;
            }
        }

        public void BreakChain() => Hooked = false;

        public bool PullOut()
        {
            if (State != EnemyState.Exposed || !Hooked) return false;
            ReleaseDemon(Tuning.DemonHealth);
            return true;
        }

        void HitGrip(float amount)
        {
            sinceGripHit = 0;
            Grip = Math.Max(0, Grip - amount);
            if (Grip > 0) return;
            State = EnemyState.Exposed;
            TimeLeft = Tuning.ExposedTime;
        }

        void HitHost(float amount)
        {
            HostLife = Math.Max(0, HostLife - amount);
            if (HostAlive) return;
            ReleaseDemon(Tuning.FreedDemonHealth);
            HostDied?.Invoke();
        }

        void HitDemon(float amount)
        {
            DemonHealth = Math.Max(0, DemonHealth - amount);
            if (DemonHealth <= 0) State = EnemyState.Destroyed;
        }

        void ReleaseDemon(float health)
        {
            Hooked = false;
            State = EnemyState.DemonOutside;
            DemonHealth = health;
            TimeLeft = Tuning.OutsideTime;
        }

        void ReturnToHost()
        {
            Hooked = false;
            State = EnemyState.Possessed;
            Grip = Tuning.GripAfterReturn;
            DemonHealth = Tuning.DemonHealth;
            sinceGripHit = 0;
        }
    }

    public class PlayerModel
    {
        public float Health { get; private set; } = Tuning.MaxHealth;
        public float Stamina { get; private set; } = Tuning.MaxStamina;
        public float Oil { get; private set; } = Tuning.MaxOil;
        public int Shells { get; private set; } = Tuning.MaxShells;
        public float Corruption { get; private set; }
        public bool Reloading => reload > 0;
        public bool Alive => Health > 0;

        float staminaRest, reload;

        public void Tick(float dt, bool flameOn)
        {
            staminaRest += dt;
            if (staminaRest > Tuning.StaminaRegenDelay)
                Stamina = Math.Min(Tuning.MaxStamina, Stamina + Tuning.StaminaRegen * dt);
            if (!flameOn) Oil = Math.Min(Tuning.MaxOil, Oil + Tuning.OilRegen * dt);
            if (reload > 0 && (reload -= dt) <= 0) Shells = Tuning.MaxShells;
        }

        public bool SpendStamina(float cost)
        {
            if (Stamina < cost) return false;
            Stamina -= cost;
            staminaRest = 0;
            return true;
        }

        public bool SpendShell()
        {
            if (Reloading || Shells <= 0) return false;
            if (--Shells == 0) reload = Tuning.ReloadTime;
            return true;
        }

        public bool BurnOil(float dt)
        {
            if (Oil <= 0) return false;
            Oil = Math.Max(0, Oil - Tuning.FlameOilCost * dt);
            return true;
        }

        public void Heal(float amount) => Health = Math.Min(Tuning.MaxHealth, Health + amount);

        public void Hurt(float amount) => Health = Math.Max(0, Health - amount);
        public void AddCorruption(float amount) => Corruption = Math.Min(100, Corruption + amount);
    }
}

using System.Collections.Generic;
using UnityEngine;

namespace AshAndSalt
{
    /// <summary>What every part of the boss fight needs to reach.</summary>
    public class BossScene
    {
        public Room14View Room;
        public PlayerController Player;
        public TouchPad Pad;
        public Camera Camera;
        public Thrower Thrower;
        public EnemyController Viktor;
        public Vector3 At => Player.transform.position;
    }

    /// <summary>One part of the boss fight. If Adrian dies, only the current part starts again.</summary>
    public abstract class BossPart
    {
        protected readonly BossScene S;
        protected float Age;
        public bool Done { get; protected set; }
        /// <summary>Set when something other than Adrian's death ends the part, such as Viktor dying.</summary>
        public string Failed { get; protected set; }

        protected BossPart(BossScene scene) { S = scene; }

        public abstract void Begin();
        protected abstract void Play(float dt);
        public virtual void Gui() { }
        public virtual void End() { }

        public void Update(float dt)
        {
            Age += dt;
            Play(dt);
        }

        protected static void Goal(string goal, string count) => Hud.Goal(goal, count);
    }

    /// <summary>An object flung at a marked place on the floor.</summary>
    public class Thrower
    {
        const float Flight = 0.7f, Radius = 0.95f, Damage = 15;

        readonly PlayerController player;
        readonly Transform mark, thing;
        Vector3 hide, from, target;
        float time = -1, tell;

        public Thrower(Room14View room, PlayerController target)
        {
            player = target;
            mark = room.Glow(Vector3.zero, null, new Color(1.6f, 0.1f, 0.05f, 1));
            mark.localRotation = Quaternion.Euler(90, 0, 0);
            mark.localScale = Vector3.one * Radius * 2.6f;
            thing = World.Shape(PrimitiveType.Cube, null, Vector3.zero, new Vector3(0.42f, 0.34f, 0.3f), new Color(0.22f, 0.13f, 0.08f)).transform;
            thing.name = "Thrown drawer";
            Cancel();
        }

        public bool Active => time >= 0;

        /// <param name="start">Where it lies before it rises.</param>
        /// <param name="raised">Where it hangs before it is thrown.</param>
        public void Throw(Vector3 start, Vector3 raised, float warning)
        {
            hide = start;
            from = raised;
            tell = warning;
            time = 0;
            Sfx.Play("SFX-AUX-09_Furniture_Brace_Throw_Telegraph");
            mark.gameObject.SetActive(true);
            thing.gameObject.SetActive(true);
        }

        public void Cancel()
        {
            time = -1;
            mark.gameObject.SetActive(false);
            thing.gameObject.SetActive(false);
        }

        /// <returns>True at the moment it lands.</returns>
        public bool Update(float dt)
        {
            if (!Active) return false;
            time += dt;
            if (time < tell)
            {
                // The mark follows you until the last half second.
                if (time < tell - 0.5f) target = player.transform.position;
                thing.position = Vector3.Lerp(hide, from, time / tell);
            }
            else
            {
                float t = (time - tell) / Flight;
                thing.position = Vector3.Lerp(from, target + Vector3.up * 0.3f, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.4f;
                if (t >= 1)
                {
                    Sfx.Play("SFX-COM-04_Furniture_Impact");
                    if (Vector3.Distance(player.transform.position, target) < Radius) player.TakeHit(Damage);
                    Cancel();
                    return true;
                }
            }
            thing.Rotate(190 * dt, 260 * dt, 0);
            mark.position = target + Vector3.up * 0.03f;
            return false;
        }

        public void Gui()
        {
            if (Active) Hud.Warning(thing.position + Vector3.up * 0.3f, 1 - time / (tell + Flight));
        }
    }

    // ------------------------------------------------------------------ part one

    /// <summary>
    /// The Crawl. Viktor fights on the floor, then climbs to the ceiling, throws things and drops on you.
    /// Salt knocks him down. It ends when the demon has been pulled out and beaten back.
    /// </summary>
    public class CrawlPart : BossPart
    {
        enum Move { Floor, Up, Ceiling, Falling, Drop }

        const float FloorTime = 9, CeilingTime = 7.5f, CeilingY = 2.97f, CrawlSpeed = 1.5f;
        const float DropTell = 1.1f, DropTime = 0.28f, DropRadius = 1.15f, DropDamage = 20;

        Move move;
        float time, until = 7;
        int throws;
        Vector3 from, goal;
        Quaternion fromTurn;
        Transform dropMark;
        bool saidHelp, saidStay, saidSalt, saidGotYou, saidRite, usedWeapons;
        float sinceFreed;

        public CrawlPart(BossScene scene) : base(scene) { }

        public override void Begin()
        {
            if (S.Viktor != null) Object.Destroy(S.Viktor.gameObject);
            S.Viktor = new GameObject("Viktor").AddComponent<EnemyController>();
            S.Viktor.Setup(S.Player);
            S.Viktor.Place(new Vector3(-1.2f, 0, 1.6f));
            S.Viktor.Salted += Knocked;
            S.Room.Shadow(S.Viktor.Host, 0.55f);
            S.Player.SetEnemy(S.Viktor);
            S.Player.Combat = true;
            S.Player.Focus = null;
            S.Player.CameraOffset = new Vector3(0.95f, 2.3f, -3.5f);
            S.Pad.Mode = TouchPad.Layout.Fight;
            Sfx.Music("MUS-BOSS-01_War_Drums", 0.5f);
            World.Say("Break the demon's grip on Viktor. Do not kill him.", 4);

            dropMark = S.Room.Glow(Vector3.zero, null, new Color(1.6f, 0.1f, 0.05f, 1));
            dropMark.localRotation = Quaternion.Euler(90, 0, 0);
            dropMark.localScale = Vector3.one * DropRadius * 2.6f;
            dropMark.gameObject.SetActive(false);
        }

        protected override void Play(float dt)
        {
            EnemyController viktor = S.Viktor;
            EnemyModel e = viktor.Model;
            Talk(e);
            S.Thrower.Update(dt);
            time += dt;

            if (e.State == EnemyState.Destroyed)
            {
                if (!e.HostAlive) { Failed = "VIKTOR IS DEAD"; return; }
                if ((sinceFreed += dt) > 2.4f) Done = true;
                return;
            }

            Transform host = viktor.Host;
            switch (move)
            {
                case Move.Floor:
                    if (e.State != EnemyState.Possessed || viktor.Warning > 0 || time < until) return;
                    if (S.Player.Hooked) return;
                    viktor.Scripted = true;
                    Go(Move.Up);
                    from = host.position;
                    fromTurn = host.rotation;
                    goal = NextPoint();
                    viktor.Animate("Crawl", 2);
                    Sfx.Play("SFX-COM-05_Ceiling_Crawl");
                    break;

                case Move.Up:
                    float up = Mathf.Clamp01(time / 0.7f);
                    host.position = Vector3.Lerp(from, new Vector3(from.x, CeilingY, from.z), up * up);
                    host.rotation = Quaternion.Slerp(fromTurn, Quaternion.LookRotation(Flat(goal - from), Vector3.down), up);
                    if (up < 1) break;
                    Go(Move.Ceiling);
                    throws = 0;
                    S.Player.CameraRoll = 4;
                    World.Say("He is on the ceiling! SALT knocks him down.", 3);
                    break;

                case Move.Ceiling:
                    Vector3 to = Flat(goal - host.position);
                    if (to.magnitude < 0.2f) goal = NextPoint();
                    else
                    {
                        host.position += to.normalized * (CrawlSpeed * dt);
                        host.rotation = Quaternion.Slerp(host.rotation, Quaternion.LookRotation(to, Vector3.down), dt * 5);
                    }
                    viktor.Animate("Crawl", 1.3f);
                    if (!S.Thrower.Active && throws < 2 && time > 0.8f + throws * 2.9f)
                    {
                        throws++;
                        S.Thrower.Throw(new Vector3(host.position.x, 0.3f, host.position.z), host.position + Vector3.down * 0.7f, 1.3f);
                    }
                    if (time < CeilingTime || S.Thrower.Active) break;
                    Go(Move.Drop);
                    from = host.position;
                    fromTurn = host.rotation;
                    dropMark.gameObject.SetActive(true);
                    Sfx.Play("SFX-COR-04_Guest_Lunge_Warning");
                    break;

                case Move.Drop:
                    if (time < DropTell)
                    {
                        if (time < DropTell - 0.45f) goal = World.KeepInside(S.At);
                        host.position = Vector3.MoveTowards(host.position, new Vector3(goal.x, CeilingY, goal.z), 6 * dt);
                        dropMark.position = goal + Vector3.up * 0.03f;
                        from = host.position;
                        break;
                    }
                    float down = Mathf.Clamp01((time - DropTell) / DropTime);
                    host.position = Vector3.Lerp(from, goal, down * down);
                    host.rotation = Quaternion.Slerp(fromTurn, Quaternion.LookRotation(Flat(S.At - goal)), down);
                    if (down < 1) break;
                    Sfx.Play("SFX-COM-04_Furniture_Impact");
                    if (Vector3.Distance(S.At, goal) < DropRadius) S.Player.TakeHit(DropDamage);
                    Land(0.5f);
                    break;

                case Move.Falling:
                    float fall = Mathf.Clamp01(time / 0.4f);
                    host.position = Vector3.Lerp(from, goal, fall * fall);
                    host.rotation = Quaternion.Slerp(fromTurn, Quaternion.LookRotation(Flat(S.At - goal)), fall);
                    if (fall < 1) break;
                    Sfx.Play("SFX-COM-04_Furniture_Impact");
                    viktor.Model.Shock(25);
                    Land(2);
                    World.Say("Knocked down! Hit him now.", 2);
                    break;
            }
        }

        void Talk(EnemyModel e)
        {
            usedWeapons |= S.Pad.Pressed(TouchPad.Button.Salt) || S.Pad.Pressed(TouchPad.Button.Chain);
            if (Once(ref saidStay, Age > 1.5f)) Sfx.Say("Adrian", "Viktor! Stay with me!", "REC-024_Adrian");
            if (Once(ref saidSalt, Age > 22 && !usedWeapons)) Sfx.Say("Father Ilie", "Salt—knock it down! Use the chain when the shadow shows!", "REC-025_Father_Ilie");
            if (Once(ref saidHelp, e.Grip < 65)) Sfx.Say("Viktor", "Help me…", "REC-023_Viktor");
            if (Once(ref saidGotYou, S.Player.Hooked)) Sfx.Say("Adrian", "I’ve got you.", "REC-031_Adrian");
            if (Once(ref saidRite, e.State == EnemyState.DemonOutside)) Sfx.Play("SFX-BOSS-04_Ashmedai_Emerges", 0.8f);
        }

        static bool Once(ref bool done, bool when)
        {
            if (done || !when) return false;
            return done = true;
        }

        /// <summary>A salt shot reached him while he was climbing.</summary>
        void Knocked()
        {
            if (move != Move.Ceiling && move != Move.Drop) return;
            S.Thrower.Cancel();
            dropMark.gameObject.SetActive(false);
            from = S.Viktor.Host.position;
            fromTurn = S.Viktor.Host.rotation;
            goal = World.KeepInside(from);
            Go(Move.Falling);
        }

        void Land(float dazed)
        {
            dropMark.gameObject.SetActive(false);
            S.Viktor.Host.position = World.KeepInside(goal);
            S.Viktor.Scripted = false;
            S.Viktor.Animate("Idle", 1);
            S.Viktor.Stagger(dazed);
            S.Player.CameraRoll = 0;
            Go(Move.Floor);
            until = FloorTime;
        }

        void Go(Move next) { move = next; time = 0; }

        static Vector3 Flat(Vector3 v)
        {
            v.y = 0;
            return v.sqrMagnitude < 0.0001f ? Vector3.forward : v;
        }

        Vector3 NextPoint()
        {
            Vector3 around = S.At + Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward * Random.Range(1.2f, 2.6f);
            return new Vector3(Mathf.Clamp(around.x, -3.6f, 3.4f), CeilingY, Mathf.Clamp(around.z, -2.3f, 2.4f));
        }

        public override void Gui()
        {
            EnemyModel e = S.Viktor.Model;
            Hud.EnemyBars(e, "Viktor");
            if (S.Viktor.Warning > 0) Hud.Warning(S.Viktor.Overhead, S.Viktor.Warning);
            if (move == Move.Drop && time < DropTell) Hud.Warning(goal + Vector3.up * 1.9f, 1 - time / DropTell);
            S.Thrower.Gui();
        }

        public override void End()
        {
            S.Player.CameraRoll = 0;
            S.Thrower.Cancel();
            Object.Destroy(dropMark.gameObject);
        }
    }

    // ------------------------------------------------------------------ part two

    /// <summary>The Mirrors. Seven Viktors stand around you, and only the real one has a shadow. Chain him.</summary>
    public class MirrorPart : BossPart
    {
        class Figure
        {
            public Transform Body;
            public CharacterView View;
            public bool Real;
            public float Angle, Pace, Dash = -1;
            public Vector3 DashFrom, DashTo;
        }

        const int Copies = 6;
        const float Ring = 2.35f, Tell = 1.0f, DashTime = 0.3f, LungeDamage = 12, WrongDamage = 10;
        static readonly Vector3 Centre = new Vector3(0.7f, 0, 0.35f);

        readonly List<Figure> figures = new List<Figure>();
        Figure aim, lunging;
        Transform pointer;
        float nextLunge = 5, nextWhisper = 2, nextStep = 1, caught = -1, shuffle = -1;
        bool saidPip;

        public Transform Real => figures.Find(f => f.Real)?.Body;

        public MirrorPart(BossScene scene) : base(scene) { }

        public override void Begin()
        {
            S.Viktor.gameObject.SetActive(false);
            S.Player.Combat = false;
            S.Player.Focus = null;
            S.Player.CameraOffset = new Vector3(0.6f, 2.05f, -1.7f);
            S.Player.Teleport(Centre, 0);
            S.Pad.Mode = TouchPad.Layout.ChainOnly;
            Sfx.Play("SFX-PUZ-01_Mirror_Crack");
            Sfx.Music("MUS-BOSS-02_Scraping_Strings", 0.4f);
            World.Say("Mirror copies. Which one is real?", 4);

            int real = Random.Range(0, Copies + 1);
            for (int i = 0; i <= Copies; i++)
            {
                var body = new GameObject(i == real ? "Viktor (real)" : "Viktor (copy)").transform;
                var f = new Figure { Body = body, Real = i == real, Angle = i * 360f / (Copies + 1), Pace = Random.Range(0.7f, 1.3f) };
                f.View = CharacterView.Create("Viktor", body, World.ShapeMaterial);
                if (f.View == null) World.Figure("Stand-in", body, new Color(0.6f, 0.12f, 0.15f), Color.grey, Color.black, false, out _);
                figures.Add(f);
                if (f.Real) S.Room.Shadow(body, 0.62f);
            }
            pointer = S.Room.Glow(Vector3.zero, null, new Color(1, 0.8f, 0.3f, 1));
            pointer.localScale = Vector3.one * 0.35f;
        }

        protected override void Play(float dt)
        {
            if (caught >= 0) { Caught(dt); return; }

            if (shuffle >= 0 && (shuffle += dt) > 0.6f) { shuffle = -1; Shuffle(); }
            foreach (Figure f in figures)
            {
                MoveFigure(f, dt);
                // Nobody may stand right in front of the picture.
                Vector3 gap = f.Body.position - S.Camera.transform.position;
                gap.y = 0;
                if (f.View != null) f.View.Show(gap.magnitude > 1.1f);
            }
            Sounds(dt);
            if (!saidPip && Age > 18 && !Sfx.Speaking)
            {
                saidPip = true;
                Sfx.Say("Pip", "One of them has a shadow. Find it!", "REC-027_Pip");
            }

            nextLunge -= dt;
            if (nextLunge <= 0 && lunging == null)
            {
                lunging = figures[Random.Range(0, figures.Count)];
                lunging.Dash = 0;
                if (lunging.View != null) lunging.View.Once("Windup", Tell, true);
                Sfx.Play("SFX-COR-04_Guest_Lunge_Warning", 0.7f);
            }

            aim = Aimed();
            pointer.gameObject.SetActive(aim != null);
            if (aim != null)
            {
                pointer.position = aim.Body.position + Vector3.up * 2.05f;
                pointer.rotation = Quaternion.LookRotation(pointer.position - S.Camera.transform.position);
            }
            if (aim == null || shuffle >= 0 || !S.Pad.Pressed(TouchPad.Button.Chain)) return;

            S.Player.ThrowChain(aim.Body.position, aim.Real ? 2.2f : 0.35f);
            if (aim.Real) { caught = 0; Sfx.Play("SFX-COM-02_Chain_Catch"); return; }

            Shards.Burst(aim.Body.position, 9);
            Sfx.Play("SFX-PUZ-01_Mirror_Crack");
            S.Player.TakeHit(WrongDamage);
            World.Say("Only glass.", 1.5f);
            if (lunging == aim) { lunging = null; nextLunge = 4; }
            figures.Remove(aim);
            Object.Destroy(aim.Body.gameObject);
            if (figures.Count < 4) AddCopy();
            shuffle = 0;
        }

        void AddCopy()
        {
            var body = new GameObject("Viktor (copy)").transform;
            figures.Add(new Figure { Body = body, Angle = Random.Range(0, 360), Pace = 1, View = CharacterView.Create("Viktor", body, World.ShapeMaterial) });
        }

        /// <summary>After a wrong guess they all change places.</summary>
        void Shuffle()
        {
            for (int i = figures.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (figures[i], figures[j]) = (figures[j], figures[i]);
            }
            for (int i = 0; i < figures.Count; i++) figures[i].Angle = i * 360f / figures.Count;
        }

        void MoveFigure(Figure f, float dt)
        {
            bool walking = Mathf.Repeat(Age * 0.5f * f.Pace + f.Angle * 0.01f, 1) > 0.45f;
            if (f.Dash < 0 && walking) f.Angle += 11 * f.Pace * dt;
            Vector3 home = World.KeepInside(Centre + Quaternion.Euler(0, f.Angle, 0) * Vector3.forward * Ring);
            Vector3 look = S.At - f.Body.position;
            look.y = 0;
            if (look.sqrMagnitude > 0.01f) f.Body.rotation = Quaternion.LookRotation(look);

            if (f.Dash < 0)
            {
                f.Body.position = (f.Body.position - home).sqrMagnitude > 16 ? home : Vector3.MoveTowards(f.Body.position, home, 5 * dt);
                if (f.View != null) f.View.Loop(walking ? "Run" : "Idle", 0.7f);
                return;
            }
            f.Dash += dt;
            if (f.Dash < Tell)
            {
                f.DashFrom = f.Body.position;
                if (f.Dash < Tell - 0.25f) f.DashTo = World.KeepInside(S.At);
                return;
            }
            float t = (f.Dash - Tell) / DashTime;
            f.Body.position = Vector3.Lerp(f.DashFrom, f.DashTo, t);
            if (t < 1) return;
            if (f.View != null) f.View.Once("Strike", 0.5f);
            Sfx.Play("SFX-COR-04_Guest_Lunge_Impact", 0.7f);
            if (Vector3.Distance(S.At, f.Body.position) < 1) S.Player.TakeHit(LungeDamage);
            f.Dash = -1;
            lunging = null;
            nextLunge = Random.Range(3.2f, 4.6f);
        }

        void Sounds(float dt)
        {
            if ((nextWhisper -= dt) < 0)
            {
                nextWhisper = Random.Range(4.5f, 7);
                Sfx.Play("REC-026_Viktor_Mirror_Copy", 0.55f);
                Sfx.Play("SFX-BOSS-02_Mirror_Copy_Light_Steps", 0.5f);
            }
            if ((nextStep -= dt) < 0)
            {
                // Only the real one is heavy, and you hear him better when you look at him.
                nextStep = 1.25f;
                Figure real = figures.Find(f => f.Real);
                Vector3 to = (real.Body.position - S.At).normalized;
                Sfx.Play("SFX-BOSS-02_Real_Viktor_Step", Mathf.Lerp(0.15f, 1, Mathf.Clamp01(Vector3.Dot(to, S.Camera.transform.forward))));
            }
        }

        /// <summary>The figure closest to the middle of the picture.</summary>
        Figure Aimed()
        {
            Figure best = null;
            float smallest = 24;
            Vector3 forward = S.Camera.transform.forward;
            forward.y = 0;
            foreach (Figure f in figures)
            {
                Vector3 to = f.Body.position - S.Camera.transform.position;
                to.y = 0;
                float angle = Vector3.Angle(forward, to);
                if (angle >= smallest || Vector3.Dot(f.Body.position - S.At, forward) < 0) continue;
                smallest = angle;
                best = f;
            }
            return best;
        }

        void Caught(float dt)
        {
            float before = caught;
            caught += dt;
            pointer.gameObject.SetActive(false);
            Figure real = figures.Find(f => f.Real);
            if (before == 0)
            {
                S.Pad.Mode = TouchPad.Layout.Hidden;
                Sfx.Say("Adrian", "There.", "REC-028_Adrian");
                if (real.View != null) real.View.Once("Hit", 0.5f);
            }
            if (before < 0.7f && caught >= 0.7f)
            {
                Sfx.Play("SFX-BOSS-03_Synchronized_Mirror_Shatter");
                foreach (Figure f in figures)
                {
                    if (f.Real) continue;
                    Shards.Burst(f.Body.position, 9);
                    f.Body.gameObject.SetActive(false);
                }
                if (real.View != null) { real.View.Loop("Saved"); }
            }
            if (caught > 3) Done = true;
        }

        public override void Gui()
        {
            Goal("Chain the real Viktor", "");
            if (lunging != null && lunging.Dash >= 0 && lunging.Dash < Tell) Hud.Warning(lunging.Body.position + Vector3.up * 2.05f, 1 - lunging.Dash / Tell);
        }

        public override void End()
        {
            foreach (Figure f in figures) if (f.Body != null) Object.Destroy(f.Body.gameObject);
            figures.Clear();
            Object.Destroy(pointer.gameObject);
        }
    }

    // ------------------------------------------------------------------ part three

    /// <summary>
    /// The King. Ashmedai tears halfway out of Viktor. Weapons do nothing. Survive the fire, chain him when he tires,
    /// and follow the three Latin lines with your finger while the chain holds.
    /// </summary>
    public class KingPart : BossPart
    {
        enum Step { Rising, Attack, Open, Line, Recoil, Beaten }

        class Eruption { public Transform Mark, Flame; public Vector3 At; public float Time; public bool Hit; }

        const float OpenTime = 4.5f, EruptTell = 1.15f, EruptRadius = 1.05f, EruptDamage = 20, SlipDamage = 10, ChainReach = 7;
        const float Sunk = 0.75f; // how deep his lower half is hidden
        static readonly Vector3 HostPlace = new Vector3(0.6f, 0, 1.5f), KingPlace = new Vector3(0.6f, 0, 2.15f);
        static readonly string[] Lines = { "Ecce crucem Domini", "fugite partes adversae", "Exorcizo te, immunde spiritus" };

        readonly List<Eruption> fires = new List<Eruption>();
        Step step;
        float time, nextFire;
        int line, firesLeft;
        Transform host, king;
        Light glare;
        CharacterView hostView, kingView;
        LatinLine tracing;
        bool saidHold;

        public LatinLine Tracing => tracing;

        public KingPart(BossScene scene) : base(scene) { }

        public override void Begin()
        {
            S.Viktor.gameObject.SetActive(false);
            host = new GameObject("Viktor (kneeling)").transform;
            host.SetPositionAndRotation(HostPlace, Quaternion.Euler(0, 180, 0));
            hostView = CharacterView.Create("Viktor", host, World.ShapeMaterial);
            if (hostView != null) hostView.Loop("Saved");
            S.Room.Shadow(host, 0.6f);

            king = new GameObject("Ashmedai").transform;
            king.SetPositionAndRotation(KingPlace + Vector3.down * 2.6f, Quaternion.Euler(0, 180, 0));
            kingView = CharacterView.Create("Ashmedai", king, World.ShapeMaterial, 1.6f);
            if (kingView != null) { kingView.Tint(new Color(1.5f, 1.35f, 1.3f)); kingView.Loop("Idle"); }

            glare = new GameObject("King light").AddComponent<Light>();
            glare.type = LightType.Point;
            glare.color = new Color(1, 0.45f, 0.18f);
            glare.range = 4.5f;
            glare.transform.position = KingPlace + new Vector3(-0.9f, 2.3f, -1.5f);

            S.Player.Combat = false;
            S.Player.Focus = host;
            S.Player.CameraOffset = new Vector3(0.9f, 2.35f, -3.6f);
            S.Player.Teleport(new Vector3(0.3f, 0, -1.9f), 0);
            S.Pad.Mode = TouchPad.Layout.ChainOnly;
            Sfx.Music("MUS-BOSS-03_Low_Organ_Growl", 0.5f);
            Sfx.Play("SFX-BOSS-04_Ashmedai_Emerges");
            World.Say("Your weapons cannot hurt him now. Only the chain and the words.", 4.5f);
            Go(Step.Rising);
        }

        void Go(Step next) { step = next; time = 0; }

        protected override void Play(float dt)
        {
            time += dt;
            glare.intensity = 3.5f + 1.5f * Mathf.PerlinNoise(Age * 6, 3);
            UpdateFires(dt);
            switch (step)
            {
                case Step.Rising:
                    king.position = KingPlace + Vector3.down * Mathf.Lerp(2.6f, Sunk, Mathf.SmoothStep(0, 1, time / 2.2f));
                    if (time > 3) StartAttack();
                    break;

                case Step.Attack:
                    nextFire -= dt;
                    if (firesLeft > 0 && nextFire <= 0)
                    {
                        firesLeft--;
                        nextFire = 1.25f - line * 0.15f;
                        Erupt(World.KeepInside(S.At));
                        if (line > 0) Erupt(World.KeepInside(S.At + Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward * 1.9f));
                        if (kingView != null) kingView.Once("Windup", EruptTell);
                        Sfx.Play("SFX-COR-04_Guest_Lunge_Warning", 0.8f);
                    }
                    if (firesLeft > 0 || fires.Count > 0) break;
                    Go(Step.Open);
                    if (kingView != null) kingView.Loop("Exposed", 0.6f);
                    World.Say("He is tired. Throw the CHAIN!", OpenTime);
                    break;

                case Step.Open:
                    if (S.Pad.Pressed(TouchPad.Button.Chain))
                    {
                        if (Vector3.Distance(S.At, HostPlace) > ChainReach) { World.Say("Too far for the chain"); break; }
                        StartLine();
                    }
                    else if (time > OpenTime) StartAttack();
                    break;

                case Step.Line:
                    S.Player.HoldChain(king.position + Vector3.up * 2.0f);
                    king.position = KingPlace + Vector3.down * Sunk + Vector3.right * Mathf.Sin(Age * 19) * 0.03f;
                    tracing.Update(dt);
                    if (!saidHold && time > 4 && !tracing.Started)
                    {
                        saidHold = true;
                        Sfx.Say("Father Ilie", "Hold the chain. Trace the lines with the pulse.", "REC-032_Father_Ilie");
                    }
                    if (tracing.Result == 0) break;
                    EndLine(tracing.Result > 0);
                    break;

                case Step.Recoil:
                    if (time > 1.2f) { if (line >= Lines.Length) { Go(Step.Beaten); Sfx.Music(null); } else StartAttack(); }
                    break;

                case Step.Beaten:
                    if (time > 1.5f) Done = true;
                    break;
            }
        }

        void StartAttack()
        {
            S.Player.Locked = false;
            S.Pad.Mode = TouchPad.Layout.ChainOnly;
            if (kingView != null) kingView.Loop("Idle");
            firesLeft = 3 + line;
            nextFire = 0.6f;
            Go(Step.Attack);
        }

        void StartLine()
        {
            Go(Step.Line);
            S.Player.Locked = true;
            S.Pad.Mode = TouchPad.Layout.Hidden;
            S.Player.ThrowChain(king.position + Vector3.up * 2.0f, 0.4f);
            Sfx.Play("SFX-COM-02_Chain_Catch");
            Sfx.Ambience("SFX-BOSS-05_Chain_Tension_Loop", 0.7f);
            if (line == 0) Sfx.Music("MUS-RITE-01_Wordless_Choir", 0.45f);
            tracing = new LatinLine(Lines[line], line);
        }

        void EndLine(bool good)
        {
            tracing = null;
            S.Player.ReleaseChain();
            S.Player.Locked = false;
            S.Pad.Mode = TouchPad.Layout.Hidden;
            Sfx.Ambience("SFX-AMB-05_Room14_Burning", 0.8f);
            if (!good)
            {
                Sfx.Play("SFX-AUX-08_Chain_Slack");
                S.Player.TakeHit(SlipDamage);
                World.Say("The chain slipped.", 2);
                StartAttack();
                return;
            }
            Sfx.Play("SFX-AUX-10_Chain_Release_Recoil");
            Sfx.Say("Adrian", Lines[line] + "!");
            line++;
            if (kingView != null)
            {
                kingView.Once("Hit", 1);
                kingView.Loop("Idle");
                kingView.Tint(Color.Lerp(new Color(1.5f, 1.35f, 1.3f), new Color(0.6f, 0.55f, 0.6f), line / 3f));
            }
            king.localScale = Vector3.one * (1 - 0.06f * line);
            Go(Step.Recoil);
        }

        void Erupt(Vector3 at)
        {
            var f = new Eruption { At = at, Mark = S.Room.Glow(at + Vector3.up * 0.03f, null, new Color(1.6f, 0.15f, 0.05f, 1)) };
            f.Mark.localRotation = Quaternion.Euler(90, 0, 0);
            f.Mark.localScale = Vector3.one * EruptRadius * 2.6f;
            fires.Add(f);
        }

        void UpdateFires(float dt)
        {
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                Eruption f = fires[i];
                f.Time += dt;
                if (f.Time < EruptTell) continue;
                if (!f.Hit)
                {
                    f.Hit = true;
                    f.Mark.gameObject.SetActive(false);
                    f.Flame = S.Room.Flame(f.At);
                    Sfx.Play("SFX-COM-04_Furniture_Impact", 0.7f);
                    if (Vector3.Distance(S.At, f.At) < EruptRadius) S.Player.TakeHit(EruptDamage);
                }
                float t = (f.Time - EruptTell) / 0.7f;
                float h = 2.6f * Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                Vector3 look = f.At - S.Camera.transform.position;
                look.y = 0;
                f.Flame.rotation = Quaternion.LookRotation(look);
                f.Flame.localScale = new Vector3(1.7f, Mathf.Max(0.01f, h), 1);
                f.Flame.position = f.At + Vector3.up * h * 0.48f;
                if (t < 1) continue;
                Object.Destroy(f.Mark.gameObject);
                Object.Destroy(f.Flame.gameObject);
                fires.RemoveAt(i);
            }
        }

        public bool ChainReady => step == Step.Open;

        public override void Gui()
        {
            if (tracing != null) { tracing.Gui(); return; }
            Goal("Bind the King", $"Latin lines  {line} / 3");
            foreach (Eruption f in fires)
                if (f.Time < EruptTell) Hud.Warning(f.At + Vector3.up * 0.4f, 1 - f.Time / EruptTell);
        }

        public override void End()
        {
            S.Player.ReleaseChain();
            S.Player.Locked = false;
            S.Player.Focus = null;
            foreach (Eruption f in fires)
            {
                Object.Destroy(f.Mark.gameObject);
                if (f.Flame != null) Object.Destroy(f.Flame.gameObject);
            }
            fires.Clear();
            if (host != null) Object.Destroy(host.gameObject);
            if (king != null) Object.Destroy(king.gameObject);
            if (glare != null) Object.Destroy(glare.gameObject);
            Sfx.Ambience("SFX-AMB-05_Room14_Burning", 0.8f);
        }
    }

    /// <summary>A line of Latin. Keep your finger on the light as it moves along the words.</summary>
    public class LatinLine
    {
        const float Time4Line = 4.6f, Forgiveness = 1.0f, StartLimit = 9;

        readonly string words;
        readonly int shape;
        float at, off, waited, beat;

        /// <summary>1 when it is done, -1 when the chain slipped, 0 while it goes on.</summary>
        public int Result { get; private set; }
        public bool Started { get; private set; }

        public LatinLine(string text, int number) { words = text; shape = number; }

        static float H => Screen.height;
        static float Reach => Screen.height * 0.10f;

        public Vector2 Point(float t)
        {
            float wave = shape == 0 ? Mathf.Sin(t * Mathf.PI) * -0.10f
                : shape == 1 ? Mathf.Sin(t * Mathf.PI * 2) * 0.10f
                : Mathf.Sin(t * Mathf.PI * 3) * 0.10f;
            return new Vector2(Screen.width * (0.18f + 0.64f * t), H * (0.66f + wave));
        }

        /// <summary>Where the light is now. The self-test uses it too.</summary>
        public Vector2 Light => Point(at);

        public void Update(float dt)
        {
            bool on = Finger.Held && (Finger.Position - Point(at)).magnitude < Reach;
            if (!Started)
            {
                if (on) { Started = true; Sfx.Play("SFX-BOSS-06_Trace_Mark_01", 0.7f); }
                else if ((waited += dt) > StartLimit) Result = -1;
                return;
            }
            // It moves with a pulse, like a heartbeat.
            at = Mathf.Min(1, at + dt / Time4Line * (1 + 0.45f * Mathf.Sin(beat)));
            beat += dt * 7;
            off = on ? Mathf.Max(0, off - dt * 0.3f) : off + dt;
            if (off > Forgiveness) Result = -1;
            else if (at >= 1) { Result = 1; Sfx.Play("SFX-BOSS-06_Trace_Mark_06"); }
        }

        public void Gui()
        {
            Hud.Fill(new Rect(0, H * 0.46f, Screen.width, H * 0.40f), new Color(0, 0, 0, 0.55f));
            int lit = Mathf.RoundToInt(words.Length * at);
            GUI.Label(new Rect(0, H * 0.465f, Screen.width, H * 0.09f),
                $"<color=#ffc45a>{words.Substring(0, lit)}</color><color=#8d8478>{words.Substring(lit)}</color>", Hud.Text(0.055f, TextAnchor.MiddleCenter, FontStyle.Bold));
            const int parts = 44;
            for (int i = 0; i < parts; i++)
            {
                float a = i / (float)parts;
                Hud.Stroke(Point(a), Point(a + 1f / parts), H * (a < at ? 0.016f : 0.007f), a < at ? Hud.Amber : new Color(0.6f, 0.56f, 0.5f));
            }
            float size = H * (0.075f + 0.02f * Mathf.Sin(beat));
            Hud.Dot(Point(at), size * 1.9f, new Color(1, 0.6f, 0.2f, 0.35f));
            Hud.Dot(Point(at), size, off > 0.05f ? new Color(1, 0.25f, 0.15f) : Color.white);
            if (!Started) GUI.Label(new Rect(0, H * 0.79f, Screen.width, H * 0.06f), "Hold your finger on the light and follow it", Hud.Text(0.032f, TextAnchor.MiddleCenter));
            else Hud.Bar(Screen.width * 0.35f, H * 0.80f, Screen.width * 0.3f, H * 0.028f, 1 - off / Forgiveness, new Color(0.7f, 0.55f, 0.25f), "");
        }
    }

    // ------------------------------------------------------------------ the final rite

    /// <summary>Draw the six letters of the name, right to left.</summary>
    public class NamePart : BossPart
    {
        // Each letter as pen strokes, inside a square: x to the right, y down.
        static readonly Vector2[][][] Letters =
        {
            Alef(),
            new[] { P(.12f,.12f, .18f,.55f, .30f,.88f, .70f,.88f, .84f,.55f, .88f,.12f), P(.50f,.12f, .47f,.45f, .32f,.70f) },            // shin
            new[] { P(.12f,.90f, .28f,.42f, .14f,.12f), P(.28f,.42f, .45f,.15f, .70f,.15f, .85f,.40f, .85f,.88f, .46f,.88f) },            // mem
            new[] { P(.14f,.18f, .86f,.18f), P(.72f,.18f, .72f,.90f) },                                                                // dalet
            Alef(),
            new[] { P(.40f,.20f, .60f,.22f, .58f,.52f) },                                                                               // yod
        };
        static Vector2[][] Alef() => new[] { P(.15f,.10f, .85f,.90f), P(.80f,.10f, .78f,.30f, .58f,.52f), P(.38f,.38f, .20f,.60f, .18f,.90f) };

        static Vector2[] P(params float[] n)
        {
            var v = new Vector2[n.Length / 2];
            for (int i = 0; i < v.Length; i++) v[i] = new Vector2(n[2 * i], n[2 * i + 1]);
            return v;
        }

        const float Near = 0.13f, Needed = 0.86f, Stray = 0.19f;

        readonly Texture2D[] bowl = { Resources.Load<Texture2D>("Room14/UiBowlHeart"), Resources.Load<Texture2D>("Room14/UiBowlRing"), Resources.Load<Texture2D>("Room14/UiBowlRim") };
        readonly List<List<Vector2>> drawn = new List<List<Vector2>>();
        readonly List<Vector2> wanted = new List<Vector2>();
        bool[] covered;
        int letter;
        float flash, wrong, done;
        bool saidRite;

        public NamePart(BossScene scene) : base(scene) { }

        static float H => Screen.height;
        static Rect Board => new Rect(Screen.width * 0.5f - H * 0.33f, H * 0.19f, H * 0.66f, H * 0.66f);

        /// <summary>The strokes of the letter that has to be drawn now, in screen positions. Used by the self-test.</summary>
        public Vector2[][] Strokes()
        {
            if (letter >= Letters.Length) return null;
            var all = new Vector2[Letters[letter].Length][];
            for (int i = 0; i < all.Length; i++) all[i] = System.Array.ConvertAll(Letters[letter][i], ToScreen);
            return all;
        }

        static Vector2 ToScreen(Vector2 p) => new Vector2(Board.x + Board.width * p.x, Board.y + Board.height * p.y);

        public override void Begin()
        {
            S.Viktor.gameObject.SetActive(false);
            S.Player.Locked = true;
            S.Pad.Mode = TouchPad.Layout.Hidden;
            Sfx.Music("MUS-RITE-01_Wordless_Choir", 0.5f);
            NextLetter(0);
        }

        void NextLetter(int number)
        {
            letter = number;
            drawn.Clear();
            wanted.Clear();
            if (number >= Letters.Length) return;
            foreach (Vector2[] stroke in Letters[number])
                for (int i = 0; i + 1 < stroke.Length; i++)
                    for (float t = 0; t <= 1; t += 0.12f) wanted.Add(Vector2.Lerp(stroke[i], stroke[i + 1], t));
            covered = new bool[wanted.Count];
        }

        protected override void Play(float dt)
        {
            flash -= dt;
            wrong -= dt;
            if (!saidRite && Age > 0.5f)
            {
                saidRite = true;
                Sfx.Say("Adrian", "Exorcizo te, immunde spiritus!");
            }
            if (letter >= Letters.Length)
            {
                if ((done += dt) > 0.8f) Done = true;
                return;
            }

            Rect b = Board;
            var p = new Vector2((Finger.Position.x - b.x) / b.width, (Finger.Position.y - b.y) / b.height);
            if (Finger.Down && p.x > -0.15f && p.x < 1.15f && p.y > -0.15f && p.y < 1.15f) drawn.Add(new List<Vector2>());
            if (drawn.Count == 0) return;
            List<Vector2> stroke = drawn[drawn.Count - 1];
            if (Finger.Held && (stroke.Count == 0 || (stroke[stroke.Count - 1] - p).magnitude > 0.012f))
            {
                // Fill in between, so that a fast finger does not leave gaps.
                Vector2 last = stroke.Count == 0 ? p : stroke[stroke.Count - 1];
                int steps = Mathf.Clamp(Mathf.CeilToInt((p - last).magnitude / 0.05f), 1, 30);
                for (int s = 1; s <= steps; s++) stroke.Add(Vector2.Lerp(last, p, s / (float)steps));
                for (int i = 0; i < wanted.Count; i++)
                    for (int s = Mathf.Max(0, stroke.Count - steps); s < stroke.Count; s++)
                        covered[i] |= (wanted[i] - stroke[s]).magnitude < Near;
            }
            if (Finger.Up) Judge();
        }

        void Judge()
        {
            int total = 0, astray = 0, hit = 0;
            foreach (List<Vector2> stroke in drawn)
                foreach (Vector2 p in stroke)
                {
                    total++;
                    float nearest = float.MaxValue;
                    foreach (Vector2 w in wanted) nearest = Mathf.Min(nearest, (w - p).magnitude);
                    if (nearest > Stray) astray++;
                }
            foreach (bool c in covered) if (c) hit++;
            if (total < 3) { drawn.Clear(); return; }

            if (astray > total * 0.3f)
            {
                // Earlier letters are never lost.
                wrong = 0.9f;
                NextLetter(letter);
                Sfx.Play("SFX-AUX-06_Trace_Near_Miss");
                if (S.Player.Model.Health > 12) S.Player.TakeHit(6);
                return;
            }
            if (hit < wanted.Count * Needed) return; // more strokes to come
            flash = 0.6f;
            Sfx.Play("SFX-BOSS-06_Trace_Mark_0" + (letter + 1));
            NextLetter(letter + 1);
        }

        public override void Gui()
        {
            float h = H;
            Hud.Fill(new Rect(0, 0, Screen.width, h), new Color(0.03f, 0.01f, 0.01f, 0.72f));
            Rect b = Board;
            Color old = GUI.color;
            float lit = letter / 6f;
            for (int i = 2; i >= 0; i--)
            {
                bool on = lit > i / 3f;
                GUI.color = on ? new Color(1, 0.75f, 0.45f, 0.75f) : new Color(0.55f, 0.5f, 0.5f, 0.55f);
                Hud.Picture(bowl[i], b.center, h * 0.86f, 0);
            }
            GUI.color = old;
            Hud.Fill(new Rect(b.x - h * 0.02f, b.y - h * 0.02f, b.width + h * 0.04f, b.height + h * 0.04f), new Color(0, 0, 0, 0.45f));

            GUI.Label(new Rect(0, h * 0.02f, Screen.width, h * 0.07f), wrong > 0 ? "Not like that. Follow the letter." : "TRACE ASHMEDAI’S NAME", Hud.Text(0.045f, TextAnchor.MiddleCenter, FontStyle.Bold));
            for (int i = 0; i < 6; i++) // right to left
            {
                Vector2 c = new Vector2(Screen.width * 0.5f + (2.5f - i) * h * 0.075f, h * 0.125f);
                DrawLetter(i, new Rect(c.x - h * 0.027f, c.y - h * 0.027f, h * 0.054f, h * 0.054f), h * 0.006f, i < letter ? Hud.Amber : new Color(0.45f, 0.42f, 0.4f));
            }
            if (letter >= 6) return;
            DrawLetter(letter, b, h * 0.060f, wrong > 0 ? new Color(0.55f, 0.12f, 0.10f) : new Color(0.36f, 0.32f, 0.28f));
            Vector2 start = ToScreen(Letters[letter][0][0]);
            if (drawn.Count == 0) Hud.Dot(start, h * (0.05f + 0.012f * Mathf.Sin(Age * 6)), Color.white);
            foreach (List<Vector2> stroke in drawn)
                for (int i = 1; i < stroke.Count; i += 1)
                    Hud.Stroke(ToScreen(stroke[i - 1]), ToScreen(stroke[i]), h * 0.022f, Hud.Amber);
            if (flash > 0) Hud.Fill(new Rect(0, 0, Screen.width, h), new Color(1, 0.7f, 0.3f, flash * 0.35f));
        }

        static void DrawLetter(int number, Rect box, float width, Color colour)
        {
            foreach (Vector2[] stroke in Letters[number])
                for (int i = 0; i + 1 < stroke.Length; i++)
                {
                    Vector2 a = new Vector2(box.x + box.width * stroke[i].x, box.y + box.height * stroke[i].y);
                    Vector2 c = new Vector2(box.x + box.width * stroke[i + 1].x, box.y + box.height * stroke[i + 1].y);
                    Hud.Stroke(a, c, width, colour);
                }
        }

        public override void End() => S.Player.Locked = false;
    }

    /// <summary>Glass flying apart.</summary>
    public class Shards : MonoBehaviour
    {
        Vector3 speed, spin;
        float age;

        public static void Burst(Vector3 at, int count)
        {
            for (int i = 0; i < count; i++)
            {
                GameObject g = World.Shape(PrimitiveType.Cube, null, at + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0.2f, 1.7f), Random.Range(-0.2f, 0.2f)),
                    new Vector3(Random.Range(0.06f, 0.22f), Random.Range(0.10f, 0.34f), 0.012f), new Color(0.62f, 0.72f, 0.78f));
                g.transform.rotation = Random.rotation;
                var s = g.AddComponent<Shards>();
                s.speed = Random.insideUnitSphere * 2.6f + Vector3.up * 1.4f;
                s.spin = Random.insideUnitSphere * 500;
            }
        }

        void Update()
        {
            age += Time.deltaTime;
            speed += Vector3.down * (9 * Time.deltaTime);
            transform.position += speed * Time.deltaTime;
            transform.Rotate(spin * Time.deltaTime);
            if (transform.position.y < 0.02f) { speed = Vector3.zero; spin = Vector3.zero; }
            if (age > 1.6f) Destroy(gameObject);
        }
    }
}

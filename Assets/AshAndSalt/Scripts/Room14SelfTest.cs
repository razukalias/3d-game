#if UNITY_EDITOR
using System.Collections;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace AshAndSalt
{
    /// <summary>
    /// Plays the whole mission by itself and saves pictures and a report in Logs/SelfTest.
    /// Start it from the menu: Ash and Salt > Run Self Test. It is not part of the finished game.
    /// </summary>
    public partial class Room14Mission
    {
        public const string TestKey = "AshAndSalt.SelfTest", PartKey = "AshAndSalt.StartPart";
        const string Folder = "Logs/SelfTest";
        int shots;

        void Start()
        {
            int startPart = SessionState.GetInt(PartKey, -1);
            SessionState.EraseInt(PartKey);
            if (startPart >= 0) { StartCoroutine(JumpTo(startPart)); return; }
            if (!SessionState.GetBool(TestKey, false)) return;
            SessionState.EraseBool(TestKey);
            if (Directory.Exists(Folder)) Directory.Delete(Folder, true);
            Directory.CreateDirectory(Folder);
            Application.logMessageReceived += Report;
            StartCoroutine(Test());
        }

        void OnDestroy()
        {
            Application.logMessageReceived -= Report;
            Finger.Pretend = null;
            TouchPad.PretendMove = Vector2.zero;
            TouchPad.PretendPress = null;
        }

        void Report(string text, string trace, LogType type)
        {
            if (type != LogType.Log) Note(type + ": " + text + "\n" + trace);
        }

        void Note(string text) => File.AppendAllText(Folder + "/report.txt", $"{Time.time,7:0.0}  {stage}/{partNumber}  hp {player.Model.Health:0}  {text}\n");

        IEnumerator JumpTo(int number)
        {
            yield return null;
            Skip();
            StartPart(number);
        }

        void Skip()
        {
            fade = fadeTarget = 0;
            room.HideDoor();
            room.SetFire(true);
            room.ShowBowl(new Vector3(-2.3f, 0.787f, -1.96f));
            chains.SetActive(false);
            Sfx.Ambience("SFX-AMB-05_Room14_Burning", 0.8f);
        }

        IEnumerator Shot(string name)
        {
            shots++;
            ScreenCapture.CaptureScreenshot($"{Folder}/{shots:00}_{name}.png");
            Note("picture " + name);
            yield return null;
            yield return null;
        }

        IEnumerator WaitFor(System.Func<bool> ready, float limit, string what)
        {
            float end = Time.time + limit;
            while (!ready() && Time.time < end) { player.Model.Heal(100); yield return null; }
            Note(ready() ? "ok      " + what : "FAILED  " + what);
        }

        IEnumerator Turn(Vector2 centre, float radius, float degrees)
        {
            float start = -90;
            for (float t = 0; t < 1; t += Time.deltaTime / Mathf.Max(0.6f, Mathf.Abs(degrees) / 200))
            {
                float a = (start + degrees * t) * Mathf.Deg2Rad;
                Finger.Pretend = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius;
                yield return null;
            }
            float b = (start + degrees) * Mathf.Deg2Rad;
            Finger.Pretend = centre + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius;
            yield return null;
            Finger.Pretend = null;
            yield return null;
            yield return null;
        }

        IEnumerator Tap(Vector2 at)
        {
            Finger.Pretend = at;
            yield return null;
            yield return null;
            Finger.Pretend = null;
            yield return new WaitForSeconds(0.3f);
        }

        IEnumerator WalkTo(Vector3 target, float limit = 8)
        {
            float end = Time.time + limit;
            while (Time.time < end)
            {
                Vector3 to = target - player.transform.position;
                to.y = 0;
                if (to.magnitude < 0.25f) break;
                Vector3 local = Quaternion.Euler(0, -player.Yaw, 0) * to.normalized;
                TouchPad.PretendMove = new Vector2(local.x, local.z);
                yield return null;
            }
            TouchPad.PretendMove = Vector2.zero;
            Note($"walked to {player.transform.position:0.0} (wanted {target:0.0})");
            yield return null;
        }

        IEnumerator Use(Puzzle expected, string name)
        {
            yield return null;
            TouchPad.PretendPress = TouchPad.Button.Use;
            yield return null;
            yield return null;
            Note(open == expected ? "ok      opened " + name : "FAILED  to open " + name);
            yield return new WaitForSeconds(0.4f);
            yield return Shot(name);
        }

        static Vector2 OnScreen(Camera c, Vector3 world)
        {
            Vector3 p = c.WorldToScreenPoint(world);
            return new Vector2(p.x, Screen.height - p.y);
        }

        IEnumerator Test()
        {
            Note($"screen {Screen.width} x {Screen.height}");
            yield return new WaitForSeconds(2.2f);
            yield return Shot("door");
            yield return WaitFor(() => stage == Stage.Search, 12, "the search starts");
            throwTimer = 9999;
            yield return new WaitForSeconds(0.5f);
            yield return Shot("room");

            player.Yaw = -60;
            yield return WalkTo(new Vector3(-1.9f, 0, 1.2f));
            yield return new WaitForSeconds(0.4f);
            yield return Shot("viktor_on_the_bed");

            throwTimer = 0;
            yield return new WaitForSeconds(1.0f);
            yield return Shot("viktor_throws");
            yield return new WaitForSeconds(2);

            player.Yaw = -90;
            yield return WalkTo(new Vector3(-3.6f, 0, -1.0f));
            yield return WalkTo(new Vector3(-4.3f, 0, -1.9f));
            yield return WalkTo(new Vector3(-6.0f, 0, -1.9f));
            yield return new WaitForSeconds(0.6f);
            yield return Shot("bathroom");
            player.Yaw = 0;
            yield return WalkTo(new Vector3(-6.0f, 0, -1.0f));
            yield return Use(mirror, "mirror");
            yield return Tap(new Vector2(Screen.safeArea.x + Screen.height * 0.1f, Screen.height * 0.09f));
            Note(open == null ? "ok      BACK closes it" : "FAILED  BACK");

            yield return WalkTo(new Vector3(-6.3f, 0, -2.9f));
            yield return Use(tiles, "tiles");
            yield return Tap(OnScreen(cam, new Vector3(-6.05f, 1.35f, -3.5f)));
            Note(!tiles.Solved ? "ok      a wrong tile stays shut" : "FAILED  wrong tile opened");
            yield return Tap(OnScreen(cam, new Vector3(-6.65f, 1.35f, -3.5f)));
            yield return WaitFor(() => tiles.Solved && pieces == 1, 2, "tile puzzle");

            yield return WalkTo(new Vector3(-6.7f, 0, -1.5f));
            yield return Use(taps, "taps");
            float r = Screen.height * 0.15f;
            yield return Turn(Taps.Centre(0), r, 90);
            yield return Turn(Taps.Centre(1), r, 168);
            yield return WaitFor(() => taps.Solved && pieces == 2, 3, "taps puzzle");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("after_taps");

            player.Yaw = 90;
            yield return WalkTo(new Vector3(-6.0f, 0, -1.9f));
            yield return WalkTo(new Vector3(-4.3f, 0, -1.9f));
            yield return WalkTo(new Vector3(-3.4f, 0, -0.8f));
            yield return WalkTo(new Vector3(1.5f, 0, 2.2f));
            yield return WalkTo(new Vector3(3.5f, 0, 2.8f));
            yield return Shot("radio_corner");
            yield return Use(radio, "radio");
            yield return Turn(RadioDial.Centre, Screen.height * 0.14f, 436);
            yield return WaitFor(() => radio.Solved && pieces == 3, 4, "radio puzzle");

            player.Yaw = 200;
            yield return WalkTo(new Vector3(0.5f, 0, 0));
            yield return WalkTo(new Vector3(-2.3f, 0, -1.1f));
            yield return Use(bowl, "bowl");
            yield return Tap(BowlTable.Shelf(0)); // the rim cannot go first
            yield return Tap(BowlTable.Shelf(1));
            yield return Tap(BowlTable.Shelf(2));
            yield return Shot("bowl_ring");
            yield return Turn(BowlTable.Centre, Screen.height * 0.3f, -137);
            yield return Tap(BowlTable.Shelf(0));
            yield return Turn(BowlTable.Centre, Screen.height * 0.3f, -251);
            yield return new WaitForSeconds(0.4f);
            yield return Shot("bowl_done");
            yield return WaitFor(() => bowl.Solved, 4, "bowl puzzle");
            yield return new WaitForSeconds(3.2f);
            yield return Shot("room_burns");
            yield return WaitFor(() => stage == Stage.Fight, 8, "the fight starts");

            if (stage != Stage.Fight) { Skip(); StartPart(0); }
            yield return TestCrawl();
            yield return TestMirrors();
            yield return TestKing();
            yield return TestName();

            yield return WaitFor(() => stage == Stage.Ending, 12, "the bowl is sealed");
            yield return new WaitForSeconds(2);
            yield return Shot("viktor_saved");
            yield return WaitFor(() => stage == Stage.Over, 25, "the end");
            yield return new WaitForSeconds(0.5f);
            yield return Shot("end");
            Note("FINISHED");
        }

        IEnumerator TestCrawl()
        {
            yield return new WaitForSeconds(1);
            yield return Shot("fight");
            bool ceiling = false, demon = false;
            float end = Time.time + 100, next = 0;
            while (partNumber == 0 && stage == Stage.Fight && Time.time < end)
            {
                player.Model.Heal(100);
                EnemyModel e = viktor.Model;
                float d = Vector3.Distance(player.transform.position, viktor.Position);
                if (viktor.Scripted && !ceiling && viktor.Host.position.y > 2.9f)
                {
                    ceiling = true;
                    yield return new WaitForSeconds(1.9f);
                    yield return Shot("on_the_ceiling");
                }
                if (e.State == EnemyState.DemonOutside && !demon)
                {
                    demon = true;
                    yield return new WaitForSeconds(0.7f);
                    yield return Shot("demon_outside");
                }
                Vector3 to = viktor.Position - player.transform.position;
                to.y = 0;
                Vector3 local = Quaternion.Euler(0, -player.Yaw, 0) * to.normalized;
                TouchPad.PretendMove = !viktor.Scripted && d > 1.5f ? new Vector2(local.x, local.z) : Vector2.zero;
                if (Time.time > next)
                {
                    next = Time.time + 0.55f;
                    if (e.State == EnemyState.Exposed) TouchPad.PretendPress = TouchPad.Button.Chain;
                    else if (ceiling && viktor.Scripted || e.State == EnemyState.DemonOutside && player.Model.Shells > 0) TouchPad.PretendPress = TouchPad.Button.Salt;
                    else if (ceiling && d < 2) TouchPad.PretendPress = TouchPad.Button.Attack;
                }
                yield return null;
            }
            TouchPad.PretendMove = Vector2.zero;
            Note(partNumber == 1 ? "ok      part one, the crawl" : "FAILED  part one, the crawl");
            if (partNumber == 0) StartPart(1);
        }

        IEnumerator TestMirrors()
        {
            yield return new WaitForSeconds(1.5f);
            yield return Shot("mirrors");
            var p = part as MirrorPart;
            float end = Time.time + 40;
            bool thrown = false;
            while (part == p && Time.time < end)
            {
                player.Model.Heal(100);
                if (!thrown && p.Real != null)
                {
                    Vector3 to = p.Real.position - player.transform.position;
                    player.Yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    yield return new WaitForSeconds(0.5f);
                    yield return Shot("the_real_one");
                    TouchPad.PretendPress = TouchPad.Button.Chain;
                    yield return new WaitForSeconds(0.85f);
                    yield return Shot("glass_breaks");
                    thrown = true;
                }
                yield return null;
            }
            Note(partNumber == 2 ? "ok      part two, the mirrors" : "FAILED  part two, the mirrors");
            if (partNumber == 1) StartPart(2);
        }

        IEnumerator TestKing()
        {
            var p = part as KingPart;
            yield return new WaitForSeconds(2.8f);
            yield return Shot("the_king");
            float end = Time.time + 120;
            bool fire = false, line = false;
            while (part == p && Time.time < end)
            {
                player.Model.Heal(100);
                if (!fire && p.ChainReady) { fire = true; yield return Shot("king_is_tired"); }
                if (p.ChainReady) TouchPad.PretendPress = TouchPad.Button.Chain;
                Finger.Pretend = p.Tracing != null ? p.Tracing.Light : (Vector2?)null;
                if (!line && p.Tracing != null && p.Tracing.Started)
                {
                    line = true;
                    for (float t = 0; t < 2 && p.Tracing != null; t += Time.deltaTime) { Finger.Pretend = p.Tracing.Light; yield return null; }
                    ScreenCapture.CaptureScreenshot($"{Folder}/{++shots:00}_latin_line.png");
                }
                yield return null;
            }
            Finger.Pretend = null;
            Note(partNumber == 3 ? "ok      part three, the king" : "FAILED  part three, the king");
            if (partNumber == 2) StartPart(3);
        }

        IEnumerator TestName()
        {
            var p = part as NamePart;
            yield return new WaitForSeconds(0.8f);
            yield return Shot("the_name");
            for (int letter = 0; letter < 6; letter++)
            {
                Vector2[][] strokes = p.Strokes();
                if (strokes == null) break;
                foreach (Vector2[] s in strokes)
                {
                    for (int i = 0; i + 1 < s.Length; i++)
                        for (float t = 0; t <= 1; t += 0.1f) { Finger.Pretend = Vector2.Lerp(s[i], s[i + 1], t); yield return null; }
                    if (letter == 2 && s == strokes[1]) yield return Shot("drawing_a_letter");
                    Finger.Pretend = null;
                    yield return null;
                    yield return null;
                }
                yield return new WaitForSeconds(0.3f);
            }
            yield return WaitFor(() => stage != Stage.Fight, 4, "the name is drawn");
        }
    }
}
#endif

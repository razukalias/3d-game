using UnityEditor;
using UnityEditor.SceneManagement;

namespace AshAndSalt.EditorTools
{
    /// <summary>Adds "Ash and Salt" to Unity's menu bar, to open a scene and start it in one step.</summary>
    public static class PlayMenu
    {
        [MenuItem("Ash and Salt/Play Mission 1", priority = 1)]
        static void Mission() => Play("Room14");

        [MenuItem("Ash and Salt/Skip to Boss 1 - The Crawl", priority = 20)]
        static void Crawl() => PlayPart(0);

        [MenuItem("Ash and Salt/Skip to Boss 2 - The Mirrors", priority = 21)]
        static void Mirrors() => PlayPart(1);

        [MenuItem("Ash and Salt/Skip to Boss 3 - The King", priority = 22)]
        static void King() => PlayPart(2);

        [MenuItem("Ash and Salt/Skip to Drawing the Name", priority = 23)]
        static void Name() => PlayPart(3);

        [MenuItem("Ash and Salt/Play Training Arena", priority = 40)]
        static void Training() => Play("Greybox");

        [MenuItem("Ash and Salt/Run Self Test", priority = 41)]
        static void Test()
        {
            SessionState.SetBool(Room14Mission.TestKey, true);
            Play("Room14");
        }

        [MenuItem("Ash and Salt/Stop", priority = 60)]
        static void Stop() => EditorApplication.ExitPlaymode();

        static void PlayPart(int number)
        {
            SessionState.SetInt(Room14Mission.PartKey, number);
            Play("Room14");
        }

        static void Play(string scene)
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene($"Assets/AshAndSalt/Scenes/{scene}.unity");
            EditorApplication.EnterPlaymode();
        }
    }
}

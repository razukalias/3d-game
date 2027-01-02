using UnityEditor;
using UnityEditor.SceneManagement;

namespace AshAndSalt.EditorTools
{
    /// <summary>Adds "Ash and Salt" to Unity's menu bar, to open a scene and start it in one step.</summary>
    public static class PlayMenu
    {
        [MenuItem("Ash and Salt/Play Mission 1")]
        static void Mission() => Play("Room14");

        [MenuItem("Ash and Salt/Play Training Arena")]
        static void Training() => Play("Greybox");

        static void Play(string scene)
        {
            if (EditorApplication.isPlaying || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene($"Assets/AshAndSalt/Scenes/{scene}.unity");
            EditorApplication.EnterPlaymode();
        }
    }
}

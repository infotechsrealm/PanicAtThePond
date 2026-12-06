using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PanicAtThePond.Editor
{
    /// <summary>
    /// Runs before every build so Unity never stops to ask whether to save.
    /// </summary>
    /// <remarks>
    /// A build that starts with a modified scene or unsaved assets makes Unity show a
    /// "save modified scenes?" dialog, and the build waits on it until someone clicks Save. Builds
    /// are often started unattended (from an automation call, with nobody at the machine), so every
    /// build entry point calls <see cref="SaveEverything"/> first: it writes each open scene that
    /// has a path and every dirty asset to disk, without any dialog.
    /// </remarks>
    public static class BuildPreflight
    {
        public static void SaveEverything()
        {
            int saved = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (!scene.isLoaded || !scene.isDirty)
                {
                    continue;
                }

                if (string.IsNullOrEmpty(scene.path))
                {
                    // An untitled scene can only be saved through a file dialog, which is exactly
                    // what this exists to avoid. It is never part of the build, so leave it.
                    Debug.LogWarning("[BuildPreflight] Skipping an untitled modified scene; it is not in the build.");
                    continue;
                }

                if (EditorSceneManager.SaveScene(scene))
                {
                    saved++;
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log($"[BuildPreflight] Saved {saved} modified scene(s) and all assets before building.");
        }
    }
}

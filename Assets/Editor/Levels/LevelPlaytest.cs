using ArrowMaze.Foundation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace ArrowMaze.Levels.Editor
{
    // Plays one LevelData in LevelTest.unity, then puts the editor back. Unity itself restores the open scenes,
    // unsaved changes included, because the test scene comes in through playModeStartScene.
    [InitializeOnLoad]
    public static class LevelPlaytest
    {
        private const string ScenePath = "Assets/Scenes/Testing/LevelTest.unity";
        private const string PreviousSceneKey = "ArrowMaze.TestPreviousStartScene";

        static LevelPlaytest()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state == PlayModeStateChange.EnteredEditMode) Finish();
            };
        }

        // Null when the test starts, otherwise the reason it cannot.
        public static string Start(LevelData level)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "Hãy thoát Play Mode trước.";
            if (EditorApplication.isCompiling || EditorUtility.scriptCompilationFailed) return "Script đang biên dịch hoặc có lỗi. Hãy chờ hoặc sửa lỗi trước.";
            var scene = AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath);
            if (!scene) return "Không tìm thấy " + ScenePath;
            Finish();

            // A copy that no window owns. HideAndDontSave keeps it through the domain reload and scene load.
            var copy = Object.Instantiate(level);
            copy.name = level.name;
            copy.hideFlags = HideFlags.HideAndDontSave;
            SessionState.SetInt(SceneScreen.TestLevelKey, copy.GetInstanceID());
            SessionState.SetString(PreviousSceneKey, AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene));
            EditorSceneManager.playModeStartScene = scene;
            EditorApplication.EnterPlaymode();
            return null;
        }

        private static void Finish()
        {
            int id = SessionState.GetInt(SceneScreen.TestLevelKey, 0);
            if (id == 0) return; // an ordinary Play Mode run
            EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(SessionState.GetString(PreviousSceneKey, ""));
            Object.DestroyImmediate(EditorUtility.InstanceIDToObject(id));
            SessionState.EraseInt(SceneScreen.TestLevelKey);
            SessionState.EraseString(PreviousSceneKey);
            EditorWindow.FocusWindowIfItsOpen<LevelStudioWindow>();
        }
    }
}

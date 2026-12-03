using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// 메뉴 Wongwirok/자동 촬영: 진행 상태를 장면에 맞게 맞추고 플레이 → AutoPilot 이 조작하며 녹화 → 끝나면 플레이 종료.
public static class AutoPilotMenu
{
    private const string ScenarioKey = "AutoPilot.Scenario";

    [MenuItem("Wongwirok/자동 촬영/0 처음부터 끝까지 (한 번에)")] private static void ShotFull() => Launch("full", "Assets/Scenes/Title.unity", false, 0);
    [MenuItem("Wongwirok/자동 촬영/1 타이틀 · 마을")] private static void ShotVillage() => Launch("village", "Assets/Scenes/Title.unity", false, 0);
    [MenuItem("Wongwirok/자동 촬영/2 연못 진입 · 전투 · 보스")] private static void ShotPond() => Launch("pond", "Assets/Scenes/HumanWorld_01.unity", false, 1);
    [MenuItem("Wongwirok/자동 촬영/2b 연못 전투만 (점검용)")] private static void ShotPondFight() => Launch("pondfight", "Assets/Scenes/BossMap_01.unity", false, 1);
    [MenuItem("Wongwirok/자동 촬영/3 궁궐 · 13궁녀")] private static void ShotPalace() => Launch("palace", "Assets/Scenes/BossMap_02.unity", true, 2);

    private static void Launch(string scenario, string scene, bool stage1Cleared, int storyHeard)
    {
        if (EditorApplication.isPlaying) return;
        GameProgress.ResetAll();
        GameProgress.ResetYanggiAndSword();
        GameProgress.Stage1Cleared = stage1Cleared;
        GameProgress.StoryHeard = storyHeard;
        TutorialHints.ResetDone();
        SessionState.SetString(ScenarioKey, scenario);
        EditorSceneManager.OpenScene(scene);
        EditorApplication.isPlaying = true;
    }

    [InitializeOnLoadMethod]
    private static void Hook()
    {
        AutoPilot.BeginRecording = name => PlayRecorder.Toggle(name == "full" ? "0_전체플레이" : name == "village" ? "1_타이틀_마을" : name == "pond" ? "2_연못" : name == "pondfight" ? "점검_연못전투" : "3_궁궐");
        AutoPilot.Finish = () =>
        {
            if (PlayRecorder.IsRecording) PlayRecorder.Toggle();
            EditorApplication.delayCall += () => EditorApplication.isPlaying = false;
        };
        EditorApplication.playModeStateChanged += s =>
        {
            if (s != PlayModeStateChange.EnteredPlayMode) return;
            string scenario = SessionState.GetString(ScenarioKey, "");
            SessionState.EraseString(ScenarioKey);
            if (scenario == "") return;
            var go = new GameObject("AutoPilot");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<AutoPilot>().scenario = scenario;
        };
    }
}

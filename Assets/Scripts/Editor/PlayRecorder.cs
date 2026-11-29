using System;
using System.IO;
using UnityEditor;
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
using UnityEngine;

// 발표용 플레이 영상: 플레이 중 F10 (또는 메뉴 Wongwirok/플레이 녹화) 으로 녹화 시작·정지.
// 1920x1080 60fps MP4 + 게임 소리, 바탕화면 원귀록_발표준비/04_플레이영상 에 시각 이름으로 저장.
public static class PlayRecorder
{
    private static RecorderController controller;

    private static string OutputDir => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "원귀록_발표준비", "04_플레이영상");

    internal static bool IsRecording => controller != null && controller.IsRecording();

    [MenuItem("Wongwirok/플레이 녹화 시작·정지 _F10")]
    private static void ToggleMenu() => Toggle();

    internal static void Toggle(string fileName = "play")
    {
        if (controller != null && controller.IsRecording())
        {
            controller.StopRecording();
            controller = null;
            Debug.Log("녹화 끝: " + OutputDir);
            return;
        }
        if (!EditorApplication.isPlaying)
        {
            Debug.LogWarning("플레이 모드에서 F10 을 눌러 주세요.");
            return;
        }

        Directory.CreateDirectory(OutputDir);
        var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
        movie.name = "PlayVideo";
        movie.Enabled = true;
        movie.EncoderSettings = new CoreEncoderSettings
        {
            Codec = CoreEncoderSettings.OutputCodec.MP4,
            EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
        };
        movie.CaptureAudio = true;
        movie.ImageInputSettings = new GameViewInputSettings { OutputWidth = 1920, OutputHeight = 1080 };
        movie.OutputFile = Path.Combine(OutputDir, fileName + "_" + DateTime.Now.ToString("MMdd_HHmmss"));

        var settings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
        settings.AddRecorderSettings(movie);
        settings.SetRecordModeToManual();
        settings.FrameRate = 60f;

        controller = new RecorderController(settings);
        controller.PrepareRecording();
        controller.StartRecording();
        Debug.Log("녹화 시작 (다시 F10 = 정지)");
    }

    // 플레이를 끄면 녹화도 자동으로 끝냄 (파일이 깨지지 않게)
    [InitializeOnLoadMethod]
    private static void StopOnExitPlay()
    {
        EditorApplication.playModeStateChanged += state =>
        {
            if (state == PlayModeStateChange.ExitingPlayMode && IsRecording)
                Toggle();
        };
    }
}

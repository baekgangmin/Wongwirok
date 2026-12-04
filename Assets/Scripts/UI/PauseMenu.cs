using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Esc 옵션 창: 게임을 멈추고 계속하기 / 소리(전체·배경 음악·효과음) / 화질 / 시작 화면으로 / 끝내기.
// 위·아래(W·S·방향키)로 고르고 좌·우(A·D·방향키)로 조절, Enter·Space 로 정함. 마우스로 가리키고 누르거나 막대를 끌어도 됨.
// 소리·화질은 PlayerPrefs 에 저장돼 다음 실행에도 유지. 씬에 두지 않아도 스스로 하나 만들어짐 (시작 화면에서는 안 열림).
[DefaultExecutionOrder(-50)]   // 양기귀 대화창이 Esc 로 닫히는 같은 프레임에 이 창이 열리지 않게 먼저 확인
public class PauseMenu : MonoBehaviour
{
    public static bool Paused => open || MapView.IsOpen;   // 지도가 펼쳐진 동안에도 플레이어 입력을 멈춤
    private static bool open;
    public static float BgmVolume => PlayerPrefs.GetFloat(KeyBgm, 1f);
    public static float SfxVolume => PlayerPrefs.GetFloat(KeySfx, 1f);

    private const string KeyMaster = "vol_master", KeyBgm = "vol_bgm", KeySfx = "vol_sfx", KeyQuality = "quality";
    private static readonly string[] Labels = { "계속하기", "전체 소리", "배경 음악", "효과음", "화질", "시작 화면으로", "끝내기" };
    private static readonly string[] VolumeKeys = { null, KeyMaster, KeyBgm, KeySfx, null, null, null };
    private static readonly Color Ink = new Color(0.12f, 0.08f, 0.06f, 1f);
    private static readonly Color Blood = new Color(0.55f, 0.06f, 0.05f, 1f);
    private static readonly Color Paper = new Color(0.92f, 0.88f, 0.78f, 1f);

    private Canvas canvas;
    private readonly RectTransform[] rows = new RectTransform[Labels.Length];
    private readonly Image[] strokes = new Image[Labels.Length];
    private readonly Text[] labels = new Text[Labels.Length];
    private readonly Text[] values = new Text[Labels.Length];
    private readonly RectTransform[] bars = new RectTransform[Labels.Length];
    private readonly RectTransform[] fills = new RectTransform[Labels.Length];
    private int selected;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        AudioListener.volume = PlayerPrefs.GetFloat(KeyMaster, 1f);
        if (PlayerPrefs.HasKey(KeyQuality)) QualitySettings.SetQualityLevel(PlayerPrefs.GetInt(KeyQuality), true);
        var go = new GameObject("PauseMenu");
        DontDestroyOnLoad(go);
        go.AddComponent<PauseMenu>();
    }

    private void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        Stretch(MakeImage(transform, "Dim", new Color(0f, 0f, 0f, 0.6f)).rectTransform);
        // 양기귀 대화창과 같은 먹 붓 테두리 종이
        var bg = MakeImage(transform, "Panel", Color.white);
        bg.sprite = Resources.Load<Sprite>("UI/Dialog_Paper");
        if (bg.sprite != null) { bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 1.6f; }
        else bg.color = new Color(0.94f, 0.91f, 0.84f, 0.94f);
        var panel = bg.rectTransform;
        panel.sizeDelta = new Vector2(900, 960);

        var brush = Resources.Load<Font>("Fonts/EastSeaDokdo-Regular");
        var hand = Resources.Load<Font>("Fonts/KirangHaerang-Regular");
        var stroke = Resources.Load<Sprite>("UI/BrushStroke_Back");
        MakeText(panel, brush, 120, "설정", new Vector2(0, 360), new Vector2(700, 140), TextAnchor.MiddleCenter);
        var keys = MakeText(panel, hand, 30, "W S  고르기      A D  조절      Enter  정하기      Esc  닫기", new Vector2(0, -385), new Vector2(800, 50), TextAnchor.MiddleCenter);
        keys.color = new Color(0.62f, 0.08f, 0.07f);

        for (int i = 0; i < Labels.Length; i++)
        {
            var row = MakeImage(panel, "Row_" + Labels[i], Color.clear);
            row.sprite = stroke;
            rows[i] = row.rectTransform;
            rows[i].anchoredPosition = new Vector2(0, 240 - i * 92);
            rows[i].sizeDelta = new Vector2(700, 82);
            strokes[i] = row;
            labels[i] = MakeText(rows[i], hand, 48, Labels[i], new Vector2(-150, 0), new Vector2(360, 80), TextAnchor.MiddleLeft);
            values[i] = MakeText(rows[i], hand, 40, "", new Vector2(250, 0), new Vector2(160, 80), TextAnchor.MiddleRight);
            if (VolumeKeys[i] == null) continue;
            bars[i] = MakeImage(rows[i], "Bar", new Color(Ink.r, Ink.g, Ink.b, 0.25f)).rectTransform;
            bars[i].anchoredPosition = new Vector2(80, 0);
            bars[i].sizeDelta = new Vector2(240, 14);
            fills[i] = MakeImage(bars[i], "Fill", Blood).rectTransform;
            Stretch(fills[i]);
        }
        canvas.enabled = false;
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (MapView.IsOpen) return;   // 지도가 Esc 를 받아 닫음
        if (!open)
        {
            if (kb == null || !kb.escapeKey.wasPressedThisFrame || SceneManager.GetActiveScene().name == "Title" || WorldTransition.IsRunning)
                return;
            var ghost = FindAnyObjectByType<YanggiGhost>();
            if (ghost == null || !ghost.IsOpen) Open();
            return;
        }

        Time.timeScale = 0f;   // 타격 멈춤 코루틴이 끝나며 시간을 되돌려도 멈춘 채로 유지
        if (kb != null)
        {
            if (kb.escapeKey.wasPressedThisFrame) { Resume(); return; }
            if (kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame) Select((selected + 1) % Labels.Length);
            if (kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame) Select((selected + Labels.Length - 1) % Labels.Length);
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame) Adjust(selected, +1);
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame) Adjust(selected, -1);
            if (kb.enterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame) Choose(selected);
        }
        var mouse = Mouse.current;
        if (mouse == null) return;
        Vector2 p = mouse.position.ReadValue();
        for (int i = 0; i < rows.Length; i++)
        {
            if (!RectTransformUtility.RectangleContainsScreenPoint(rows[i], p, null)) continue;
            if (!mouse.leftButton.isPressed) Select(i);
            if (bars[i] != null && mouse.leftButton.isPressed && i == selected)
            {
                RectTransformUtility.ScreenPointToLocalPointInRectangle(bars[i], p, null, out Vector2 local);
                SetVolume(i, local.x / bars[i].rect.width + 0.5f);
            }
            else if (mouse.leftButton.wasPressedThisFrame) Choose(i);
        }
    }

    private void Open()
    {
        open = true;
        canvas.enabled = true;
        AudioListener.pause = true;   // 효과음은 멈추고 배경 음악만 계속 (Bgm 은 ignoreListenerPause)
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        selected = 0;
        Paint();
        Sfx.Play("sfx_ui_select", 0.6f);
    }

    private void Resume()
    {
        open = false;
        canvas.enabled = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        if (FindAnyObjectByType<ThirdPersonCamera>() != null)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    private void Select(int i)
    {
        if (selected == i) return;
        selected = i;
        Paint();
    }

    private void Adjust(int i, int dir)
    {
        if (VolumeKeys[i] != null) SetVolume(i, PlayerPrefs.GetFloat(VolumeKeys[i], 1f) + dir * 0.1f);
        else if (i == 4) ToggleQuality();
    }

    private void Choose(int i)
    {
        Sfx.Play("sfx_ui_select");
        switch (i)
        {
            case 0: Resume(); break;
            case 4: ToggleQuality(); break;
            case 5:
                Resume();
                Cursor.lockState = CursorLockMode.None;   // 시작 화면은 마우스로 메뉴를 고름
                Cursor.visible = true;
                SceneManager.LoadScene("Title");
                break;
            case 6:
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                break;
        }
    }

    private void SetVolume(int i, float v)
    {
        v = Mathf.Round(Mathf.Clamp01(v) * 20f) / 20f;   // 5% 단위
        PlayerPrefs.SetFloat(VolumeKeys[i], v);
        if (VolumeKeys[i] == KeyMaster) AudioListener.volume = v;
        if (VolumeKeys[i] == KeyBgm) Bgm.ApplyVolume();
        Paint();
    }

    // 프로젝트 품질 단계(0 = 낮음, 마지막 = 높음)를 오감
    private void ToggleQuality()
    {
        int q = QualitySettings.GetQualityLevel() == 0 ? QualitySettings.names.Length - 1 : 0;
        QualitySettings.SetQualityLevel(q, true);
        PlayerPrefs.SetInt(KeyQuality, q);
        Paint();
    }

    private void Paint()
    {
        for (int i = 0; i < rows.Length; i++)
        {
            bool on = i == selected;
            strokes[i].color = new Color(Paper.r * 0.85f, Paper.g * 0.82f, Paper.b * 0.75f, on ? 0.95f : 0f);
            labels[i].color = on ? Blood : Ink;
            if (VolumeKeys[i] != null)
            {
                float v = PlayerPrefs.GetFloat(VolumeKeys[i], 1f);
                fills[i].anchorMax = new Vector2(v, 1f);
                values[i].text = Mathf.RoundToInt(v * 100f) + "%";
            }
            else if (i == 4) values[i].text = QualitySettings.GetQualityLevel() == 0 ? "낮음" : "높음";
        }
        PlayerPrefs.Save();
    }

    private static Image MakeImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static Text MakeText(Transform parent, Font font, int size, string s, Vector2 pos, Vector2 box, TextAnchor align)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.GetComponent<Text>();
        t.font = font; t.fontSize = size; t.text = s; t.color = Ink; t.alignment = align; t.raycastTarget = false;
        return t;
    }
}

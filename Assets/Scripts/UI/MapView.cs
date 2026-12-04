using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// M 지도 (인간 세계 마을에서만): 먹 붓 종이 위에 위에서 내려다본 마을 지도를 펼치고 게임을 멈춘다.
// 주인공 위치·방향과, 진행 상태에 따라 "지금 가야 할 곳"(핏빛 동그라미)과 할 일 한 줄을 보여 준다. M·Esc 로 닫음.
public class MapView : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    // 지도 그림(Resources/UI/Map_HumanWorld)이 덮는 월드 범위: 위에서 찍은 사진을 x -90~90, z -210~120 으로 자름
    private static readonly Rect World = Rect.MinMaxRect(-90f, -210f, 90f, 120f);
    private static readonly Color Ink = new Color(0.12f, 0.08f, 0.06f, 1f);
    private static readonly Color Blood = new Color(0.62f, 0.08f, 0.07f, 1f);

    private Canvas canvas;
    private RectTransform map, player, goal;
    private Text task;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("MapView");
        DontDestroyOnLoad(go);
        go.AddComponent<MapView>();
    }

    private void Awake()
    {
        canvas = gameObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 90;
        var scaler = gameObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 1f;

        var dim = NewImage(transform, "Dim", new Color(0f, 0f, 0f, 0.6f)).rectTransform;
        dim.anchorMin = Vector2.zero; dim.anchorMax = Vector2.one; dim.offsetMin = dim.offsetMax = Vector2.zero;

        // 양기귀 대화창과 같은 먹 붓 테두리 종이
        var bg = NewImage(transform, "Panel", Color.white);
        bg.sprite = Resources.Load<Sprite>("UI/Dialog_Paper");
        if (bg.sprite != null) { bg.type = Image.Type.Sliced; bg.pixelsPerUnitMultiplier = 1.6f; }
        else bg.color = new Color(0.94f, 0.91f, 0.84f, 0.94f);
        var panel = bg.rectTransform;
        panel.sizeDelta = new Vector2(1100, 1040);

        var brush = Resources.Load<Font>("Fonts/EastSeaDokdo-Regular");
        var hand = Resources.Load<Font>("Fonts/KirangHaerang-Regular");
        NewText(panel, brush, 100, "궁궐 지도", new Vector2(300, 390), new Vector2(380, 120), Ink);

        var tex = Resources.Load<Texture2D>("UI/Map_HumanWorld");
        var raw = new GameObject("Map", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        raw.transform.SetParent(panel, false);
        raw.texture = tex;
        raw.raycastTarget = false;
        map = raw.rectTransform;
        map.anchoredPosition = new Vector2(-120, -10);
        map.sizeDelta = new Vector2(450, 825);   // 그림 비율(180m:330m) 그대로

        // 두루마리: 지도 위아래에 나무 막대
        var wood = new Color(0.30f, 0.18f, 0.10f, 1f);
        foreach (float y in new[] { 430f, -430f })
        {
            var rod = NewImage(map, "Rod", wood).rectTransform;
            rod.anchoredPosition = new Vector2(0, y);
            rod.sizeDelta = new Vector2(500, 22);
            foreach (float x in new[] { -258f, 258f })
            {
                var knob = NewImage(rod, "Knob", new Color(0.18f, 0.10f, 0.06f, 1f)).rectTransform;
                knob.anchoredPosition = new Vector2(x, 0);
                knob.sizeDelta = new Vector2(22, 34);
            }
        }

        // 장소 이름 (월드 좌표에 붙임)
        Label(brush, "연못", new Vector3(-2f, 0f, 45f), 44);
        Label(brush, "정자", new Vector3(16f, 0f, 96f), 32);
        Label(brush, "궁궐", new Vector3(-50f, 0f, -45f), 44);
        Label(brush, "정전", new Vector3(0f, 0f, -96f), 32);
        Label(brush, "대비전", new Vector3(50f, 0f, -48f), 32);
        Label(brush, "정문", new Vector3(0f, 0f, -196f), 32);
        var north = NewText(map, brush, 40, "북\n↑", Vector2.zero, new Vector2(60, 90), Blood).rectTransform;
        north.anchoredPosition = new Vector2(195, 370);

        var ring = MakeRing();
        goal = NewImage(map, "Goal", Blood).rectTransform;
        goal.GetComponent<Image>().sprite = ring;
        goal.sizeDelta = new Vector2(70, 70);
        player = NewImage(map, "Player", Ink).rectTransform;
        player.GetComponent<Image>().sprite = MakeArrow();
        player.sizeDelta = new Vector2(34, 34);

        NewText(panel, hand, 34, "지금 할 일", new Vector2(300, 250), new Vector2(380, 50), Blood);
        task = NewText(panel, hand, 38, "", new Vector2(300, 120), new Vector2(380, 220), Ink);
        task.alignment = TextAnchor.UpperCenter;
        task.horizontalOverflow = HorizontalWrapMode.Wrap;
        NewText(panel, hand, 30, "검은 세모  나\n붉은 동그라미  가야 할 곳", new Vector2(300, -150), new Vector2(380, 90), Ink);
        NewText(panel, hand, 30, "M · Esc  닫기", new Vector2(300, -420), new Vector2(380, 50), Blood);
        canvas.enabled = false;
    }

    private void Update()
    {
        var kb = Keyboard.current;
        if (IsOpen)
        {
            Time.timeScale = 0f;   // 타격 멈춤 코루틴이 시간을 되돌려도 멈춘 채로 유지
            goal.localScale = Vector3.one * (1f + 0.12f * Mathf.Sin(Time.unscaledTime * 4f));
            if (kb != null && (kb.mKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)) Close();
            return;
        }
        if (kb == null || !kb.mKey.wasPressedThisFrame || PauseMenu.Paused || WorldTransition.IsRunning) return;
        if (!SceneManager.GetActiveScene().name.StartsWith("HumanWorld")) return;
        var ghost = FindAnyObjectByType<YanggiGhost>();
        if (ghost != null && ghost.IsOpen) return;
        Open();
    }

    private void Open()
    {
        var hero = FindAnyObjectByType<PlayerMovement>();
        if (hero == null) return;
        IsOpen = true;
        canvas.enabled = true;
        AudioListener.pause = true;
        Place(player, hero.transform.position);
        player.localEulerAngles = new Vector3(0f, 0f, -hero.transform.eulerAngles.y);   // 지도 위쪽 = 북쪽(+z)
        Transform target = Goal(out string what);
        goal.gameObject.SetActive(target != null);
        if (target != null) Place(goal, target.position);
        task.text = what;
        Sfx.Play("sfx_ui_select", 0.6f);
    }

    private void Close()
    {
        IsOpen = false;
        canvas.enabled = false;
        Time.timeScale = 1f;
        AudioListener.pause = false;
    }

    // 진행 상태로 지금 가야 할 곳을 고름 (양기귀 이야기가 남았으면 양기귀가 먼저)
    private static Transform Goal(out string what)
    {
        var ghost = FindAnyObjectByType<YanggiGhost>();
        if (ghost != null && YanggiGhost.StoryPending)
        {
            what = "양기귀에게 말을 걸어\n이야기를 듣자";
            return ghost.transform;
        }
        if (!GameProgress.Stage1Cleared)
        {
            what = "연못가 버드나무에\n밧줄을 몸에 감고\n물속으로 걸어 들어가자";
            var tree = FindAnyObjectByType<RopeTieTree>();
            return tree != null ? tree.transform : null;
        }
        if (!GameProgress.Stage2Cleared)
        {
            what = "대비전 뒤뜰 우물\n기둥에 밧줄을 묶고\n우물로 뛰어들자";
            var well = FindAnyObjectByType<WellEntry>();
            return well != null ? well.transform : null;
        }
        what = "양기귀에게 들러\n양기로 나뭇가지를 바꾸자";
        return ghost != null ? ghost.transform : null;
    }

    private void Label(Font font, string s, Vector3 world, int size)
    {
        var t = NewText(map, font, size, s, Vector2.zero, new Vector2(160, size * 1.3f), Ink);
        t.gameObject.AddComponent<Outline>().effectColor = new Color(0.95f, 0.92f, 0.84f, 0.9f);   // 지도 무늬 위에서도 읽히게
        Place(t.rectTransform, world);
    }

    private void Place(RectTransform marker, Vector3 world)
    {
        float u = Mathf.InverseLerp(World.xMin, World.xMax, world.x) - 0.5f;
        float v = Mathf.InverseLerp(World.yMin, World.yMax, world.z) - 0.5f;
        marker.anchoredPosition = new Vector2(u * map.sizeDelta.x, v * map.sizeDelta.y);
    }

    // 붓으로 그린 듯한 동그라미 (안이 빈 고리)
    private static Sprite MakeRing()
    {
        const int n = 64;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(n / 2f, n / 2f)) / (n / 2f);
                float a = Mathf.Clamp01(1f - Mathf.Abs(d - 0.78f) / 0.14f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    // 위쪽을 가리키는 세모 화살표
    private static Sprite MakeArrow()
    {
        const int n = 64;
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float half = (n - y) * 0.42f;   // 위로 갈수록 좁아짐
                bool inside = y > 4 && Mathf.Abs(x - n / 2f) < half * (y < 18 ? (y - 4) / 14f + 0.2f : 1f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, inside ? 1f : 0f));
            }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }

    private static Image NewImage(Transform parent, string name, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static Text NewText(Transform parent, Font font, int size, string s, Vector2 pos, Vector2 box, Color color)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = (RectTransform)go.transform;
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        var t = go.GetComponent<Text>();
        t.font = font; t.fontSize = size; t.text = s; t.color = color; t.alignment = TextAnchor.MiddleCenter; t.raycastTarget = false;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }
}

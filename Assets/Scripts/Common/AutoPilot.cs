#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

// 발표 영상용 자동 조작: 가짜 키보드·마우스 입력으로 주인공을 움직이며 녹화한다 (메뉴 Wongwirok/자동 촬영 → Editor/AutoPilotMenu.cs).
// 게임 코드는 그대로 두고 Input System 에 입력만 넣으므로, 동작·소리·연출은 실제 플레이와 같다. 에디터에서만 컴파일됨.
public class AutoPilot : MonoBehaviour
{
    // 녹화 시작/끝은 에디터 쪽(PlayRecorder)이 채워 넣음
    public static System.Action<string> BeginRecording;
    public static System.Action Finish;

    public string scenario;

    // ───────────── 입력 ─────────────
    private readonly HashSet<Key> hold = new HashSet<Key>();
    private readonly List<Key> taps = new List<Key>();
    private bool lmbHold, lmbTap, rmbTap;
    private float camYaw;
    private InputSettings.BackgroundBehavior oldBackground;
    private InputSettings.EditorInputBehaviorInPlayMode oldEditorInput;

    private void Tap(Key k) => taps.Add(k);

    // 회복은 전투 루프가 기다리는 동안(차지 베기 등)에도 빠짐없이 확인
    private void Update() { var p = Player; if (p != null) KeepAlive(p); }

    private void LateUpdate()
    {
        if (Keyboard.current != null)
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(hold.Concat(taps).ToArray()));
        if (Mouse.current != null)
            InputSystem.QueueStateEvent(Mouse.current, new MouseState { position = new Vector2(5, 5) }   // 구석: 시작 메뉴 위에 올라가 다른 항목이 골라지지 않게
                .WithButton(MouseButton.Left, lmbHold || lmbTap).WithButton(MouseButton.Right, rmbTap));
        taps.Clear();
        lmbTap = rmbTap = false;
    }

    private IEnumerator Start()
    {
        // 에디터 창에 초점이 없어도 넣은 입력이 게임에 들어가게
        oldBackground = InputSystem.settings.backgroundBehavior;
        oldEditorInput = InputSystem.settings.editorInputBehaviorInPlayMode;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
        InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
        Application.runInBackground = true;

        yield return null;
        BeginRecording?.Invoke(scenario);
        yield return scenario == "full" ? Full() : scenario == "village" ? Village() : scenario == "pond" ? Pond() : scenario == "pondfight" ? PondFight() : Palace();
        hold.Clear();
        yield return new WaitForSeconds(1f);
        Finish?.Invoke();
    }

    private void OnDestroy()
    {
        InputSystem.settings.backgroundBehavior = oldBackground;
        InputSystem.settings.editorInputBehaviorInPlayMode = oldEditorInput;
    }

    // ───────────── 장면 ─────────────
    private IEnumerator Village()
    {
        yield return new WaitForSeconds(2f);
        foreach (Key k in new[] { Key.S, Key.S, Key.W, Key.W }) { Tap(k); yield return new WaitForSeconds(0.7f); }
        yield return new WaitForSeconds(0.5f);
        Tap(Key.Enter);
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name.StartsWith("HumanWorld") && Player != null);
        yield return new WaitForSeconds(2.5f);
        // 양기귀 이야기: 한 장씩 읽을 시간을 두고 넘김
        for (int i = 0; i < 5 && DialogOpen; i++) { yield return new WaitForSeconds(2.8f); Tap(Key.E); }
        yield return new WaitForSeconds(0.5f);
        if (DialogOpen) Tap(Key.Escape);          // 이야기 뒤에 거래 창이 남으면 닫음
        yield return new WaitForSeconds(1f);
        // 조작 안내 따라 하기: 이동 → 공격 → 패링 → 구르기
        hold.Add(Key.W); yield return new WaitForSeconds(2.5f); hold.Remove(Key.W);
        for (int i = 0; i < 3; i++) { lmbTap = true; yield return new WaitForSeconds(0.45f); }
        yield return new WaitForSeconds(1.2f);
        rmbTap = true; yield return new WaitForSeconds(1.2f);
        Tap(Key.C); yield return new WaitForSeconds(1.5f);
        // 궁궐 쪽으로 달려감
        hold.Add(Key.W); hold.Add(Key.LeftShift);
        yield return new WaitForSeconds(5f);
        hold.Clear();
    }

    private IEnumerator Pond()
    {
        yield return new WaitUntil(() => Player != null);
        var tree = FindAnyObjectByType<RopeTieTree>();
        var tie = (Transform)typeof(RopeTieTree).GetField("tiePoint", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(tree);
        if (scenario == "full") yield return Cut(tie.position + new Vector3(6f, 0f, 0.5f), 270f);
        else Teleport(tie.position + new Vector3(6f, 0f, 0.5f), 270f);   // 동쪽에서 다가감 (남쪽에선 버드나무가 카메라를 가림)
        yield return new WaitForSeconds(1.5f);
        yield return MoveTo(tie.position, 1.8f, false, 6f);
        yield return new WaitForSeconds(0.4f);
        Tap(Key.E);                               // 밧줄을 몸에 감는다
        yield return new WaitForSeconds(1.5f);
        Vector3 deep = tie.position + new Vector3(0f, 0f, 14f);
        yield return MoveTo(deep, 0.5f, false, 12f, () => WorldTransition.IsRunning);
        hold.Clear();
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "BossMap_01" && !WorldTransition.IsRunning);
        yield return PondFight();
    }

    // 처음부터 끝까지 한 번에: 타이틀 → 마을 → 연못 → 원귀 → 밧줄 귀환 → 양기귀 → 우물 → 궁궐 → 밧줄 귀환 → 양기귀. 치트 없음.
    // 먼 거리 이동만 짧은 암전 컷으로 건너뜀 (마을이 넓어서).
    private IEnumerator Full()
    {
        yield return Village();
        yield return Pond();
        if (!GameProgress.Stage1Cleared && !BossDead()) { Debug.LogWarning("[AutoPilot] 1스테이지 실패"); yield break; }
        yield return PullRopeHome();
        yield return Story(4);

        var well = FindAnyObjectByType<WellEntry>();
        Vector3 front = well.transform.position - well.transform.forward * 5f;
        yield return Cut(front, Quaternion.LookRotation(well.transform.forward).eulerAngles.y);
        yield return MoveTo(well.transform.position, 1.6f, false, 8f);
        yield return new WaitForSeconds(0.6f);
        Tap(Key.E);                               // 대비전 기둥에 밧줄을 묶는다
        yield return new WaitForSeconds(1.8f);
        Tap(Key.E);                               // 우물로 뛰어든다
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "BossMap_02" && !WorldTransition.IsRunning);
        yield return new WaitUntil(() => Player != null);
        yield return new WaitForSeconds(1.5f);
        yield return Fight(() => GameProgress.Stage2Cleared, 900f);
        if (!GameProgress.Stage2Cleared) { Debug.LogWarning("[AutoPilot] 2스테이지 실패 dead=" + (Player != null && Player.GetComponent<PlayerHealth>().IsDead)); yield break; }
        yield return new WaitForSeconds(3f);
        yield return PullRopeHome();
        yield return Story(3);
        hold.Add(Key.W); yield return new WaitForSeconds(2f); hold.Clear();
        yield return new WaitForSeconds(3f);
    }

    private bool BossDead()
    {
        var b = FindAnyObjectByType<PondGhostBoss>(FindObjectsInactive.Include);
        return b != null && b.GetComponent<EnemyHealth>().IsDead;
    }

    // 보스를 쓰러뜨린 뒤 E 로 밧줄을 당겨 마을로 끌려 나옴
    private IEnumerator PullRopeHome()
    {
        hold.Clear();
        Tap(Key.E);
        yield return new WaitUntil(() => SceneManager.GetActiveScene().name.StartsWith("HumanWorld") && !WorldTransition.IsRunning && Player != null);
        yield return new WaitForSeconds(1f);
    }

    // 돌아오면 양기귀가 다가와 이야기를 들려줌 → 한 장씩 읽고, 이어지는 거래 창에서 양기가 되면 가지를 바꿈
    private IEnumerator Story(int pages)
    {
        for (float t = 0f; t < 8f && !DialogOpen; t += Time.deltaTime) yield return null;
        for (int i = 0; i < pages && DialogOpen; i++) { yield return new WaitForSeconds(3f); Tap(Key.E); }
        yield return new WaitForSeconds(1.5f);
        if (DialogOpen) { Tap(Key.E); yield return new WaitForSeconds(2.5f); }   // 양기를 건넨다 (모자라면 아무 일 없음)
        if (DialogOpen) { Tap(Key.Escape); yield return new WaitForSeconds(1f); }
    }

    // 먼 거리 이동: 잠깐 어두워졌다가 다른 자리에서 밝아짐
    private IEnumerator Cut(Vector3 pos, float yaw)
    {
        var canvas = new GameObject("AutoPilotFade", typeof(Canvas)).GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 999;
        var img = new GameObject("Black", typeof(RectTransform), typeof(UnityEngine.UI.Image)).GetComponent<UnityEngine.UI.Image>();
        img.transform.SetParent(canvas.transform, false);
        var rt = img.rectTransform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        hold.Clear();
        for (float t = 0f; t < 0.5f; t += Time.deltaTime) { img.color = new Color(0, 0, 0, t / 0.5f); yield return null; }
        img.color = Color.black;
        Teleport(pos, yaw);
        yield return new WaitForSeconds(0.6f);
        for (float t = 0f; t < 0.5f; t += Time.deltaTime) { img.color = new Color(0, 0, 0, 1f - t / 0.5f); yield return null; }
        Destroy(canvas.gameObject);
    }

    private IEnumerator PondFight()
    {
        yield return new WaitUntil(() => Player != null);
        yield return new WaitForSeconds(1.5f);
        var boss = FindAnyObjectByType<PondGhostBoss>(FindObjectsInactive.Include);
        var bossHealth = boss.GetComponent<EnemyHealth>();
        yield return Fight(() => bossHealth.IsDead, scenario == "full" ? 600f : 240f);
        yield return new WaitForSeconds(4f);
    }

    private IEnumerator Palace()
    {
        yield return new WaitUntil(() => Player != null);
        yield return new WaitForSeconds(1.5f);
        yield return Fight(() => GameProgress.Stage2Cleared, 300f);
        yield return new WaitForSeconds(3f);
    }

    // ───────────── 이동 · 전투 ─────────────
    private PlayerMovement Player => FindAnyObjectByType<PlayerMovement>();

    private bool DialogOpen
    {
        get
        {
            var g = FindAnyObjectByType<YanggiGhost>();
            return g != null && (bool)typeof(YanggiGhost).GetField("open", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(g);
        }
    }

    private void Teleport(Vector3 pos, float yaw)
    {
        var p = Player;
        var cc = p.GetComponent<CharacterController>();
        cc.enabled = false;
        p.transform.SetPositionAndRotation(pos + Vector3.up * 1f, Quaternion.Euler(0f, yaw, 0f));
        cc.enabled = true;
        camYaw = yaw;
        ThirdPersonCamera.Instance?.SetYaw(yaw);
    }

    // 카메라를 목표 쪽으로 돌려 두면 W 가 곧 그쪽으로 걷기 (이동이 카메라 기준이라)
    private void Steer(Vector3 target, float turnSpeed = 220f)
    {
        Vector3 d = target - Player.transform.position; d.y = 0f;
        if (d.sqrMagnitude < 0.0001f || ThirdPersonCamera.Instance == null) return;
        camYaw = Mathf.MoveTowardsAngle(camYaw, Quaternion.LookRotation(d).eulerAngles.y, turnSpeed * Time.deltaTime);
        ThirdPersonCamera.Instance.SetYaw(camYaw);
    }

    private static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0f; return Vector3.Distance(a, b); }

    private IEnumerator MoveTo(Vector3 target, float stop, bool run, float timeout, System.Func<bool> until = null)
    {
        camYaw = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.transform.eulerAngles.y : 0f;
        for (float t = 0f; t < timeout; t += Time.deltaTime)
        {
            if (until != null && until()) break;
            if (Player == null || Flat(Player.transform.position, target) <= stop) break;
            Steer(target);
            hold.Add(Key.W);
            if (run) hold.Add(Key.LeftShift); else hold.Remove(Key.LeftShift);
            yield return null;
        }
        hold.Remove(Key.W); hold.Remove(Key.LeftShift);
    }

    // 카메라는 viewYaw 로 고정(기둥에 덜 가림)하고, 원하는 방향을 W·A·S·D 조합으로 걸음
    private void MoveDir(Vector3 dir, float viewYaw)
    {
        Vector3 local = Quaternion.Euler(0f, -viewYaw, 0f) * dir.normalized;
        if (local.z > 0.38f) hold.Add(Key.W);
        if (local.z < -0.38f) hold.Add(Key.S);
        if (local.x > 0.38f) hold.Add(Key.D);
        if (local.x < -0.38f) hold.Add(Key.A);
    }

    // shortcut: 촬영 시간을 줄이려고 적 체력만 줄임 (영상 전용, 실제 게임 밸런스는 그대로)
    private static void ScaleEnemyHealth(float k)
    {
        var max = typeof(EnemyHealth).GetField("maxHealth", BindingFlags.NonPublic | BindingFlags.Instance);
        var cur = typeof(EnemyHealth).GetField("currentHealth", BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (var e in FindObjectsByType<EnemyHealth>(FindObjectsInactive.Include))
        {
            max.SetValue(e, e.MaxHealth * k);
            cur.SetValue(e, e.CurrentHealth * k);
        }
    }

    private IEnumerator Fight(System.Func<bool> done, float timeout, float viewYaw = 0f)
    {
        if (scenario != "full") ScaleEnemyHealth(0.35f);   // 전체 플레이 영상은 적 체력 그대로
        float nextClick = 0f, lastDodge = -9f, lastParry = -9f, nextShowRoll = 6f, nextCharge = 10f;
        int combo = 0;
        var wasActive = new HashSet<EnemyAttack>();
        camYaw = ThirdPersonCamera.Instance != null ? ThirdPersonCamera.Instance.transform.eulerAngles.y : viewYaw;
        for (float t = 0f; t < timeout && !done(); t += Time.deltaTime)
        {
            var player = Player;
            if (player == null) { yield return null; continue; }
            if (player.GetComponent<PlayerHealth>().IsDead) break;
            hold.Clear();
            KeepAlive(player);   // 전체 플레이도 회복은 켬 (자동 조작이 보스 공격을 다 못 피함)
            Vector3 pp = player.transform.position;

            // 보스 예고(머리카락 선 · 물기둥 표시)가 내 자리에 걸리면 그 바깥쪽으로 구름
            Vector3 escape = BossDodgeDir(pp);
            if (escape != Vector3.zero && Time.time - lastDodge > 0.9f)
            {
                lastDodge = Time.time;
                Steer(pp + escape, 720f);
                MoveDir(escape, camYaw);
                Tap(Key.C);
                yield return null; yield return null;
                continue;
            }

            var enemies = FindObjectsByType<EnemyHealth>()
                .Where(e => !e.IsDead && e.GetComponent<Collider>() is Collider c && c.enabled && Engaged(e)).ToList();

            // 공격 판정이 켜지는 순간 우클릭 = 패링 (성공하면 다음 클릭이 패링 반격)
            bool threatened = false;
            foreach (var a in FindObjectsByType<EnemyAttack>())
            {
                if (a.GetComponent<EnemyHealth>().IsDead || Flat(a.transform.position, pp) > 2.4f) continue;
                if (a.IsBusy && !a.IsAttackActive) threatened = true;
                // 사람처럼 가끔은 타이밍을 놓침 (5번 중 1번)
                if (a.IsAttackActive && !wasActive.Contains(a) && Time.time - lastParry > 0.6f) { lastParry = Time.time; if (Random.value < 0.8f) { rmbTap = true; nextClick = Time.time + 0.25f; } }
            }
            wasActive = new HashSet<EnemyAttack>(FindObjectsByType<EnemyAttack>().Where(a => a.IsAttackActive));

            // 잡기 · 불길처럼 패링이 안 되는 공격은 굴러서 피함
            // (원거리 도깨비불은 제외: 피하면 다시 멀어져서 영영 못 잡음)
            bool unparryable = enemies.Any(e => (e.GetComponent<EnemyGrabAttack>() || e.GetComponent<EnemyBreathAttack>()) && e.GetComponent<IEnemyAttack>().IsBusy && Flat(e.transform.position, pp) < 3f);
            if (unparryable && Time.time - lastDodge > 1.5f)
            {
                lastDodge = Time.time; hold.Add(Key.S); Tap(Key.C);
                yield return null; yield return null; continue;
            }

            var target = enemies.OrderBy(e => Flat(e.transform.position, pp)).FirstOrDefault();
            if (target == null) { yield return null; continue; }
            var col = target.GetComponent<Collider>();
            float reach = 1.4f + Mathf.Max(col.bounds.extents.x, col.bounds.extents.z);
            float dist = Flat(col.bounds.center, pp);
            Vector3 to = col.bounds.center - pp; to.y = 0f;
            Steer(col.bounds.center, 150f);          // 카메라가 노리는 적 쪽으로 천천히 돌아감 (주인공 뒤에서 보는 시점)

            if (dist > reach)
            {
                MoveDir(to, camYaw);
                if (dist > 7f) hold.Add(Key.LeftShift);
            }
            else if (Vector3.Angle(player.transform.forward, to) > 30f && !player.GetComponent<PlayerAttack>().IsAttacking)
                MoveDir(to, camYaw);                 // 베기 전에 몸을 적 쪽으로 돌림
            else if (!threatened && Time.time >= nextClick)
            {
                if (Time.time > nextCharge)          // 가끔 차지 베기
                {
                    nextCharge = Time.time + 14f;
                    lmbHold = true; yield return new WaitForSeconds(1.3f); lmbHold = false;
                    nextClick = Time.time + 1.2f;
                }
                else if (Time.time > nextShowRoll)   // 가끔 옆으로 굴렀다가 회피 공격
                {
                    nextShowRoll = Time.time + 9f;
                    hold.Add(Random.value < 0.5f ? Key.A : Key.D); Tap(Key.C);
                    yield return new WaitForSeconds(0.55f);
                    lmbTap = true;
                    nextClick = Time.time + 0.9f;
                }
                else   // 3연타 뒤에는 잠깐 숨 고르기, 클릭 간격도 조금씩 다르게
                {
                    lmbTap = true;
                    combo = (combo + 1) % 3;
                    nextClick = Time.time + (combo == 0 ? Random.Range(0.55f, 0.95f) : Random.Range(0.32f, 0.45f));
                }
            }
            yield return null;
        }
        hold.Clear();
    }

    // 머리카락 예고선이 내 쪽을 지나면 선에서 수직으로 멀어지는 방향, 물기둥 원 안이면 원 밖으로. 안 걸리면 zero.
    private static Vector3 BossDodgeDir(Vector3 pp)
    {
        pp.y = 0f;
        foreach (var lr in FindObjectsByType<LineRenderer>())
        {
            if (lr.name != "HairTelegraph" || lr.positionCount < 2) continue;
            Vector3 a = lr.GetPosition(0), b = lr.GetPosition(lr.positionCount - 1); a.y = b.y = 0f;
            Vector3 d = (b - a).normalized;
            Vector3 off = pp - a - d * Mathf.Clamp(Vector3.Dot(pp - a, d), 0f, (b - a).magnitude);
            if (off.magnitude > 2.2f) continue;
            Vector3 side = Vector3.Cross(Vector3.up, d);
            return Vector3.Dot(off, side) >= 0f ? side : -side;
        }
        var ring = GameObject.Find("PillarIndicator");
        if (ring == null) return Vector3.zero;
        Vector3 c = ring.transform.position; c.y = 0f;
        Vector3 away = pp - c;
        if (away.magnitude > ring.transform.localScale.x * 0.5f + 1.2f) return Vector3.zero;
        return away.sqrMagnitude > 0.01f ? away.normalized : Vector3.right;
    }

    // 2스테이지에서 대비 곁에 대기 중인 궁녀(추적이 꺼져 있음)는 노리지 않음
    private static bool Engaged(EnemyHealth e)
    {
        var chase = e.GetComponent<EnemyChase>();
        return chase == null || chase.enabled;
    }

    // 영상이 끊기지 않게: 체력이 절반 아래로 내려가면 조용히 채움 (shortcut: 촬영 전용, 실제 게임엔 없음)
    private static void KeepAlive(PlayerMovement p)
    {
        var h = p.GetComponent<PlayerHealth>();
        // 궁녀 여럿이 한꺼번에 때리면 한 프레임에 크게 깎여서, 넉넉하게 70% 아래면 채움
        if (h == null || h.IsDead || h.CurrentHealth > h.MaxHealth * 0.7f) return;
        typeof(PlayerHealth).GetField("currentHealth", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(h, h.MaxHealth);
    }
}
#endif

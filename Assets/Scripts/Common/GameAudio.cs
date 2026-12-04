using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// 효과음: Resources/Audio/<이름> 을 이름으로 불러 2D 로 한 번 재생 (씬마다 AudioSource 를 연결하지 않아도 되게)
public static class Sfx
{
    private static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();
    private static AudioSource source;

    public static void Play(string name, float volume = 1f)
    {
        AudioClip clip = Load(name);
        if (clip == null)
            return;
        if (source == null)
        {
            var go = new GameObject("Sfx");
            Object.DontDestroyOnLoad(go);
            source = go.AddComponent<AudioSource>();
            source.playOnAwake = false;
        }
        source.PlayOneShot(clip, volume * PauseMenu.SfxVolume);
    }

    public static AudioClip Load(string name)
    {
        if (!cache.TryGetValue(name, out AudioClip clip))
            cache[name] = clip = Resources.Load<AudioClip>("Audio/" + name);
        return clip;
    }
}

// 배경음악: 씬 이름으로 곡을 고르고, 보스전처럼 바꿀 땐 Bgm.Play 로 부름. 곡이 바뀌면 1초 동안 겹쳐 바뀜
public class Bgm : MonoBehaviour
{
    private const float BaseVolume = 0.35f;
    private const float FadeTime = 1f;
    private static float Volume => BaseVolume * PauseMenu.BgmVolume;   // 옵션 창의 배경 음악 크기 반영

    private static Bgm instance;
    private AudioSource source;
    private string current;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Init()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        Play(ForScene(SceneManager.GetActiveScene().name));
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode) => Play(ForScene(scene.name));

    private static string ForScene(string scene)
    {
        if (scene == "Title") return "bgm_title";
        if (scene.StartsWith("HumanWorld")) return "bgm_village";
        if (scene.StartsWith("BossMap")) return "bgm_spirit_world";
        return null;
    }

    public static void Play(string name)
    {
        if (string.IsNullOrEmpty(name))
            return;
        if (instance == null)
        {
            var go = new GameObject("Bgm");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Bgm>();
            instance.source = go.AddComponent<AudioSource>();
            instance.source.loop = true;
            instance.source.playOnAwake = false;
            instance.source.ignoreListenerPause = true;   // 옵션 창이 열려 효과음이 멈춰도 음악은 계속
        }
        if (instance.current == name)
            return;
        instance.current = name;
        instance.StopAllCoroutines();
        instance.StartCoroutine(instance.Switch(Sfx.Load(name)));
    }

    // 옵션 창에서 배경 음악 크기를 바꾸면 바로 적용 (곡이 바뀌는 중이면 그 끝에 적용됨)
    public static void ApplyVolume()
    {
        if (instance != null && instance.source.isPlaying) instance.source.volume = Volume;
    }

    private IEnumerator Switch(AudioClip clip)
    {
        for (float v = source.volume; source.isPlaying && v > 0f; v -= Time.unscaledDeltaTime * Volume / FadeTime)
        {
            source.volume = v;
            yield return null;
        }
        source.clip = clip;
        if (clip == null)
            yield break;
        source.Play();
        for (float v = 0f; v < Volume; v += Time.unscaledDeltaTime * Volume / FadeTime)
        {
            source.volume = v;
            yield return null;
        }
        source.volume = Volume;
    }
}

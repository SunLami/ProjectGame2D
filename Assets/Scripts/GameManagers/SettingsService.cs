using System;
using UnityEngine;

public readonly struct SettingsSnapshot
{
    public SettingsSnapshot(float sfxVolume, float musicVolume, bool fullScreen)
    {
        SfxVolume = sfxVolume;
        MusicVolume = musicVolume;
        FullScreen = fullScreen;
    }

    public float SfxVolume { get; }
    public float MusicVolume { get; }
    public bool FullScreen { get; }
}

[DefaultExecutionOrder(-1000)]
public sealed class SettingsService : MonoBehaviour
{
    private const string SfxVolumeKey = "Settings_SfxVolume";
    private const string MusicVolumeKey = "Settings_MusicVolume";
    private const string FullScreenKey = "Settings_FullScreen";

    public static SettingsService Instance { get; private set; }

    public SettingsSnapshot Current { get; private set; }

    public event Action<SettingsSnapshot> Changed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
            return;

        GameObject serviceObject = new(nameof(SettingsService));
        serviceObject.AddComponent<SettingsService>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        Current = Load();
        ApplyAudioSettings();
        ApplyDisplayMode(Current.FullScreen, resizeWindow: false);
    }

    public void SetSfxVolume(float value)
    {
        Replace(new SettingsSnapshot(Mathf.Clamp01(value), Current.MusicVolume, Current.FullScreen));
    }

    public void SetMusicVolume(float value)
    {
        Replace(new SettingsSnapshot(Current.SfxVolume, Mathf.Clamp01(value), Current.FullScreen));
    }

    public void SetFullScreen(bool value)
    {
        Replace(new SettingsSnapshot(Current.SfxVolume, Current.MusicVolume, value));
    }

    public void Restore(SettingsSnapshot snapshot)
    {
        Replace(new SettingsSnapshot(
            Mathf.Clamp01(snapshot.SfxVolume),
            Mathf.Clamp01(snapshot.MusicVolume),
            snapshot.FullScreen));
    }

    public void Save()
    {
        PlayerPrefs.SetFloat(SfxVolumeKey, Current.SfxVolume);
        PlayerPrefs.SetFloat(MusicVolumeKey, Current.MusicVolume);
        PlayerPrefs.SetInt(FullScreenKey, Current.FullScreen ? 1 : 0);
        PlayerPrefs.Save();
    }

    public void ApplyAudioSettings()
    {
        SoundFXManager.SetVolume(Current.SfxVolume);
        MusicManager.SetVolume(Current.MusicVolume);
    }

    private void Replace(SettingsSnapshot next)
    {
        bool displayModeChanged = next.FullScreen != Current.FullScreen;
        Current = next;
        ApplyAudioSettings();
        if (displayModeChanged)
            ApplyDisplayMode(next.FullScreen, resizeWindow: true);
        Changed?.Invoke(Current);
    }

    /// <summary>Full screen always uses the display's native resolution. Setting only
    /// Screen.fullScreen keeps whatever size Unity last saved (for example an old window or an
    /// ultrawide display), which letterboxes the game (D-126).</summary>
    private static void ApplyDisplayMode(bool fullScreen, bool resizeWindow)
    {
        if (Application.isEditor)
            return;

        int displayWidth = Display.main.systemWidth;
        int displayHeight = Display.main.systemHeight;

        if (fullScreen)
        {
            int height = Application.platform == RuntimePlatform.OSXPlayer
                ? HeightBelowNotch(displayWidth, displayHeight)
                : displayHeight;
            Screen.SetResolution(displayWidth, height, FullScreenMode.FullScreenWindow);
        }
        else if (resizeWindow)
        {
            // Leave room for the title bar and Dock/taskbar, and keep the 16:9 authoring ratio.
            float scale = Mathf.Min(displayWidth * 0.8f / 16f, displayHeight * 0.8f / 9f);
            Screen.SetResolution(
                Mathf.RoundToInt(scale * 16f), Mathf.RoundToInt(scale * 9f), FullScreenMode.Windowed);
        }
        else
        {
            Screen.fullScreen = false;
        }
    }

    /// <summary>MacBook displays with a notch are a 16:10 area plus a thin strip beside the notch
    /// (for example 3456x2160 of 3456x2234). macOS keeps full-screen apps below that strip, so
    /// rendering the full panel height is shrunk to fit and leaves bars on both sides.</summary>
    internal static int HeightBelowNotch(int displayWidth, int displayHeight)
    {
        int usableHeight = Mathf.RoundToInt(displayWidth * 10f / 16f);
        float strip = (float)(displayHeight - usableHeight) / Mathf.Max(1, usableHeight);
        return strip > 0f && strip < 0.05f ? usableHeight : displayHeight;
    }

    private static SettingsSnapshot Load()
    {
        return new SettingsSnapshot(
            PlayerPrefs.GetFloat(SfxVolumeKey, 1f),
            PlayerPrefs.GetFloat(MusicVolumeKey, 1f),
            PlayerPrefs.GetInt(FullScreenKey, Screen.fullScreen ? 1 : 0) == 1);
    }

    private void OnDestroy()
    {
        if (Instance == this)
            Instance = null;
    }
}

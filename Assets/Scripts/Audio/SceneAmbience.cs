using System.Collections.Generic;
using UnityEngine;

/// <summary>Scene-level ambience: one or two looping beds (through the SFX channel, so the Settings SFX volume applies) plus
/// the fallback footstep surface used when the tile under the player carries no clip. Put one per scene (or arena).
/// The scene's <see cref="SfxSceneProfile"/> (Resources/Audio/SfxScenes, matched by scene name) overrides the
/// serialized values.</summary>
public sealed class SceneAmbience : MonoBehaviour
{
    [SerializeField] private string _bedId = SfxIds.AmbForest;
    [SerializeField] private string _secondBedId = "";
    [SerializeField, Range(0f, 1f)] private float _bedLevel = 0.6f;
    [SerializeField, Range(0f, 1f)] private float _secondBedLevel = 0.4f;
    [SerializeField, Min(0f)] private float _fadeInSeconds = 2f;
    [Tooltip("Footstep SFX id used when the walked tile has no audio clip (empty = SoundFXManager.DefaultFootstepId).")]
    [SerializeField] private string _fallbackFootstepId = "";

    // Enabled ambiences, oldest first. Scene transitions load the incoming scene additively before the outgoing one
    // unloads, so two ambiences overlap for a while; the most recently enabled one owns the footstep surface and the
    // scene mix. (The previous "restore the id I replaced" logic reset MapDuy to silent after MapNhat unloaded,
    // because both scenes used the same id -- D-124.)
    private static readonly List<SceneAmbience> Active = new List<SceneAmbience>();

    private SfxLoopHandle _bed;
    private SfxLoopHandle _second;
    private SfxSceneProfile _profile;

    public string BedId => _bedId;
    public SfxLoopHandle Bed => _bed;
    public string FallbackFootstepId => _fallbackFootstepId;

    public void Configure(string bedId, string secondBedId, float bedLevel, float secondBedLevel, string fallbackFootstepId)
    {
        _bedId = bedId;
        _secondBedId = secondBedId;
        _bedLevel = bedLevel;
        _secondBedLevel = secondBedLevel;
        _fallbackFootstepId = fallbackFootstepId;
        if (Active.Contains(this))
            ApplyOwner();
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() => Active.Clear();

    private void OnEnable()
    {
        _profile = SfxSceneProfile.Find(gameObject.scene.name);
        if (_profile != null)
        {
            _bedId = _profile.bedId;
            _secondBedId = _profile.secondBedId;
            _bedLevel = _profile.bedLevel;
            _secondBedLevel = _profile.secondBedLevel;
            _fadeInSeconds = _profile.fadeInSeconds;
            _fallbackFootstepId = _profile.fallbackFootstepId;
        }

        if (!string.IsNullOrEmpty(_bedId))
            _bed = SoundFXManager.StartLoop(_bedId, _bedLevel, 1f, _fadeInSeconds);
        if (!string.IsNullOrEmpty(_secondBedId))
            _second = SoundFXManager.StartLoop(_secondBedId, _secondBedLevel, 1f, _fadeInSeconds);

        Active.Remove(this);
        Active.Add(this);
        ApplyOwner();
    }

    private void OnDisable()
    {
        _bed?.Stop(1f);
        _second?.Stop(1f);
        _bed = _second = null;
        Active.Remove(this);
        ApplyOwner();
    }

    private static void ApplyOwner()
    {
        Active.RemoveAll(a => a == null);
        SceneAmbience owner = Active.Count > 0 ? Active[Active.Count - 1] : null;
        SoundFXManager.FallbackFootstepId = owner != null ? owner._fallbackFootstepId : null;
        SfxSceneMix.Current = owner != null ? owner._profile : null;
    }
}

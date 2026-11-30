using NUnit.Framework;
using UnityEngine;

/// <summary>D-124: footsteps are never silent in a gameplay map and survive the additive MapNhat -> MapDuy handover
/// (incoming scene enables before the outgoing one unloads).</summary>
public sealed class SceneFootstepPlayModeTests
{
    private GameObject _manager;

    [SetUp]
    public void SetUp()
    {
        Cleanup();
        SoundFXManager.FallbackFootstepId = null;
        SfxSceneMix.Current = null;
        _manager = new GameObject("SoundFXManagerUnderTest");
        _manager.SetActive(false);
        _manager.AddComponent<AudioSource>();
        _manager.AddComponent<SoundFXLibrary>(); // loads the real SfxBanks from Resources
        _manager.AddComponent<SoundFXManager>();
        _manager.SetActive(true);
        SoundFXManager.ClearRecentRequests();
    }

    [TearDown]
    public void TearDown()
    {
        Cleanup();
        SoundFXManager.FallbackFootstepId = null;
        SfxSceneMix.Current = null;
    }

    private static void Cleanup()
    {
        foreach (SceneAmbience a in Object.FindObjectsByType<SceneAmbience>(FindObjectsInactive.Include))
            Object.DestroyImmediate(a.gameObject);
        foreach (SoundFXManager m in Object.FindObjectsByType<SoundFXManager>(FindObjectsInactive.Include))
            Object.DestroyImmediate(m.gameObject);
        if (MapManager.Instance != null)
            Object.DestroyImmediate(MapManager.Instance.gameObject);
    }

    private static SceneAmbience Ambience(string name, string footstep)
    {
        var go = new GameObject(name);
        go.SetActive(false);
        SceneAmbience ambience = go.AddComponent<SceneAmbience>();
        ambience.Configure("", "", 0f, 0f, footstep);
        go.SetActive(true);
        return ambience;
    }

    private static SfxRequest LastRequest()
    {
        Assert.IsNotEmpty(SoundFXManager.RecentRequests);
        return SoundFXManager.RecentRequests[SoundFXManager.RecentRequests.Count - 1];
    }

    [Test]
    public void Footstep_WithoutSceneSurface_PlaysTheDefault()
    {
        SoundFXManager.PlayFootSteps(Vector2.zero, false);

        SfxRequest request = LastRequest();
        Assert.AreEqual(SoundFXManager.DefaultFootstepId, request.Id);
        Assert.IsTrue(request.Played, "Default footstep must resolve to a real clip in the SFX banks");
    }

    [Test]
    public void SameSurfaceHandover_OutgoingSceneDoesNotSilenceIncoming()
    {
        SceneAmbience mapNhat = Ambience("MapNhat_Ambience", SfxIds.StepGrass);
        Ambience("MapDuy_Ambience", SfxIds.StepGrass);
        Object.DestroyImmediate(mapNhat.gameObject); // outgoing scene unloads last

        Assert.AreEqual(SfxIds.StepGrass, SoundFXManager.FallbackFootstepId);
        SoundFXManager.PlayFootSteps(Vector2.zero, true);
        Assert.AreEqual(SfxIds.StepGrass, LastRequest().Id);
        Assert.IsTrue(LastRequest().Played);
    }

    [Test]
    public void IncomingScene_OwnsSurface_AndOutgoingRestoresNothingStale()
    {
        SceneAmbience mapDuy = Ambience("MapDuy_Ambience", SfxIds.StepGrass);
        SceneAmbience arena = Ambience("BossArena_Ambience", SfxIds.StepStone);
        Object.DestroyImmediate(mapDuy.gameObject);
        Assert.AreEqual(SfxIds.StepStone, SoundFXManager.FallbackFootstepId);

        Ambience("MapDuy_Ambience_Return", SfxIds.StepGrass);
        Object.DestroyImmediate(arena.gameObject);
        Assert.AreEqual(SfxIds.StepGrass, SoundFXManager.FallbackFootstepId);
    }
}

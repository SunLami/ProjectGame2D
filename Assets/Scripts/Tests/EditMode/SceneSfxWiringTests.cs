using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>D-124 guard: every build scene that hosts the Player gets its SFX the same way -- SoundFXManager +
/// SoundFXLibrary only from Bootstrap, one SceneAmbience, a scene profile with a footstep surface that exists in the
/// banks, and the Player's footstep animation-event receiver. Catches a new or edited map that would be silent
/// (the MapDuy footstep bug). Reads the scene YAML so no scene has to be opened.</summary>
public sealed class SceneSfxWiringTests
{
    private const string BootstrapPath = "Assets/Scenes/Bootstrap.unity";

    // Scenes that host the Player but are not walkable maps: IntroCutscene is director-driven (Timeline actors play
    // their own footsteps, AudioSfxSystem.md Phase B) and has no ambience bed by design.
    private static readonly HashSet<string> NonMapScenes = new HashSet<string> { "IntroCutscene" };

    private static string Guid<T>() where T : MonoBehaviour
    {
        string[] hits = AssetDatabase.FindAssets(typeof(T).Name + " t:MonoScript");
        foreach (string guid in hits)
        {
            var script = AssetDatabase.LoadAssetAtPath<MonoScript>(AssetDatabase.GUIDToAssetPath(guid));
            if (script != null && script.GetClass() == typeof(T))
                return guid;
        }

        Assert.Fail("MonoScript for " + typeof(T).Name + " not found");
        return null;
    }

    private static bool Has<T>(string sceneText) where T : MonoBehaviour =>
        sceneText.Contains("guid: " + Guid<T>() + ",");

    private static IEnumerable<string> GameplayBuildScenes()
    {
        foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
        {
            if (scene.enabled && !NonMapScenes.Contains(Path.GetFileNameWithoutExtension(scene.path))
                && File.ReadAllText(scene.path).Contains("guid: " + Guid<Player>() + ","))
                yield return scene.path;
        }
    }

    private static Dictionary<string, SfxBank.Row> BankRows()
    {
        var rows = new Dictionary<string, SfxBank.Row>();
        foreach (string guid in AssetDatabase.FindAssets("t:SfxBank", new[] { "Assets/Resources/Audio/SfxBanks" }))
        {
            var bank = AssetDatabase.LoadAssetAtPath<SfxBank>(AssetDatabase.GUIDToAssetPath(guid));
            foreach (SfxBank.Row row in bank.rows)
                rows[row.id] = row;
        }

        return rows;
    }

    private static SfxSceneProfile Profile(string sceneName) =>
        AssetDatabase.FindAssets("t:SfxSceneProfile", new[] { "Assets/Resources/Audio/SfxScenes" })
            .Select(g => AssetDatabase.LoadAssetAtPath<SfxSceneProfile>(AssetDatabase.GUIDToAssetPath(g)))
            .FirstOrDefault(p => p != null && p.sceneName == sceneName);

    [Test]
    public void GameplayScenes_IncludeMapNhatMapDuyAndEveryBossArena()
    {
        List<string> names = GameplayBuildScenes().Select(Path.GetFileNameWithoutExtension).ToList();
        CollectionAssert.Contains(names, "MapNhat");
        CollectionAssert.Contains(names, "MapDuy");
        foreach (string arena in new[] { "BossArena_Earth", "BossArena_Water", "BossArena_Wind" })
        {
            Assert.IsTrue(SceneTravel.IsBossArena(arena));
            CollectionAssert.Contains(names, arena);
        }
    }

    [Test]
    public void Bootstrap_OwnsTheSharedSfxService()
    {
        string text = File.ReadAllText(BootstrapPath);
        Assert.IsTrue(Has<SoundFXManager>(text), "Bootstrap must host SoundFXManager");
        Assert.IsTrue(Has<SoundFXLibrary>(text), "Bootstrap must host SoundFXLibrary");
    }

    [Test]
    public void GameplayScenes_UseBootstrapSfx_AndHaveAmbienceProfileAndFootsteps()
    {
        Dictionary<string, SfxBank.Row> rows = BankRows();
        var failures = new List<string>();
        foreach (string path in GameplayBuildScenes())
        {
            string scene = Path.GetFileNameWithoutExtension(path);
            string text = File.ReadAllText(path);
            if (Has<SoundFXManager>(text) || Has<SoundFXLibrary>(text))
                failures.Add(scene + ": has its own SoundFXManager/SoundFXLibrary (must come from Bootstrap)");
            if (!Has<SceneAmbience>(text))
                failures.Add(scene + ": no SceneAmbience (run Tools/SFX/Install Scene Ambience)");
            if (!Has<PlayerAnimationEvent>(text))
                failures.Add(scene + ": Player has no PlayerAnimationEvent (footstep animation events go nowhere)");

            SfxSceneProfile profile = Profile(scene);
            if (profile == null)
            {
                failures.Add(scene + ": no SfxSceneProfile in Resources/Audio/SfxScenes");
                continue;
            }

            if (string.IsNullOrEmpty(profile.fallbackFootstepId))
                failures.Add(scene + ": profile has no fallbackFootstepId (footsteps rely on the global default)");
            else if (!rows.TryGetValue(profile.fallbackFootstepId, out SfxBank.Row row) || row.clips.Count == 0 || row.clips.Exists(c => c == null))
                failures.Add(scene + ": footstep '" + profile.fallbackFootstepId + "' has no clips in the SFX banks");
            if (string.IsNullOrEmpty(profile.bedId))
                failures.Add(scene + ": profile has no ambience bed");
        }

        Assert.IsEmpty(failures, string.Join("\n", failures));
    }

    [Test]
    public void DefaultFootstep_ExistsInBanks()
    {
        Assert.IsTrue(BankRows().TryGetValue(SoundFXManager.DefaultFootstepId, out SfxBank.Row row));
        Assert.IsNotEmpty(row.clips);
    }

    [Test]
    public void FootstepGain_RunIsLouderThanWalk()
    {
        Assert.Less(SoundFXManager.FootstepGain(false), SoundFXManager.FootstepGain(true));
        Assert.AreEqual(SoundFXManager.WalkFootstepGain, SoundFXManager.FootstepGain(false));
        Assert.AreEqual(SoundFXManager.RunFootstepGain, SoundFXManager.FootstepGain(true));
    }
}

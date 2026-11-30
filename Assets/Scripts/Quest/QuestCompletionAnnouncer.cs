using System.Collections;
using UnityEngine;

/// <summary>Shows QuestDefinition.CompletionMessage in a centred popup once the player is back in
/// normal play. Listens to live completion only, so restoring a save never repeats it.</summary>
public sealed class QuestCompletionAnnouncer : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        var host = new GameObject(nameof(QuestCompletionAnnouncer));
        host.AddComponent<QuestCompletionAnnouncer>();
        DontDestroyOnLoad(host);
    }

    private void OnEnable() => QuestManager.QuestTurnedIn += HandleQuestTurnedIn;
    private void OnDisable() => QuestManager.QuestTurnedIn -= HandleQuestTurnedIn;

    private void HandleQuestTurnedIn(string questId)
    {
        if (QuestManager.Instance?.Catalog != null
            && QuestManager.Instance.Catalog.TryResolve(questId, out QuestDefinition quest)
            && !string.IsNullOrEmpty(quest.CompletionMessage))
            StartCoroutine(ShowWhenPlaying(quest.CompletionMessage));
    }

    private static IEnumerator ShowWhenPlaying(string message)
    {
        // The quest completes while its dialogue or accept popup is still closing.
        yield return null;
        while (GameStateManager.Instance != null && GameStateManager.Instance.CurrentState != GameState.Playing)
        {
            if (GameStateManager.Instance.CurrentState == GameState.MainMenu)
                yield break;
            yield return null;
        }
        WorldMessagePopupUI.ShowAnnouncement(message);
    }
}

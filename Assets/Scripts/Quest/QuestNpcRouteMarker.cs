using UnityEngine;

/// <summary>Placed on a world exit: points quest navigation at this exit for NPCs that live in the
/// destination scene, so the direction arrow works across maps.</summary>
public sealed class QuestNpcRouteMarker : MonoBehaviour
{
    [SerializeField] private string[] _npcIds;

    private void OnEnable()
    {
        foreach (string npcId in _npcIds)
            QuestNpcRegistry.Register(npcId, transform);
    }

    private void OnDisable()
    {
        foreach (string npcId in _npcIds)
            QuestNpcRegistry.Unregister(npcId, transform);
    }
}

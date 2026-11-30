using System;
using UnityEngine;

[Serializable]
public sealed class DialogueChoiceDefinition
{
    [SerializeField] private string _text;
    [SerializeField] private string _nextNodeId;
    [Tooltip("Optional: hide this choice until the quest has been accepted. Empty = always shown.")]
    [SerializeField] private string _requiredAcceptedQuestId;

    public string Text => _text;
    public string NextNodeId => _nextNodeId;
    public string RequiredAcceptedQuestId => _requiredAcceptedQuestId;
}

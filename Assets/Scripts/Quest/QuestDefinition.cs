using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Data-driven quest content. questId is the save contract -- renaming displayName/description
/// never changes it. Read-only at runtime; QuestManager never mutates this asset (progress lives
/// in QuestRuntimeState, see DataDrivenDevelopment.md three-layer model).
/// </summary>
[CreateAssetMenu(fileName = "NewQuestDefinition", menuName = "Game/Quest/Quest Definition")]
public sealed class QuestDefinition : ScriptableObject
{
    [SerializeField] private string _questId;
    [SerializeField] private string _displayName;
    [SerializeField] private string[] _prerequisiteQuestIds;
    [SerializeField] private QuestObjectiveDefinition[] _objectives;
    [SerializeField] private QuestRewardDefinition _rewards;
    [SerializeField] private QuestRewardDefinition _acceptanceSupplies;
    [SerializeField] private bool _showOfferTutorial;
    [SerializeField] private string _autoStartQuestId;
    [Tooltip("Optional: shown in a centred popup once this quest is completed (e.g. the end of an act).")]
    [SerializeField] private string _completionMessage;
    [SerializeField] private bool _isTutorialQuest;
    [SerializeField] private bool _isMainQuest;
    [Tooltip("Presentation category used to place Daily Quests after Main and Side Quests. Daily reset/generation is owned by a future system.")]
    [SerializeField] private bool _isDailyQuest;
    [Tooltip("Development-only content. It is excluded from save/restore and unavailable in non-development builds.")]
    [SerializeField] private bool _isDebugQuest;

    [Tooltip("Stable npcId that offers this quest while it is Available.")]
    [SerializeField] private string _giverNpcId;

    [Tooltip("Prevent restarting quests that supply items or world state on acceptance.")]
    [SerializeField] private bool _preventAbandon;

    [Tooltip("Stable npcId that accepts turn-in while this quest is ReadyToTurnIn.")]
    [SerializeField] private string _turnInNpcId;

    [Tooltip("Turns in itself the instant its objectives become ReadyToTurnIn, with no NPC visit "
        + "required -- for a quest whose completion is itself the signal (e.g. \"equip a weapon\"), "
        + "as opposed to one meant to be handed in face-to-face.")]
    [SerializeField] private bool _autoTurnIn;
    [SerializeField] private bool _objectivesInAnyOrder;

    [Tooltip("QuestTracker line while this quest is Available and nothing is in progress: who to "
        + "meet and where. Presentation only -- the quest is still accepted through the giver's dialogue.")]
    [SerializeField, TextArea] private string _offerDirections;
    [Tooltip("QuestTracker/QuestLog line naming who receives the turn-in and where (shown at READY).")]
    [SerializeField, TextArea] private string _turnInDirections;

    public string OfferDirections => _offerDirections;
    public string TurnInDirections => _turnInDirections;
    public string QuestId => _questId;
    public string DisplayName => _displayName;
    public IReadOnlyList<string> PrerequisiteQuestIds => _prerequisiteQuestIds ?? Array.Empty<string>();
    public IReadOnlyList<QuestObjectiveDefinition> Objectives => _objectives ?? Array.Empty<QuestObjectiveDefinition>();
    public QuestRewardDefinition Rewards => _rewards;
    public QuestRewardDefinition AcceptanceSupplies => _acceptanceSupplies;
    public bool ShowOfferTutorial => _showOfferTutorial;
    public string AutoStartQuestId => _autoStartQuestId;
    public string CompletionMessage => _completionMessage;
    public bool IsTutorialQuest => _isTutorialQuest;
    public bool IsMainQuest => _isMainQuest;
    public bool IsDailyQuest => _isDailyQuest;
    public bool IsDebugQuest => _isDebugQuest;
    public string GiverNpcId => _giverNpcId;
    public bool CanAbandon => !_preventAbandon && !string.IsNullOrEmpty(_giverNpcId);
    public string TurnInNpcId => _turnInNpcId;
    public bool AutoTurnIn => _autoTurnIn;
    public bool ObjectivesInAnyOrder => _objectivesInAnyOrder;
}

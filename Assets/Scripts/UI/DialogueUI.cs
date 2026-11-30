using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public sealed class DialogueUI : MonoBehaviour
{
    public static DialogueUI Instance { get; private set; }

    [Header("Presentation")]
    [SerializeField] private GameObject _root;
    [SerializeField] private Image _portrait;
    [SerializeField] private TMP_Text _speakerName;
    [SerializeField] private TMP_Text _bodyText;
    [SerializeField] private Vector2 _bodyTextWithChoicesPosition = new(98f, 45f);
    [SerializeField] private Vector2 _bodyTextWithChoicesSize = new(360f, 28f);
    [SerializeField] private float _bodyTextWithChoicesFontSize = 12f;
    [SerializeField] private Vector2 _bodyTextWithoutChoicesPosition = new(98f, -7f);
    [SerializeField] private Vector2 _bodyTextWithoutChoicesSize = new(360f, 96f);
    [SerializeField] private float _bodyTextWithoutChoicesFontSize = 14f;
    [SerializeField] private GameObject _continueIndicator;
    [SerializeField] private Transform _choiceRoot;
    [SerializeField] private Button _choiceTemplate;
    [SerializeField, Min(1f)] private float _charactersPerSecond = 42f;

    [Header("Node Transition")]
    [Tooltip("The box that pops when a new speaker/line appears. Defaults to the root panel.")]
    [SerializeField] private RectTransform _panelTransform;
    [SerializeField, Range(0.5f, 1f)] private float _nodeTransitionPunchScale = 0.92f;
    [SerializeField, Min(0.01f)] private float _nodeTransitionPunchDuration = 0.16f;

    private readonly List<Button> _choiceButtons = new();
    private DialogueDefinition _definition;
    private DialogueNodeDefinition _currentNode;
    private Action<string> _completed;
    private Coroutine _typewriter;
    private Coroutine _panelPunch;
    private Vector3 _panelBaseScale = Vector3.one;
    private bool _isRevealing;
    private DialogueHudGroup _hiddenHudGroup;
    private bool _hudWasActive;

    public bool IsOpen => _root != null && _root.activeSelf;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        if (_panelTransform == null)
            _panelTransform = _root.transform as RectTransform;
        if (_panelTransform != null)
            _panelBaseScale = _panelTransform.localScale;
        _root.SetActive(false);
        foreach (Button slot in _choiceRoot.GetComponentsInChildren<Button>(true))
            slot.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!IsOpen)
            return;

        bool confirm = Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
        confirm |= Keyboard.current != null && (Keyboard.current.spaceKey.wasPressedThisFrame || Keyboard.current.enterKey.wasPressedThisFrame);
        if (confirm && !IsPointerOverChoice())
            Continue();

        bool cancel = Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;
        cancel |= Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame;
        if (cancel)
            Close(false);
    }

    public bool Open(DialogueDefinition definition, Action<string> completed = null)
    {
        if (definition == null || GameStateManager.Instance == null)
            return false;

        // Cutscene state is allowed so Timeline-driven dialogue (e.g. GameplayTimelineController
        // pausing a PlayableDirector mid-cutscene) can reuse this same presentation instead of a
        // parallel dialogue UI. GameState's Push/Pop stack unwinds back to Cutscene on Close().
        GameState currentState = GameStateManager.Instance.CurrentState;
        if ((currentState != GameState.Playing && currentState != GameState.Cutscene)
            || !definition.TryGetNode(definition.InitialNodeId, out DialogueNodeDefinition initial))
            return false;

        _definition = definition;
        _completed = completed;
        HideOtherHud();
        _root.SetActive(true);
        GameStateManager.Instance.PushState(GameState.Dialogue);
        ShowNode(initial);
        return true;
    }

    public void Continue()
    {
        if (!IsOpen || _currentNode == null)
            return;
        if (_isRevealing)
        {
            FinishReveal();
            return;
        }
        if (_currentNode.Choices.Count > 0)
            return;
        if (!string.IsNullOrEmpty(_currentNode.NextNodeId)
            && _definition.TryGetNode(_currentNode.NextNodeId, out DialogueNodeDefinition next))
        {
            ShowNode(next);
            return;
        }
        Close(true);
    }

    public void Close(bool reportCompletion)
    {
        if (!IsOpen)
            return;

        string outcome = reportCompletion ? _currentNode?.OutcomeId : null;
        if (_typewriter != null)
            StopCoroutine(_typewriter);
        _typewriter = null;
        if (_panelPunch != null)
            StopCoroutine(_panelPunch);
        _panelPunch = null;
        if (_panelTransform != null)
            _panelTransform.localScale = _panelBaseScale;
        _isRevealing = false;
        ClearChoices();
        _root.SetActive(false);
        _definition = null;
        _currentNode = null;
        Action<string> completed = _completed;
        _completed = null;
        RestoreOtherHud();
        GameStateManager.Instance?.ReturnToPreviousState();
        if (reportCompletion)
            completed?.Invoke(outcome ?? string.Empty);
    }

    private void ShowNode(DialogueNodeDefinition node)
    {
        _currentNode = node;
        ClearChoices();
        _speakerName.text = node.SpeakerName;
        _portrait.sprite = node.Portrait;
        _portrait.enabled = node.Portrait != null;
        ApplyBodyLayout(node.Choices.Count > 0);
        _bodyText.text = node.Text ?? string.Empty;
        _bodyText.maxVisibleCharacters = 0;
        _continueIndicator.SetActive(false);
        _typewriter = StartCoroutine(RevealText());
        PunchPanel();
    }

    /// <summary>Quick scale-down-then-spring-back pop so each new line reads as a fresh beat,
    /// not just a text swap inside a static box.</summary>
    private void PunchPanel()
    {
        if (_panelTransform == null)
            return;
        if (_panelPunch != null)
            StopCoroutine(_panelPunch);
        _panelPunch = StartCoroutine(PunchPanelRoutine());
    }

    private IEnumerator PunchPanelRoutine()
    {
        float elapsed = 0f;
        while (elapsed < _nodeTransitionPunchDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / _nodeTransitionPunchDuration);
            // Ease-out back: dip to _nodeTransitionPunchScale immediately, then overshoot past 1
            // before settling, so the pop reads as a spring rather than a linear resize.
            float eased = 1f - Mathf.Pow(1f - t, 3f);
            float scale = Mathf.Lerp(_nodeTransitionPunchScale, 1f, eased);
            _panelTransform.localScale = new Vector3(
                _panelBaseScale.x * scale,
                _panelBaseScale.y * scale,
                _panelBaseScale.z);
            yield return null;
        }
        _panelTransform.localScale = _panelBaseScale;
        _panelPunch = null;
    }

    private void ApplyBodyLayout(bool hasChoices)
    {
        RectTransform bodyRect = _bodyText.rectTransform;
        bodyRect.anchoredPosition = hasChoices
            ? _bodyTextWithChoicesPosition
            : _bodyTextWithoutChoicesPosition;
        bodyRect.sizeDelta = hasChoices
            ? _bodyTextWithChoicesSize
            : _bodyTextWithoutChoicesSize;
        _bodyText.enableAutoSizing = true;
        _bodyText.fontSizeMin = 12f;
        _bodyText.fontSizeMax = hasChoices
            ? _bodyTextWithChoicesFontSize
            : _bodyTextWithoutChoicesFontSize;
        _bodyText.enableWordWrapping = true;
        _bodyText.overflowMode = TextOverflowModes.Ellipsis;
        _choiceRoot.gameObject.SetActive(hasChoices);
    }

    private IEnumerator RevealText()
    {
        _isRevealing = true;
        _bodyText.ForceMeshUpdate();
        int count = _bodyText.textInfo.characterCount;
        float delay = 1f / _charactersPerSecond;
        for (int visible = 1; visible <= count; visible++)
        {
            _bodyText.maxVisibleCharacters = visible;
            if (visible % 3 == 1)
                SoundFXManager.PlaySfx(SfxIds.UiDialogueBlip);
            yield return new WaitForSecondsRealtime(delay);
        }
        FinishReveal();
    }

    private void FinishReveal()
    {
        if (_typewriter != null)
            StopCoroutine(_typewriter);
        _typewriter = null;
        _isRevealing = false;
        _bodyText.maxVisibleCharacters = int.MaxValue;
        BuildChoices();
        _continueIndicator.SetActive(_currentNode.Choices.Count == 0);
    }

    private void BuildChoices()
    {
        Button[] slots = _choiceRoot.GetComponentsInChildren<Button>(true);
        int slotIndex = 0;
        foreach (DialogueChoiceDefinition choice in _currentNode.Choices)
        {
            if (!IsChoiceUnlocked(choice))
                continue;
            if (slotIndex >= slots.Length)
                break;
            Button button = slots[slotIndex++];
            button.gameObject.SetActive(true);
            TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
            label.text = choice.Text;
            label.enableWordWrapping = false;
            label.overflowMode = TextOverflowModes.Ellipsis;
            string nextNodeId = choice.NextNodeId;
            button.onClick.RemoveAllListeners();
            button.onClick.AddListener(() => SelectChoice(nextNodeId));
            _choiceButtons.Add(button);
        }

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_choiceRoot as RectTransform);
    }

    private static bool IsChoiceUnlocked(DialogueChoiceDefinition choice) =>
        string.IsNullOrEmpty(choice.RequiredAcceptedQuestId)
        || (QuestManager.Instance != null
            && QuestManager.Instance.GetStatus(choice.RequiredAcceptedQuestId)
                is QuestStatus.Active or QuestStatus.ReadyToTurnIn or QuestStatus.Completed);

    private void SelectChoice(string nextNodeId)
    {
        if (_definition.TryGetNode(nextNodeId, out DialogueNodeDefinition next))
            ShowNode(next);
    }

    private void ClearChoices()
    {
        foreach (Button button in _choiceButtons)
        {
            if (button == null)
                continue;
            button.GetComponent<DialogueChoiceHighlight>()?.ResetState();
            button.onClick.RemoveAllListeners();
            button.gameObject.SetActive(false);
        }
        _choiceButtons.Clear();
        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(_choiceRoot as RectTransform);
    }

    private bool IsPointerOverChoice()
    {
        foreach (Button button in _choiceButtons)
            if (button != null && button.IsActive() && button.transform is RectTransform rect
                && RectTransformUtility.RectangleContainsScreenPoint(rect, Mouse.current?.position.ReadValue() ?? Vector2.zero))
                return true;
        return false;
    }

    private void HideOtherHud()
    {
        _hiddenHudGroup = FindAnyObjectByType<DialogueHudGroup>(FindObjectsInactive.Include);
        if (_hiddenHudGroup == null)
            return;
        _hudWasActive = _hiddenHudGroup.gameObject.activeSelf;
        _hiddenHudGroup.gameObject.SetActive(false);
    }

    private void RestoreOtherHud()
    {
        if (_hiddenHudGroup == null)
            return;

        // During Play Mode shutdown or scene teardown the remembered HUD can already be in the
        // destruction queue. Reactivating it at that point produces a Unity lifecycle error.
        if (!Application.isPlaying || !_hiddenHudGroup.gameObject.scene.isLoaded)
        {
            _hiddenHudGroup = null;
            return;
        }

        _hiddenHudGroup.gameObject.SetActive(_hudWasActive);
        _hiddenHudGroup = null;
    }

    private void OnDestroy()
    {
        RestoreOtherHud();
        if (Instance == this)
            Instance = null;
    }
}

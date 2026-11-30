using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Read-only notes window opened from Wigheard's dialogue. GameStateManager owns open/close
/// (Escape included), so the window only mirrors GameplayMenuPage.Encyclopedia. The prefab is a base
/// layout: restyle its Images freely, but keep the serialized references below assigned.</summary>
public sealed class GameEncyclopediaUI : MonoBehaviour
{
    public const string OpenOutcomeId = "encyclopedia.open";
    private const string PrefabResource = "UI/Encyclopedia/GameEncyclopediaUI";
    private const string NormalTabResource = "UI/Encyclopedia/LightFantasy/encyclopedia_tab_normal_v1";
    private const string SelectedTabResource = "UI/Encyclopedia/LightFantasy/encyclopedia_tab_selected_v2";

    [SerializeField] private GameEncyclopediaDefinition _definition;
    [SerializeField] private GameObject _window;
    [SerializeField] private Button _closeButton;
    [SerializeField] private Transform _pageListContent;
    [SerializeField] private Button _pageButtonTemplate;
    [SerializeField] private TMP_Text _pageTitle;
    [SerializeField] private TMP_Text _pageBody;
    [SerializeField] private Image _pageImage;
    [SerializeField] private ScrollRect _bodyScroll;
    private static GameEncyclopediaUI _instance;
    private GameStateManager _state;
    private readonly List<Button> _pageButtons = new();
    private Sprite _normalTabSprite;
    private Sprite _selectedTabSprite;

    public bool IsOpen => _state != null && _state.CurrentState == GameState.GameplayMenu
        && _state.CurrentMenuPage == GameplayMenuPage.Encyclopedia;

    public static bool Open()
    {
        GameStateManager state = GameStateManager.Instance;
        if (state == null || state.CurrentState != GameState.Playing)
            return false;

        if (_instance == null)
        {
            GameEncyclopediaUI prefab = Resources.Load<GameEncyclopediaUI>(PrefabResource);
            if (prefab == null)
            {
                Debug.LogError($"GameEncyclopediaUI prefab is missing at Resources/{PrefabResource}.");
                return false;
            }
            _instance = Instantiate(prefab);
        }

        state.OpenMenu(GameplayMenuPage.Encyclopedia);
        return _instance.IsOpen;
    }

    private void Awake()
    {
        _normalTabSprite = Resources.Load<Sprite>(NormalTabResource);
        _selectedTabSprite = Resources.Load<Sprite>(SelectedTabResource);
        _closeButton.onClick.AddListener(Close);
        _pageButtonTemplate.gameObject.SetActive(false);
        SetButtonArt(_pageButtonTemplate, _normalTabSprite);
        _window.SetActive(false);

        if (_definition == null)
            return;
        for (int i = 0; i < _definition.Pages.Count; i++)
        {
            int index = i;
            Button button = Instantiate(_pageButtonTemplate, _pageListContent);
            button.GetComponentInChildren<TMP_Text>(true).text = _definition.Pages[i].Title;
            button.onClick.AddListener(() => ShowPage(index));
            _pageButtons.Add(button);
            button.gameObject.SetActive(true);
        }
    }

    private void OnEnable()
    {
        _state = GameStateManager.Instance;
        if (_state != null)
            _state.StateChanged += HandleStateChanged;
        Refresh();
    }

    private void OnDisable()
    {
        if (_state != null)
            _state.StateChanged -= HandleStateChanged;
    }

    private void OnDestroy()
    {
        if (_instance == this)
            _instance = null;
    }

    private void Close()
    {
        if (IsOpen)
            _state.ReturnToPreviousState();
    }

    private void HandleStateChanged(GameStateChange change) => Refresh();

    private void Refresh()
    {
        bool open = IsOpen;
        if (open && !_window.activeSelf)
            ShowPage(0);
        _window.SetActive(open);
    }

    private void ShowPage(int index)
    {
        bool hasPage = _definition != null && index >= 0 && index < _definition.Pages.Count;
        GameEncyclopediaDefinition.Page page = hasPage ? _definition.Pages[index] : null;
        _pageTitle.text = page?.Title ?? string.Empty;
        _pageBody.text = page?.Body ?? string.Empty;
        _pageImage.sprite = page?.Image;
        _pageImage.gameObject.SetActive(page?.Image != null);
        for (int i = 0; i < _pageButtons.Count; i++)
        {
            SetButtonArt(_pageButtons[i], i == index ? _selectedTabSprite : _normalTabSprite);
        }
        _bodyScroll.verticalNormalizedPosition = 1f;
    }

    private static void SetButtonArt(Button button, Sprite sprite)
    {
        Image image = button.targetGraphic as Image ?? button.GetComponent<Image>();
        if (image == null || sprite == null)
            return;
        image.sprite = sprite;
        image.type = Image.Type.Simple;
        image.color = Color.white;
    }
}

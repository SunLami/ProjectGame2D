using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Builds the base Game Encyclopedia prefab with plain colours, ready to be reskinned.
/// Refuses to overwrite an existing prefab so finished art is never lost.</summary>
public static class GameEncyclopediaUIBuilder
{
    private const string PrefabPath = "Assets/Resources/UI/Encyclopedia/GameEncyclopediaUI.prefab";
    private const string DefinitionPath = "Assets/Game/Encyclopedia/GameEncyclopedia.asset";
    private const string ArtPath = "Assets/Resources/UI/Encyclopedia/LightFantasy/";
    private static readonly Color Board = new(0.10f, 0.09f, 0.08f, 0.98f);
    private static readonly Color Panel = new(0.16f, 0.14f, 0.12f, 1f);
    private static readonly Color Gold = new(0.87f, 0.78f, 0.59f, 1f);

    [MenuItem("Tools/ProjectGame2D/UI/Build Game Encyclopedia Base")]
    public static void Build()
    {
        if (File.Exists(PrefabPath))
        {
            Debug.LogWarning($"{PrefabPath} already exists; delete it first to rebuild the base.");
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(PrefabPath));
        Directory.CreateDirectory(Path.GetDirectoryName(DefinitionPath));
        AssetDatabase.Refresh();

        var definition = AssetDatabase.LoadAssetAtPath<GameEncyclopediaDefinition>(DefinitionPath);
        if (definition == null)
        {
            definition = ScriptableObject.CreateInstance<GameEncyclopediaDefinition>();
            var content = new SerializedObject(definition);
            SerializedProperty pages = content.FindProperty("_pages");
            pages.arraySize = 1;
            pages.GetArrayElementAtIndex(0).FindPropertyRelative("_title").stringValue = "Materials";
            pages.GetArrayElementAtIndex(0).FindPropertyRelative("_body").stringValue = "The notes will be added here.";
            content.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(definition, DefinitionPath);
        }

        var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Fonts/DigitalDisco SDF v3.asset");
        var root = new GameObject("GameEncyclopediaUI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
            typeof(GraphicRaycaster), typeof(GameEncyclopediaUI));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 225;
        PopupViewportFit.ConfigureCanvas(root.GetComponent<CanvasScaler>());

        GameObject window = Box("Window", root.transform, new Color(0f, 0f, 0f, 0.55f));
        Stretch(window, 0f, 0f, 0f, 0f);
        GameObject board = Box("Board", window.transform, Board);
        Place(board, Vector2.zero, new Vector2(1400f, 820f));
        PopupViewportFit.Configure(board, new Vector2(1400f, 820f));
        Image boardImage = board.GetComponent<Image>();
        boardImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + "encyclopedia_board_v1.png");
        boardImage.color = Color.white;
        boardImage.preserveAspect = false;

        TMP_Text heading = Label("Heading", board.transform, font, 44f, Gold, TextAlignmentOptions.Center);
        heading.text = "GAME ENCYCLOPEDIA";
        heading.enableAutoSizing = true;
        heading.fontSizeMin = 20f;
        heading.fontSizeMax = 40f;
        Place(heading.gameObject, new Vector2(0f, 364f), new Vector2(280f, 44f));

        Button close = MakeButton("CloseButton", board.transform, font, string.Empty, 30f);
        Place(close.gameObject, new Vector2(612f, 362f), new Vector2(48f, 48f));
        Image closeImage = close.GetComponent<Image>();
        closeImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + "encyclopedia_close_v1.png");
        closeImage.color = Color.white;

        TMP_Text closeLabel = close.GetComponentInChildren<TMP_Text>(true);
        if (closeLabel != null)
            closeLabel.enabled = false;

        GameObject list = Box("PageList", board.transform, Panel);
        Place(list, new Vector2(-480f, -40f), new Vector2(360f, 680f));
        Image listImage = list.GetComponent<Image>();
        listImage.color = Color.clear;
        listImage.raycastTarget = false;
        Transform listContent = Scroll(list, out _);
        Button template = MakeButton("PageButtonTemplate", listContent, font, "Page", 26f);
        template.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;
        Image templateImage = template.GetComponent<Image>();
        templateImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + "encyclopedia_tab_normal_v1.png");
        templateImage.type = Image.Type.Simple;
        templateImage.color = Color.white;

        GameObject page = Box("Page", board.transform, Panel);
        Place(page, new Vector2(200f, -40f), new Vector2(920f, 680f));
        Image pageImage = page.GetComponent<Image>();
        pageImage.color = Color.clear;
        pageImage.raycastTarget = false;
        TMP_Text title = Label("PageTitle", page.transform, font, 36f, Gold, TextAlignmentOptions.Left);
        Place(title.gameObject, new Vector2(0f, 280f), new Vector2(840f, 48f));
        GameObject divider = Box("PageDivider", page.transform, Color.white);
        Image dividerImage = divider.GetComponent<Image>();
        dividerImage.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(ArtPath + "encyclopedia_divider_v1.png");
        dividerImage.raycastTarget = false;
        Place(divider, new Vector2(0f, 248f), new Vector2(840f, 16f));
        GameObject bodyArea = new("BodyArea", typeof(RectTransform));
        bodyArea.transform.SetParent(page.transform, false);
        Place(bodyArea, new Vector2(0f, -34f), new Vector2(860f, 524f));
        Transform bodyContent = Scroll(bodyArea, out ScrollRect scroll);
        Stretch(scroll.viewport.gameObject, 10f, 40f, 4f, 9f);
        AddScrollbar(bodyArea, scroll);
        GameObject image = Box("PageImage", bodyContent, Color.white);
        image.GetComponent<Image>().preserveAspect = true;
        image.AddComponent<LayoutElement>().preferredHeight = 260f;
        TMP_Text body = Label("PageBody", bodyContent, font, 26f, Color.white, TextAlignmentOptions.TopLeft);

        var data = new SerializedObject(root.GetComponent<GameEncyclopediaUI>());
        data.FindProperty("_definition").objectReferenceValue = definition;
        data.FindProperty("_window").objectReferenceValue = window;
        data.FindProperty("_closeButton").objectReferenceValue = close;
        data.FindProperty("_pageListContent").objectReferenceValue = listContent;
        data.FindProperty("_pageButtonTemplate").objectReferenceValue = template;
        data.FindProperty("_pageTitle").objectReferenceValue = title;
        data.FindProperty("_pageBody").objectReferenceValue = body;
        data.FindProperty("_pageImage").objectReferenceValue = image.GetComponent<Image>();
        data.FindProperty("_bodyScroll").objectReferenceValue = scroll;
        data.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log($"Built {PrefabPath}.");
    }

    private static Transform Scroll(GameObject area, out ScrollRect scroll)
    {
        scroll = area.AddComponent<ScrollRect>();
        scroll.horizontal = false;
        GameObject viewport = new("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewport.transform.SetParent(area.transform, false);
        viewport.GetComponent<Image>().color = Color.clear;
        viewport.GetComponent<Image>().raycastTarget = true;
        Stretch(viewport, 28f, 28f, 28f, 28f);
        GameObject content = new("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        var rect = (RectTransform)content.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = Vector2.zero;
        var layout = content.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 12f;
        layout.childForceExpandHeight = false;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = (RectTransform)viewport.transform;
        scroll.content = rect;
        return content.transform;
    }

    private static void AddScrollbar(GameObject area, ScrollRect scroll)
    {
        GameObject track = Box("Scrollbar", area.transform, new Color(0f, 0f, 0f, 0.6f));
        var rect = (RectTransform)track.transform;
        rect.anchorMin = new Vector2(1f, 0f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(1f, 0.5f);
        rect.anchoredPosition = new Vector2(-10f, 0f);
        rect.sizeDelta = new Vector2(10f, -8f);
        GameObject handle = Box("Handle", track.transform, Gold);
        ((RectTransform)handle.transform).sizeDelta = Vector2.zero;
        Scrollbar bar = track.AddComponent<Scrollbar>();
        bar.handleRect = (RectTransform)handle.transform;
        bar.targetGraphic = handle.GetComponent<Image>();
        bar.direction = Scrollbar.Direction.BottomToTop;
        bar.navigation = new Navigation { mode = Navigation.Mode.None };
        scroll.verticalScrollbar = bar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 28f;
    }

    private static GameObject Box(string name, Transform parent, Color color)
    {
        var box = new GameObject(name, typeof(RectTransform), typeof(Image));
        box.transform.SetParent(parent, false);
        box.GetComponent<Image>().color = color;
        return box;
    }

    private static TMP_Text Label(string name, Transform parent, TMP_FontAsset font, float size, Color color, TextAlignmentOptions alignment)
    {
        var label = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        label.transform.SetParent(parent, false);
        TMP_Text text = label.GetComponent<TMP_Text>();
        text.font = font;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static Button MakeButton(string name, Transform parent, TMP_FontAsset font, string caption, float size)
    {
        GameObject box = Box(name, parent, new Color(0.26f, 0.22f, 0.17f, 1f));
        Button button = box.AddComponent<Button>();
        button.targetGraphic = box.GetComponent<Image>();
        TMP_Text text = Label("Label", box.transform, font, size, Color.white, TextAlignmentOptions.Center);
        text.text = caption;
        Stretch(text.gameObject, 8f, 8f, 4f, 4f);
        return button;
    }

    private static void Place(GameObject target, Vector2 position, Vector2 size)
    {
        var rect = (RectTransform)target.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(GameObject target, float left, float right, float top, float bottom)
    {
        var rect = (RectTransform)target.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, bottom);
        rect.offsetMax = new Vector2(-right, -top);
    }
}

using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class AIDetailsUI : MonoBehaviour
{
    [SerializeField] private CommandManager commandManager;
    [SerializeField] private GameObject detailsPanel;
    [SerializeField] private Button detailsButton;

    private const float GraphWidth = 520f;
    private static readonly Color White = new Color32(241, 245, 249, 255);
    private static readonly Color Muted = new Color32(187, 199, 215, 255);
    private static readonly Color Blue = new Color32(96, 165, 250, 255);
    private static readonly Color Green = new Color32(74, 222, 128, 255);
    private static readonly Color Amber = new Color32(251, 191, 36, 255);
    private static readonly Color Track = new Color32(49, 62, 79, 255);

    private TMP_FontAsset font;
    private TMP_Text queryText, marginText, decisionText;
    private readonly TMP_Text[] names = new TMP_Text[3];
    private readonly TMP_Text[] values = new TMP_Text[3];
    private readonly RectTransform[] bars = new RectTransform[3];
    private CommandValidator.Decision displayedDecision;

    private void Awake()
    {
        if (commandManager == null || detailsPanel == null || detailsButton == null)
        {
            Debug.LogError("AIDetailsUI: missing references!");
            enabled = false;
            return;
        }

        var buttonText = detailsButton.GetComponentInChildren<TMP_Text>();
        font = buttonText != null ? buttonText.font : TMP_Settings.defaultFontAsset;

        BuildPanel();
        Refresh();
        detailsPanel.SetActive(false);
        detailsButton.onClick.AddListener(TogglePanel);
    }

    private void OnDestroy()
    {
        if (detailsButton != null)
            detailsButton.onClick.RemoveListener(TogglePanel);
    }

    private void Update()
    {
        if (detailsPanel.activeSelf && displayedDecision != commandManager.LastDecision)
            Refresh();
    }

    public void TogglePanel()
    {
        bool open = !detailsPanel.activeSelf;
        if (open)
            Refresh();
        detailsPanel.SetActive(open);
    }

    private void BuildPanel()
    {
        RectTransform root = detailsPanel.GetComponent<RectTransform>();
        var background = detailsPanel.GetComponent<Image>();
        if (background != null)
        {
            // The default Panel sprite has its own transparency.
            background.sprite = null;
            background.type = Image.Type.Simple;
            background.color = new Color32(24, 33, 46, 250);
        }

        RectTransform content = MakeRect(root, "GeneratedContent", 0, 0, 560, 450);

        Label(content, "Title", "AI Details", 20, 12, 520, 36, 30, White, true);
        queryText = Label(content, "LastQuery", "", 20, 52, 520, 54, 22, Muted);
        queryText.enableWordWrapping = true;
        Label(content, "ScaleTitle", "Top 3 candidates · cosine similarity", 20, 110, 520, 28, 23, White, true);

        for (int i = 0; i < 3; i++)
        {
            float y = 144 + i * 58;
            names[i] = Label(content, "Candidate" + (i + 1), "", 20, y, 426, 29, 23, White);
            names[i].enableAutoSizing = true;
            names[i].fontSizeMin = 18;
            names[i].fontSizeMax = 23;

            values[i] = Label(content, "Score" + (i + 1), "", 450, y, 90, 29, 23, White);
            values[i].alignment = TextAlignmentOptions.MidlineRight;

            RectTransform track = MakeImage(content, "Track" + (i + 1),
                20, y + 32, GraphWidth, 14, Track);

            bars[i] = MakeImage(track, "Bar" + (i + 1),
                GraphWidth / 2f, 0, 0, 14, i == 0 ? Blue : Muted);

            MakeImage(track, "Zero", GraphWidth / 2f - 1, 0, 2, 14, White);
        }

        Label(content, "MinusOne", "-1", 20, 309, 70, 25, 20, Muted);
        var zero = Label(content, "ZeroLabel", "0", 245, 309, 70, 25, 20, Muted);
        zero.alignment = TextAlignmentOptions.Center;
        var plus = Label(content, "PlusOne", "+1", 470, 309, 70, 25, 20, Muted);
        plus.alignment = TextAlignmentOptions.MidlineRight;

        marginText = Label(content, "Margin", "", 20, 343, 520, 29, 23, White);
        decisionText = Label(content, "Decision", "", 20, 380, 520, 54, 24, White, true);
        decisionText.enableWordWrapping = true;
        decisionText.enableAutoSizing = true;
        decisionText.fontSizeMin = 18;
        decisionText.fontSizeMax = 24;
    }

    private void Refresh()
    {
        var decision = commandManager.LastDecision;
        displayedDecision = decision;
        queryText.text = decision == null ? "No command submitted yet." :
            "Last command: " + commandManager.LastQuery;

        var ranking = decision != null ? decision.ranking : null;
        for (int i = 0; i < 3; i++)
        {
            var entry = ranking != null && i < ranking.Count ? ranking[i] : null;
            bool valid = entry != null && entry.intent != null &&
                !float.IsNaN(entry.score) && !float.IsInfinity(entry.score);

            names[i].text = valid ? DescribeIntent(entry.intent) : "—";
            values[i].text = valid ? Number(entry.score) : "—";

            // Full cosine domain: zero at center, negatives left, positives right.
            float score = valid ? Mathf.Clamp(entry.score, -1f, 1f) : 0f;
            float width = Mathf.Abs(score) * GraphWidth / 2f;
            bars[i].sizeDelta = new Vector2(width, 14);
            bars[i].anchoredPosition = new Vector2(
                GraphWidth / 2f - (score < 0f ? width : 0f), 0);
        }

        bool hasMargin = decision != null && ranking != null && ranking.Count >= 2 &&
            !float.IsNaN(decision.margin) && !float.IsInfinity(decision.margin);
        marginText.text = "Margin (1st − 2nd): " + (hasMargin ? Number(decision.margin) : "—");

        if (decision == null)
        {
            decisionText.text = "Validation: waiting for command";
            decisionText.color = Muted;
        }
        else
        {
            decisionText.text = decision.accepted ? "Validation: accepted" :
                "Validation: rejected — " + DescribeReason(decision.reason);
            decisionText.color = decision.accepted ? Green : Amber;
        }
    }

    private static string Number(float value)
    {
        return value.ToString("F4", CultureInfo.InvariantCulture);
    }

    private static string DescribeIntent(IntentData intent)
    {
        string target = (intent.target ?? intent.id ?? "").Replace('_', ' ');
        switch (intent.action)
        {
            case "TURN_ON": return "Turn on " + target;
            case "TURN_OFF": return "Turn off " + target;
            case "OPEN": return "Open " + target;
            case "CLOSE": return "Close " + target;
            default: return intent.id ?? target;
        }
    }

    private static string DescribeReason(CommandValidator.DecisionReason reason)
    {
        switch (reason)
        {
            case CommandValidator.DecisionReason.Negation: return "negated command";
            case CommandValidator.DecisionReason.PossibleMultipleCommand: return "multiple commands";
            case CommandValidator.DecisionReason.LowSimilarity: return "low similarity";
            case CommandValidator.DecisionReason.LowMargin: return "ambiguous command";
            case CommandValidator.DecisionReason.EmptyQuery: return "empty command";
            case CommandValidator.DecisionReason.InvalidScore: return "invalid score";
            default: return "no valid candidate";
        }
    }

    private static RectTransform MakeRect(Transform parent, string name,
        float x, float y, float width, float height)
    {
        var obj = new GameObject(name, typeof(RectTransform));
        obj.layer = parent.gameObject.layer;
        var rect = (RectTransform)obj.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(0, 1);
        rect.anchoredPosition = new Vector2(x, -y);
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static RectTransform MakeImage(Transform parent, string name,
        float x, float y, float width, float height, Color color)
    {
        var rect = MakeRect(parent, name, x, y, width, height);
        var image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private TMP_Text Label(Transform parent, string name, string value,
        float x, float y, float width, float height, float size, Color color, bool bold = false)
    {
        var rect = MakeRect(parent, name, x, y, width, height);
        var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null)
            label.font = font;
        label.text = value;
        label.fontSize = size;
        label.color = color;
        label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.enableWordWrapping = false;
        label.overflowMode = TextOverflowModes.Truncate;
        label.richText = false;
        label.raycastTarget = false;
        return label;
    }
}

using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class FinishedTraineeCollectionWindow : MonoBehaviour
{
    private static readonly Color PanelColor = new Color(0.97f, 0.97f, 0.97f, 1f);

    private readonly List<FinishedTraineeData> trainees = new List<FinishedTraineeData>();
    private GameClient client;
    private RectTransform gridContent;
    private TMP_Text statusText;
    private int generation;

    public static FinishedTraineeCollectionWindow Create(Transform parent, GameClient gameClient)
    {
        Image backdrop = MakeImage(parent, "FinishedTraineeCollection", new Color(0f, 0f, 0f, 0.9f),
            Vector2.zero, Vector2.one);
        Button backdropButton = backdrop.gameObject.AddComponent<Button>();
        backdropButton.targetGraphic = backdrop;
        backdropButton.transition = Selectable.Transition.None;
        backdropButton.navigation = new Navigation { mode = Navigation.Mode.None };

        FinishedTraineeCollectionWindow window =
            backdrop.gameObject.AddComponent<FinishedTraineeCollectionWindow>();
        window.client = gameClient;
        backdropButton.onClick.AddListener(window.Close);
        window.BuildUi();
        window.gameObject.SetActive(false);
        return window;
    }

    public void Open()
    {
        int request = ++generation;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        statusText.text = "Loading finished trainees...";
        ClearGrid();
        client.FetchFinishedTrainees(loaded => LoadTrainees(request, loaded), error =>
        {
            if (IsCurrent(request))
            {
                statusText.text = "Could not load finished trainees: " + error;
            }
        });
    }

    public void Close()
    {
        generation++;
        gameObject.SetActive(false);
    }

    private void BuildUi()
    {
        Image panel = MakeImage(transform, "Panel", PanelColor,
            new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f));
        AddClickShield(panel);

        TMP_Text title = MakeText(panel.transform, "Title",
            new Vector2(0.05f, 0.91f), new Vector2(0.85f, 0.99f), 34f);
        title.text = "Collection";
        title.alignment = TextAlignmentOptions.Center;

        Button closeButton = MakeButton(panel.transform, "Close",
            new Vector2(0.91f, 0.91f), new Vector2(0.98f, 0.99f), out TMP_Text closeLabel);
        closeLabel.text = "X";
        closeButton.onClick.AddListener(Close);

        statusText = MakeText(panel.transform, "Status",
            new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.90f), 19f);
        statusText.alignment = TextAlignmentOptions.Center;

        RectTransform scrollRoot = MakeRect(panel.transform, "TraineeGrid",
            new Vector2(0.04f, 0.11f), new Vector2(0.96f, 0.82f));
        ScrollRect scroll = scrollRoot.gameObject.AddComponent<ScrollRect>();
        Image viewportImage = MakeImage(scrollRoot, "Viewport",
            new Color(0.92f, 0.92f, 0.92f, 1f), Vector2.zero, Vector2.one);
        viewportImage.gameObject.AddComponent<RectMask2D>();
        gridContent = MakeRect(viewportImage.transform, "Content", new Vector2(0f, 1f), Vector2.one);
        gridContent.pivot = new Vector2(0.5f, 1f);
        GridLayoutGroup grid = gridContent.gameObject.AddComponent<GridLayoutGroup>();
        grid.padding = new RectOffset(12, 12, 12, 12);
        grid.spacing = new Vector2(12f, 12f);
        grid.cellSize = new Vector2(220f, 300f);
        grid.childAlignment = TextAnchor.UpperCenter;
        grid.constraint = GridLayoutGroup.Constraint.Flexible;
        gridContent.gameObject.AddComponent<ContentSizeFitter>().verticalFit =
            ContentSizeFitter.FitMode.PreferredSize;
        scroll.viewport = (RectTransform)viewportImage.transform;
        scroll.content = gridContent;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 35f;
        RightClickValuePopup.AddClickHint(panel.transform, "InteractionHint",
            "Right Mouse: Details", new Color(0.1f, 0.1f, 0.1f, 1f),
            new Vector2(0.68f, 0.045f), new Vector2(0.96f, 0.095f), 15f);
    }

    private void LoadTrainees(int request, FinishedTraineeData[] loaded)
    {
        if (!IsCurrent(request))
        {
            return;
        }

        trainees.Clear();
        HashSet<string> traineeIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (FinishedTraineeData finished in loaded)
        {
            if (finished == null || string.IsNullOrWhiteSpace(finished.trainee_id)
                || finished.trainee == null || string.IsNullOrWhiteSpace(finished.trainee.id)
                || (finished.has_score && finished.score < 0)
                || !traineeIds.Add(finished.trainee_id))
            {
                Debug.LogError("Finished trainee collection received invalid or duplicate data.", this);
                continue;
            }

            trainees.Add(finished);
        }

        trainees.Sort((left, right) =>
        {
            int leftScore = left.has_score ? left.score : -1;
            int rightScore = right.has_score ? right.score : -1;
            int scoreOrder = rightScore.CompareTo(leftScore);
            return scoreOrder != 0
                ? scoreOrder
                : string.Compare(left.trainee_id, right.trainee_id, StringComparison.Ordinal);
        });

        RefreshGrid();
        statusText.text = trainees.Count == 0 ? "No finished trainees yet." : string.Empty;
    }

    private void RefreshGrid()
    {
        ClearGrid();
        foreach (FinishedTraineeData finished in trainees)
        {
            AddTraineeTile(finished);
        }
    }

    private void AddTraineeTile(FinishedTraineeData finished)
    {
        Button button = MakeButton(gridContent, "Trainee_" + finished.trainee_id,
            Vector2.zero, Vector2.one, out TMP_Text nameLabel);
        button.transition = Selectable.Transition.None;

        Image portrait = MakeImage(button.transform, "Portrait", Color.white,
            new Vector2(0.05f, 0.23f), new Vector2(0.95f, 0.96f));
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        portrait.sprite = Resources.Load<Sprite>($"Images/Characters/{finished.trainee.id}");
        if (portrait.sprite == null)
        {
            Debug.LogWarning($"Missing portrait for finished trainee {finished.trainee.id}.", this);
        }

        Image scoreBackground = MakeImage(portrait.transform, "ScoreBackground",
            new Color(0f, 0f, 0f, 0.72f),
            new Vector2(0.02f, 0.72f), new Vector2(0.57f, 0.99f));
        scoreBackground.raycastTarget = false;
        TMP_Text rank = MakeText(scoreBackground.transform, "Rank",
            new Vector2(0.02f, 0.52f), new Vector2(0.98f, 0.98f), 30f);
        rank.alignment = TextAlignmentOptions.Center;
        rank.color = Color.white;
        rank.enableAutoSizing = true;
        rank.fontSizeMin = 12f;
        rank.fontSizeMax = 30f;
        TMP_Text score = MakeText(scoreBackground.transform, "Score",
            new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.48f), 12f);
        score.text = finished.has_score ? $"Score: {finished.score}" : "Score: N/A";
        score.alignment = TextAlignmentOptions.Center;
        score.color = Color.white;
        score.enableAutoSizing = true;
        score.fontSizeMin = 9f;
        score.fontSizeMax = 12f;
        if (finished.has_score)
        {
            string rankValue = FinishedTraineeRanking.GetRank(finished.score);
            rank.text = FinishedTraineeRanking.FormatRank(rankValue);
            FinishedTraineeRanking.ApplyRankOutline(rank, rankValue);
        }
        else
        {
            rank.text = "N/A";
        }

        nameLabel.rectTransform.anchorMin = new Vector2(0.04f, 0.04f);
        nameLabel.rectTransform.anchorMax = new Vector2(0.96f, 0.22f);
        nameLabel.text = finished.trainee.name;
        nameLabel.alignment = TextAlignmentOptions.Center;
        nameLabel.enableAutoSizing = true;
        nameLabel.fontSizeMin = 12f;
        nameLabel.fontSizeMax = 20f;

        TMP_Text rankLabel = MakeText(button.transform, "Rank",
            new Vector2(0.04f, 0.22f), new Vector2(0.96f, 0.29f), 16f);
        rankLabel.text = CharacterData.FormatStars(finished.trainee.tier);
        rankLabel.alignment = TextAlignmentOptions.Center;

        RightClickValuePopup.BindFinishedTrainee(button.gameObject, finished, portrait.sprite);
    }

    private bool IsCurrent(int request)
    {
        return gameObject.activeInHierarchy && generation == request && client.IsLoggedIn;
    }

    private void ClearGrid()
    {
        for (int i = gridContent.childCount - 1; i >= 0; i--)
        {
            Destroy(gridContent.GetChild(i).gameObject);
        }
    }

    private static void AddClickShield(Image image)
    {
        Button shield = image.gameObject.AddComponent<Button>();
        shield.targetGraphic = image;
        shield.transition = Selectable.Transition.None;
        shield.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    private static Button MakeButton(
        Transform parent, string name, Vector2 min, Vector2 max, out TMP_Text label)
    {
        Image image = MakeImage(parent, name, new Color(0.88f, 0.88f, 0.88f, 1f), min, max);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        label = MakeText(image.transform, "Label", new Vector2(0.04f, 0.04f),
            new Vector2(0.96f, 0.96f), 20f);
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }

    private static Image MakeImage(Transform parent, string name, Color color, Vector2 min, Vector2 max)
    {
        Image image = MakeRect(parent, name, min, max).gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static TMP_Text MakeText(
        Transform parent, string name, Vector2 min, Vector2 max, float fontSize)
    {
        TMP_Text text = MakeRect(parent, name, min, max).gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = new Color(0.1f, 0.1f, 0.1f, 1f);
        text.raycastTarget = false;
        return text;
    }

    private static RectTransform MakeRect(Transform parent, string name, Vector2 min, Vector2 max)
    {
        GameObject child = new GameObject(name, typeof(RectTransform));
        child.layer = parent.gameObject.layer;
        child.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)child.transform;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}

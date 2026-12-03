using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattleRunMap : MonoBehaviour
{
    private const int InitialVisibleBattleCount = 8;
    private const int FutureBattleCount = 5;
    private const float NodeSpacing = 190f;
    private const float NodeWidth = 118f;
    private const float NodeHeight = 92f;
    private const float NodeMargin = 90f;
    private const float PartyMarkerOffset = 72f;
    private const float PartyPortraitSize = 34f;
    private const float PartyPortraitSpacing = 29f;
    private const float RewardTransferDuration = 1f;
    private const float ExpeditionStartMessageDuration = 2f;
    private const long ExpeditionStartMessageDurationMillis = 2000L;
    private const int MaxTravelPoints = 4;
    private const long TravelPointIntervalMillis = 3_600_000L;

    private static readonly Color PanelColor = new Color(0.07f, 0.1f, 0.15f, 1f);
    private static readonly Color ViewportColor = new Color(0.035f, 0.055f, 0.085f, 1f);
    private static readonly Color ConnectionColor = new Color(0.31f, 0.47f, 0.59f, 1f);
    private static readonly Color CompletedNodeColor = new Color(0.3f, 0.68f, 0.48f, 1f);
    private static readonly Color CurrentNodeColor = new Color(0.85f, 0.69f, 0.29f, 1f);
    private static readonly Color FutureNodeColor = new Color(0.25f, 0.31f, 0.4f, 1f);
    private static readonly Color FailedNodeColor = new Color(0.72f, 0.32f, 0.32f, 1f);

    private readonly List<Vector2> waypointPositions = new List<Vector2>();
    private readonly Dictionary<string, FinishedTraineeData> partyDetailsByCharacterId =
        new Dictionary<string, FinishedTraineeData>(StringComparer.Ordinal);
    private GameClient client;
    private Sprite buttonSprite;
    private RectTransform routeContent;
    private RectTransform routeViewport;
    private RectTransform partyMarker;
    private ScrollRect routeScroll;
    private TMP_Text titleText;
    private TMP_Text statusText;
    private TMP_Text currentBattleLabel;
    private TMP_Text totalRewardsText;
    private TMP_Text rewardPopupTitle;
    private TMP_Text newRewardText;
    private TMP_Text totalRewardText;
    private TMP_Text rewardPopupHint;
    private TMP_Text expeditionStartText;
    private Button closeButton;
    private Button currentBattleButton;
    private Button abandonButton;
    private TMP_Text abandonButtonLabel;
    private Button fastTravelButton;
    private TMP_Text fastTravelButtonLabel;
    private Button rewardPopupButton;
    private Button claimButton;
    private Button continueButton;
    private TMP_Text claimButtonLabel;
    private TMP_Text continueButtonLabel;
    private GameObject rewardPopupOverlay;
    private GameObject abandonConfirmationOverlay;
    private string runId;
    private string teamId;
    private string[] characterIds = Array.Empty<string>();
    private int nextBattleNumber = 1;
    private int lastBattleNumber;
    private long totalRewardTokens;
    private long travelDurationSeconds;
    private long startedAtEpochMs;
    private long nextBattleAvailableAtEpochMs;
    private long serverTimeAtSyncEpochMs;
    private float realtimeAtSync;
    private bool runOver;
    private bool isMoving;
    private bool isOpeningExpedition;
    private bool isShowingExpeditionStart;
    private bool initialTravelHasCarryover;
    private bool isAbandoning;
    private bool isFastTraveling;
    private bool rewardPopupIsDefeat;
    private bool isTransferringReward;
    private Coroutine expeditionStartSequence;
    private long rewardBeforeBattle;
    private long rewardAfterBattle;
    private int newRewardTokens;
    private float rewardTransferStartedAt;
    private int travelPoints;
    private long travelPointsNextAtEpochMs;
    private int partyDetailsGeneration;

    public static BattleRunMap Create(Transform parent, GameClient gameClient, Sprite sprite)
    {
        GameObject root = new GameObject(
            "BattleRunMap", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(BattleRunMap));
        root.layer = parent.gameObject.layer;
        RectTransform rootRect = (RectTransform)root.transform;
        rootRect.SetParent(parent, false);
        rootRect.anchorMin = Vector2.zero;
        rootRect.anchorMax = Vector2.one;
        rootRect.offsetMin = Vector2.zero;
        rootRect.offsetMax = Vector2.zero;

        Image rootImage = root.GetComponent<Image>();
        rootImage.color = Color.clear;
        rootImage.raycastTarget = false;

        BattleRunMap map = root.GetComponent<BattleRunMap>();
        map.client = gameClient;
        map.buttonSprite = sprite;
        map.BuildUi();
        root.SetActive(false);
        return map;
    }

    public void Open(
        string newRunId, string newTeamId, int battleNumber, string[] partyCharacterIds,
        long travelSeconds, long availableAtEpochMs, long serverTimeEpochMs, long totalRewards,
        long expeditionStartedAtEpochMs, bool hasInitialTravelCarryover, bool showStartSequence,
        int currentTravelPoints, long nextTravelPointAtEpochMs)
    {
        runId = newRunId;
        teamId = newTeamId;
        nextBattleNumber = battleNumber;
        lastBattleNumber = battleNumber - 1;
        characterIds = partyCharacterIds ?? Array.Empty<string>();
        totalRewardTokens = totalRewards;
        travelDurationSeconds = travelSeconds;
        startedAtEpochMs = expeditionStartedAtEpochMs;
        nextBattleAvailableAtEpochMs = availableAtEpochMs;
        SetServerClock(serverTimeEpochMs);
        runOver = false;
        isMoving = false;
        if (expeditionStartSequence != null)
        {
            StopCoroutine(expeditionStartSequence);
            expeditionStartSequence = null;
        }
        isOpeningExpedition = battleNumber == 1 && availableAtEpochMs > serverTimeEpochMs;
        isShowingExpeditionStart = showStartSequence && battleNumber == 1;
        initialTravelHasCarryover = battleNumber == 1 && hasInitialTravelCarryover;
        isAbandoning = false;
        isFastTraveling = false;
        travelPoints = Mathf.Clamp(currentTravelPoints, 0, MaxTravelPoints);
        travelPointsNextAtEpochMs = nextTravelPointAtEpochMs;
        if (rewardPopupOverlay != null)
        {
            rewardPopupOverlay.SetActive(false);
        }
        if (abandonConfirmationOverlay != null)
        {
            abandonConfirmationOverlay.SetActive(false);
        }

        titleText.text = "ENDLESS EXPEDITION";
        UpdateInstruction();
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        closeButton.interactable = true;
        SetRouteScrollingEnabled((!isOpeningExpedition && !isShowingExpeditionStart)
            || (initialTravelHasCarryover && !isShowingExpeditionStart));
        expeditionStartText.gameObject.SetActive(false);
        BuildRoute();
        UpdateTotalRewardsText();
        UpdateAbandonButton();
        UpdateFastTravelButton();
        LoadPartyDetails();
        if (isShowingExpeditionStart)
        {
            expeditionStartSequence = StartCoroutine(PlayExpeditionStartSequence());
        }
    }

    public void ApplyBattleResult(
        int battleNumber, int rewardTokens, int followingBattleNumber, bool missionOver,
        long totalRewards, long availableAtEpochMs, long serverTimeEpochMs)
    {
        lastBattleNumber = battleNumber;
        totalRewardTokens = totalRewards;
        runOver = missionOver;
        nextBattleAvailableAtEpochMs = availableAtEpochMs;
        SetServerClock(serverTimeEpochMs);
        if (runOver)
        {
            statusText.text = "Expedition ended. Review your total rewards.";
            titleText.text = "EXPEDITION OVER";
        }
        else
        {
            nextBattleNumber = followingBattleNumber;
            statusText.text = "Battle cleared. Your party is fully restored.";
            titleText.text = "ENDLESS EXPEDITION";
        }

        closeButton.interactable = true;
        BuildRoute();
        UpdateTotalRewardsText();
        UpdateAbandonButton();
        ShowRewardPopup(rewardTokens, runOver, totalRewards);
    }

    private void Update()
    {
        if (!gameObject.activeInHierarchy)
        {
            return;
        }

        UpdateTravelPoints();
        UpdateRewardTransfer();
        UpdateAbandonButton();
        UpdateFastTravelButton();
        if (runOver)
        {
            return;
        }

        bool available = IsNextBattleAvailable();
        if (isOpeningExpedition && available)
        {
            isOpeningExpedition = false;
            SetRouteScrollingEnabled(true);
        }
        UpdatePartyProgress();
        if (currentBattleButton == null)
        {
            return;
        }

        bool canStartBattle = available && !isMoving && !isOpeningExpedition;
        currentBattleButton.interactable = canStartBattle;
        UpdateCurrentBattleButtonColor(canStartBattle);
        currentBattleLabel.text = canStartBattle ? "Battle" : string.Empty;
        if (available)
        {
            statusText.text = "Battle is ready. Select the orange destination.";
        }
        else
        {
            statusText.text = "Travel in progress. Next destination unlocks in " + FormatCountdown() + ".";
        }
    }

    private void UpdateTotalRewardsText()
    {
        totalRewardsText.text = "Total rewards: " + totalRewardTokens + " tokens";
    }

    private bool CanAbandonExpedition()
    {
        return !runOver && !isMoving && !isAbandoning && !IsNextBattleAvailable();
    }

    private void UpdateAbandonButton()
    {
        if (abandonButton != null)
        {
            bool canAbandon = CanAbandonExpedition();
            if (abandonButton.interactable != canAbandon)
            {
                abandonButton.interactable = canAbandon;
                SetButtonColors(abandonButton, canAbandon
                    ? new Color(0.55f, 0.22f, 0.22f, 1f)
                    : FutureNodeColor);
            }
        }
    }

    private void ShowAbandonConfirmation()
    {
        if (!CanAbandonExpedition())
        {
            UpdateAbandonButton();
            return;
        }

        abandonConfirmationOverlay.SetActive(true);
        abandonConfirmationOverlay.transform.SetAsLastSibling();
    }

    private void ConfirmAbandonExpedition()
    {
        if (!CanAbandonExpedition())
        {
            abandonConfirmationOverlay.SetActive(false);
            UpdateAbandonButton();
            return;
        }

        abandonConfirmationOverlay.SetActive(false);
        isAbandoning = true;
        closeButton.interactable = false;
        UpdateAbandonButton();
        statusText.text = "Abandoning expedition...";
        client.AbandonBattleRun(runId, () =>
        {
            isAbandoning = false;
            gameObject.SetActive(false);
        }, error =>
        {
            isAbandoning = false;
            closeButton.interactable = true;
            statusText.text = "Could not abandon expedition: " + error;
            UpdateAbandonButton();
        });
    }

    private bool CanFastTravel()
    {
        return nextBattleNumber >= 2 && !runOver && !isMoving && !isAbandoning && !isFastTraveling
            && !IsNextBattleAvailable();
    }

    private void UpdateFastTravelButton()
    {
        if (fastTravelButton == null)
        {
            return;
        }

        bool availableForRun = nextBattleNumber >= 2 && !runOver;
        fastTravelButton.gameObject.SetActive(availableForRun);
        if (!availableForRun)
        {
            return;
        }

        fastTravelButtonLabel.text = "Fast Travel\n" + travelPoints + "TP -> "
            + Mathf.Max(0, travelPoints - 1) + "TP";
        bool canFastTravel = CanFastTravel() && travelPoints > 0;
        fastTravelButton.interactable = canFastTravel;
        SetButtonColors(fastTravelButton, canFastTravel
            ? new Color(0.25f, 0.51f, 0.66f, 1f)
            : FutureNodeColor);
    }

    private void FastTravel()
    {
        if (!CanFastTravel() || travelPoints <= 0)
        {
            UpdateFastTravelButton();
            return;
        }

        isFastTraveling = true;
        UpdateFastTravelButton();
        statusText.text = "Fast traveling...";
        client.FastTravelBattleRun(runId, response =>
        {
            isFastTraveling = false;
        }, error =>
        {
            isFastTraveling = false;
            statusText.text = "Could not fast travel: " + error;
            UpdateFastTravelButton();
        });
    }

    public void FastTravelSucceeded(
        long availableAtEpochMs, long serverTimeEpochMs, int currentTravelPoints,
        long nextTravelPointAtEpochMs)
    {
        isFastTraveling = false;
        nextBattleAvailableAtEpochMs = availableAtEpochMs;
        travelPoints = Mathf.Clamp(currentTravelPoints, 0, MaxTravelPoints);
        travelPointsNextAtEpochMs = nextTravelPointAtEpochMs;
        SetServerClock(serverTimeEpochMs);
        UpdateFastTravelButton();
        UpdateAbandonButton();
    }

    private void UpdateTravelPoints()
    {
        long now = EstimatedServerTimeEpochMs();
        while (travelPoints < MaxTravelPoints && travelPointsNextAtEpochMs > 0L
            && now >= travelPointsNextAtEpochMs)
        {
            travelPoints++;
            travelPointsNextAtEpochMs += TravelPointIntervalMillis;
        }
        if (travelPoints >= MaxTravelPoints)
        {
            travelPointsNextAtEpochMs = 0L;
        }
    }

    public void BattleStartFailed(string error)
    {
        isMoving = false;
        closeButton.interactable = true;
        if (currentBattleButton != null)
        {
            currentBattleButton.interactable = IsNextBattleAvailable();
        }
        statusText.text = "Could not start Battle " + nextBattleNumber + ": " + error;
    }

    public void BattleSceneRestored()
    {
        closeButton.interactable = true;
        if (currentBattleButton != null && !runOver)
        {
            currentBattleButton.interactable = IsNextBattleAvailable();
        }
    }

    private void BuildUi()
    {
        MakeImage(transform, "Backdrop", new Color(0.015f, 0.025f, 0.04f, 0.88f),
            Vector2.zero, Vector2.one);
        Image panel = MakeImage(transform, "Panel", PanelColor,
            new Vector2(0.04f, 0.04f), new Vector2(0.96f, 0.96f));
        AddClickShield(panel);

        titleText = MakeText(panel.transform, "Title", new Vector2(0.04f, 0.91f),
            new Vector2(0.87f, 0.99f), 32f);
        titleText.text = "ENDLESS EXPEDITION";
        titleText.alignment = TextAlignmentOptions.Center;

        statusText = MakeText(panel.transform, "Status", new Vector2(0.08f, 0.84f),
            new Vector2(0.92f, 0.9f), 19f);
        statusText.alignment = TextAlignmentOptions.Center;
        totalRewardsText = MakeText(panel.transform, "TotalRewards",
            new Vector2(0.06f, 0.025f), new Vector2(0.38f, 0.105f), 18f);
        totalRewardsText.alignment = TextAlignmentOptions.MidlineLeft;

        closeButton = MakeAnchoredButton(panel.transform, "Close",
            new Vector2(0.91f, 0.91f), new Vector2(0.98f, 0.99f),
            new Color(0.48f, 0.51f, 0.55f, 1f), out TMP_Text closeLabel);
        closeLabel.text = "X";
        closeButton.onClick.AddListener(() => client.HideBattleRunMap());
        fastTravelButton = MakeAnchoredButton(panel.transform, "FastTravel",
            new Vector2(0.4f, 0.025f), new Vector2(0.65f, 0.105f),
            new Color(0.25f, 0.51f, 0.66f, 1f), out fastTravelButtonLabel);
        fastTravelButtonLabel.fontSize = 14f;
        fastTravelButton.onClick.AddListener(FastTravel);
        abandonButton = MakeAnchoredButton(panel.transform, "AbandonExpedition",
            new Vector2(0.68f, 0.025f), new Vector2(0.96f, 0.105f),
            new Color(0.55f, 0.22f, 0.22f, 1f), out abandonButtonLabel);
        abandonButtonLabel.text = "Abandon Expedition";
        abandonButtonLabel.fontSize = 17f;
        abandonButton.onClick.AddListener(ShowAbandonConfirmation);

        Image viewportImage = MakeImage(panel.transform, "RouteViewport", ViewportColor,
            new Vector2(0.07f, 0.17f), new Vector2(0.93f, 0.82f));
        viewportImage.raycastTarget = true;
        viewportImage.gameObject.AddComponent<RectMask2D>();
        routeViewport = viewportImage.rectTransform;
        routeScroll = viewportImage.gameObject.AddComponent<ScrollRect>();
        routeScroll.viewport = routeViewport;
        routeScroll.horizontal = false;
        routeScroll.vertical = true;
        routeScroll.scrollSensitivity = 45f;
        routeScroll.movementType = ScrollRect.MovementType.Clamped;
        RightClickValuePopup.AddClickHint(panel.transform, "PartyInteractionHint",
            "Right Mouse: Details", Color.white,
            new Vector2(0.68f, 0.125f), new Vector2(0.93f, 0.165f), 14f);

        routeContent = MakeRect(routeViewport, "Route", Vector2.zero, Vector2.one);
        routeContent.anchorMin = new Vector2(0f, 0f);
        routeContent.anchorMax = new Vector2(1f, 0f);
        routeContent.pivot = new Vector2(0.5f, 0f);
        routeContent.anchoredPosition = Vector2.zero;
        routeScroll.content = routeContent;

        BuildRewardPopup();
        expeditionStartText = MakeText(transform, "ExpeditionStart",
            new Vector2(0.08f, 0.4f), new Vector2(0.92f, 0.6f), 72f);
        expeditionStartText.text = "Expedition Start";
        expeditionStartText.fontStyle = FontStyles.Bold;
        expeditionStartText.raycastTarget = false;
        expeditionStartText.gameObject.SetActive(false);
        BuildAbandonConfirmation();
    }

    private void BuildRewardPopup()
    {
        Image overlay = MakeImage(transform, "RewardPopupOverlay",
            new Color(0.01f, 0.02f, 0.035f, 0.8f), Vector2.zero, Vector2.one);
        rewardPopupOverlay = overlay.gameObject;
        rewardPopupButton = overlay.gameObject.AddComponent<Button>();
        rewardPopupButton.targetGraphic = overlay;
        rewardPopupButton.transition = Selectable.Transition.None;
        rewardPopupButton.navigation = new Navigation { mode = Navigation.Mode.None };
        rewardPopupButton.onClick.AddListener(CloseRewardPopup);

        Image popup = MakeImage(overlay.transform, "RewardPopup",
            PanelColor, new Vector2(0.2f, 0.32f), new Vector2(0.8f, 0.68f));
        popup.raycastTarget = false;
        rewardPopupTitle = MakeText(popup.transform, "Title",
            new Vector2(0.06f, 0.76f), new Vector2(0.94f, 0.96f), 30f);
        newRewardText = MakeText(popup.transform, "NewRewards",
            new Vector2(0.06f, 0.56f), new Vector2(0.94f, 0.74f), 23f);
        totalRewardText = MakeText(popup.transform, "TotalRewards",
            new Vector2(0.06f, 0.36f), new Vector2(0.94f, 0.54f), 23f);
        rewardPopupHint = MakeText(popup.transform, "Hint",
            new Vector2(0.06f, 0.22f), new Vector2(0.94f, 0.34f), 17f);
        claimButton = MakeAnchoredButton(popup.transform, "Claim",
            new Vector2(0.34f, 0.04f), new Vector2(0.66f, 0.2f),
            CurrentNodeColor, out claimButtonLabel);
        claimButtonLabel.text = "Claim";
        claimButton.onClick.AddListener(ClaimRewards);
        continueButton = MakeAnchoredButton(popup.transform, "Continue",
            new Vector2(0.34f, 0.04f), new Vector2(0.66f, 0.2f),
            CurrentNodeColor, out continueButtonLabel);
        continueButtonLabel.text = "Continue";
        continueButton.onClick.AddListener(CloseRewardPopup);
        continueButton.gameObject.SetActive(false);
        rewardPopupOverlay.SetActive(false);
    }

    private void BuildAbandonConfirmation()
    {
        Image overlay = MakeImage(transform, "AbandonConfirmationOverlay",
            new Color(0.01f, 0.02f, 0.035f, 0.82f), Vector2.zero, Vector2.one);
        abandonConfirmationOverlay = overlay.gameObject;
        Button blocker = overlay.gameObject.AddComponent<Button>();
        blocker.targetGraphic = overlay;
        blocker.transition = Selectable.Transition.None;
        blocker.navigation = new Navigation { mode = Navigation.Mode.None };

        Image popup = MakeImage(overlay.transform, "ConfirmationPopup",
            PanelColor, new Vector2(0.2f, 0.38f), new Vector2(0.8f, 0.62f));
        popup.raycastTarget = false;
        TMP_Text message = MakeText(popup.transform, "Message",
            new Vector2(0.06f, 0.52f), new Vector2(0.94f, 0.92f), 24f);
        message.text = "Abandon this expedition?\nEarned rewards will be kept.";

        Button cancelButton = MakeAnchoredButton(popup.transform, "Cancel",
            new Vector2(0.12f, 0.1f), new Vector2(0.46f, 0.4f),
            new Color(0.38f, 0.43f, 0.5f, 1f), out TMP_Text cancelLabel);
        cancelLabel.text = "Cancel";
        cancelButton.onClick.AddListener(() => abandonConfirmationOverlay.SetActive(false));

        Button confirmButton = MakeAnchoredButton(popup.transform, "Confirm",
            new Vector2(0.54f, 0.1f), new Vector2(0.88f, 0.4f),
            new Color(0.55f, 0.22f, 0.22f, 1f), out TMP_Text confirmLabel);
        confirmLabel.text = "Abandon";
        confirmButton.onClick.AddListener(ConfirmAbandonExpedition);
        abandonConfirmationOverlay.SetActive(false);
    }

    private void ShowRewardPopup(int rewardTokens, bool defeat, long totalRewards)
    {
        rewardPopupIsDefeat = defeat;
        newRewardTokens = rewardTokens;
        rewardAfterBattle = totalRewards;
        rewardBeforeBattle = Math.Max(0L, totalRewards - rewardTokens);
        rewardPopupTitle.text = defeat ? "EXPEDITION OVER" : "BATTLE REWARDS";
        newRewardText.gameObject.SetActive(!defeat);
        isTransferringReward = false;
        claimButton.gameObject.SetActive(true);
        continueButton.gameObject.SetActive(false);
        claimButtonLabel.text = "Claim";
        rewardPopupButton.interactable = false;
        if (defeat)
        {
            totalRewardText.text = "Total rewards: " + totalRewards + " tokens";
            rewardPopupHint.text = "Claim rewards to return home.";
        }
        else
        {
            newRewardText.text = "New rewards: +" + rewardTokens + " tokens";
            totalRewardText.text = "Old rewards: " + rewardBeforeBattle + " tokens";
            rewardPopupHint.text = "Claim to add tokens to your total.";
        }

        rewardPopupOverlay.SetActive(true);
        rewardPopupOverlay.transform.SetAsLastSibling();
    }

    private void ClaimRewards()
    {
        if (isTransferringReward)
        {
            return;
        }

        claimButton.gameObject.SetActive(false);
        if (rewardPopupIsDefeat)
        {
            rewardPopupHint.text = "Continue to return home.";
            continueButton.gameObject.SetActive(true);
            return;
        }

        totalRewardText.text = "Total rewards: " + rewardBeforeBattle + " tokens";
        if (newRewardTokens <= 0 || rewardBeforeBattle >= rewardAfterBattle)
        {
            rewardPopupHint.text = "Continue to return to the map.";
            continueButton.gameObject.SetActive(true);
            return;
        }

        rewardPopupHint.text = "Adding rewards to your total...";
        rewardTransferStartedAt = Time.unscaledTime;
        isTransferringReward = true;
    }

    private void UpdateRewardTransfer()
    {
        if (!isTransferringReward)
        {
            return;
        }

        float progress = Mathf.Clamp01(
            (Time.unscaledTime - rewardTransferStartedAt) / RewardTransferDuration);
        long transferred = (long)Math.Round(newRewardTokens * (double)progress);
        long remaining = newRewardTokens - transferred;
        newRewardText.text = "New rewards: +" + remaining + " tokens";
        totalRewardText.text = "Total rewards: "
            + (rewardBeforeBattle + transferred) + " tokens";
        if (progress >= 1f)
        {
            isTransferringReward = false;
            newRewardText.text = "New rewards: +0 tokens";
            totalRewardText.text = "Total rewards: " + rewardAfterBattle + " tokens";
            rewardPopupHint.text = "Continue to return to the map.";
            continueButton.gameObject.SetActive(true);
        }
    }

    private void CloseRewardPopup()
    {
        if (isTransferringReward)
        {
            return;
        }

        rewardPopupOverlay.SetActive(false);
        if (rewardPopupIsDefeat)
        {
            client.HideBattleRunMap();
        }
    }

    private void BuildRoute()
    {
        for (int i = routeContent.childCount - 1; i >= 0; i--)
        {
            Destroy(routeContent.GetChild(i).gameObject);
        }
        waypointPositions.Clear();
        partyMarker = null;
        currentBattleButton = null;
        currentBattleLabel = null;

        int lastVisibleBattle = runOver
            ? Mathf.Max(InitialVisibleBattleCount, lastBattleNumber)
            : Mathf.Max(InitialVisibleBattleCount, nextBattleNumber + FutureBattleCount - 1);
        int waypointCount = lastVisibleBattle + 1;

        Canvas.ForceUpdateCanvases();
        float routeWidth = routeViewport.rect.width;
        if (routeWidth <= 0f)
        {
            routeWidth = Screen.width;
        }
        float routeHeight = NodeMargin * 2f + (waypointCount - 1) * NodeSpacing;
        routeContent.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, routeHeight);

        float horizontalRange = Mathf.Max(0f, routeWidth * 0.32f - NodeWidth * 0.5f);
        for (int i = 0; i < waypointCount; i++)
        {
            float x = routeWidth * 0.5f + Mathf.Sin(i * 1.55f) * horizontalRange;
            float y = NodeMargin + i * NodeSpacing;
            waypointPositions.Add(new Vector2(x, y));
        }

        for (int i = 0; i < waypointPositions.Count - 1; i++)
        {
            CreateConnection(i);
        }
        for (int i = 0; i < waypointPositions.Count; i++)
        {
            CreateWaypoint(i);
        }

        int partyWaypoint = runOver ? lastBattleNumber : Mathf.Max(0, nextBattleNumber - 1);
        CreatePartyMarker(Mathf.Clamp(partyWaypoint, 0, waypointPositions.Count - 1));
        Canvas.ForceUpdateCanvases();
        if (!runOver)
        {
            UpdatePartyProgress();
        }
        int focusWaypoint = runOver ? lastBattleNumber : isOpeningExpedition ? 0 : nextBattleNumber;
        ScrollToWaypoint(Mathf.Clamp(focusWaypoint, 0, waypointPositions.Count - 1));
    }

    private void CreateConnection(int fromWaypoint)
    {
        Vector2 start = waypointPositions[fromWaypoint];
        Vector2 end = waypointPositions[fromWaypoint + 1];
        Vector2 delta = end - start;
        RectTransform lineRect = MakeRect(routeContent, "Path_" + fromWaypoint, Vector2.zero, Vector2.one);
        lineRect.anchorMin = Vector2.zero;
        lineRect.anchorMax = Vector2.zero;
        lineRect.pivot = new Vector2(0.5f, 0.5f);
        lineRect.anchoredPosition = (start + end) * 0.5f;
        lineRect.sizeDelta = new Vector2(delta.magnitude, 6f);
        lineRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        Image line = lineRect.gameObject.AddComponent<Image>();
        line.color = ConnectionColor;
        line.raycastTarget = false;
        lineRect.SetAsFirstSibling();
    }

    private void CreateWaypoint(int waypointIndex)
    {
        bool isStart = waypointIndex == 0;
        int battleNumber = waypointIndex;
        bool completed = !isStart && battleNumber < nextBattleNumber;
        bool current = !runOver && !isStart && battleNumber == nextBattleNumber;
        bool failed = runOver && battleNumber == lastBattleNumber;
        bool available = current && IsNextBattleAvailable();
        Color nodeColor = isStart
            ? new Color(0.3f, 0.5f, 0.72f, 1f)
            : completed ? CompletedNodeColor
            : failed ? FailedNodeColor
            : current ? (available ? CurrentNodeColor : FutureNodeColor)
            : FutureNodeColor;
        Button button = MakePositionedButton(routeContent, isStart ? "Start" : "Battle_" + battleNumber,
            waypointPositions[waypointIndex], new Vector2(NodeWidth, NodeHeight), nodeColor,
            out TMP_Text label);
        label.fontSize = isStart ? 18f : 20f;
        label.text = isStart ? "BASE" : completed ? "Completed" : current && available ? "Battle" : string.Empty;
        button.interactable = false;
        if (current)
        {
            currentBattleButton = button;
            currentBattleLabel = label;
            button.onClick.AddListener(() => StartBattle(battleNumber));
        }
    }

    private void CreatePartyMarker(int waypointIndex)
    {
        float width = Mathf.Max(PartyPortraitSize,
            characterIds.Length * PartyPortraitSpacing + 16f);
        RectTransform markerRect = MakeRect(routeContent, "PartyMarker", Vector2.zero, Vector2.one);
        markerRect.anchorMin = Vector2.zero;
        markerRect.anchorMax = Vector2.zero;
        markerRect.pivot = new Vector2(0.5f, 0.5f);
        markerRect.sizeDelta = new Vector2(width, PartyPortraitSize + 12f);
        markerRect.anchoredPosition = waypointPositions[waypointIndex] + Vector2.up * PartyMarkerOffset;
        partyMarker = markerRect;

        for (int i = 0; i < characterIds.Length; i++)
        {
            RectTransform portraitRect = MakeRect(markerRect, "Party_" + i, Vector2.zero, Vector2.one);
            portraitRect.anchorMin = new Vector2(0.5f, 0.5f);
            portraitRect.anchorMax = new Vector2(0.5f, 0.5f);
            portraitRect.pivot = new Vector2(0.5f, 0.5f);
            portraitRect.sizeDelta = new Vector2(PartyPortraitSize, PartyPortraitSize);
            portraitRect.anchoredPosition = new Vector2(
                (i - (characterIds.Length - 1) * 0.5f) * PartyPortraitSpacing, 0f);
            Image portrait = portraitRect.gameObject.AddComponent<Image>();
            portrait.preserveAspect = true;
            portrait.raycastTarget = true;
            Sprite sprite = Resources.Load<Sprite>("Images/Characters/" + characterIds[i]);
            if (sprite != null)
            {
                portrait.sprite = sprite;
            }
            else
            {
                portrait.color = new Color(0.38f, 0.56f, 0.72f, 1f);
            }
        }

        BindPartyMarkerDetails();
    }

    private void LoadPartyDetails()
    {
        int request = ++partyDetailsGeneration;
        partyDetailsByCharacterId.Clear();
        client.FetchBattleTeams(response =>
        {
            if (!gameObject.activeInHierarchy || request != partyDetailsGeneration)
            {
                return;
            }

            BattleTeamData selectedTeam = null;
            foreach (BattleTeamData team in response.teams)
            {
                if (team != null && team.team_id == teamId)
                {
                    selectedTeam = team;
                    break;
                }

            }
            if (selectedTeam == null || selectedTeam.slots == null)
            {
                Debug.LogError($"Could not find expedition team '{teamId}' for party details.", this);
                return;
            }

            HashSet<string> selectedTraineeIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (BattleTeamSlotData slot in selectedTeam.slots)
            {
                if (slot == null || string.IsNullOrWhiteSpace(slot.trainee_id)
                    || !selectedTraineeIds.Add(slot.trainee_id))
                {
                    Debug.LogError($"Expedition team '{teamId}' contains invalid or duplicate trainee slots.", this);
                    return;
                }
            }
            client.FetchFinishedTrainees(trainees =>
            {
                if (!gameObject.activeInHierarchy || request != partyDetailsGeneration)
                {
                    return;
                }

                Dictionary<string, FinishedTraineeData> traineesById =
                    new Dictionary<string, FinishedTraineeData>(StringComparer.Ordinal);
                foreach (FinishedTraineeData finished in trainees)
                {
                    if (finished != null && !string.IsNullOrWhiteSpace(finished.trainee_id))
                    {
                        traineesById[finished.trainee_id] = finished;
                    }
                }

                foreach (string traineeId in selectedTraineeIds)
                {
                    if (!traineesById.TryGetValue(traineeId, out FinishedTraineeData finished)
                        || string.IsNullOrWhiteSpace(finished.trainee?.id))
                    {
                        Debug.LogError($"Expedition team references missing trainee '{traineeId}'.", this);
                        continue;
                    }
                    partyDetailsByCharacterId[finished.trainee.id] = finished;
                }
                BindPartyMarkerDetails();
            }, error =>
            {
                if (gameObject.activeInHierarchy && request == partyDetailsGeneration)
                {
                    Debug.LogError($"Failed to load expedition party details: {error}", this);
                }
            });
        }, error =>
        {
            if (gameObject.activeInHierarchy && request == partyDetailsGeneration)
            {
                Debug.LogError($"Failed to load expedition team details: {error}", this);
            }
        });
    }

    private void BindPartyMarkerDetails()
    {
        if (partyMarker == null)
        {
            return;
        }

        for (int i = 0; i < characterIds.Length && i < partyMarker.childCount; i++)
        {
            GameObject portraitObject = partyMarker.GetChild(i).gameObject;
            Image portrait = portraitObject.GetComponent<Image>();
            if (portrait == null)
            {
                continue;
            }

            if (partyDetailsByCharacterId.TryGetValue(characterIds[i], out FinishedTraineeData finished))
            {
                RightClickValuePopup.BindFinishedTrainee(portraitObject, finished, portrait.sprite);
            }
            else
            {
                RightClickValuePopup.ClearBinding(portraitObject);
            }
        }
    }

    private void StartBattle(int battleNumber)
    {
        if (isMoving || isOpeningExpedition || runOver
            || battleNumber != nextBattleNumber || !IsNextBattleAvailable())
        {
            return;
        }
        if (expeditionStartSequence != null)
        {
            StopCoroutine(expeditionStartSequence);
            expeditionStartSequence = null;
            expeditionStartText.gameObject.SetActive(false);
            isShowingExpeditionStart = false;
            SetRouteScrollingEnabled(true);
        }
        StartCoroutine(MovePartyToWaypoint(battleNumber));
    }

    private void UpdateCurrentBattleButtonColor(bool ready)
    {
        Color nodeColor = ready ? CurrentNodeColor : FutureNodeColor;
        ColorBlock colors = currentBattleButton.colors;
        colors.normalColor = nodeColor;
        colors.highlightedColor = ready
            ? Color.Lerp(nodeColor, Color.white, 0.4f)
            : FutureNodeColor;
        colors.pressedColor = ready
            ? Color.Lerp(nodeColor, Color.black, 0.15f)
            : FutureNodeColor;
        colors.disabledColor = FutureNodeColor;
        currentBattleButton.colors = colors;
    }

    private IEnumerator MovePartyToWaypoint(int battleNumber)
    {
        isMoving = true;
        closeButton.interactable = false;
        if (currentBattleButton != null)
        {
            currentBattleButton.interactable = false;
        }
        Vector2 start = partyMarker.anchoredPosition;
        Vector2 end = waypointPositions[battleNumber] + Vector2.up * PartyMarkerOffset;
        float elapsed = 0f;
        float duration = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            partyMarker.anchoredPosition = Vector2.Lerp(start, end, Mathf.Clamp01(elapsed / duration));
            yield return null;
        }
        partyMarker.anchoredPosition = end;
        isMoving = false;
        client.StartBattleRunBattle(runId, teamId, battleNumber);
    }

    private void UpdatePartyProgress()
    {
        if (isMoving || isShowingExpeditionStart || partyMarker == null
            || nextBattleNumber < 1 || nextBattleNumber >= waypointPositions.Count)
        {
            return;
        }

        double travelStartedAtEpochMs;
        double intervalMilliseconds;
        if (nextBattleNumber == 1)
        {
            travelStartedAtEpochMs = startedAtEpochMs + ExpeditionStartMessageDurationMillis;
            intervalMilliseconds = nextBattleAvailableAtEpochMs - travelStartedAtEpochMs;
            if (intervalMilliseconds <= 0d)
            {
                float initialProgress = EstimatedServerTimeEpochMs() >= nextBattleAvailableAtEpochMs
                    ? 1f
                    : 0f;
                partyMarker.anchoredPosition = Vector2.Lerp(
                    waypointPositions[0] + Vector2.up * PartyMarkerOffset,
                    waypointPositions[1] + Vector2.up * PartyMarkerOffset,
                    initialProgress);
                return;
            }
        }
        else
        {
            intervalMilliseconds = travelDurationSeconds * 1000d;
            travelStartedAtEpochMs = nextBattleAvailableAtEpochMs - intervalMilliseconds;
        }

        float progress = Mathf.Clamp01((float)(
            (EstimatedServerTimeEpochMs() - travelStartedAtEpochMs) / intervalMilliseconds));
        Vector2 start = waypointPositions[nextBattleNumber - 1] + Vector2.up * PartyMarkerOffset;
        Vector2 end = waypointPositions[nextBattleNumber] + Vector2.up * PartyMarkerOffset;
        partyMarker.anchoredPosition = Vector2.Lerp(start, end, progress);
    }

    private IEnumerator PlayExpeditionStartSequence()
    {
        expeditionStartText.gameObject.SetActive(true);
        expeditionStartText.transform.SetAsLastSibling();
        yield return new WaitForSecondsRealtime(ExpeditionStartMessageDuration);
        expeditionStartText.gameObject.SetActive(false);

        if (partyMarker != null && waypointPositions.Count > 1 && nextBattleNumber == 1)
        {
            Vector2 start = partyMarker.anchoredPosition;
            Vector2 end = waypointPositions[1] + Vector2.up * PartyMarkerOffset;
            float elapsed = 0f;
            while (elapsed < 2f && nextBattleNumber == 1 && !runOver)
            {
                elapsed += Time.unscaledDeltaTime;
                partyMarker.anchoredPosition = Vector2.Lerp(start, end, Mathf.Clamp01(elapsed / 2f));
                yield return null;
            }
            partyMarker.anchoredPosition = end;
        }

        isShowingExpeditionStart = false;
        expeditionStartSequence = null;
        SetRouteScrollingEnabled(true);
    }

    private void ScrollToWaypoint(int waypointIndex)
    {
        float scrollableHeight = routeContent.rect.height - routeViewport.rect.height;
        if (scrollableHeight <= 0f)
        {
            routeScroll.verticalNormalizedPosition = 0f;
            return;
        }
        float targetOffset = waypointPositions[waypointIndex].y - routeViewport.rect.height * 0.42f;
        routeScroll.verticalNormalizedPosition = Mathf.Clamp01(targetOffset / scrollableHeight);
    }

    private void SetRouteScrollingEnabled(bool enabled)
    {
        routeScroll.StopMovement();
        routeScroll.vertical = enabled;
    }

    private void UpdateInstruction()
    {
        statusText.text = "Preparing the next destination.";
    }

    private void SetServerClock(long serverTimeEpochMs)
    {
        serverTimeAtSyncEpochMs = serverTimeEpochMs;
        realtimeAtSync = Time.realtimeSinceStartup;
    }

    private long EstimatedServerTimeEpochMs()
    {
        return serverTimeAtSyncEpochMs
            + (long)((Time.realtimeSinceStartup - realtimeAtSync) * 1000f);
    }

    private bool IsNextBattleAvailable()
    {
        return EstimatedServerTimeEpochMs() >= nextBattleAvailableAtEpochMs;
    }

    private string FormatCountdown()
    {
        long remainingSeconds = Math.Max(
            0L, (long)Math.Ceiling((nextBattleAvailableAtEpochMs - EstimatedServerTimeEpochMs()) / 1000d));
        TimeSpan remaining = TimeSpan.FromSeconds(remainingSeconds);
        return remaining.TotalHours >= 1
            ? ((int)remaining.TotalHours).ToString("00") + ":" + remaining.Minutes.ToString("00")
                + ":" + remaining.Seconds.ToString("00")
            : remaining.Minutes.ToString("00") + ":" + remaining.Seconds.ToString("00");
    }

    private static Image MakeImage(
        Transform parent, string name, Color color, Vector2 anchorMin, Vector2 anchorMax)
    {
        RectTransform rect = MakeRect(parent, name, anchorMin, anchorMax);
        Image image = rect.gameObject.AddComponent<Image>();
        image.color = color;
        return image;
    }

    private static RectTransform MakeRect(
        Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax)
    {
        GameObject child = new GameObject(name, typeof(RectTransform));
        child.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)child.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }

    private static TMP_Text MakeText(
        Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, float fontSize)
    {
        RectTransform rect = MakeRect(parent, name, anchorMin, anchorMax);
        TextMeshProUGUI text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.fontSize = fontSize;
        text.color = Color.white;
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        return text;
    }

    private Button MakePositionedButton(
        Transform parent, string name, Vector2 position, Vector2 size, Color color, out TMP_Text label)
    {
        Button button = MakeAnchoredButton(parent, name,
            new Vector2(0.91f, 0.91f), new Vector2(0.98f, 0.99f), color, out label);
        RectTransform rect = (RectTransform)button.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = button.GetComponent<Image>();
        if (buttonSprite != null)
        {
            image.sprite = buttonSprite;
            image.type = Image.Type.Sliced;
        }
        SetButtonColors(button, color);
        label.fontSize = 16f;
        label.raycastTarget = false;
        return button;
    }

    private Button MakeAnchoredButton(
        Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color color, out TMP_Text label)
    {
        Image image = MakeImage(parent, name, Color.white, anchorMin, anchorMax);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
        if (buttonSprite != null)
        {
            image.sprite = buttonSprite;
            image.type = Image.Type.Sliced;
        }
        SetButtonColors(button, color);
        label = MakeText(image.transform, "Label", Vector2.zero, Vector2.one, 22f);
        return button;
    }

    private static void SetButtonColors(Button button, Color color)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = color;
        colors.highlightedColor = Color.Lerp(color, Color.white, 0.15f);
        colors.pressedColor = Color.Lerp(color, Color.black, 0.15f);
        colors.disabledColor = color;
        button.colors = colors;
    }

    private static void AddClickShield(Image panel)
    {
        Button shield = panel.gameObject.AddComponent<Button>();
        shield.targetGraphic = panel;
        shield.transition = Selectable.Transition.None;
        shield.navigation = new Navigation { mode = Navigation.Mode.None };
    }
}

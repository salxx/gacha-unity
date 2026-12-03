using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public sealed class BattleSceneController : MonoBehaviour
{
    [SerializeField] private Image[] characterImages;
    [SerializeField] private Image[] enemyImages;
    [Tooltip("Array indexes align corresponding character slots across lanes: Front[0] aligns with Close[0], Mid[0], and Back[0].")]
    [SerializeField] private Transform[] characterFrontPositions;
    [Tooltip("Array indexes align corresponding character slots across lanes: Close[0] aligns with Front[0], Mid[0], and Back[0].")]
    [SerializeField] private Transform[] characterClosePositions;
    [Tooltip("Array indexes align corresponding character slots across lanes: Mid[0] aligns with Front[0], Close[0], and Back[0].")]
    [SerializeField] private Transform[] characterMidPositions;
    [Tooltip("Array indexes align corresponding character slots across lanes: Back[0] aligns with Front[0], Close[0], and Mid[0].")]
    [SerializeField] private Transform[] characterBackPositions;
    [Tooltip("Array indexes align corresponding enemy slots across lanes: Front[0] aligns with Mid[0] and Back[0].")]
    [SerializeField] private Transform[] enemyFrontPositions;
    [Tooltip("Array indexes align corresponding enemy slots across lanes: Mid[0] aligns with Front[0] and Back[0].")]
    [SerializeField] private Transform[] enemyMidPositions;
    [Tooltip("Array indexes align corresponding enemy slots across lanes: Back[0] aligns with Front[0] and Mid[0].")]
    [SerializeField] private Transform[] enemyBackPositions;
    [SerializeField] private TMP_Text logText;
    [SerializeField] private Button finishButton;

    private const float InitialPlaybackSpeed = 1f;
    private const float FastPlaybackSpeed = 2f;
    private const float GearTriggerPauseDelay = 0.2f;
    private const float GearTriggerTransitionDuration = 0.3f;
    private const float GearTriggerDisplayDuration = 1f;
    private const float FloatingDamageDuration = 1.2f;
    private const float FloatingTextQueueGap = 0.3f;
    private const float FloatingDamageStartOffset = 0.05f;
    private const float FloatingDamageEndOffset = 0.2f;
    private static readonly Color CrippledTextColor = new Color(1f, 0.5f, 0f, 1f);
    private const float AttackDashDuration = 0.25f;
    private const float AttackDashDistance = 0.15f;
    private const float VictoryDelay = 1f;
    private const float EnemyDisappearDuration = 1.5f;
    private const float VictoryCheerDuration = 0.75f;
    private const float VictoryCheerHeight = 0.12f;
    private const float VictoryExitDuration = 2f;
    private const float FinalBattleSecondsToShow = 3f;
    private float playbackSpeed = InitialPlaybackSpeed;
    private float previousTimeScale = 1f;
    private bool isBattlePaused;
    private bool isShowingGearIntro;
    private GameObject activeGearIntroObject;
    private Button speedButton;
    private TMP_Text speedButtonText;
    private TMP_Text finishButtonText;
    private Image replayProgressFill;
    private RectTransform replayProgressFillRect;
    private TMP_Text resultText;
    private bool skipToFinalSecondsRequested;
    private bool hasSkippedToFinalSeconds;
    private bool skipRemainingCombatRequested;
    private bool battleResultShown;
    private bool charactersTeleportedForResultClick;
    private bool isFinishingBattle;
    private string battleWinner;
    private float combatReplayDuration;
    private float replayDuration;
    private readonly Dictionary<string, BattleCombatant> combatantsById =
        new Dictionary<string, BattleCombatant>();
    private readonly Dictionary<string, CombatantUi> uiByCombatantId =
        new Dictionary<string, CombatantUi>();
    private readonly Dictionary<string, string> namesById =
        new Dictionary<string, string>();
    private readonly Dictionary<string, float> lastAttackTimesById =
        new Dictionary<string, float>();
    private readonly Dictionary<string, CrippledTextState> crippledTextsByCombatantId =
        new Dictionary<string, CrippledTextState>();
    private readonly HashSet<string> combatantsWithGearIntro =
        new HashSet<string>();
    private readonly StringBuilder logBuilder = new StringBuilder();
    private BattleRunResponseEnvelope currentBattleRunResponse;
    private Button resultClickButton;

    private void Awake()
    {
        finishButtonText = finishButton.GetComponentInChildren<TMP_Text>(true);
        if (finishButtonText != null)
        {
            finishButtonText.text = "Skip";
        }
        speedButton = Instantiate(finishButton, finishButton.transform.parent, false);
        speedButton.name = "SpeedButton";
        speedButton.onClick = new Button.ButtonClickedEvent();
        speedButton.interactable = true;
        RectTransform rect = (RectTransform)speedButton.transform;
        rect.anchorMin = Vector2.one;
        rect.anchorMax = Vector2.one;
        rect.pivot = Vector2.one;
        rect.anchoredPosition = new Vector2(-20f, -20f);
        rect.sizeDelta = new Vector2(140f, 70f);
        speedButtonText = speedButton.GetComponentInChildren<TMP_Text>(true);

        RectTransform canvasRect = (RectTransform)logText.canvas.rootCanvas.transform;
        CreateReplayProgress(canvasRect);
        CreateResultText(canvasRect);
        CreateResultClickButton(canvasRect);
        RightClickValuePopup.AddClickHint(canvasRect, "BattleInteractionHint",
            "Right Mouse: Pause and View Details", Color.white,
            new Vector2(0.65f, 0.015f), new Vector2(0.98f, 0.06f), 15f);
    }

    private void CreateReplayProgress(RectTransform canvasRect)
    {
        GameObject backgroundObject = new GameObject(
            "ReplayProgress", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        backgroundObject.layer = logText.gameObject.layer;
        RectTransform backgroundRect = (RectTransform)backgroundObject.transform;
        backgroundRect.SetParent(canvasRect, false);
        backgroundRect.anchorMin = new Vector2(0.2f, 1f);
        backgroundRect.anchorMax = new Vector2(0.8f, 1f);
        backgroundRect.pivot = new Vector2(0.5f, 1f);
        backgroundRect.anchoredPosition = new Vector2(0f, -18f);
        backgroundRect.sizeDelta = new Vector2(0f, 42f);
        Image background = backgroundObject.GetComponent<Image>();
        background.color = new Color(0.03f, 0.045f, 0.065f, 0.94f);
        background.raycastTarget = false;

        GameObject fillObject = new GameObject(
            "Fill", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        fillObject.layer = logText.gameObject.layer;
        RectTransform fillRect = (RectTransform)fillObject.transform;
        fillRect.SetParent(backgroundRect, false);
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 1f);
        fillRect.pivot = new Vector2(0f, 0.5f);
        fillRect.offsetMin = new Vector2(3f, 3f);
        fillRect.offsetMax = new Vector2(-3f, -3f);
        replayProgressFillRect = fillRect;
        replayProgressFill = fillObject.GetComponent<Image>();
        replayProgressFill.color = new Color(0.91f, 0.63f, 0.24f, 1f);
        replayProgressFill.type = Image.Type.Simple;
        replayProgressFill.raycastTarget = false;

        UpdateReplayProgress(0f, 0f);
    }

    private void CreateResultText(RectTransform canvasRect)
    {
        GameObject resultObject = new GameObject(
            "BattleResult", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        resultObject.layer = logText.gameObject.layer;
        RectTransform resultRect = (RectTransform)resultObject.transform;
        resultRect.SetParent(canvasRect, false);
        resultRect.anchorMin = new Vector2(0.1f, 0.4f);
        resultRect.anchorMax = new Vector2(0.9f, 0.6f);
        resultRect.offsetMin = Vector2.zero;
        resultRect.offsetMax = Vector2.zero;
        resultText = resultObject.GetComponent<TextMeshProUGUI>();
        resultText.font = logText.font;
        resultText.fontSize = 88f;
        resultText.fontStyle = FontStyles.Bold;
        resultText.alignment = TextAlignmentOptions.Center;
        resultText.raycastTarget = false;
        resultText.gameObject.SetActive(false);
    }

    private void CreateResultClickButton(RectTransform canvasRect)
    {
        GameObject clickObject = new GameObject(
            "ResultClickArea", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        clickObject.layer = logText.gameObject.layer;
        RectTransform clickRect = (RectTransform)clickObject.transform;
        clickRect.SetParent(canvasRect, false);
        clickRect.anchorMin = Vector2.zero;
        clickRect.anchorMax = Vector2.one;
        clickRect.offsetMin = Vector2.zero;
        clickRect.offsetMax = Vector2.zero;
        Image clickImage = clickObject.GetComponent<Image>();
        clickImage.color = new Color(0f, 0f, 0f, 0f);
        clickImage.raycastTarget = true;
        resultClickButton = clickObject.AddComponent<Button>();
        resultClickButton.targetGraphic = clickImage;
        resultClickButton.transition = Selectable.Transition.None;
        resultClickButton.navigation = new Navigation { mode = Navigation.Mode.None };
        resultClickButton.onClick.AddListener(HandleResultScreenClick);
        clickObject.SetActive(false);
    }

    private void UpdateReplayProgress(float currentTime, float duration)
    {
        float replayCurrentTime = Mathf.Clamp(currentTime, 0f, Mathf.Max(0f, duration));
        replayDuration = Mathf.Max(0f, duration);
        if (replayProgressFill != null)
        {
            float progress = replayDuration > 0f
                ? replayCurrentTime / replayDuration
                : 0f;
            replayProgressFillRect.localScale = new Vector3(progress, 1f, 1f);
        }
    }

    private void ShowBattleResult(string result)
    {
        if (battleResultShown)
        {
            return;
        }

        battleResultShown = true;
        resultText.text = result;
        resultText.color = result == "Victory"
            ? new Color(1f, 0.82f, 0.25f, 1f)
            : new Color(0.9f, 0.2f, 0.2f, 1f);
        resultText.gameObject.SetActive(true);
        finishButton.gameObject.SetActive(false);
        speedButton.gameObject.SetActive(false);
        resultClickButton.gameObject.SetActive(true);
        resultClickButton.transform.SetAsLastSibling();
        resultText.transform.SetAsLastSibling();
    }

    private void OnEnable()
    {
        previousTimeScale = Time.timeScale;
        isBattlePaused = false;
        isShowingGearIntro = false;
        skipToFinalSecondsRequested = false;
        hasSkippedToFinalSeconds = false;
        skipRemainingCombatRequested = false;
        battleResultShown = false;
        charactersTeleportedForResultClick = false;
        isFinishingBattle = false;
        battleWinner = null;
        combatReplayDuration = 0f;
        replayDuration = 0f;
        UpdateReplayProgress(0f, 0f);
        finishButton.interactable = true;
        finishButton.gameObject.SetActive(true);
        if (finishButtonText != null)
        {
            finishButtonText.text = "Skip";
        }
        resultClickButton.gameObject.SetActive(false);
        resultText.gameObject.SetActive(false);
        speedButton.gameObject.SetActive(true);
        speedButton.onClick.AddListener(TogglePlaybackSpeed);
        UpdateSpeedButton();
        ApplyPlaybackTimeScale();
        finishButton.onClick.AddListener(FinishBattle);
    }

    private void OnDisable()
    {
        finishButton.onClick.RemoveListener(FinishBattle);
        skipToFinalSecondsRequested = false;
        isFinishingBattle = false;
        speedButton.onClick.RemoveListener(TogglePlaybackSpeed);
        speedButton.gameObject.SetActive(false);
        isBattlePaused = false;
        isShowingGearIntro = false;
        if (activeGearIntroObject != null)
        {
            Destroy(activeGearIntroObject);
            activeGearIntroObject = null;
        }
        Time.timeScale = previousTimeScale;
    }

    private void OnDestroy()
    {
        if (speedButton != null)
        {
            Destroy(speedButton.gameObject);
        }
    }

    public void PauseBattle()
    {
        isBattlePaused = true;
        ApplyPlaybackTimeScale();
    }

    public void ResumeBattle()
    {
        isBattlePaused = false;
        ApplyPlaybackTimeScale();
    }

    public void SetPlaybackSpeed(float speed)
    {
        if (speed <= 0f || float.IsNaN(speed) || float.IsInfinity(speed))
        {
            throw new ArgumentOutOfRangeException(
                nameof(speed), "Playback speed must be positive and finite.");
        }

        playbackSpeed = speed;
        UpdateSpeedButton();
        ApplyPlaybackTimeScale();
    }

    private void TogglePlaybackSpeed()
    {
        SetPlaybackSpeed(playbackSpeed == InitialPlaybackSpeed ? FastPlaybackSpeed : InitialPlaybackSpeed);
    }

    private void UpdateSpeedButton()
    {
        speedButtonText.text = playbackSpeed.ToString("0.#") + "x";
    }

    private void ApplyPlaybackTimeScale()
    {
        if (!isActiveAndEnabled)
        {
            return;
        }
        Time.timeScale = isBattlePaused || isShowingGearIntro ? 0f : playbackSpeed;
    }

    private void Start()
    {
        logText.text = "Preparing battle...";
        StartCoroutine(LoadAndPlayBattle());
    }

    private IEnumerator LoadAndPlayBattle()
    {
        GameClient client = GameClient.Instance;
        if (!client.IsLoggedIn)
        {
            ShowError("Connect to a player before starting a battle.");
            yield break;
        }

        if (client.IsBattleRunActive)
        {
            yield return LoadAndPlayBattleRun(client);
            yield break;
        }

        string playerId = client.CurrentPlayer.playerId;
        string url = client.BackendUrl.TrimEnd('/') + "/battle?player_id="
            + UnityWebRequest.EscapeURL(playerId);
        if (!string.IsNullOrWhiteSpace(client.SelectedBattleTeamId))
        {
            url += "&team_id=" + UnityWebRequest.EscapeURL(client.SelectedBattleTeamId);
        }

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

            if (request.result != UnityWebRequest.Result.Success)
            {
                string responseDetails = request.downloadHandler == null
                    ? string.Empty
                    : request.downloadHandler.text;
                ShowError("Could not load battle: " + request.error
                    + (string.IsNullOrEmpty(responseDetails) ? string.Empty : "\n" + responseDetails));
                yield break;
            }

            BattleReplay replay;
            try
            {
                replay = JsonUtility.FromJson<BattleReplay>(request.downloadHandler.text);
            }
            catch (Exception exception)
            {
                ShowError("Could not read battle response: " + exception.Message);
                yield break;
            }

            if (!IsValidReplay(replay))
            {
                ShowError("The backend returned an incomplete battle replay.");
                yield break;
            }

            battleWinner = replay.winner;
            if (!InitializeCombatants(replay.combatants))
            {
                yield break;
            }
            ClearLog();
            yield return PlayActions(replay.actions);
            if (replay.winner == "character")
            {
                yield return PlayVictorySequence();
            }
            else
            {
                ShowBattleResult("Defeat");
            }
            AppendLog("Battle finished. Winner: " + replay.winner + ".");
            CompleteBattlePlayback();
        }
    }

    private IEnumerator LoadAndPlayBattleRun(GameClient client)
    {
        BattleRunResponseEnvelope response;
        try
        {
            response = JsonUtility.FromJson<BattleRunResponseEnvelope>(
                client.PendingBattleRunResponseJson);
        }
        catch (Exception exception)
        {
            ShowError("Could not read battle-run response: " + exception.Message);
            yield break;
        }

        if (response == null || !response.success || response.run_id != client.ActiveBattleRunId
            || response.battle_number != client.ActiveBattleNumber || response.reward_tokens < 0
            || response.stats == null || response.battle == null || !response.battle.success
            || !IsValidReplay(response.battle))
        {
            ShowError("The backend returned an incomplete battle-run response.");
            yield break;
        }

        if (!InitializeCombatants(response.battle.combatants))
        {
            yield break;
        }
        battleWinner = response.battle.winner;
        currentBattleRunResponse = response;
        ClearLog();
        yield return PlayActions(response.battle.actions);
        if (response.battle.winner == "character")
        {
            yield return PlayVictorySequence();
        }
        else
        {
            ShowBattleResult("Defeat");
        }
        AppendLog("Battle finished. Winner: " + response.battle.winner + ".");
        CompleteBattlePlayback();
    }

    private static bool IsValidReplay(BattleReplay replay)
    {
        if (replay == null || !replay.success || replay.combatants == null
            || replay.actions == null || string.IsNullOrEmpty(replay.winner))
        {
            return false;
        }

        int characterCount = 0;
        int enemyCount = 0;
        Dictionary<string, int> characterPositionCounts = new Dictionary<string, int>();
        HashSet<string> occupiedCharacterSlots = new HashSet<string>();
        bool hasSelectedTeam = GameClient.Instance != null
            && !string.IsNullOrWhiteSpace(GameClient.Instance.SelectedBattleTeamId);
        foreach (BattleCombatant combatant in replay.combatants)
        {
            if (combatant == null || string.IsNullOrEmpty(combatant.id)
                || combatant.traits == null)
            {
                return false;
            }

            if (combatant.side == "character")
            {
                characterCount++;
            }
            else if (combatant.side == "enemy")
            {
                enemyCount++;
            }
            else
            {
                return false;
            }

            string position = GetPosition(combatant);
            if (combatant.side == "enemy" && position == "close")
            {
                return false;
            }
            if (combatant.side == "character")
            {
                characterPositionCounts.TryGetValue(position, out int positionCount);
                characterPositionCounts[position] = positionCount + 1;
                if (positionCount >= 2)
                {
                    return false;
                }
            }
            if (hasSelectedTeam && combatant.side == "character"
                && (!combatant.has_slot || combatant.slot < 0 || combatant.slot > 1
                    || !occupiedCharacterSlots.Add(position + ":" + combatant.slot)))
            {
                return false;
            }
        }

        return characterCount > 0 && characterCount <= 8 && enemyCount > 0;
    }

    private bool InitializeCombatants(List<BattleCombatant> combatants)
    {
        combatantsById.Clear();
        uiByCombatantId.Clear();
        namesById.Clear();
        lastAttackTimesById.Clear();
        crippledTextsByCombatantId.Clear();
        combatantsWithGearIntro.Clear();
        RectTransform canvasRect = (RectTransform)logText.canvas.rootCanvas.transform;

        int characterCount = 0;
        int enemyCount = 0;
        foreach (BattleCombatant combatant in combatants)
        {
            if (combatant.side == "character")
            {
                characterCount++;
            }
            else
            {
                enemyCount++;
            }
        }
        if (!EnsureImageCapacity(ref characterImages, characterCount, "character")
            || !EnsureImageCapacity(ref enemyImages, enemyCount, "enemy"))
        {
            return false;
        }
        if (!TryAssignRandomEnemySlots(
                combatants,
                canvasRect,
                out Dictionary<string, int> enemySlotIndices,
                out Dictionary<string, EnemyVisualPlacement> enemyPlacements))
        {
            return false;
        }

        foreach (Image image in characterImages)
        {
            if (image == null)
            {
                continue;
            }
            image.gameObject.SetActive(false);
            image.color = Color.white;
        }
        foreach (Image image in enemyImages)
        {
            if (image == null)
            {
                continue;
            }
            image.gameObject.SetActive(false);
            image.color = Color.white;
        }

        int characterIndex = 0;
        int enemyIndex = 0;
        Dictionary<string, int> positionSlotIndices = new Dictionary<string, int>();
        List<CombatantRenderOrder> combatantRenderOrder =
            new List<CombatantRenderOrder>();

        foreach (BattleCombatant combatant in combatants)
        {
            Image[] sideImages = combatant.side == "character" ? characterImages : enemyImages;
            int sideIndex = combatant.side == "character" ? characterIndex++ : enemyIndex++;
            if (sideIndex >= sideImages.Length)
            {
                ShowError("Assign an image for every " + combatant.side + " combatant in the Inspector.");
                return false;
            }

            Image image = sideImages[sideIndex];
            string position = GetPosition(combatant);
            int slotIndex;
            Vector3 imagePosition;
            float imageScale = 1f;
            if (combatant.side == "enemy")
            {
                slotIndex = enemySlotIndices[combatant.id];
                EnemyVisualPlacement placement = enemyPlacements[combatant.id];
                imagePosition = placement.worldPosition;
                imageScale = placement.scale;
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(GameClient.Instance.SelectedBattleTeamId))
                {
                    slotIndex = combatant.slot;
                }
                else
                {
                    string positionKey = combatant.side + ":" + position;
                    positionSlotIndices.TryGetValue(positionKey, out slotIndex);
                    positionSlotIndices[positionKey] = slotIndex + 1;
                }
                Transform[] lanePositions = GetLanePositions(combatant.side, position);
                if (slotIndex >= lanePositions.Length || lanePositions[slotIndex] == null)
                {
                    ShowError("Assign a " + combatant.side + " position GameObject for "
                    + position + " slot " + (slotIndex + 1) + " in the Inspector.");
                    return false;
                }
                imagePosition = lanePositions[slotIndex].position;
            }
            if (combatant.side == "character" && !string.IsNullOrEmpty(combatant.character_id))
            {
                Sprite characterSprite = Resources.Load<Sprite>(
                    "Images/Characters/" + combatant.character_id);
                if (characterSprite != null)
                {
                    image.sprite = characterSprite;
                }
            }

            Slider[] sliders = image.GetComponentsInChildren<Slider>(true);
            if (sliders.Length < 2)
            {
                ShowError("The " + combatant.side + " image at index " + sideIndex
                    + " must have health and cooldown child Sliders.");
                return false;
            }

            PositionCombatantImage(
                image.rectTransform,
                sliders,
                canvasRect,
                imagePosition,
                imageScale,
                combatant.side == "enemy");
            combatant.health = combatant.initial_health;
            GameObject detailsTarget = CreateCombatantDetailsTarget(image);
            RightClickValuePopup.BindBattleCombatant(
                detailsTarget,
                string.IsNullOrWhiteSpace(combatant.name) ? combatant.side : combatant.name,
                combatant.character_title,
                combatant.tier,
                ToTraits(combatant.traits),
                combatant.health,
                combatant.max_health,
                position,
                combatant.skills,
                image.sprite,
                () =>
                {
                    bool wasPaused = isBattlePaused;
                    PauseBattle();
                    return () =>
                    {
                        if (!wasPaused)
                        {
                            ResumeBattle();
                        }
                    };
                });
            combatantsById.Add(combatant.id, combatant);
            CombatantUi combatantUi = new CombatantUi(image, sliders[0], sliders[1]);
            uiByCombatantId.Add(combatant.id, combatantUi);
            combatantRenderOrder.Add(new CombatantRenderOrder(
                combatant.side, position, slotIndex, combatantUi));
            lastAttackTimesById.Add(combatant.id, 0f);
            namesById.Add(combatant.id, string.IsNullOrEmpty(combatant.name)
                ? combatant.side
                : combatant.name);
            SetHealth(combatantUi, combatant.max_health, combatant.initial_health);
            SetCooldown(sliders[1], 0f);
            image.gameObject.SetActive(true);
        }

        SortCombatantRenderOrder(combatantRenderOrder);
        speedButton.transform.SetAsLastSibling();
        return true;
    }

    private static GameObject CreateCombatantDetailsTarget(Image image)
    {
        Transform existing = image.transform.Find("DetailsClickTarget");
        GameObject target;
        if (existing != null)
        {
            target = existing.gameObject;
        }
        else
        {
            target = new GameObject(
                "DetailsClickTarget", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            target.layer = image.gameObject.layer;
            target.transform.SetParent(image.transform, false);
        }

        RectTransform rect = (RectTransform)target.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.SetAsLastSibling();
        Image clickImage = target.GetComponent<Image>();
        clickImage.color = new Color(0f, 0f, 0f, 0f);
        clickImage.raycastTarget = true;
        return target;
    }

    private static Traits ToTraits(BattleTraits traits)
    {
        return traits == null
            ? null
            : new Traits
            {
                power = traits.power,
                agility = traits.agility,
                impact = traits.impact,
                defense = traits.defense,
                finesse = traits.finesse
            };
    }

    private static void SortCombatantRenderOrder(List<CombatantRenderOrder> combatants)
    {
        combatants.Sort((left, right) =>
        {
            int sideOrder = string.CompareOrdinal(left.side, right.side);
            if (sideOrder != 0)
            {
                return sideOrder;
            }

            int laneOrder = string.CompareOrdinal(left.position, right.position);
            return laneOrder != 0
                ? laneOrder
                : left.slotIndex.CompareTo(right.slotIndex);
        });

        foreach (CombatantRenderOrder combatant in combatants)
        {
            combatant.ui.slider.transform.SetAsLastSibling();
            combatant.ui.cooldownSlider.transform.SetAsLastSibling();
            combatant.ui.image.transform.SetAsLastSibling();
        }
    }

    private bool TryAssignRandomEnemySlots(
        List<BattleCombatant> combatants,
        RectTransform canvasRect,
        out Dictionary<string, int> slotIndices,
        out Dictionary<string, EnemyVisualPlacement> placements)
    {
        slotIndices = new Dictionary<string, int>();
        placements = new Dictionary<string, EnemyVisualPlacement>();
        Dictionary<string, List<BattleCombatant>> enemiesByLane =
            new Dictionary<string, List<BattleCombatant>>();
        foreach (BattleCombatant combatant in combatants)
        {
            if (combatant.side != "enemy")
            {
                continue;
            }

            string lane = GetPosition(combatant);
            if (!enemiesByLane.TryGetValue(lane, out List<BattleCombatant> laneEnemies))
            {
                laneEnemies = new List<BattleCombatant>();
                enemiesByLane.Add(lane, laneEnemies);
            }
            laneEnemies.Add(combatant);
        }

        Dictionary<string, Vector3> laneCenters = new Dictionary<string, Vector3>();
        List<float> laneCenterXs = new List<float>();
        foreach (KeyValuePair<string, List<BattleCombatant>> lane in enemiesByLane)
        {
            Transform[] lanePositions = GetLanePositions("enemy", lane.Key);
            Vector3 center = Vector3.zero;
            int positionCount = 0;
            foreach (Transform lanePosition in lanePositions)
            {
                if (lanePosition != null)
                {
                    center += canvasRect.InverseTransformPoint(lanePosition.position);
                    positionCount++;
                }
            }
            if (positionCount == 0)
            {
                ShowError("Assign a position GameObject for every enemy in the " + lane.Key + " lane.");
                return false;
            }
            center /= positionCount;
            laneCenters.Add(lane.Key, center);
            laneCenterXs.Add(center.x);
        }

        float imageWidth = Mathf.Max(1f, enemyImages[0].rectTransform.rect.width);
        float imageHeight = Mathf.Max(1f, enemyImages[0].rectTransform.rect.height);
        float maxScaleForLaneSpacing = 1f;
        if (laneCenterXs.Count > 1)
        {
            laneCenterXs.Sort();
            float minimumLaneSpacing = float.PositiveInfinity;
            for (int i = 1; i < laneCenterXs.Count; i++)
            {
                minimumLaneSpacing = Mathf.Min(
                    minimumLaneSpacing, laneCenterXs[i] - laneCenterXs[i - 1]);
            }
            maxScaleForLaneSpacing = Mathf.Clamp(
                (minimumLaneSpacing - 12f) / imageWidth, 0.05f, 1f);
        }

        const float StackGapRatio = 0.08f;
        float usableHeight = Mathf.Max(1f, canvasRect.rect.height * 0.85f);
        foreach (KeyValuePair<string, List<BattleCombatant>> lane in enemiesByLane)
        {
            List<BattleCombatant> laneEnemies = lane.Value;
            float totalHeightAtScaleOne =
                imageHeight * (1f + (laneEnemies.Count - 1) * (1f + StackGapRatio));
            float scale = Mathf.Min(
                maxScaleForLaneSpacing,
                usableHeight / totalHeightAtScaleOne);
            scale = Mathf.Clamp(scale, 0.05f, 1f);

            float scaledHeight = imageHeight * scale;
            float step = scaledHeight * (1f + StackGapRatio);
            float totalHeight = scaledHeight + step * (laneEnemies.Count - 1);
            Vector3 laneCenter = laneCenters[lane.Key];
            float groupCenterY = laneCenter.y + scaledHeight * 0.5f;
            float firstPositionY = groupCenterY - totalHeight * 0.5f;
            List<EnemyVisualPlacement> lanePlacements =
                new List<EnemyVisualPlacement>(laneEnemies.Count);
            for (int i = 0; i < laneEnemies.Count; i++)
            {
                Vector3 localPosition = new Vector3(
                    laneCenter.x, firstPositionY + step * i, laneCenter.z);
                lanePlacements.Add(new EnemyVisualPlacement(
                    canvasRect.TransformPoint(localPosition), scale, i));
            }

            for (int i = 0; i < lanePlacements.Count; i++)
            {
                int swapIndex = UnityEngine.Random.Range(i, lanePlacements.Count);
                (lanePlacements[i], lanePlacements[swapIndex]) =
                    (lanePlacements[swapIndex], lanePlacements[i]);
            }
            for (int i = 0; i < laneEnemies.Count; i++)
            {
                EnemyVisualPlacement placement = lanePlacements[i];
                slotIndices.Add(laneEnemies[i].id, placement.slotIndex);
                placements.Add(laneEnemies[i].id, placement);
            }
        }
        return true;
    }

    private bool EnsureImageCapacity(ref Image[] images, int requiredCount, string side)
    {
        images = images ?? Array.Empty<Image>();
        if (requiredCount == 0)
        {
            return true;
        }
        Image template = null;
        foreach (Image image in images)
        {
            if (image != null)
            {
                template = image;
                break;
            }
        }
        if (template == null)
        {
            ShowError("Assign at least one " + side + " image template in the Inspector.");
            return false;
        }

        Image[] expandedImages = new Image[Mathf.Max(requiredCount, images.Length)];
        Array.Copy(images, expandedImages, images.Length);
        for (int i = 0; i < requiredCount; i++)
        {
            if (expandedImages[i] != null)
            {
                continue;
            }
            GameObject clone = Instantiate(
                template.gameObject, template.transform.parent, false);
            clone.name = template.name + " (" + (i + 1) + ")";
            clone.SetActive(false);
            expandedImages[i] = clone.GetComponent<Image>();
        }
        images = expandedImages;
        return true;
    }

    private static string GetPosition(BattleCombatant combatant)
    {
        if (combatant.position == "front" || combatant.position == "close"
            || combatant.position == "mid" || combatant.position == "back")
        {
            return combatant.position;
        }
        return combatant.side == "enemy" ? "mid" : "front";
    }

    private Transform[] GetLanePositions(string side, string lane)
    {
        if (side == "character")
        {
            return lane switch
            {
                "front" => characterFrontPositions ?? Array.Empty<Transform>(),
                "close" => characterClosePositions ?? Array.Empty<Transform>(),
                "mid" => characterMidPositions ?? Array.Empty<Transform>(),
                "back" => characterBackPositions ?? Array.Empty<Transform>(),
                _ => Array.Empty<Transform>()
            };
        }

        return lane switch
        {
            "front" => enemyFrontPositions ?? Array.Empty<Transform>(),
            "mid" => enemyMidPositions ?? Array.Empty<Transform>(),
            "back" => enemyBackPositions ?? Array.Empty<Transform>(),
            _ => Array.Empty<Transform>()
        };
    }

    private static void PositionCombatantImage(
        RectTransform imageRect,
        Slider[] sliders,
        RectTransform canvasRect,
        Vector3 position,
        float scale,
        bool applyScale)
    {
        Vector3[] sliderOffsets = new Vector3[sliders.Length];
        for (int i = 0; i < sliders.Length; i++)
        {
            sliderOffsets[i] = imageRect.InverseTransformPoint(sliders[i].transform.position);
            sliders[i].transform.SetParent(canvasRect, true);
        }

        imageRect.SetParent(canvasRect, true);
        imageRect.position = position;
        if (applyScale)
        {
            imageRect.localScale = Vector3.one * scale;
        }

        for (int i = 0; i < sliders.Length; i++)
        {
            sliders[i].transform.position = imageRect.TransformPoint(sliderOffsets[i]);
        }
    }

    private IEnumerator PlayActions(List<BattleAction> actions)
    {
        float previousTime = 0f;
        float replayEndTime = 0f;
        foreach (BattleAction action in actions)
        {
            replayEndTime = Mathf.Max(replayEndTime, action.time_seconds);
        }
        combatReplayDuration = replayEndTime;
        replayDuration = combatReplayDuration;
        UpdateReplayProgress(0f, replayDuration);

        for (int actionIndex = 0; actionIndex < actions.Count; actionIndex++)
        {
            if (skipRemainingCombatRequested)
            {
                skipRemainingCombatRequested = false;
                if (!ApplyRemainingActions(actions, actionIndex))
                {
                    yield break;
                }
                previousTime = replayEndTime;
                UpdateCooldowns(previousTime);
                UpdateReplayProgress(previousTime, replayDuration);
                break;
            }

            if (skipToFinalSecondsRequested)
            {
                skipToFinalSecondsRequested = false;
                float targetTime = Mathf.Max(previousTime, replayEndTime - FinalBattleSecondsToShow);
                int nextActionIndex = actionIndex;
                if (!ApplySkippedActionsBeforeTime(actions, ref nextActionIndex, targetTime))
                {
                    yield break;
                }
                previousTime = targetTime;
                UpdateCooldowns(previousTime);
                UpdateReplayProgress(previousTime, replayDuration);
                actionIndex = nextActionIndex - 1;
                continue;
            }

            BattleAction action = actions[actionIndex];
            float actionTime = Mathf.Max(previousTime, action.time_seconds);
            bool skippedCurrentAction = false;
            while (previousTime < actionTime)
            {
                yield return null;
                if (skipRemainingCombatRequested)
                {
                    skipRemainingCombatRequested = false;
                    if (!ApplyRemainingActions(actions, actionIndex))
                    {
                        yield break;
                    }
                    previousTime = replayEndTime;
                    UpdateCooldowns(previousTime);
                    UpdateReplayProgress(previousTime, replayDuration);
                    actionIndex = actions.Count;
                    break;
                }
                if (skipToFinalSecondsRequested)
                {
                    skipToFinalSecondsRequested = false;
                    float targetTime = Mathf.Max(
                        previousTime, replayEndTime - FinalBattleSecondsToShow);
                    int nextActionIndex = actionIndex;
                    if (!ApplySkippedActionsBeforeTime(actions, ref nextActionIndex, targetTime))
                    {
                        yield break;
                    }
                    previousTime = targetTime;
                    UpdateCooldowns(previousTime);
                    UpdateReplayProgress(previousTime, replayDuration);
                    skippedCurrentAction = nextActionIndex > actionIndex;
                    if (skippedCurrentAction)
                    {
                        actionIndex = nextActionIndex - 1;
                    }
                    break;
                }
                else
                {
                    previousTime = Mathf.Min(actionTime, previousTime + Time.deltaTime);
                }
                UpdateCooldowns(previousTime);
                UpdateReplayProgress(previousTime, replayDuration);
            }
            if (skippedCurrentAction)
            {
                continue;
            }
            if (actionIndex >= actions.Count)
            {
                break;
            }

            if (!combatantsById.TryGetValue(action.target_id, out BattleCombatant target)
                || !uiByCombatantId.TryGetValue(action.target_id, out CombatantUi targetUi))
            {
                ShowError("Battle replay references an unknown target: " + action.target_id);
                yield break;
            }

            if (IsGearEffectTrigger(action)
                && combatantsById.TryGetValue(action.attacker_id, out BattleCombatant gearAttacker)
                && gearAttacker.side == "character"
                && uiByCombatantId.TryGetValue(action.attacker_id, out CombatantUi gearAttackerUi)
                && combatantsWithGearIntro.Add(action.attacker_id))
            {
                yield return ShowGearTriggerIntro(gearAttackerUi.image);
                if (skipRemainingCombatRequested)
                {
                    skipRemainingCombatRequested = false;
                    if (!ApplyRemainingActions(actions, actionIndex))
                    {
                        yield break;
                    }
                    previousTime = replayEndTime;
                    UpdateCooldowns(previousTime);
                    UpdateReplayProgress(previousTime, replayDuration);
                    break;
                }
            }

            if (combatantsById.TryGetValue(action.attacker_id, out BattleCombatant attacker)
                && uiByCombatantId.TryGetValue(action.attacker_id, out CombatantUi attackerUi))
            {
                float direction = attacker.side == "character" ? 1f : -1f;
                StartCoroutine(AnimateAttackDash(attackerUi.image.rectTransform, direction));
                if (action.type == "attack" || action.type == "execute")
                {
                    lastAttackTimesById[action.attacker_id] = actionTime;
                    SetCooldown(attackerUi.cooldownSlider, 0f);
                }
            }

            SetHealth(targetUi, target.max_health, action.target_health);
            if (action.target_health <= 0)
            {
                targetUi.image.color = Color.gray;
                targetUi.slider.gameObject.SetActive(false);
                targetUi.cooldownSlider.gameObject.SetActive(false);
            }
            if (action.damage > 0)
            {
                QueueFloatingText(
                    targetUi, "-" + action.damage, new Color(0.6f, 0.08f, 0.08f, 1f));
            }
            else if (action.evaded)
            {
                QueueFloatingText(targetUi, "Evade", new Color(0.2f, 0.2f, 0.2f, 1f));
            }

            string attackerName = namesById[action.attacker_id];
            string targetName = namesById[action.target_id];
            string attackName = action.type switch
            {
                "double_slash" => "double-slash",
                "execute" => "execute",
                _ => "attack"
            };
            if (action.triggered_skills != null)
            {
                foreach (BattleTriggeredSkill triggeredSkill in action.triggered_skills)
                {
                    if (triggeredSkill != null)
                    {
                        if (triggeredSkill.id == "skill_004a" || triggeredSkill.id == "skill_004b")
                        {
                            int healthAfterDamage = Mathf.Max(0, target.health - action.damage);
                            int healing = action.target_health - healthAfterDamage;
                            if (healing > 0)
                            {
                                QueueFloatingText(targetUi, "+" + healing, new Color(0.08f, 0.6f, 0.08f, 1f));
                            }
                        }
                        AppendLog(FormatTime(action.time_seconds) + " " + attackerName
                            + " triggered " + triggeredSkill.name + ".");
                    }
                }
            }
            if (action.triggered_effects != null)
            {
                foreach (BattleTriggeredEffect triggeredEffect in action.triggered_effects)
                {
                    if (triggeredEffect != null)
                    {
                        if (triggeredEffect.id == "gear_002")
                        {
                            ShowCrippledText(
                                target.id,
                                targetUi.image,
                                triggeredEffect.duration_seconds);
                        }
                        AppendLog(FormatTime(action.time_seconds) + " " + attackerName
                            + " triggered " + triggeredEffect.name + " on " + targetName
                            + ", halving remaining damage mitigation after Impact for "
                            + triggeredEffect.duration_seconds.ToString("0.###") + "s.");
                    }
                }
            }
            if (action.evaded)
            {
                AppendLog(FormatTime(action.time_seconds) + " " + targetName + " evaded "
                    + attackerName + "'s " + attackName + " #" + action.attacker_attack_count + ".");
            }
            else if (action.type == "execute")
            {
                AppendLog(FormatTime(action.time_seconds) + " " + attackerName
                    + " executed " + targetName + " for " + action.damage
                    + " damage. " + target.health + " -> " + action.target_health + " HP.");
            }
            else
            {
                AppendLog(FormatTime(action.time_seconds) + " " + attackerName + " "
                    + attackName + " #" + action.attacker_attack_count + " hit "
                    + targetName + " for " + action.damage + " damage. "
                    + target.health + " -> " + action.target_health + " HP.");
            }
            target.health = action.target_health;
            previousTime = actionTime;
            UpdateReplayProgress(previousTime, replayDuration);
        }

        UpdateReplayProgress(combatReplayDuration, replayDuration);
    }

    private bool ApplySkippedActionsBeforeTime(
        List<BattleAction> actions, ref int nextActionIndex, float targetTime)
    {
        while (nextActionIndex < actions.Count
            && actions[nextActionIndex].time_seconds < targetTime)
        {
            if (!ApplySkippedAction(actions[nextActionIndex]))
            {
                return false;
            }
            nextActionIndex++;
        }
        return true;
    }

    private bool ApplyRemainingActions(List<BattleAction> actions, int startIndex)
    {
        for (int actionIndex = startIndex; actionIndex < actions.Count; actionIndex++)
        {
            if (!ApplySkippedAction(actions[actionIndex]))
            {
                return false;
            }
        }
        return true;
    }

    private bool ApplySkippedAction(BattleAction action)
    {
        if (!combatantsById.TryGetValue(action.target_id, out BattleCombatant target)
            || !uiByCombatantId.TryGetValue(action.target_id, out CombatantUi targetUi))
        {
            ShowError("Battle replay references an unknown target: " + action.target_id);
            return false;
        }

        target.health = action.target_health;
        SetHealth(targetUi, target.max_health, target.health);
        if (target.health <= 0)
        {
            targetUi.image.color = Color.gray;
            targetUi.slider.gameObject.SetActive(false);
            targetUi.cooldownSlider.gameObject.SetActive(false);
        }
        if ((action.type == "attack" || action.type == "execute")
            && lastAttackTimesById.ContainsKey(action.attacker_id))
        {
            lastAttackTimesById[action.attacker_id] = action.time_seconds;
        }
        return true;
    }

    private static bool IsGearEffectTrigger(BattleAction action)
    {
        if (action.type == "execute" || action.type == "double_slash")
        {
            return true;
        }
        if (action.triggered_effects == null)
        {
            return false;
        }
        foreach (BattleTriggeredEffect effect in action.triggered_effects)
        {
            if (effect != null)
            {
                return true;
            }
        }
        return false;
    }

    private void UpdateCooldowns(float simulationTime)
    {
        foreach (KeyValuePair<string, CombatantUi> entry in uiByCombatantId)
        {
            BattleCombatant combatant = combatantsById[entry.Key];
            float interval = AttackInterval(combatant.traits.agility);
            float elapsed = simulationTime - lastAttackTimesById[entry.Key];
            SetCooldown(entry.Value.cooldownSlider, elapsed / interval);
        }
    }

    private static float AttackInterval(int agility)
    {
        float safeAgility = Mathf.Max(1f, agility);
        return Mathf.Max(0.5f, 3f - 1.25f * Mathf.Log10(safeAgility / 100f));
    }

    private void QueueFloatingText(CombatantUi combatantUi, string message, Color color)
    {
        combatantUi.floatingTexts.Enqueue(new FloatingTextRequest(message, color));
        if (!combatantUi.isDisplayingFloatingText)
        {
            StartCoroutine(DisplayFloatingTextQueue(combatantUi));
        }
    }

    private IEnumerator DisplayFloatingTextQueue(CombatantUi combatantUi)
    {
        combatantUi.isDisplayingFloatingText = true;
        while (combatantUi.floatingTexts.Count > 0)
        {
            FloatingTextRequest request = combatantUi.floatingTexts.Dequeue();
            StartCoroutine(ShowFloatingText(combatantUi.image, request.message, request.color));
            yield return new WaitForSeconds(FloatingTextQueueGap);
        }
        combatantUi.isDisplayingFloatingText = false;
    }

    private IEnumerator ShowFloatingText(Image targetImage, string message, Color textColor)
    {
        Canvas canvas = targetImage.canvas.rootCanvas;
        RectTransform canvasRect = (RectTransform)canvas.transform;
        RectTransform imageRect = targetImage.rectTransform;
        Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;
        Vector2 startPosition = GetTextPosition(
            imageRect, canvasRect, eventCamera, -FloatingDamageStartOffset);
        Vector2 endPosition = GetTextPosition(
            imageRect, canvasRect, eventCamera, FloatingDamageEndOffset);

        TextMeshProUGUI floatingText = CreateFloatingText(
            canvasRect, startPosition, message, textColor);
        RectTransform textRect = floatingText.rectTransform;

        float elapsed = 0f;
        while (elapsed < FloatingDamageDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / FloatingDamageDuration);
            textRect.anchoredPosition = Vector2.Lerp(startPosition, endPosition, progress);
            Color color = floatingText.color;
            color.a = 1f - Mathf.Clamp01((progress - 0.5f) * 2f);
            floatingText.color = color;
            yield return null;
        }
        Destroy(floatingText.gameObject);
    }

    private void ShowCrippledText(string targetId, Image targetImage, float duration)
    {
        float expiresAt = Time.time + Mathf.Max(0f, duration);
        if (crippledTextsByCombatantId.TryGetValue(targetId, out CrippledTextState existing))
        {
            existing.expiresAt = Mathf.Max(existing.expiresAt, expiresAt);
            return;
        }

        Canvas canvas = targetImage.canvas.rootCanvas;
        RectTransform canvasRect = (RectTransform)canvas.transform;
        Camera eventCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null
            : canvas.worldCamera;
        Vector2 position = GetTextPosition(
            targetImage.rectTransform, canvasRect, eventCamera, -FloatingDamageStartOffset);
        TextMeshProUGUI text = CreateFloatingText(
            canvasRect, position, "crippled", CrippledTextColor);
        CrippledTextState state = new CrippledTextState(text, expiresAt);
        crippledTextsByCombatantId.Add(targetId, state);
        StartCoroutine(RemoveCrippledTextWhenExpired(targetId, state));
    }

    private IEnumerator ShowGearTriggerIntro(Image characterImage)
    {
        isShowingGearIntro = true;
        ApplyPlaybackTimeScale();
        GameObject introObject = null;
        try
        {
            yield return new WaitForSecondsRealtime(GearTriggerPauseDelay);

            Canvas canvas = characterImage.canvas.rootCanvas;
            RectTransform canvasRect = (RectTransform)canvas.transform;
            introObject = new GameObject(
                "Gear Trigger Character",
                typeof(RectTransform),
                typeof(CanvasRenderer),
                typeof(Image));
            activeGearIntroObject = introObject;

            RectTransform introRect = (RectTransform)introObject.transform;
            introRect.SetParent(canvasRect, false);
            introRect.SetAsLastSibling();
            introRect.anchorMin = new Vector2(0.5f, 0.5f);
            introRect.anchorMax = new Vector2(0.5f, 0.5f);
            introRect.pivot = new Vector2(0.5f, 0.5f);
            introRect.sizeDelta = canvasRect.rect.size;

            Image introImage = introObject.GetComponent<Image>();
            introImage.sprite = characterImage.sprite;
            introImage.material = characterImage.material;
            introImage.preserveAspect = true;
            introImage.raycastTarget = false;
            Color visibleColor = characterImage.color;
            Color transparentColor = visibleColor;
            transparentColor.a = 0f;
            introImage.color = transparentColor;

            Vector2 startPosition = new Vector2(-canvasRect.rect.width, 0f);
            introRect.anchoredPosition = startPosition;
            float elapsed = 0f;
            while (elapsed < GearTriggerTransitionDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.SmoothStep(
                    0f, 1f, Mathf.Clamp01(elapsed / GearTriggerTransitionDuration));
                introRect.anchoredPosition = Vector2.Lerp(startPosition, Vector2.zero, progress);
                Color color = visibleColor;
                color.a = visibleColor.a * progress;
                introImage.color = color;
                yield return null;
            }
            introRect.anchoredPosition = Vector2.zero;
            introImage.color = visibleColor;
            yield return new WaitForSecondsRealtime(GearTriggerDisplayDuration);

            Vector2 endPosition = new Vector2(canvasRect.rect.width, 0f);
            elapsed = 0f;
            while (elapsed < GearTriggerTransitionDuration)
            {
                elapsed += Time.unscaledDeltaTime;
                float progress = Mathf.SmoothStep(
                    0f, 1f, Mathf.Clamp01(elapsed / GearTriggerTransitionDuration));
                introRect.anchoredPosition = Vector2.Lerp(Vector2.zero, endPosition, progress);
                Color color = visibleColor;
                color.a = visibleColor.a * (1f - progress);
                introImage.color = color;
                yield return null;
            }
            introRect.anchoredPosition = endPosition;
            Color hiddenColor = visibleColor;
            hiddenColor.a = 0f;
            introImage.color = hiddenColor;

            yield return new WaitForSecondsRealtime(GearTriggerPauseDelay);
        }
        finally
        {
            if (introObject != null)
            {
                Destroy(introObject);
            }
            if (activeGearIntroObject == introObject)
            {
                activeGearIntroObject = null;
            }
            isShowingGearIntro = false;
            ApplyPlaybackTimeScale();
        }
    }

    private IEnumerator RemoveCrippledTextWhenExpired(string targetId, CrippledTextState state)
    {
        while (Time.time < state.expiresAt)
        {
            yield return null;
        }

        crippledTextsByCombatantId.Remove(targetId);
        Destroy(state.text.gameObject);
    }

    private TextMeshProUGUI CreateFloatingText(
        RectTransform canvasRect, Vector2 position, string message, Color textColor)
    {
        GameObject textObject = new GameObject(
            "Floating Battle Text",
            typeof(RectTransform),
            typeof(TextMeshProUGUI));
        RectTransform textRect = (RectTransform)textObject.transform;
        textRect.SetParent(canvasRect, false);
        textRect.SetAsLastSibling();
        textRect.anchorMin = new Vector2(0.5f, 0.5f);
        textRect.anchorMax = new Vector2(0.5f, 0.5f);
        textRect.pivot = new Vector2(0.5f, 0.5f);
        textRect.sizeDelta = new Vector2(200f, 60f);
        textRect.anchoredPosition = position;

        TextMeshProUGUI floatingText = textObject.GetComponent<TextMeshProUGUI>();
        floatingText.font = logText.font;
        floatingText.fontSharedMaterial = logText.fontSharedMaterial;
        floatingText.fontSize = Mathf.Max(24f, logText.fontSize * 1.5f);
        floatingText.alignment = TextAlignmentOptions.Center;
        floatingText.text = message;
        floatingText.color = textColor;
        floatingText.fontStyle = FontStyles.Bold;
        return floatingText;
    }

    private static Vector2 GetTextPosition(
        RectTransform imageRect,
        RectTransform canvasRect,
        Camera eventCamera,
        float verticalOffset)
    {
        Rect imageBounds = imageRect.rect;
        float horizontalCenter = (imageBounds.xMin + imageBounds.xMax) * 0.5f;
        float top = imageBounds.yMax;
        Vector3 worldPosition = imageRect.TransformPoint(
            new Vector3(
                horizontalCenter,
                top + imageBounds.height * verticalOffset));
        return ToCanvasPosition(worldPosition, canvasRect, eventCamera);
    }

    private IEnumerator AnimateAttackDash(RectTransform attackerRect, float direction)
    {
        Vector3 startPosition = attackerRect.localPosition;
        float dashDistance = attackerRect.rect.width * AttackDashDistance * direction;
        float elapsed = 0f;
        while (elapsed < AttackDashDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / AttackDashDuration);
            float dash = Mathf.Sin(progress * Mathf.PI) * dashDistance;
            attackerRect.localPosition = startPosition + Vector3.right * dash;
            yield return null;
        }

        attackerRect.localPosition = startPosition;
    }

    private IEnumerator PlayVictorySequence()
    {
        ShowBattleResult("Victory");
        yield return new WaitForSeconds(VictoryDelay);

        RectTransform canvasRect = (RectTransform)logText.canvas.rootCanvas.transform;
        List<RectTransform> enemies = new List<RectTransform>();
        List<Vector3> enemyScales = new List<Vector3>();
        List<RectTransform> survivingCharacters = new List<RectTransform>();

        foreach (KeyValuePair<string, CombatantUi> entry in uiByCombatantId)
        {
            BattleCombatant combatant = combatantsById[entry.Key];
            if (combatant.side == "enemy")
            {
                RectTransform enemyRect = entry.Value.image.rectTransform;
                enemies.Add(enemyRect);
                enemyScales.Add(enemyRect.localScale);
            }
            else
            {
                entry.Value.slider.gameObject.SetActive(false);
                entry.Value.cooldownSlider.gameObject.SetActive(false);
                if (combatant.health > 0)
                {
                    survivingCharacters.Add(entry.Value.image.rectTransform);
                }
            }
        }

        float elapsed = 0f;
        while (elapsed < EnemyDisappearDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / EnemyDisappearDuration);
            for (int i = 0; i < enemies.Count; i++)
            {
                enemies[i].localScale = Vector3.Lerp(enemyScales[i], Vector3.zero, progress);
            }
            yield return null;
        }

        for (int i = 0; i < enemies.Count; i++)
        {
            enemies[i].localScale = Vector3.zero;
        }

        List<Vector3> characterStartPositions = new List<Vector3>();
        List<float> characterJumpHeights = new List<float>();
        foreach (RectTransform character in survivingCharacters)
        {
            characterStartPositions.Add(character.localPosition);
            characterJumpHeights.Add(character.rect.height * VictoryCheerHeight);
        }

        elapsed = 0f;
        while (elapsed < VictoryCheerDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / VictoryCheerDuration);
            float jumpCycle = Mathf.Abs(Mathf.Sin(progress * Mathf.PI * 2f));
            for (int i = 0; i < survivingCharacters.Count; i++)
            {
                survivingCharacters[i].localPosition = characterStartPositions[i]
                    + Vector3.up * (jumpCycle * characterJumpHeights[i]);
            }
            yield return null;
        }

        List<Vector3> exitTargets = new List<Vector3>();
        for (int i = 0; i < survivingCharacters.Count; i++)
        {
            RectTransform character = survivingCharacters[i];
            character.localPosition = characterStartPositions[i];
            exitTargets.Add(GetOffscreenRightPosition(character, canvasRect));
        }

        List<Vector3> exitStartPositions = new List<Vector3>(characterStartPositions);
        elapsed = 0f;
        while (elapsed < VictoryExitDuration)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / VictoryExitDuration);
            for (int i = 0; i < survivingCharacters.Count; i++)
            {
                survivingCharacters[i].localPosition =
                    Vector3.Lerp(exitStartPositions[i], exitTargets[i], progress);
            }
            yield return null;
        }

        for (int i = 0; i < survivingCharacters.Count; i++)
        {
            survivingCharacters[i].localPosition = exitTargets[i];
        }
    }

    private static Vector3 GetOffscreenRightPosition(
        RectTransform imageRect, RectTransform canvasRect)
    {
        Vector3[] imageCorners = new Vector3[4];
        imageRect.GetWorldCorners(imageCorners);
        Vector3 pivotInCanvas = canvasRect.InverseTransformPoint(imageRect.position);
        float rightExtentFromPivot = float.NegativeInfinity;
        foreach (Vector3 corner in imageCorners)
        {
            float cornerX = canvasRect.InverseTransformPoint(corner).x;
            rightExtentFromPivot = Mathf.Max(
                rightExtentFromPivot, cornerX - pivotInCanvas.x);
        }

        Vector3 targetInCanvas = new Vector3(
            canvasRect.rect.xMax + 50f + imageRect.rect.width * 2f - rightExtentFromPivot,
            pivotInCanvas.y,
            pivotInCanvas.z);
        Vector3 targetWorld = canvasRect.TransformPoint(targetInCanvas);
        return imageRect.parent.InverseTransformPoint(targetWorld);
    }

    private static Vector2 ToCanvasPosition(
        Vector3 worldPosition, RectTransform canvasRect, Camera eventCamera)
    {
        Vector2 screenPosition = RectTransformUtility.WorldToScreenPoint(
            eventCamera, worldPosition);
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect, screenPosition, eventCamera, out Vector2 canvasPosition);
        return canvasPosition;
    }

    private static void SetHealth(CombatantUi ui, int maxHealth, int health)
    {
        Slider slider = ui.slider;
        int maximum = Mathf.Max(1, maxHealth);
        int current = Mathf.Clamp(health, 0, maximum);
        slider.minValue = 0;
        slider.maxValue = maximum;
        slider.wholeNumbers = true;
        slider.value = current;
        ui.healthText.text = $"{current}/{maximum}";
    }

    private static TMP_Text CreateHealthText(Slider slider)
    {
        GameObject label = new GameObject("HealthText", typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        label.layer = slider.gameObject.layer;
        label.transform.SetParent(slider.transform, false);
        RectTransform rect = (RectTransform)label.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(0f, 4f);
        rect.offsetMax = new Vector2(0f, -4f);
        TMP_Text text = label.GetComponent<TMP_Text>();
        text.alignment = TextAlignmentOptions.Center;
        text.fontStyle = FontStyles.Bold;
        text.color = new Color(0.1f, 0.1f, 0.1f, 1f);
        text.fontSize = 22f;
        text.enableAutoSizing = true;
        text.fontSizeMin = 8f;
        text.fontSizeMax = 22f;
        text.raycastTarget = false;
        return text;
    }

    private static void SetCooldown(Slider slider, float progress)
    {
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.wholeNumbers = false;
        slider.value = Mathf.Clamp01(progress);
    }

    private sealed class CombatantUi
    {
        public readonly Image image;
        public readonly Slider slider;
        public readonly Slider cooldownSlider;
        public readonly TMP_Text healthText;
        public readonly Queue<FloatingTextRequest> floatingTexts =
            new Queue<FloatingTextRequest>();
        public bool isDisplayingFloatingText;

        public CombatantUi(Image image, Slider slider, Slider cooldownSlider)
        {
            this.image = image;
            this.slider = slider;
            this.cooldownSlider = cooldownSlider;
            healthText = CreateHealthText(slider);
        }
    }

    private readonly struct EnemyVisualPlacement
    {
        public readonly Vector3 worldPosition;
        public readonly float scale;
        public readonly int slotIndex;

        public EnemyVisualPlacement(Vector3 worldPosition, float scale, int slotIndex)
        {
            this.worldPosition = worldPosition;
            this.scale = scale;
            this.slotIndex = slotIndex;
        }
    }

    private readonly struct CombatantRenderOrder
    {
        public readonly string side;
        public readonly string position;
        public readonly int slotIndex;
        public readonly CombatantUi ui;

        public CombatantRenderOrder(
            string side, string position, int slotIndex, CombatantUi ui)
        {
            this.side = side;
            this.position = position;
            this.slotIndex = slotIndex;
            this.ui = ui;
        }
    }

    private readonly struct FloatingTextRequest
    {
        public readonly string message;
        public readonly Color color;

        public FloatingTextRequest(string message, Color color)
        {
            this.message = message;
            this.color = color;
        }

    }

    private sealed class CrippledTextState
    {
        public readonly TextMeshProUGUI text;
        public float expiresAt;

        public CrippledTextState(TextMeshProUGUI text, float expiresAt)
        {
            this.text = text;
            this.expiresAt = expiresAt;
        }
    }

    private void ClearLog()
    {
        logBuilder.Clear();
        logText.text = string.Empty;
    }

    private void AppendLog(string message)
    {
        logBuilder.AppendLine(message);
        logText.text = logBuilder.ToString();
    }

    private void ShowError(string message)
    {
        Debug.LogError(message, this);
        AppendLog(message);
    }

    private static string FormatTime(float seconds)
    {
        return "[" + seconds.ToString("0.00") + "s]";
    }

    private void FinishBattle()
    {
        if (isFinishingBattle || battleResultShown)
        {
            return;
        }

        if (string.IsNullOrEmpty(battleWinner) || skipToFinalSecondsRequested
            || skipRemainingCombatRequested
            || !finishButton.interactable)
        {
            return;
        }

        if (!hasSkippedToFinalSeconds)
        {
            hasSkippedToFinalSeconds = true;
            skipToFinalSecondsRequested = true;
            if (finishButtonText != null)
            {
                finishButtonText.text = "End";
            }
        }
        else
        {
            skipRemainingCombatRequested = true;
            finishButton.interactable = false;
        }
        isBattlePaused = false;
        ApplyPlaybackTimeScale();
    }

    private void CompleteBattlePlayback()
    {
        skipToFinalSecondsRequested = false;
        skipRemainingCombatRequested = false;
        finishButton.gameObject.SetActive(false);
        speedButton.gameObject.SetActive(false);
        UpdateReplayProgress(replayDuration, replayDuration);
    }

    private void HandleResultScreenClick()
    {
        if (!battleResultShown || isFinishingBattle)
        {
            return;
        }

        if (battleWinner == "character" && !charactersTeleportedForResultClick)
        {
            TeleportSurvivingCharactersOffscreen();
            charactersTeleportedForResultClick = true;
            return;
        }
        ReturnFromBattle();
    }

    private void TeleportSurvivingCharactersOffscreen()
    {
        RectTransform canvasRect = (RectTransform)logText.canvas.rootCanvas.transform;
        foreach (KeyValuePair<string, CombatantUi> entry in uiByCombatantId)
        {
            if (combatantsById[entry.Key].side == "character"
                && combatantsById[entry.Key].health > 0)
            {
                RectTransform characterRect = entry.Value.image.rectTransform;
                characterRect.localPosition = GetOffscreenRightPosition(characterRect, canvasRect);
            }
        }
    }

    private void ReturnFromBattle()
    {
        if (isFinishingBattle)
        {
            return;
        }
        isFinishingBattle = true;
        GameClient client = GameClient.Instance;
        if (currentBattleRunResponse == null)
        {
            client.UnloadBattleScene();
            return;
        }

        BattleRunResponseEnvelope response = currentBattleRunResponse;
        client.UnloadBattleScene(() =>
        {
            client.CompleteBattleRunBattle(
                response.run_id,
                response.battle_number,
                response.reward_tokens,
                response.next_battle_number,
                response.run_over,
                response.stats);
            currentBattleRunResponse = null;
        });
    }

    [Serializable]
    private sealed class BattleRunResponseEnvelope
    {
        public bool success;
        public string run_id;
        public int battle_number;
        public int reward_tokens;
        public int next_battle_number;
        public bool run_over;
        public long started_at_epoch_ms;
        public long travel_duration_seconds;
        public long next_battle_available_at_epoch_ms;
        public long server_time_epoch_ms;
        public long total_reward_tokens;
        public string[] party_character_ids;
        public PlayerStats stats;
        public BattleReplay battle;
    }

    [Serializable]
    private sealed class BattleReplay
    {
        public bool success;
        public string winner;
        public List<BattleCombatant> combatants;
        public List<BattleAction> actions;
    }

    [Serializable]
    private sealed class BattleCombatant
    {
        public string id;
        public string side;
        public string name;
        public string character_id;
        public string character_title;
        public string enemy_id;
        public int tier;
        public string position;
        public int slot;
        public bool has_slot;
        public BattleTraits traits;
        public int max_health;
        public int initial_health;
        public int health;
        public string[] skills = Array.Empty<string>();
    }

    [Serializable]
    private sealed class BattleTraits
    {
        public int power;
        public int agility;
        public int impact;
        public int defense;
        public int finesse;
    }

    [Serializable]
    private sealed class BattleAction
    {
        public float time_seconds;
        public string type;
        public string attacker;
        public string attacker_id;
        public int attacker_attack_count;
        public string target;
        public string target_id;
        public bool evaded;
        public int damage;
        public int target_health;
        public BattleTriggeredSkill[] triggered_skills;
        public BattleTriggeredEffect[] triggered_effects;
    }

    [Serializable]
    private sealed class BattleTriggeredSkill
    {
        public string id;
        public string name;
    }

    [Serializable]
    private sealed class BattleTriggeredEffect
    {
        public string id;
        public string name;
        public float duration_seconds;
    }
}

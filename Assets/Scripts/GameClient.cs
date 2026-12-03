using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Talks to the gacha backend: login, player stats and pack pulls.
/// </summary>
public class GameClient : Singleton<GameClient>
{
    public const int PackCost = 900;
    public const string TrainingSceneName = "TrainingScene";
    public const string BattleSceneName = "BattleScene";

    [SerializeField] private string backendUrl = "http://127.0.0.1:5000";
    [SerializeField] private Canvas mainCanvas;
    [SerializeField] private TMP_Text playerIdText;
    [SerializeField] private Button trainingButton;
    [SerializeField] private TMP_Text trainingButtonText;
    [SerializeField] private Button battleButton;
    [SerializeField] private SupportCardTeamSelector supportCardTeamSelector;
    [SerializeField] private GameObject characterSelectorBackground;
    [SerializeField] private CharacterGridManager characterGridManager;

    private Sprite loginButtonSprite;
    private Button characterSelectorBackgroundButton;
    private Button upgradeButton;
    private Button collectionButton;
    private TMP_Text battleButtonText;
    private string defaultBattleButtonText;
    private CharacterUpgradeWindow characterUpgradeWindow;
    private FinishedTraineeCollectionWindow finishedTraineeCollectionWindow;
    private BattleRunMap battleRunMap;
    private string selectedCharacterId;
    private int characterSelectionGeneration;
    private int cardSelectionGeneration;
    private bool isLoadingBattle;
    private bool isStartingBattleRun;
    private bool isAbandoningBattleRun;
    private bool isFastTravelingBattleRun;
    private bool isCheckingBattleRunStatus;
    private bool openBattleUiAfterStatus;
    private bool isBattleRunActive;
    private string activeBattleRunId;
    private int activeBattleNumber;
    private int battleRunNextBattleNumber;
    private string pendingBattleRunResponseJson;
    private string[] battleRunCharacterIds = Array.Empty<string>();
    private long battleRunStartedAtEpochMs;
    private long battleRunNextBattleAvailableAtEpochMs;
    private bool battleRunInitialTravelHasCarryover;
    private long battleRunTravelDurationSeconds;
    private long battleRunServerTimeEpochMs;
    private float battleRunRealtimeAtSync;
    private long battleRunTotalRewardTokens;
    private BattleTeamSelector battleTeamSelector;
    private DailyLoginPopup dailyLoginPopup;
    private SkillDefinitionData[] skillCatalogCache;
    private TrainingEventSummaryData[] trainingEventCatalogCache;
    private CharacterData[] characterCatalogCache;

    public PlayerData CurrentPlayer { get; private set; }
    public string BackendUrl => backendUrl;
    public TrainingRunData CurrentTrainingRun { get; private set; }
    public string[] TrainingTexts { get; private set; } = Array.Empty<string>();
    public bool IsLoggedIn => CurrentPlayer != null;
    public bool CanAffordPack => IsLoggedIn && CurrentPlayer.Tokens >= PackCost;
    public string SelectedBattleTeamId { get; private set; }
    public bool IsBattleRunActive => isBattleRunActive;
    public string ActiveBattleRunId => activeBattleRunId;
    public int ActiveBattleNumber => activeBattleNumber;
    public string PendingBattleRunResponseJson => pendingBattleRunResponseJson;

    public event Action OnLoginSuccess;
    public event Action OnPullStarted;

    /// <summary>Raised when a pull request completes, whether it succeeded or failed.</summary>
    public event Action OnPullFinished;

    public event Action<TrainingRunData> OnTrainingRunUpdated;

    private bool isCheckingTrainingState;
    private bool isStartingTraining;

    private void Start()
    {
        SubscribeToCardSelector();
        InitializeCharacterSelectorBackground();
        if (mainCanvas != null)
        {
            LoginScript loginScript = FindObjectOfType<LoginScript>();
            loginButtonSprite = loginScript == null ? null : loginScript.LoginButtonSprite;
            characterUpgradeWindow =
                CharacterUpgradeWindow.Create(mainCanvas.transform, this, loginButtonSprite);
            finishedTraineeCollectionWindow =
                FinishedTraineeCollectionWindow.Create(mainCanvas.transform, this);
            battleRunMap = BattleRunMap.Create(mainCanvas.transform, this, loginButtonSprite);
        }
        if (trainingButton != null)
        {
            trainingButton.onClick.AddListener(OnTrainingButtonClicked);
            trainingButton.gameObject.SetActive(false);
        }
        if (battleButton != null)
        {
            battleButtonText = battleButton.GetComponentInChildren<TMP_Text>(true);
            defaultBattleButtonText = battleButtonText == null ? null : battleButtonText.text;
            CreateUpgradeButton();
            CreateCollectionButton();
            battleButton.onClick.AddListener(OnBattleButtonClicked);
            battleButton.gameObject.SetActive(false);
        }

        OnPullStarted += HideTrainingButton;
        
        StartCoroutine(Get("/", _ => Debug.Log($"Backend reachable at {backendUrl}"), _ => { }));
    }

    protected override void OnDestroy()
    {
        OnPullStarted -= HideTrainingButton;
        if (characterSelectorBackgroundButton != null)
        {
            characterSelectorBackgroundButton.onClick.RemoveListener(CancelCharacterSelection);
        }

        if (characterGridManager != null)
        {
            characterGridManager.OnBackgroundClicked -= CancelCharacterSelection;
        }

        if (trainingButton != null)
        {
            trainingButton.onClick.RemoveListener(OnTrainingButtonClicked);
        }

        if (battleButton != null)
        {
            battleButton.onClick.RemoveListener(OnBattleButtonClicked);
        }

        if (upgradeButton != null)
        {
            upgradeButton.onClick.RemoveListener(OpenCharacterUpgradeWindow);
        }

        if (collectionButton != null)
        {
            collectionButton.onClick.RemoveListener(OpenFinishedTraineeCollection);
        }

        if (supportCardTeamSelector != null)
        {
            supportCardTeamSelector.OnContinue -= StartTrainingWithCards;
            supportCardTeamSelector.OnCancel -= CancelTrainingSelection;
        }

        base.OnDestroy();
    }

    public void Login(string playerId, Action onSuccess, Action<string> onError)
    {
        if (string.IsNullOrWhiteSpace(playerId))
        {
            onError?.Invoke("Player ID cannot be empty.");
            return;
        }

        string normalizedPlayerId = playerId.Trim();
        StartCoroutine(Get($"/connect?player_id={UnityWebRequest.EscapeURL(normalizedPlayerId)}", json =>
        {
            ConnectResponse response = JsonUtility.FromJson<ConnectResponse>(json);
            if (response == null || !response.success)
            {
                throw new FormatException("response did not confirm a successful login");
            }

            CurrentPlayer = new PlayerData(response.player_id ?? normalizedPlayerId, response.stats);
            isCheckingBattleRunStatus = false;
            openBattleUiAfterStatus = false;
            isBattleRunActive = false;
            activeBattleRunId = null;
            activeBattleNumber = 0;
            battleRunNextBattleNumber = 0;
            pendingBattleRunResponseJson = null;
            SetBattleButtonLabel(false);
            if (battleRunMap != null)
            {
                battleRunMap.gameObject.SetActive(false);
            }
            TrainingTexts = Array.Empty<string>();
            if (trainingButton != null)
            {
                trainingButton.gameObject.SetActive(true);
            }
            if (battleButton != null)
            {
                battleButton.gameObject.SetActive(true);
            }
            if (upgradeButton != null)
            {
                upgradeButton.gameObject.SetActive(true);
            }
            if (collectionButton != null)
            {
                collectionButton.gameObject.SetActive(true);
            }

            FetchTrainingState();
            ShowStatus();
            OnLoginSuccess?.Invoke();
            onSuccess?.Invoke();
            if (mainCanvas == null)
            {
                Debug.LogError("Cannot check daily login rewards without the home canvas.", this);
                ShowStatus("Cannot check daily login rewards: home canvas is missing.");
                return;
            }
            if (dailyLoginPopup == null)
            {
                dailyLoginPopup = DailyLoginPopup.Create(mainCanvas.transform, this);
            }
            dailyLoginPopup.Open();
            RefreshBattleRunStatus(false);
        }, error => onError?.Invoke(error)));
    }

    public void FetchDailyLogin(Action<DailyLoginStatus> onSuccess, Action<string> onError)
    {
        string playerId = CurrentPlayer.playerId;
        PlayerStats statsAtRequest = CurrentPlayer.stats;
        StartCoroutine(Get($"/daily-login?player_id={UnityWebRequest.EscapeURL(playerId)}", json =>
        {
            DailyLoginStatus response = JsonUtility.FromJson<DailyLoginStatus>(json);
            if (response == null || !response.success || response.player_id != playerId || response.stats == null
                || string.IsNullOrEmpty(response.date) || response.rewards == null)
            {
                throw new FormatException("Invalid daily login status");
            }
            if (!IsLoggedIn || CurrentPlayer.playerId != playerId) return;
            if (CurrentPlayer.stats == statsAtRequest)
            {
                CurrentPlayer.stats = response.stats;
                ShowStatus();
            }
            onSuccess(response);
        }, onError));
    }

    public void ClaimDailyLogin(string date, Action onSuccess, Action<string> onError)
    {
        string playerId = CurrentPlayer.playerId;
        string query = $"/daily-login/claim?player_id={UnityWebRequest.EscapeURL(playerId)}"
            + $"&date={UnityWebRequest.EscapeURL(date)}";
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            DailyLoginClaim response = JsonUtility.FromJson<DailyLoginClaim>(json);
            if (response == null || !response.success || response.player_id != playerId || response.stats == null)
            {
                throw new FormatException("Invalid daily login claim response");
            }
            if (!IsLoggedIn || CurrentPlayer.playerId != playerId) return;
            CurrentPlayer.stats = response.stats;
            ShowStatus();
            onSuccess();
        }, onError));
    }

    public void OnTrainingButtonClicked()
    {
        if (!IsLoggedIn || isCheckingTrainingState || isStartingTraining)
        {
            return;
        }

        isCheckingTrainingState = true;
        if (trainingButton != null)
        {
            trainingButton.interactable = false;
        }

        FetchTrainingState(run =>
        {
            isCheckingTrainingState = false;
            if (trainingButton != null)
            {
                trainingButton.interactable = true;
            }

            if (run != null && (run.status == "active" || run.status == "completed"))
            {
                LoadTrainingSceneAdditive();
            }
            else
            {
                OpenCharacterSelector();
            }
        }, error =>
        {
            isCheckingTrainingState = false;
            if (trainingButton != null)
            {
                trainingButton.interactable = true;
            }

            ShowStatus($"Failed to load training state: {error}");
        });
    }

    private void OpenCharacterSelector()
    {
        if (characterSelectorBackground == null || characterGridManager == null)
        {
            ShowStatus("Character selector background or grid is not assigned.");
            return;
        }

        SetUpgradeButtonVisible(false);
        int selectionGeneration = ++characterSelectionGeneration;
        characterSelectorBackground.SetActive(true);
        FetchCharacterSelection(characterId =>
            characterGridManager.Open(
                characterId,
                character => HandleCharacterSelected(selectionGeneration, character),
                ShowStatus),
            error =>
            {
                if (selectionGeneration == characterSelectionGeneration)
                {
                    characterSelectorBackground.SetActive(false);
                    SetUpgradeButtonVisible(true);
                    ShowStatus($"Failed to load saved character selection: {error}");
                }
            });
    }

    private void CreateUpgradeButton()
    {
        upgradeButton = Instantiate(battleButton, battleButton.transform.parent, false);
        upgradeButton.gameObject.name = "UpgradeButton";
        RectTransform missionRect = battleButton.GetComponent<RectTransform>();
        RectTransform upgradeRect = upgradeButton.GetComponent<RectTransform>();
        upgradeRect.anchoredPosition = missionRect.anchoredPosition
            + new Vector2(0f, missionRect.rect.height + 12f);
        TMP_Text label = upgradeButton.GetComponentInChildren<TMP_Text>(true);
        if (label == null)
        {
            Debug.LogError("Could not create the home upgrade button label.", this);
            Destroy(upgradeButton.gameObject);
            upgradeButton = null;
            return;
        }

        label.text = "Upgrade";
        upgradeButton.onClick.RemoveAllListeners();
        upgradeButton.onClick.AddListener(OpenCharacterUpgradeWindow);
        upgradeButton.gameObject.SetActive(false);
    }

    private void OpenCharacterUpgradeWindow()
    {
        if (characterUpgradeWindow == null)
        {
            ShowStatus("Character upgrade window is unavailable.");
            return;
        }

        characterUpgradeWindow.Open();
    }

    private void CreateCollectionButton()
    {
        if (upgradeButton == null || battleButton == null)
        {
            Debug.LogError("Cannot create the home Collection button without the mission and Upgrade buttons.", this);
            return;
        }

        collectionButton = Instantiate(battleButton, battleButton.transform.parent, false);
        collectionButton.gameObject.name = "CollectionButton";
        RectTransform missionRect = battleButton.GetComponent<RectTransform>();
        RectTransform upgradeRect = upgradeButton.GetComponent<RectTransform>();
        RectTransform collectionRect = collectionButton.GetComponent<RectTransform>();
        collectionRect.anchoredPosition = upgradeRect.anchoredPosition
            + new Vector2(0f, missionRect.rect.height + 12f);
        TMP_Text label = collectionButton.GetComponentInChildren<TMP_Text>(true);
        if (label == null)
        {
            Debug.LogError("Could not create the home Collection button label.", this);
            Destroy(collectionButton.gameObject);
            collectionButton = null;
            return;
        }

        label.text = "Collection";
        collectionButton.onClick.RemoveAllListeners();
        collectionButton.onClick.AddListener(OpenFinishedTraineeCollection);
        collectionButton.gameObject.SetActive(false);
    }

    private void OpenFinishedTraineeCollection()
    {
        if (finishedTraineeCollectionWindow == null)
        {
            ShowStatus("Finished trainee collection is unavailable.");
            return;
        }

        finishedTraineeCollectionWindow.Open();
    }

    private void HandleCharacterSelected(int selectionGeneration, OwnedCharacterData character)
    {
        if (character == null || string.IsNullOrWhiteSpace(character.character_id))
        {
            ShowStatus("Selected character is invalid.");
            return;
        }

        SaveCharacterSelection(character.character_id, () =>
        {
            if (selectionGeneration != characterSelectionGeneration)
            {
                return;
            }

            selectedCharacterId = character.character_id;
            characterSelectorBackground.SetActive(false);
            OpenCardSelector();
        }, error => ShowStatus($"Failed to save character selection: {error}"));
    }

    private void InitializeCharacterSelectorBackground()
    {
        if (characterSelectorBackground == null)
        {
            Debug.LogError("Character selector background is not assigned.", this);
            return;
        }

        Image backgroundImage = characterSelectorBackground.GetComponent<Image>();
        if (backgroundImage == null)
        {
            Debug.LogError("Character selector background does not have an Image component.", this);
            return;
        }

        characterSelectorBackgroundButton = characterSelectorBackground.GetComponent<Button>();
        if (characterSelectorBackgroundButton == null)
        {
            characterSelectorBackgroundButton = characterSelectorBackground.AddComponent<Button>();
        }

        characterSelectorBackgroundButton.targetGraphic = backgroundImage;
        characterSelectorBackgroundButton.transition = Selectable.Transition.None;
        characterSelectorBackgroundButton.onClick.AddListener(CancelCharacterSelection);

        if (characterGridManager == null)
        {
            Debug.LogError("Character grid manager is not assigned.", this);
            return;
        }

        if (characterGridManager.GetComponent<Image>() == null)
        {
            Debug.LogError("Character selector scroll view does not have an Image component.", this);
            return;
        }

        characterGridManager.OnBackgroundClicked -= CancelCharacterSelection;
        characterGridManager.OnBackgroundClicked += CancelCharacterSelection;
    }

    private void CancelCharacterSelection()
    {
        characterSelectionGeneration++;
        if (characterSelectorBackground != null)
        {
            characterSelectorBackground.SetActive(false);
        }

        selectedCharacterId = null;
        SetUpgradeButtonVisible(true);
    }

    private void OpenCardSelector()
    {
        SubscribeToCardSelector();
        if (supportCardTeamSelector == null)
        {
            SetUpgradeButtonVisible(true);
            ShowStatus("Card selector is not assigned.");
            return;
        }

        supportCardTeamSelector.gameObject.SetActive(true);
        supportCardTeamSelector.SetTrainee(selectedCharacterId);
        int generation = ++cardSelectionGeneration;
        int selectionGeneration = supportCardTeamSelector.SelectionGeneration;
        FetchSupportCardPreset(cardIds =>
        {
            if (generation == cardSelectionGeneration && supportCardTeamSelector != null
                && selectionGeneration == supportCardTeamSelector.SelectionGeneration)
            {
                supportCardTeamSelector.LoadPreset(cardIds, error => ShowStatus(error));
            }
        }, error =>
        {
            if (generation == cardSelectionGeneration)
            {
                ShowStatus($"Failed to load saved support card preset: {error}");
            }
        });
    }

    private void SubscribeToCardSelector()
    {
        if (supportCardTeamSelector == null)
        {
            supportCardTeamSelector =
                FindFirstObjectByType<SupportCardTeamSelector>(FindObjectsInactive.Include);
        }

        if (supportCardTeamSelector == null)
        {
            return;
        }

        supportCardTeamSelector.OnContinue -= StartTrainingWithCards;
        supportCardTeamSelector.OnContinue += StartTrainingWithCards;
        supportCardTeamSelector.OnCancel -= CancelTrainingSelection;
        supportCardTeamSelector.OnCancel += CancelTrainingSelection;
    }

    private void CancelTrainingSelection()
    {
        cardSelectionGeneration++;
        selectedCharacterId = null;
        isStartingTraining = false;
        SetUpgradeButtonVisible(true);
    }

    private void SetUpgradeButtonVisible(bool visible)
    {
        if (upgradeButton != null)
        {
            upgradeButton.gameObject.SetActive(visible);
        }
        if (collectionButton != null)
        {
            collectionButton.gameObject.SetActive(visible);
        }
    }

    private void StartTrainingWithCards(SupportCardData[] selectedCards)
    {
        if (isStartingTraining)
        {
            return;
        }

        isStartingTraining = true;
        if (supportCardTeamSelector != null)
        {
            supportCardTeamSelector.gameObject.SetActive(false);
        }

        StartOrResumeTraining(selectedCharacterId, selectedCards, _ =>
        {
            isStartingTraining = false;
            LoadTrainingSceneAdditive();
        }, error =>
        {
            isStartingTraining = false;
            ShowStatus($"Training failed to start: {error}");
            if (supportCardTeamSelector != null)
            {
                supportCardTeamSelector.gameObject.SetActive(true);
            }
        });
    }

    public void LoadTrainingSceneAdditive()
    {
        mainCanvas.gameObject.SetActive(false);

        if (!SceneManager.GetSceneByName(TrainingSceneName).isLoaded)
        {
            SceneManager.LoadSceneAsync(TrainingSceneName, LoadSceneMode.Additive);
        }
    }

    private void OnBattleButtonClicked()
    {
        if (!IsLoggedIn || isLoadingBattle)
        {
            return;
        }

        if (mainCanvas == null)
        {
            ShowStatus("Cannot open battle selection without the home canvas.");
            return;
        }
        RefreshBattleRunStatus(true);
    }

    private void OpenBattleTeamSelection()
    {
        if (battleTeamSelector == null)
        {
            battleTeamSelector = BattleTeamSelector.Create(mainCanvas.transform, this, loginButtonSprite);
        }
        battleTeamSelector.Open();
    }

    private void OpenBattleRunMap()
    {
        if (battleRunMap == null)
        {
            battleRunMap = BattleRunMap.Create(mainCanvas.transform, this, loginButtonSprite);
        }
        battleRunMap.Open(
            activeBattleRunId,
            SelectedBattleTeamId,
            battleRunNextBattleNumber,
            battleRunCharacterIds,
            battleRunTravelDurationSeconds,
            battleRunNextBattleAvailableAtEpochMs,
            EstimateBattleRunServerTimeEpochMs(),
            battleRunTotalRewardTokens,
            battleRunStartedAtEpochMs,
            battleRunInitialTravelHasCarryover,
            false,
            CurrentPlayer.stats.travel_points,
            CurrentPlayer.stats.travel_points_next_at_epoch_ms);
    }

    private long EstimateBattleRunServerTimeEpochMs()
    {
        return battleRunServerTimeEpochMs
            + (long)((Time.realtimeSinceStartup - battleRunRealtimeAtSync) * 1000f);
    }

    private void RefreshBattleRunStatus(bool openWhenReady)
    {
        if (isCheckingBattleRunStatus)
        {
            openBattleUiAfterStatus |= openWhenReady;
            return;
        }

        isCheckingBattleRunStatus = true;
        openBattleUiAfterStatus = openWhenReady;
        string playerId = CurrentPlayer.playerId;
        string query = "/battle-run?player_id=" + UnityWebRequest.EscapeURL(playerId);
        StartCoroutine(Get(query, json =>
        {
            BattleRunStatusResponseData response = JsonUtility.FromJson<BattleRunStatusResponseData>(json);
            if (response == null || !response.success || response.stats == null
                || response.server_time_epoch_ms <= 0
                || (response.active && (response.run_over || string.IsNullOrWhiteSpace(response.run_id)
                    || string.IsNullOrWhiteSpace(response.team_id) || response.next_battle_number < 1
                    || response.started_at_epoch_ms <= 0 || response.travel_duration_seconds < 1
                    || response.next_battle_available_at_epoch_ms <= 0
                    || response.party_character_ids == null || response.party_character_ids.Length < 3)))
            {
                throw new FormatException("response did not contain a valid expedition status");
            }
            if (!IsLoggedIn || CurrentPlayer.playerId != playerId)
            {
                isCheckingBattleRunStatus = false;
                openBattleUiAfterStatus = false;
                return;
            }

            isCheckingBattleRunStatus = false;
            bool shouldOpen = openBattleUiAfterStatus;
            openBattleUiAfterStatus = false;
            CurrentPlayer.stats = response.stats;
            if (response.active)
            {
                isBattleRunActive = true;
                activeBattleRunId = response.run_id;
                SelectedBattleTeamId = response.team_id;
                battleRunNextBattleNumber = response.next_battle_number;
                battleRunTravelDurationSeconds = response.travel_duration_seconds;
                battleRunStartedAtEpochMs = response.started_at_epoch_ms;
                battleRunNextBattleAvailableAtEpochMs = response.next_battle_available_at_epoch_ms;
                battleRunInitialTravelHasCarryover = response.initial_travel_has_carryover;
                battleRunServerTimeEpochMs = response.server_time_epoch_ms;
                battleRunRealtimeAtSync = Time.realtimeSinceStartup;
                battleRunTotalRewardTokens = response.total_reward_tokens;
                battleRunCharacterIds = response.party_character_ids;
            }
            else
            {
                isBattleRunActive = false;
                activeBattleRunId = null;
                SelectedBattleTeamId = null;
                activeBattleNumber = 0;
                pendingBattleRunResponseJson = null;
                battleRunCharacterIds = Array.Empty<string>();
                battleRunInitialTravelHasCarryover = false;
            }
            SetBattleButtonLabel(isBattleRunActive);
            ShowStatus();

            if (shouldOpen)
            {
                if (isBattleRunActive)
                {
                    OpenBattleRunMap();
                }
                else
                {
                    OpenBattleTeamSelection();
                }
            }
        }, error =>
        {
            isCheckingBattleRunStatus = false;
            bool requestedOpen = openBattleUiAfterStatus;
            openBattleUiAfterStatus = false;
            if (requestedOpen)
            {
                ShowStatus("Could not check expedition status: " + error);
            }
            else
            {
                Debug.LogWarning("Could not check expedition status: " + error, this);
            }
        }));
    }

    private void SetBattleButtonLabel(bool hasActiveRun)
    {
        if (battleButtonText == null)
        {
            return;
        }
        battleButtonText.text = hasActiveRun ? "Continue expedition"
            : string.IsNullOrWhiteSpace(defaultBattleButtonText) ? "Battle" : defaultBattleButtonText;
    }

    public void StartBattleWithTeam(string teamId)
    {
        if (!IsLoggedIn || isLoadingBattle || string.IsNullOrWhiteSpace(teamId))
        {
            Debug.LogError("Cannot start a battle without a logged-in player and selected team.", this);
            return;
        }

        SelectedBattleTeamId = teamId;
        isBattleRunActive = false;
        activeBattleRunId = null;
        activeBattleNumber = 0;
        pendingBattleRunResponseJson = null;
        SetBattleButtonLabel(false);
        OpenBattleScene();
    }

    public void StartBattleRun(string teamId, Action onSuccess, Action<string> onError)
    {
        if (!IsLoggedIn || isStartingBattleRun || isLoadingBattle || isBattleRunActive
            || string.IsNullOrWhiteSpace(teamId) || mainCanvas == null)
        {
            onError?.Invoke("A battle team and home canvas are required to start an expedition.");
            return;
        }

        isStartingBattleRun = true;
        string query = "/battle-run/start?player_id="
            + UnityWebRequest.EscapeURL(CurrentPlayer.playerId)
            + "&team_id=" + UnityWebRequest.EscapeURL(teamId);
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            BattleRunStartResponseData response = JsonUtility.FromJson<BattleRunStartResponseData>(json);
            if (response == null || !response.success || string.IsNullOrWhiteSpace(response.run_id)
                || response.next_battle_number < 1 || response.stats == null
                || response.started_at_epoch_ms <= 0 || response.travel_duration_seconds < 1
                || response.next_battle_available_at_epoch_ms <= 0 || response.server_time_epoch_ms <= 0
                || response.party_character_ids == null || response.party_character_ids.Length < 3)
            {
                throw new FormatException("response did not contain a valid battle run");
            }

            isStartingBattleRun = false;
            isBattleRunActive = true;
            activeBattleRunId = response.run_id;
            activeBattleNumber = 0;
            battleRunNextBattleNumber = response.next_battle_number;
            pendingBattleRunResponseJson = null;
            battleRunTravelDurationSeconds = response.travel_duration_seconds;
            battleRunStartedAtEpochMs = response.started_at_epoch_ms;
            battleRunNextBattleAvailableAtEpochMs = response.next_battle_available_at_epoch_ms;
            battleRunInitialTravelHasCarryover = response.initial_travel_has_carryover;
            battleRunServerTimeEpochMs = response.server_time_epoch_ms;
            battleRunRealtimeAtSync = Time.realtimeSinceStartup;
            battleRunTotalRewardTokens = response.total_reward_tokens;
            battleRunCharacterIds = response.party_character_ids;
            SelectedBattleTeamId = teamId;
            CurrentPlayer.stats = response.stats;
            if (battleRunMap == null)
            {
                battleRunMap = BattleRunMap.Create(mainCanvas.transform, this, loginButtonSprite);
            }
            SetBattleButtonLabel(true);
            battleRunMap.Open(
                response.run_id,
                teamId,
                response.next_battle_number,
                response.party_character_ids,
                response.travel_duration_seconds,
                response.next_battle_available_at_epoch_ms,
                EstimateBattleRunServerTimeEpochMs(),
                response.total_reward_tokens,
                response.started_at_epoch_ms,
                response.initial_travel_has_carryover,
                true,
                response.stats.travel_points,
                response.stats.travel_points_next_at_epoch_ms);
            ShowStatus();
            onSuccess?.Invoke();
        }, error =>
        {
            isStartingBattleRun = false;
            onError?.Invoke(error);
        }));
    }

    public void StartBattleRunBattle(string runId, string teamId, int battleNumber)
    {
        if (!IsLoggedIn || !isBattleRunActive || isLoadingBattle
            || string.IsNullOrWhiteSpace(runId) || runId != activeBattleRunId
            || string.IsNullOrWhiteSpace(teamId) || battleNumber < 1
            || battleNumber != battleRunNextBattleNumber)
        {
            battleRunMap?.BattleStartFailed("The selected battle run is no longer active.");
            return;
        }

        isLoadingBattle = true;
        string query = "/battle-run/battle?player_id="
            + UnityWebRequest.EscapeURL(CurrentPlayer.playerId)
            + "&run_id=" + UnityWebRequest.EscapeURL(runId)
            + "&battle_number=" + battleNumber;
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            BattleRunResponseData response = JsonUtility.FromJson<BattleRunResponseData>(json);
            if (response == null || !response.success || response.run_id != runId
                || response.battle_number != battleNumber || response.battle == null
                || !response.battle.success || string.IsNullOrWhiteSpace(response.battle.winner)
                || response.stats == null
                || response.started_at_epoch_ms <= 0 || response.travel_duration_seconds < 1
                || response.server_time_epoch_ms <= 0 || response.party_character_ids == null
                || response.party_character_ids.Length < 3
                || (response.battle.winner == "character"
                    && (response.run_over
                        || response.reward_tokens != 25L * (battleNumber - 1L)
                        || battleNumber == int.MaxValue
                        || response.next_battle_number != battleNumber + 1))
                || (response.battle.winner == "enemy"
                    && (!response.run_over || response.reward_tokens != 0
                        || response.next_battle_number != 0))
                || (response.battle.winner != "character" && response.battle.winner != "enemy"))
            {
                throw new FormatException("response did not contain a valid battle replay");
            }

            activeBattleNumber = battleNumber;
            battleRunNextBattleNumber = response.next_battle_number;
            pendingBattleRunResponseJson = json;
            battleRunTravelDurationSeconds = response.travel_duration_seconds;
            battleRunStartedAtEpochMs = response.started_at_epoch_ms;
            battleRunNextBattleAvailableAtEpochMs = response.next_battle_available_at_epoch_ms;
            battleRunServerTimeEpochMs = response.server_time_epoch_ms;
            battleRunRealtimeAtSync = Time.realtimeSinceStartup;
            battleRunTotalRewardTokens = response.total_reward_tokens;
            battleRunCharacterIds = response.party_character_ids;
            SelectedBattleTeamId = teamId;
            CurrentPlayer.stats = response.stats;
            OpenBattleScene();
        }, error =>
        {
            isLoadingBattle = false;
            battleRunMap?.BattleStartFailed(error);
            ShowStatus("Could not start battle: " + error);
        }));
    }

    public void AbandonBattleRun(string runId, Action onSuccess, Action<string> onError)
    {
        if (!IsLoggedIn || !isBattleRunActive || isLoadingBattle || isStartingBattleRun
            || isAbandoningBattleRun || string.IsNullOrWhiteSpace(runId)
            || runId != activeBattleRunId)
        {
            onError?.Invoke("The expedition is no longer available to abandon.");
            return;
        }

        isAbandoningBattleRun = true;
        string playerId = CurrentPlayer.playerId;
        string query = "/battle-run/abandon?player_id="
            + UnityWebRequest.EscapeURL(playerId)
            + "&run_id=" + UnityWebRequest.EscapeURL(runId);
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            BattleRunAbandonResponseData response =
                JsonUtility.FromJson<BattleRunAbandonResponseData>(json);
            if (response == null || !response.success)
            {
                throw new FormatException("response did not confirm expedition abandonment");
            }
            if (!IsLoggedIn || CurrentPlayer.playerId != playerId || activeBattleRunId != runId)
            {
                isAbandoningBattleRun = false;
                return;
            }

            isAbandoningBattleRun = false;
            isBattleRunActive = false;
            activeBattleRunId = null;
            activeBattleNumber = 0;
            battleRunNextBattleNumber = 0;
            battleRunStartedAtEpochMs = 0;
            battleRunNextBattleAvailableAtEpochMs = 0;
            battleRunInitialTravelHasCarryover = false;
            battleRunCharacterIds = Array.Empty<string>();
            pendingBattleRunResponseJson = null;
            SelectedBattleTeamId = null;
            SetBattleButtonLabel(false);
            ShowStatus("Expedition abandoned. Your earned rewards are retained.");
            onSuccess?.Invoke();
        }, error =>
        {
            isAbandoningBattleRun = false;
            if (IsLoggedIn && CurrentPlayer.playerId == playerId)
            {
                onError?.Invoke(error);
            }
        }));
    }

    public void FastTravelBattleRun(
        string runId, Action<BattleRunFastTravelResponseData> onSuccess, Action<string> onError)
    {
        if (!IsLoggedIn || !isBattleRunActive || isLoadingBattle || isStartingBattleRun
            || isAbandoningBattleRun || isFastTravelingBattleRun
            || string.IsNullOrWhiteSpace(runId) || runId != activeBattleRunId)
        {
            onError?.Invoke("The expedition is no longer available for fast travel.");
            return;
        }

        isFastTravelingBattleRun = true;
        string playerId = CurrentPlayer.playerId;
        string query = "/battle-run/fast-travel?player_id="
            + UnityWebRequest.EscapeURL(playerId)
            + "&run_id=" + UnityWebRequest.EscapeURL(runId);
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            BattleRunFastTravelResponseData response =
                JsonUtility.FromJson<BattleRunFastTravelResponseData>(json);
            if (response == null || !response.success || response.run_id != runId
                || response.next_battle_number != battleRunNextBattleNumber
                || response.next_battle_available_at_epoch_ms <= 0
                || response.server_time_epoch_ms <= 0 || response.stats == null)
            {
                throw new FormatException("response did not confirm expedition fast travel");
            }
            if (!IsLoggedIn || CurrentPlayer.playerId != playerId || activeBattleRunId != runId)
            {
                isFastTravelingBattleRun = false;
                return;
            }

            isFastTravelingBattleRun = false;
            CurrentPlayer.stats = response.stats;
            battleRunNextBattleAvailableAtEpochMs = response.next_battle_available_at_epoch_ms;
            battleRunServerTimeEpochMs = response.server_time_epoch_ms;
            battleRunRealtimeAtSync = Time.realtimeSinceStartup;
            battleRunMap?.FastTravelSucceeded(
                response.next_battle_available_at_epoch_ms,
                response.server_time_epoch_ms,
                response.stats.travel_points,
                response.stats.travel_points_next_at_epoch_ms);
            ShowStatus();
            onSuccess?.Invoke(response);
        }, error =>
        {
            isFastTravelingBattleRun = false;
            if (IsLoggedIn && CurrentPlayer.playerId == playerId)
            {
                onError?.Invoke(error);
            }
        }));
    }

    public void CompleteBattleRunBattle(
        string runId, int battleNumber, int rewardTokens, int followingBattleNumber,
        bool runOver, PlayerStats stats)
    {
        if (!isBattleRunActive || runId != activeBattleRunId || battleNumber != activeBattleNumber
            || stats == null || battleRunMap == null)
        {
            Debug.LogError("Cannot apply a result for an inactive or mismatched battle run.");
            return;
        }

        CurrentPlayer.stats = stats;
        battleRunNextBattleNumber = followingBattleNumber;
        activeBattleNumber = 0;
        pendingBattleRunResponseJson = null;
        ShowStatus();
        battleRunMap.ApplyBattleResult(
            battleNumber,
            rewardTokens,
            followingBattleNumber,
            runOver,
            battleRunTotalRewardTokens,
            battleRunNextBattleAvailableAtEpochMs,
            EstimateBattleRunServerTimeEpochMs());
        if (runOver)
        {
            isBattleRunActive = false;
            activeBattleRunId = null;
            SelectedBattleTeamId = null;
            SetBattleButtonLabel(false);
        }
    }

    public void HideBattleRunMap()
    {
        if (battleRunMap != null)
        {
            battleRunMap.gameObject.SetActive(false);
        }
    }

    private void OpenBattleScene()
    {
        isLoadingBattle = true;
        if (battleButton != null)
        {
            battleButton.interactable = false;
        }
        mainCanvas.gameObject.SetActive(false);
        Scene battleScene = SceneManager.GetSceneByName(BattleSceneName);
        if (battleScene.isLoaded)
        {
            isLoadingBattle = false;
            if (!SceneManager.SetActiveScene(battleScene))
            {
                RestoreHomeAfterBattle();
                ShowStatus($"Failed to activate {BattleSceneName}.");
                if (isBattleRunActive)
                {
                    battleRunMap?.BattleStartFailed($"Failed to activate {BattleSceneName}.");
                }
            }
            return;
        }

        StartCoroutine(LoadBattleScene());
    }

    private IEnumerator LoadBattleScene()
    {
        AsyncOperation loadOperation = SceneManager.LoadSceneAsync(BattleSceneName, LoadSceneMode.Additive);
        if (loadOperation == null)
        {
            RestoreHomeAfterBattle();
            ShowStatus($"Failed to load {BattleSceneName}.");
            if (isBattleRunActive)
            {
                battleRunMap?.BattleStartFailed($"Failed to load {BattleSceneName}.");
            }
            yield break;
        }

        yield return loadOperation;

        Scene battleScene = SceneManager.GetSceneByName(BattleSceneName);
        if (!battleScene.isLoaded || !SceneManager.SetActiveScene(battleScene))
        {
            RestoreHomeAfterBattle();
            ShowStatus($"Failed to activate {BattleSceneName}.");
            if (isBattleRunActive)
            {
                battleRunMap?.BattleStartFailed($"Failed to activate {BattleSceneName}.");
            }
            yield break;
        }

        isLoadingBattle = false;
    }

    public void UnloadBattleScene(Action onCompleted = null)
    {
        Scene battleScene = SceneManager.GetSceneByName(BattleSceneName);
        if (!battleScene.isLoaded)
        {
            RestoreHomeAfterBattle();
            onCompleted?.Invoke();
            return;
        }

        Scene homeScene = gameObject.scene;
        if (!SceneManager.SetActiveScene(homeScene))
        {
            Debug.LogError("Could not reactivate the home scene before closing the battle.");
            return;
        }

        AsyncOperation unloadOperation = SceneManager.UnloadSceneAsync(battleScene);
        if (unloadOperation == null)
        {
            Debug.LogError("Could not unload the battle scene.");
            return;
        }

        unloadOperation.completed += _ =>
        {
            RestoreHomeAfterBattle();
            onCompleted?.Invoke();
        };
    }

    private void RestoreHomeAfterBattle()
    {
        isLoadingBattle = false;
        mainCanvas.gameObject.SetActive(true);
        SetUpgradeButtonVisible(IsLoggedIn);
        if (battleButton != null)
        {
            battleButton.interactable = true;
        }
        if (!isBattleRunActive)
        {
            SelectedBattleTeamId = null;
        }
        else
        {
            battleRunMap?.BattleSceneRestored();
        }
    }

    public void UnloadTrainingScene(Action onCompleted = null)
    {
        if (SceneManager.GetSceneByName(TrainingSceneName).isLoaded)
        {
            AsyncOperation op = SceneManager.UnloadSceneAsync(TrainingSceneName);
            if (op != null)
            {
                op.completed += _ =>
                {
                    mainCanvas.gameObject.SetActive(true);
                    SetUpgradeButtonVisible(IsLoggedIn);
                    onCompleted?.Invoke();
                };
                return;
            }
        }

        mainCanvas.gameObject.SetActive(true);
        SetUpgradeButtonVisible(IsLoggedIn);
        UpdateTrainingButtonLabel();
        onCompleted?.Invoke();
    }

    public void UpdateTrainingButtonLabel()
    {
        string labelText = (CurrentTrainingRun != null
                            && (CurrentTrainingRun.status == "active" || CurrentTrainingRun.status == "completed"))
            ? "Continue Training"
            : "Start Training";

        if (trainingButtonText != null)
        {
            trainingButtonText.text = labelText;
        }
        else if (trainingButton != null)
        {
            TMP_Text childText = trainingButton.GetComponentInChildren<TMP_Text>();
            if (childText != null)
            {
                childText.text = labelText;
            }
        }
    }

    public void FetchTrainingState(Action<TrainingRunData> onSuccess = null, Action<string> onError = null)
    {
        if (!IsLoggedIn) return;

        string query = $"/training/state?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            TrainingResponse response = JsonUtility.FromJson<TrainingResponse>(json);
            SetTrainingSession(response);
            UpdateTrainingButtonLabel();
            OnTrainingRunUpdated?.Invoke(CurrentTrainingRun);
            EnsureTrainingRunPresetSaved(CurrentTrainingRun);
            onSuccess?.Invoke(CurrentTrainingRun);
        }, error =>
        {
            CurrentTrainingRun = null;
            TrainingTexts = Array.Empty<string>();
            UpdateTrainingButtonLabel();
            onError?.Invoke(error);
        }, () =>
        {
            CurrentTrainingRun = null;
            TrainingTexts = Array.Empty<string>();
            UpdateTrainingButtonLabel();
            OnTrainingRunUpdated?.Invoke(null);
            onSuccess?.Invoke(null);
        }));
    }

    public void StartOrResumeTraining(Action<TrainingRunData> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn) return;
        RequestStartOrResumeTraining(null, null, onSuccess, onError);
    }

    public void StartOrResumeTraining(
            SupportCardData[] supportCards, Action<TrainingRunData> onSuccess, Action<string> onError = null)
    {
        StartOrResumeTraining(selectedCharacterId, supportCards, onSuccess, onError);
    }

    public void StartOrResumeTraining(
            string characterId, SupportCardData[] supportCards,
            Action<TrainingRunData> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn) return;
        if (!HasSixUniqueCards(supportCards))
        {
            onError?.Invoke("Select exactly 6 cards with unique IDs.");
            return;
        }
        if (!string.IsNullOrWhiteSpace(characterId))
        {
            foreach (SupportCardData card in supportCards)
            {
                if (string.IsNullOrWhiteSpace(card.CharacterId))
                {
                    onError?.Invoke($"Support card '{card.id}' has no character ID.");
                    return;
                }
                if (string.Equals(card.CharacterId, characterId, StringComparison.Ordinal))
                {
                    onError?.Invoke($"Support card '{card.id}' belongs to the selected training character.");
                    return;
                }
            }
        }

        string supportCardIds = string.Join(",", Array.ConvertAll(supportCards, card => card.id));
        RequestStartOrResumeTraining(characterId, supportCardIds, onSuccess, onError);
    }

    private void RequestStartOrResumeTraining(
            string characterId, string supportCardIds, Action<TrainingRunData> onSuccess, Action<string> onError)
    {
        string query = $"/training/start-or-resume?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        if (!string.IsNullOrWhiteSpace(characterId))
        {
            query += $"&character_id={UnityWebRequest.EscapeURL(characterId)}";
        }

        if (!string.IsNullOrEmpty(supportCardIds))
        {
            query += $"&support_card_ids={UnityWebRequest.EscapeURL(supportCardIds)}";
        }

        StartCoroutine(Get(query, json =>
        {
            TrainingResponse response = JsonUtility.FromJson<TrainingResponse>(json);
            SetTrainingSession(response);
            UpdateTrainingButtonLabel();
            OnTrainingRunUpdated?.Invoke(CurrentTrainingRun);
            onSuccess?.Invoke(CurrentTrainingRun);
        }, error => { onError?.Invoke(error); }));
    }

    private static bool HasSixUniqueCards(SupportCardData[] cards)
    {
        if (cards == null || cards.Length != 6)
        {
            return false;
        }

        var cardIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (SupportCardData card in cards)
        {
            if (card == null || string.IsNullOrWhiteSpace(card.id) || !cardIds.Add(card.id))
            {
                return false;
            }
        }

        return true;
    }

    private void SetTrainingSession(TrainingResponse response)
    {
        if (response == null || !response.success || response.run == null || response.training_texts == null
            || Array.Exists(response.training_texts, string.IsNullOrWhiteSpace))
        {
            throw new FormatException("response did not contain the training session and its texts");
        }

        CurrentTrainingRun = response.run;
        TrainingTexts = response.training_texts;
    }

    public void EndAndResetTraining(Action onSuccess = null, Action<string> onError = null)
    {
        if (!IsLoggedIn) return;

        string query = $"/training/reset?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            CurrentTrainingRun = null;
            TrainingTexts = Array.Empty<string>();
            UpdateTrainingButtonLabel();
            OnTrainingRunUpdated?.Invoke(null);
            onSuccess?.Invoke();
        }, error =>
        {
            onError?.Invoke(error);
        }));
    }

    public void TrainFacility(string facility, Action<TrainingResponse> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn) return;

        string query =
            $"/training/train?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}&facility={UnityWebRequest.EscapeURL(facility)}";
        StartCoroutine(Get(query, json =>
        {
            TrainingResponse response = JsonUtility.FromJson<TrainingResponse>(json);
            CurrentTrainingRun = response.run;
            UpdateTrainingButtonLabel();
            OnTrainingRunUpdated?.Invoke(CurrentTrainingRun);
            onSuccess?.Invoke(response);
        }, error => { onError?.Invoke(error); }));
    }

    public void RestTraining(Action<TrainingResponse> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn) return;

        string query = $"/training/rest?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            TrainingResponse response = JsonUtility.FromJson<TrainingResponse>(json);
            CurrentTrainingRun = response.run;
            UpdateTrainingButtonLabel();
            OnTrainingRunUpdated?.Invoke(CurrentTrainingRun);
            onSuccess?.Invoke(response);
        }, error => { onError?.Invoke(error); }));
    }

    public void FetchTrainingEvent(Action<TrainingEventData> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn) return;

        string query = $"/training/event?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            TrainingEventResponse response = JsonUtility.FromJson<TrainingEventResponse>(json);
            if (response == null || !response.success || response.@event == null)
            {
                onError?.Invoke("Invalid event response from server.");
                return;
            }

            onSuccess?.Invoke(response.@event);
        }, error => { onError?.Invoke(error); }));
    }

    /// <summary>
    /// Advances the pending event. On the final page the effects are applied server-side and the updated run
    /// is published through OnTrainingRunUpdated.
    /// </summary>
    public void AdvanceTrainingEvent(string choiceId, Action<TrainingEventResponse> onSuccess,
        Action<string> onError = null)
    {
        if (!IsLoggedIn) return;

        string query = $"/training/event/advance?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        string body = JsonUtility.ToJson(new EventAdvanceRequestData { choice_id = choiceId });
        StartCoroutine(PostWithResponse(query, body, json =>
        {
            TrainingEventResponse response = JsonUtility.FromJson<TrainingEventResponse>(json);
            if (response == null || !response.success)
            {
                onError?.Invoke("Invalid event response from server.");
                return;
            }

            if (response.finished)
            {
                CurrentTrainingRun = response.run;
                UpdateTrainingButtonLabel();
                OnTrainingRunUpdated?.Invoke(CurrentTrainingRun);
            }

            onSuccess?.Invoke(response);
        }, error => { onError?.Invoke(error); }));
    }

    public void FetchTrainingSkills(
        Action<TrainingSkillsResponse> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("You must be logged in to load training skills.");
            return;
        }

        string query = $"/training/skills?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            TrainingSkillsResponse response = JsonUtility.FromJson<TrainingSkillsResponse>(json);
            if (response == null || !response.success || response.skills == null)
            {
                onError?.Invoke("Invalid skill shop response from server.");
                return;
            }

            onSuccess?.Invoke(response);
        }, error => { onError?.Invoke(error); }));
    }

    public void FetchSkillCatalog(
        Action<SkillDefinitionData[]> onSuccess, Action<string> onError = null)
    {
        if (skillCatalogCache != null && skillCatalogCache.Length > 0)
        {
            onSuccess?.Invoke(skillCatalogCache);
            return;
        }

        skillCatalogCache = null;
        StartCoroutine(Get("/database/skills", json =>
        {
            SkillCatalogResponse response = JsonUtility.FromJson<SkillCatalogResponse>(json);
            if (response == null || !response.success || response.skills == null)
            {
                onError?.Invoke("Invalid skill catalog response from server.");
                return;
            }

            if (response.skills.Length == 0)
            {
                onError?.Invoke("Skill catalog response contained no skill definitions.");
                return;
            }

            if (Array.Exists(response.skills, skill =>
                    skill == null || string.IsNullOrWhiteSpace(skill.id)
                    || string.IsNullOrWhiteSpace(skill.name)
                    || string.IsNullOrWhiteSpace(skill.description)))
            {
                onError?.Invoke("Invalid skill catalog response from server.");
                return;
            }

            skillCatalogCache = response.skills;
            onSuccess?.Invoke(skillCatalogCache);
        }, error => onError?.Invoke(error)));
    }

    public void FetchTrainingEventCatalog(
        Action<TrainingEventSummaryData[]> onSuccess, Action<string> onError = null)
    {
        if (trainingEventCatalogCache != null && trainingEventCatalogCache.Length > 0)
        {
            onSuccess?.Invoke(trainingEventCatalogCache);
            return;
        }

        trainingEventCatalogCache = null;
        StartCoroutine(Get("/database/events", json =>
        {
            TrainingEventCatalogResponse response = JsonUtility.FromJson<TrainingEventCatalogResponse>(json);
            if (response == null || !response.success || response.events == null
                || Array.Exists(response.events, item =>
                    item == null || string.IsNullOrWhiteSpace(item.event_id)
                    || string.IsNullOrWhiteSpace(item.name)
                    || string.IsNullOrWhiteSpace(item.description)))
            {
                onError?.Invoke("Invalid training event catalog response from server.");
                return;
            }

            if (response.events.Length == 0)
            {
                onError?.Invoke("Training event catalog response contained no event definitions.");
                return;
            }

            trainingEventCatalogCache = response.events;
            onSuccess?.Invoke(trainingEventCatalogCache);
        }, error => onError?.Invoke(error)));
    }

    public void PurchaseTrainingSkills(
        string[] skillIds, Action<TrainingRunData> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("You must be logged in to purchase training skills.");
            return;
        }
        if (skillIds == null || skillIds.Length == 0)
        {
            onError?.Invoke("Select at least one skill to purchase.");
            return;
        }

        string query = $"/training/skills/purchase?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        SkillPurchaseRequestData request = new SkillPurchaseRequestData { skill_ids = skillIds };
        StartCoroutine(PostWithResponse(query, JsonUtility.ToJson(request), json =>
        {
            TrainingResponse response = JsonUtility.FromJson<TrainingResponse>(json);
            if (response == null || !response.success || response.run == null)
            {
                onError?.Invoke("Invalid skill purchase response from server.");
                return;
            }

            CurrentTrainingRun = response.run;
            UpdateTrainingButtonLabel();
            OnTrainingRunUpdated?.Invoke(CurrentTrainingRun);
            onSuccess?.Invoke(CurrentTrainingRun);
        }, error => { onError?.Invoke(error); }));
    }

    public void FetchDailyGachaBanners(Action<DailyGachaBannersResponse> onSuccess, Action<string> onError)
    {
        StartCoroutine(Get("/gacha-banners", json =>
        {
            DailyGachaBannersResponse response = JsonUtility.FromJson<DailyGachaBannersResponse>(json);
            if (response == null || !response.success
                || !IsValidDailyGacha(response.character, false) || !IsValidDailyGacha(response.support_card, true))
            {
                throw new FormatException("response did not contain valid daily gacha banners");
            }

            if (!string.IsNullOrWhiteSpace(response.support_card.character_color))
            {
                onSuccess(response);
                return;
            }

            FetchCharacterCatalog(characters =>
            {
                CharacterData featuredCharacter = Array.Find(
                    characters, character => character.id == response.support_card.character_id);
                if (featuredCharacter == null || !IsValidBannerColor(featuredCharacter.color))
                {
                    Debug.LogWarning(
                        $"Could not resolve a valid color for featured character {response.support_card.character_id}.");
                }
                else
                {
                    response.support_card.character_color = featuredCharacter.color;
                }

                onSuccess(response);
            }, error =>
            {
                Debug.LogWarning($"Could not load the character catalog for the featured banner color: {error}");
                onSuccess(response);
            });
        }, onError));
    }

    public void FetchCharacterCatalog(Action<CharacterData[]> onSuccess, Action<string> onError = null)
    {
        if (characterCatalogCache != null && characterCatalogCache.Length > 0)
        {
            onSuccess?.Invoke(characterCatalogCache);
            return;
        }

        StartCoroutine(Get("/database.json", json =>
        {
            CharacterCatalogResponse response = JsonUtility.FromJson<CharacterCatalogResponse>(json);
            if (response == null || response.characters == null || response.characters.Length == 0
                || Array.Exists(response.characters, character =>
                    character == null || string.IsNullOrWhiteSpace(character.id)))
            {
                onError?.Invoke("Invalid character catalog response from server.");
                return;
            }

            characterCatalogCache = response.characters;
            onSuccess?.Invoke(characterCatalogCache);
        }, error => onError?.Invoke(error)));
    }

    private static bool IsValidDailyGacha(DailyFeaturedGacha banner, bool supportCard)
    {
        return banner != null && !string.IsNullOrWhiteSpace(banner.featured_id)
            && !string.IsNullOrWhiteSpace(banner.character_id) && !string.IsNullOrWhiteSpace(banner.name)
            && !string.IsNullOrWhiteSpace(banner.title) && !string.IsNullOrWhiteSpace(banner.rotation_date)
            && (string.IsNullOrWhiteSpace(banner.character_color) || IsValidBannerColor(banner.character_color))
            && DateTimeOffset.TryParse(banner.ends_at, out _)
            && IsValidBannerTrait(supportCard ? banner.facility : banner.main_trait);
    }

    private static bool IsValidBannerColor(string color)
    {
        return color != null && color.Length == 6 && ColorUtility.TryParseHtmlString("#" + color, out _);
    }

    private static bool IsValidBannerTrait(string trait)
    {
        return trait == "power" || trait == "agility" || trait == "impact"
            || trait == "defense" || trait == "finesse";
    }

    public void Pull(string banner, DailyFeaturedGacha featured, Action<string> onError)
    {
        Pull(banner, featured, featured != null && banner == "SUPPORT_CARD", onError);
    }

    public void Pull(
        string banner, DailyFeaturedGacha featured, bool specialSupportCardBanner, Action<string> onError)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before pulling.");
            OnPullFinished?.Invoke();
            return;
        }

        if (!CanAffordPack)
        {
            string error = $"Insufficient tokens ({PackCost} tokens required)";
            ShowStatus(error);
            onError?.Invoke(error);
            OnPullFinished?.Invoke();
            return;
        }

        OnPullStarted?.Invoke();

        string query =
            $"/gacha-pack?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}&target={UnityWebRequest.EscapeURL(banner)}";
        if (featured != null)
        {
            query += $"&rotation_date={UnityWebRequest.EscapeURL(featured.rotation_date)}"
                + $"&featured_id={UnityWebRequest.EscapeURL(featured.featured_id)}";
        }
        StartCoroutine(Get(query, json =>
        {
            GachaResponse response = JsonUtility.FromJson<GachaResponse>(json);
            if (response.rewards == null || response.rewards.Length
                == 0)
            {
                throw new FormatException("response contained no rewards");
            }

            CurrentPlayer.stats = response.stats ?? CurrentPlayer.stats;
            CurrentPlayer.AddRewards(response.rewards, banner.Equals("CHARACTER"));
            ShowStatus();
            GachaItemSpawner.Instance.AssembleRewards(response.rewards, featured, specialSupportCardBanner);
            OnPullFinished?.Invoke();
        }, error =>
        {
            ShowStatus(error);
            onError?.Invoke(error);
            OnPullFinished?.Invoke();
        }));
    }

    public void OnGachaSceneClosed()
    {
        if (mainCanvas != null)
        {
            mainCanvas.gameObject.SetActive(true);
        }

        if (trainingButton != null)
        {
            trainingButton.gameObject.SetActive(true);
        }
    }

    public void OnGachaSceneOpened()
    {
        if (mainCanvas != null)
        {
            mainCanvas.gameObject.SetActive(false);
        }
    }

    private void HideTrainingButton()
    {
        if (trainingButton != null)
        {
            trainingButton.gameObject.SetActive(false);
        }
    }

    public void RefreshPlayerStats()
    {
        if (!IsLoggedIn)
        {
            return;
        }

        StartCoroutine(Get($"/player-stats?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}", json =>
        {
            CurrentPlayer.stats = JsonUtility.FromJson<PlayerStatsResponse>(json).stats ?? CurrentPlayer.stats;
            ShowStatus();
        }, error => Debug.LogWarning($"Failed to refresh player stats: {error}")));
    }

    public void FetchSupportCards(Action<SupportCardData[]> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before fetching support cards.");
            return;
        }

        string query = $"/database/user-cards?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            SupportCardsResponse response = JsonUtility.FromJson<SupportCardsResponse>(json);
            if (response == null || !response.success || response.support_cards == null)
            {
                throw new FormatException("response did not contain support cards");
            }

            onSuccess?.Invoke(response.support_cards);
        }, error => onError?.Invoke(error)));
    }

    public void FetchPlayerCharacters(Action<OwnedCharacterData[]> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before fetching characters.");
            return;
        }

        string query = $"/player-characters?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            PlayerCharactersResponse response = JsonUtility.FromJson<PlayerCharactersResponse>(json);
            if (response == null || !response.success || response.characters == null)
            {
                throw new FormatException("response did not contain player characters");
            }

            onSuccess?.Invoke(response.characters);
        }, error => onError?.Invoke(error)));
    }

    public void UpgradePlayerCharacter(
        string characterId,
        Action<OwnedCharacterData> onSuccess,
        Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before upgrading characters.");
            return;
        }

        if (string.IsNullOrWhiteSpace(characterId))
        {
            onError?.Invoke("Character ID cannot be empty.");
            return;
        }

        string playerId = CurrentPlayer.playerId;
        string query = $"/player-characters/{UnityWebRequest.EscapeURL(characterId)}/upgrade"
            + $"?player_id={UnityWebRequest.EscapeURL(playerId)}";
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            PlayerCharacterResponse response = JsonUtility.FromJson<PlayerCharacterResponse>(json);
            if (response == null || !response.success || response.player_id != playerId
                || response.character == null || response.character.character_id != characterId
                || response.character.tier < 1 || response.character.tier > 5
                || response.character.shards < 0)
            {
                throw new FormatException("response did not contain the upgraded player character");
            }

            onSuccess?.Invoke(response.character);
        }, error => onError?.Invoke(error)));
    }

    public void UpgradeSupportCard(
        string cardId,
        Action<SupportCardData> onSuccess,
        Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before upgrading support cards.");
            return;
        }

        if (string.IsNullOrWhiteSpace(cardId))
        {
            onError?.Invoke("Support card ID cannot be empty.");
            return;
        }

        string playerId = CurrentPlayer.playerId;
        string query = $"/player-support-cards/{UnityWebRequest.EscapeURL(cardId)}/upgrade"
            + $"?player_id={UnityWebRequest.EscapeURL(playerId)}";
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            PlayerSupportCardUpgradeResponse response =
                JsonUtility.FromJson<PlayerSupportCardUpgradeResponse>(json);
            if (response == null || !response.success || response.player_id != playerId
                || response.support_card == null || response.support_card.id != cardId
                || response.support_card.copy_level < 1 || response.support_card.copy_level > 5
                || response.support_card.multiples < 0)
            {
                throw new FormatException("response did not contain the upgraded support card");
            }

            onSuccess?.Invoke(response.support_card);
        }, error => onError?.Invoke(error)));
    }

    public void ShredExcessSupportCards(
        Action<PlayerSupportCardShredResponse> onSuccess,
        Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before shredding support cards.");
            return;
        }

        string playerId = CurrentPlayer.playerId;
        string query = $"/player-support-cards/shred?player_id={UnityWebRequest.EscapeURL(playerId)}";
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            PlayerSupportCardShredResponse response = JsonUtility.FromJson<PlayerSupportCardShredResponse>(json);
            if (response == null || !response.success || response.player_id != playerId
                || response.tier1_dust_added < 0 || response.tier2_dust_added < 0
                || response.tier3_dust_added < 0 || response.support_cards == null || response.stats == null)
            {
                throw new FormatException("response did not contain support card shred results");
            }

            onSuccess?.Invoke(response);
        }, error => onError?.Invoke(error)));
    }

    public void ShredMaxedCharacterShards(
        Action<PlayerCharacterShredResponse> onSuccess,
        Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before shredding character shards.");
            return;
        }

        string playerId = CurrentPlayer.playerId;
        string query = $"/player-characters/shred?player_id={UnityWebRequest.EscapeURL(playerId)}";
        StartCoroutine(PostWithResponse(query, "{}", json =>
        {
            PlayerCharacterShredResponse response = JsonUtility.FromJson<PlayerCharacterShredResponse>(json);
            if (response == null || !response.success || response.player_id != playerId
                || response.character_shards_added < 0 || response.characters == null || response.stats == null)
            {
                throw new FormatException("response did not contain character shard shred results");
            }

            onSuccess?.Invoke(response);
        }, error => onError?.Invoke(error)));
    }

    public void FetchFinishedTrainees(Action<FinishedTraineeData[]> onSuccess, Action<string> onError)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before loading finished trainees.");
            return;
        }
        string query = $"/player-finished-trainees?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            FinishedTraineesResponse response = JsonUtility.FromJson<FinishedTraineesResponse>(json);
            if (response == null || !response.success || response.trainees == null)
            {
                throw new FormatException("response did not contain finished trainees");
            }
            onSuccess?.Invoke(response.trainees);
        }, error => onError?.Invoke(error)));
    }

    public void FetchBattleTeams(Action<BattleTeamsResponse> onSuccess, Action<string> onError)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before loading battle teams.");
            return;
        }
        string query = $"/player-battle-teams?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Get(query, json =>
        {
            BattleTeamsResponse response = JsonUtility.FromJson<BattleTeamsResponse>(json);
            if (response == null || !response.success || response.teams == null || response.affinity_modifiers == null)
            {
                throw new FormatException("response did not contain battle teams and affinity modifiers");
            }
            onSuccess?.Invoke(response);
        }, error => onError?.Invoke(error)));
    }

    public void SaveBattleTeam(BattleTeamData team, Action<BattleTeamData> onSuccess, Action<string> onError)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before saving a battle team.");
            return;
        }
        string query = $"/player-battle-teams?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(PostWithResponse(query, JsonUtility.ToJson(team), json =>
        {
            BattleTeamResponse response = JsonUtility.FromJson<BattleTeamResponse>(json);
            if (response == null || !response.success || response.team == null)
            {
                throw new FormatException("response did not contain the saved battle team");
            }
            onSuccess?.Invoke(response.team);
        }, error => onError?.Invoke(error)));
    }

    public void FetchCharacterSelection(Action<string> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before loading a character selection.");
            return;
        }

        string query =
            $"/player-support-card-presets?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}&preset_id=default";
        StartCoroutine(Get(query, json =>
        {
            SupportCardPresetResponse response = JsonUtility.FromJson<SupportCardPresetResponse>(json);
            if (response == null || !response.success)
            {
                throw new FormatException("response did not contain a character selection");
            }

            onSuccess?.Invoke(response.character_id);
        }, error => onError?.Invoke(error)));
    }

    public void FetchSupportCardPreset(Action<string[]> onSuccess, Action<string> onError = null)
    {
        if (!IsLoggedIn)
        {
            onError?.Invoke("Connect to a player before loading a support card preset.");
            return;
        }

        string query =
            $"/player-support-card-presets?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}&preset_id=default";
        StartCoroutine(Get(query, json =>
        {
            SupportCardPresetResponse response = JsonUtility.FromJson<SupportCardPresetResponse>(json);
            if (response == null || !response.success || response.support_card_ids == null)
            {
                throw new FormatException("response did not contain a support card preset");
            }

            onSuccess?.Invoke(response.support_card_ids);
        }, error => onError?.Invoke(error)));
    }

    private void EnsureTrainingRunPresetSaved(TrainingRunData run)
    {
        if (run?.support_cards == null || run.support_cards.Length != 6)
        {
            return;
        }

        FetchSupportCardPreset(cardIds =>
        {
            if (cardIds.Length == 0)
            {
                SaveSupportCardPreset(run.support_cards, error =>
                    Debug.LogWarning($"Failed to save the previous training card preset: {error}"));
            }
        }, error => Debug.LogWarning($"Failed to check the saved training card preset: {error}"));
    }

    private void SaveSupportCardPreset(SupportCardData[] cards, Action<string> onError = null)
    {
        if (!HasSixUniqueCards(cards))
        {
            onError?.Invoke("Select exactly 6 cards with unique IDs.");
            return;
        }

        var update = new SupportCardPresetUpdateRequest
        {
            support_card_ids = Array.ConvertAll(cards, card => card.id)
        };
        string query = $"/player-support-card-presets?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Post(query, JsonUtility.ToJson(update), null, error => onError?.Invoke(error)));
    }

    private void SaveCharacterSelection(string characterId, Action onSuccess, Action<string> onError = null)
    {
        var update = new SupportCardPresetUpdateRequest
        {
            character_id = characterId
        };
        string query = $"/player-support-card-presets?player_id={UnityWebRequest.EscapeURL(CurrentPlayer.playerId)}";
        StartCoroutine(Post(query, JsonUtility.ToJson(update), onSuccess, onError));
    }

    private IEnumerator Post(string path, string json, Action onSuccess, Action<string> onError)
    {
        yield return PostWithResponse(path, json, _ => onSuccess?.Invoke(), onError);
    }

    private IEnumerator PostWithResponse(
        string path, string json, Action<string> onSuccess, Action<string> onError)
    {
        string url = backendUrl.TrimEnd('/') + path;
        using UnityWebRequest request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST);
        request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type", "application/json");
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            string body = request.downloadHandler.text;
            Debug.LogError($"POST {url} failed: {request.error} (HTTP {request.responseCode}) {body}");
            onError?.Invoke(ParseErrorMessage(body) ?? request.error);
            yield break;
        }

        try
        {
            onSuccess?.Invoke(request.downloadHandler.text);
        }
        catch (Exception ex)
        {
            string body = request.downloadHandler.text;
            Debug.LogError($"Failed to handle response from {url}: {ex.Message}\n{body}");
            onError?.Invoke("Invalid response from server.");
        }
    }

    /// <summary>
    /// Shows the logged-in player's currencies, optionally followed by an error line.
    /// </summary>
    public void ShowStatus(string errorMessage = null)
    {
        string text = IsLoggedIn
            ? $"Logged in as: {CurrentPlayer.DisplayName}\n"
                + $"Tokens: {CurrentPlayer.Tokens} | Character-shard: {CurrentPlayer.stats.character_shards}\n"
                + $"Tier1-dust: {CurrentPlayer.stats.tier1_dust} | Tier2-dust: {CurrentPlayer.stats.tier2_dust}"
                + $" | Tier3-dust: {CurrentPlayer.stats.tier3_dust}"
            : string.Empty;
        if (!string.IsNullOrEmpty(errorMessage))
        {
            text += $"\n<color=red>{errorMessage}</color>";
        }

        playerIdText.text = text;
    }

    /// <summary>
    /// Sends a GET request to the backend. onError receives the server's message when available.
    /// Exceptions thrown by onSuccess (e.g. malformed JSON) are reported through onError as well.
    /// </summary>
    private IEnumerator Get(string path, Action<string> onSuccess, Action<string> onError,
        Action onNoActiveTrainingRun = null)
    {
        string url = backendUrl.TrimEnd('/') + path;
        using UnityWebRequest request = UnityWebRequest.Get(url);
        yield return request.SendWebRequest();

        string body = request.downloadHandler.text;
        if (request.result != UnityWebRequest.Result.Success)
        {
            if (request.responseCode == 404
                && onNoActiveTrainingRun != null
                && ParseErrorMessage(body) == "No active training run found for player")
            {
                onNoActiveTrainingRun();
                yield break;
            }

            Debug.LogError($"GET {url} failed: {request.error} (HTTP {request.responseCode}) {body}");
            onError(ParseErrorMessage(body) ?? request.error);
            yield break;
        }

        try
        {
            onSuccess(body);
        }
        catch (Exception ex)
        {
            Debug.LogError($"Failed to handle response from {url}: {ex.Message}\n{body}");
            onError("Invalid response from server.");
        }
    }

    private static string ParseErrorMessage(string body)
    {
        try
        {
            ErrorResponse error = JsonUtility.FromJson<ErrorResponse>(body);
            if (string.IsNullOrEmpty(error?.message))
            {
                return null;
            }

            return error.required_tokens > 0
                ? $"{error.message} ({error.required_tokens} tokens required)"
                : error.message;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
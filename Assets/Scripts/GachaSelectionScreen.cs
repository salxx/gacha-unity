using System;
using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class GachaSelectionScreen : MonoBehaviour
{
    [SerializeField] private Button backgroundButton;
    [SerializeField] private Button[] buttons = new Button[4];
    [SerializeField] private TMP_Text[] labels = new TMP_Text[4];
    [SerializeField] private Image[] portraits = new Image[4];
    [SerializeField] private TMP_Text status;
    [SerializeField] private RectTransform boosterSeason1Prefab;
    [SerializeField] private RectTransform boosterSpecialPrefab;
    [SerializeField] private float characterLabelWithPortraitMinX = 0.39f;
    [SerializeField] private float supportCardLabelWithPortraitMinX = 0.23f;
    [SerializeField] private float supportCardLabelWithPortraitMaxX = 0.60f;

    private readonly Vector2[] labelAnchorMins = new Vector2[4];
    private readonly Vector2[] labelAnchorMaxs = new Vector2[4];
    private GameClient client;
    private Action<string, DailyFeaturedGacha, bool> onPull;
    private DailyGachaBannersResponse dailyBanners;
    private RectTransform boosterSeason1Decoration;
    private RectTransform boosterSpecialDecoration;
    private Image boosterSpecialImage;
    private Image boosterSpecialCharacterImage;
    private Color boosterSpecialOriginalColor;
    private Color boosterSpecialOriginalCharacterColor;
    private Sprite boosterSpecialOriginalCharacterSprite;
    private DateTimeOffset characterExpiry;
    private DateTimeOffset supportCardExpiry;
    private string pullError;
    private int generation;
    private double nextCountdownUpdate;

    public static GachaSelectionScreen Create(
        Transform parent, GameClient gameClient, Action<string, DailyFeaturedGacha, bool> pull)
    {
        GameObject prefab = Resources.Load<GameObject>("Prefabs/GachaSelectionScreen");
        if (prefab == null)
        {
            Debug.LogError("Gacha selection prefab not found at Resources/Prefabs/GachaSelectionScreen.");
            return null;
        }
        GachaSelectionScreen template = prefab.GetComponent<GachaSelectionScreen>();
        if (template == null)
        {
            Debug.LogError("Gacha selection prefab is missing its GachaSelectionScreen component.", prefab);
            return null;
        }
        GachaSelectionScreen screen = Instantiate(template, parent, false);
        screen.gameObject.SetActive(false);
        if (!screen.Initialize(gameClient, pull))
        {
            Destroy(screen.gameObject);
            return null;
        }
        return screen;
    }

    private bool Initialize(GameClient gameClient, Action<string, DailyFeaturedGacha, bool> pull)
    {
        if (backgroundButton == null || status == null || buttons == null || buttons.Length != 4
            || labels == null || labels.Length != 4 || portraits == null || portraits.Length != 4)
        {
            Debug.LogError("Gacha selection prefab has missing or invalid UI references.", this);
            return false;
        }
        for (int i = 0; i < buttons.Length; i++)
        {
            if (buttons[i] == null || labels[i] == null || portraits[i] == null)
            {
                Debug.LogError($"Gacha selection prefab has missing references for banner {i}.", this);
                return false;
            }
        }
        if (!InitializeBoosterDecorations())
        {
            return false;
        }

        client = gameClient;
        onPull = pull;
        backgroundButton.onClick.AddListener(() => gameObject.SetActive(false));
        for (int i = 0; i < buttons.Length; i++)
        {
            int index = i;
            labelAnchorMins[i] = labels[i].rectTransform.anchorMin;
            labelAnchorMaxs[i] = labels[i].rectTransform.anchorMax;
            buttons[i].onClick.AddListener(() =>
            {
                DailyFeaturedGacha featured = index == 1 ? dailyBanners?.character
                    : index == 3 ? dailyBanners?.support_card : null;
                if ((index == 1 || index == 3) && featured == null) return;
                pullError = null;
                onPull(index < 2 ? "CHARACTER" : "SUPPORT_CARD", featured, index == 3);
            });
        }
        return true;
    }

    private bool InitializeBoosterDecorations()
    {
        if (boosterSeason1Prefab == null || boosterSpecialPrefab == null)
        {
            Debug.LogError("Gacha selection prefab is missing its support-card booster references.", this);
            return false;
        }

        boosterSeason1Decoration = Instantiate(boosterSeason1Prefab, buttons[2].transform, false);
        boosterSpecialDecoration = Instantiate(boosterSpecialPrefab, buttons[3].transform, false);
        boosterSeason1Decoration.gameObject.SetActive(true);
        boosterSpecialDecoration.gameObject.SetActive(true);
        PositionBoosterDecoration(boosterSeason1Decoration, -14f);
        PositionBoosterDecoration(boosterSpecialDecoration, -14f);

        boosterSpecialImage = boosterSpecialDecoration.GetComponent<Image>();
        Transform characterTransform = boosterSpecialDecoration.Find("Character");
        boosterSpecialCharacterImage = characterTransform != null
            ? characterTransform.GetComponent<Image>()
            : null;
        if (boosterSpecialImage == null || boosterSpecialCharacterImage == null)
        {
            Debug.LogError("Booster-Special needs its cover Image and Character child Image.", boosterSpecialDecoration);
            return false;
        }

        boosterSpecialOriginalColor = boosterSpecialImage.color;
        boosterSpecialOriginalCharacterColor = boosterSpecialCharacterImage.color;
        boosterSpecialOriginalCharacterSprite = boosterSpecialCharacterImage.sprite;
        DisableBoosterRaycasts(boosterSeason1Decoration);
        DisableBoosterRaycasts(boosterSpecialDecoration);
        return true;
    }

    private static void PositionBoosterDecoration(RectTransform booster, float rotation)
    {
        booster.anchorMin = new Vector2(0.03f, 0.97f);
        booster.anchorMax = booster.anchorMin;
        booster.anchoredPosition = new Vector2(55f, -60f);
        booster.localScale = Vector3.one * 0.63f;
        booster.localRotation = Quaternion.Euler(0f, 0f, rotation);
        booster.SetAsFirstSibling();
    }

    private static void DisableBoosterRaycasts(RectTransform booster)
    {
        foreach (Image image in booster.GetComponentsInChildren<Image>(true))
        {
            image.raycastTarget = false;
        }
    }

    public void Open()
    {
        pullError = null;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        RefreshBanners();
    }

    public void RefreshBanners()
    {
        if (!gameObject.activeInHierarchy) return;
        int requestGeneration = ++generation;
        string playerId = client.CurrentPlayer.playerId;
        dailyBanners = null;
        Refresh();
        status.text = pullError ?? "Loading daily featured gachas...";
        client.FetchDailyGachaBanners(response =>
        {
            if (!IsCurrent(requestGeneration, playerId)) return;
            characterExpiry = DateTimeOffset.Parse(response.character.ends_at, CultureInfo.InvariantCulture);
            supportCardExpiry = DateTimeOffset.Parse(response.support_card.ends_at, CultureInfo.InvariantCulture);
            dailyBanners = response;
            status.text = pullError ?? "Choose a gacha. Click the background to close.";
            Refresh();
        }, error =>
        {
            if (!IsCurrent(requestGeneration, playerId)) return;
            status.text = (pullError == null ? "" : pullError + "\n")
                + "Could not load daily gachas: " + error + " Close and reopen to retry.";
        });
    }

    public void ShowError(string error)
    {
        pullError = error;
        status.text = error;
    }

    private void OnDisable()
    {
        generation++;
    }

    private void Update()
    {
        if (dailyBanners == null || Time.realtimeSinceStartupAsDouble < nextCountdownUpdate) return;
        nextCountdownUpdate = Time.realtimeSinceStartupAsDouble + 1;
        DateTimeOffset now = DateTimeOffset.UtcNow;
        UpdateDailyText(1, dailyBanners.character, characterExpiry, now);
        UpdateDailyText(3, dailyBanners.support_card, supportCardExpiry, now);
    }

    private bool IsCurrent(int requestGeneration, string playerId)
    {
        return gameObject.activeInHierarchy && generation == requestGeneration && client.IsLoggedIn
            && client.CurrentPlayer.playerId == playerId;
    }

    private void Refresh()
    {
        labels[0].text = StandardText();
        labels[2].text = StandardText();
        ShowDaily(1, dailyBanners?.character, characterExpiry);
        ShowDaily(3, dailyBanners?.support_card, supportCardExpiry);
    }

    private static string StandardText()
    {
        return $"<b>10 Pack</b>\n<b>{GameClient.PackCost} tokens</b>";
    }

    private void ShowDaily(int index, DailyFeaturedGacha featured, DateTimeOffset expiresAt)
    {
        buttons[index].interactable = featured != null;
        if (index == 3)
        {
            ConfigureSpecialBooster(featured);
        }
        if (featured == null)
        {
            labels[index].text = StandardText();
            SetPortrait(index, null);
            return;
        }

        UpdateDailyText(index, featured, expiresAt, DateTimeOffset.UtcNow);
        SetPortrait(index, index == 1 ? featured.character_id : featured.featured_id);
    }

    private void UpdateDailyText(
        int index, DailyFeaturedGacha featured, DateTimeOffset expiresAt, DateTimeOffset now)
    {
        string trait = index == 1 ? featured.main_trait : featured.facility;
        labels[index].text = $"<b>10 Pack</b>\n"
            + $"<b><sprite=\"{trait}\" name=\"{trait}\"> {featured.name}</b>\n"
            + $"<b>{GameClient.PackCost} tokens</b>\n"
            + $"Expires in: {FormatCountdown(expiresAt, now)}";
    }

    private void ConfigureSpecialBooster(DailyFeaturedGacha featured)
    {
        if (boosterSpecialImage == null || boosterSpecialCharacterImage == null)
        {
            return;
        }
        boosterSpecialImage.color = boosterSpecialOriginalColor;
        boosterSpecialCharacterImage.color = boosterSpecialOriginalCharacterColor;
        boosterSpecialCharacterImage.sprite = boosterSpecialOriginalCharacterSprite;
        if (featured == null)
        {
            return;
        }
        if (string.IsNullOrWhiteSpace(featured.character_id))
        {
            Debug.LogError("The featured support-card banner has no character_id.", this);
            return;
        }

        Sprite characterSprite = Resources.Load<Sprite>($"Images/Characters/{featured.character_id}");
        if (characterSprite == null)
        {
            Debug.LogError($"Featured character image not found at Resources/Images/Characters/{featured.character_id}.", this);
            return;
        }
        if (string.IsNullOrWhiteSpace(featured.character_color)
            || !ColorUtility.TryParseHtmlString("#" + featured.character_color, out Color characterColor))
        {
            Debug.LogError($"The featured banner has an invalid character color for {featured.character_id}.", this);
            return;
        }

        boosterSpecialCharacterImage.sprite = characterSprite;
        boosterSpecialCharacterImage.color = Color.white;
        boosterSpecialCharacterImage.preserveAspect = true;
        boosterSpecialImage.color = characterColor;
    }

    private static string FormatCountdown(DateTimeOffset expiresAt, DateTimeOffset now)
    {
        long seconds = Math.Max(0L, (long)Math.Ceiling((expiresAt - now).TotalSeconds));
        return $"{seconds / 3600:D2}:{seconds / 60 % 60:D2}:{seconds % 60:D2}";
    }

    private void SetPortrait(int index, string featuredId)
    {
        Sprite sprite = null;
        if (featuredId != null)
        {
            string path = (index == 1 ? "Images/Characters/" : "Images/Cards/") + featuredId;
            sprite = Resources.Load<Sprite>(path);
            if (sprite == null)
            {
                Debug.LogWarning($"Featured image not found at Resources/{path}.", this);
            }
        }
        portraits[index].sprite = sprite;
        portraits[index].gameObject.SetActive(sprite != null);
        Vector2 anchor = labelAnchorMins[index];
        Vector2 anchorMax = labelAnchorMaxs[index];
        if (sprite != null && index == 1)
        {
            anchor.x = Mathf.Max(anchor.x, characterLabelWithPortraitMinX);
        }
        else if (index == 3)
        {
            anchor.x = Mathf.Max(anchor.x, supportCardLabelWithPortraitMinX);
            anchorMax.x = Mathf.Min(anchorMax.x, supportCardLabelWithPortraitMaxX);
        }
        labels[index].rectTransform.anchorMin = anchor;
        labels[index].rectTransform.anchorMax = anchorMax;
    }
}

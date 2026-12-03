using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class CharacterUpgradeWindow : MonoBehaviour
{
    private enum ShredTarget
    {
        None,
        SupportCards,
        Characters
    }

    private static readonly Color PanelColor = new Color(0.97f, 0.97f, 0.97f, 1f);
    private static readonly Color ButtonColor = new Color(0.88f, 0.88f, 0.88f, 1f);
    private static readonly Color DisabledConfirmColor = new Color(0.70f, 0.78f, 0.70f, 0.9f);
    private const float FacilityIconWidth = 0.17f;
    private const float FacilityIconHeight = 0.25f;

    private readonly List<OwnedCharacterData> characters = new List<OwnedCharacterData>();
    private readonly List<SupportCardData> supportCards = new List<SupportCardData>();
    private Sprite confirmationButtonSprite;
    private GameClient client;
    private RectTransform gridContent;
    private RectTransform traitChangesRoot;
    private RectTransform cardChangesRoot;
    private readonly TMP_Text[] cardChangeValues = new TMP_Text[5];
    private TMP_Text statusText;
    private TMP_Text popupTitle;
    private GameObject popupRoot;
    private Image popupPortrait;
    private Image popupFacilityIcon;
    private TMP_Text popupDetails;
    private TMP_Text popupStatus;
    private TMP_Text popupUpgradeLabel;
    private Button popupUpgradeButton;
    private Button popupCancelButton;
    private Button shredButton;
    private Button charactersTab;
    private Button cardsTab;
    private OwnedCharacterData upgradeTarget;
    private SupportCardData cardUpgradeTarget;
    private ShredTarget shredTarget;
    private bool showingCards;
    private bool upgradePending;
    private bool dataLoading;
    private int generation;

    public static CharacterUpgradeWindow Create(
        Transform parent, GameClient gameClient, Sprite confirmationButtonSprite)
    {
        Image background = MakeImage(parent, "CharacterUpgradeWindow",
            new Color(0f, 0f, 0f, 0.9f), Vector2.zero, Vector2.one);
        Button backgroundButton = background.gameObject.AddComponent<Button>();
        backgroundButton.targetGraphic = background;
        backgroundButton.transition = Selectable.Transition.None;
        backgroundButton.navigation = new Navigation { mode = Navigation.Mode.None };
        CharacterUpgradeWindow window = background.gameObject.AddComponent<CharacterUpgradeWindow>();
        window.client = gameClient;
        window.confirmationButtonSprite = confirmationButtonSprite;
        if (confirmationButtonSprite == null)
        {
            Debug.LogError("Could not get the confirmation button sprite from the login button.", window);
        }
        backgroundButton.onClick.AddListener(window.Close);
        window.BuildUi();
        window.gameObject.SetActive(false);
        return window;
    }

    public void Open()
    {
        int request = ++generation;
        showingCards = false;
        upgradeTarget = null;
        cardUpgradeTarget = null;
        shredTarget = ShredTarget.None;
        upgradePending = false;
        dataLoading = true;
        gameObject.SetActive(true);
        transform.SetAsLastSibling();
        popupRoot.SetActive(false);
        UpdateTabButtons();
        statusText.text = "Loading characters...";
        ClearGrid();
        client.FetchPlayerCharacters(characters => LoadCharacters(request, characters), error =>
        {
            if (IsCurrent(request))
            {
                dataLoading = false;
                UpdateShredButton();
                SetStatus("Could not load characters: " + error, true);
            }
        });
    }

    public void Close()
    {
        generation++;
        upgradeTarget = null;
        cardUpgradeTarget = null;
        shredTarget = ShredTarget.None;
        gameObject.SetActive(false);
    }

    private void BuildUi()
    {
        Image panel = MakeImage(transform, "Panel", PanelColor,
            new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f));
        AddClickShield(panel);
        TMP_Text title = MakeText(panel.transform, "Title", new Vector2(0.05f, 0.91f),
            new Vector2(0.85f, 0.99f), 34f);
        title.text = "Upgrades";
        title.alignment = TextAlignmentOptions.Center;

        Button closeButton = MakeButton(panel.transform, "Close",
            new Vector2(0.91f, 0.91f), new Vector2(0.98f, 0.99f), out TMP_Text closeLabel);
        closeLabel.text = "X";
        closeButton.onClick.AddListener(Close);

        charactersTab = MakeButton(panel.transform, "CharactersTab",
            new Vector2(0.30f, 0.83f), new Vector2(0.49f, 0.90f), out TMP_Text charactersLabel);
        charactersLabel.text = "Characters";
        charactersTab.onClick.AddListener(OpenCharactersTab);

        cardsTab = MakeButton(panel.transform, "CardsTab",
            new Vector2(0.51f, 0.83f), new Vector2(0.70f, 0.90f), out TMP_Text cardsLabel);
        cardsLabel.text = "Cards";
        cardsTab.onClick.AddListener(OpenCardsTab);
        UpdateTabButtons();

        statusText = MakeText(panel.transform, "Status", new Vector2(0.05f, 0.77f),
            new Vector2(0.63f, 0.82f), 19f);
        statusText.alignment = TextAlignmentOptions.Center;
        shredButton = MakeButton(panel.transform, "Shred",
            new Vector2(0.66f, 0.765f), new Vector2(0.95f, 0.83f), out TMP_Text shredLabel);
        shredLabel.text = "Shred Excess";
        SetButtonSprite(shredButton, confirmationButtonSprite);
        SetGreenButtonColors(shredButton);
        shredButton.onClick.AddListener(ShowShredConfirmation);
        UpdateShredButton();

        RectTransform scrollRoot = MakeRect(panel.transform, "CharacterGrid",
            new Vector2(0.04f, 0.11f), new Vector2(0.96f, 0.76f));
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
            "Left Mouse: Upgrade - Right Mouse: Details", new Color(0.1f, 0.1f, 0.1f, 1f),
            new Vector2(0.48f, 0.045f), new Vector2(0.96f, 0.095f), 15f);

        BuildUpgradePopup();
    }

    private void BuildUpgradePopup()
    {
        Image popupBackground = MakeImage(transform, "UpgradePopup",
            new Color(0f, 0f, 0f, 0.9f), Vector2.zero, Vector2.one);
        popupRoot = popupBackground.gameObject;
        Button popupBackgroundButton = popupBackground.gameObject.AddComponent<Button>();
        popupBackgroundButton.targetGraphic = popupBackground;
        popupBackgroundButton.transition = Selectable.Transition.None;
        popupBackgroundButton.navigation = new Navigation { mode = Navigation.Mode.None };
        popupBackgroundButton.onClick.AddListener(CloseUpgradePopup);
        Image panel = MakeImage(popupRoot.transform, "Panel", PanelColor,
            new Vector2(0.16f, 0.09f), new Vector2(0.84f, 0.91f));
        AddClickShield(panel);
        popupPortrait = MakeImage(panel.transform, "ItemPortrait", Color.white,
            new Vector2(0.04f, 0.20f), new Vector2(0.40f, 0.83f));
        popupPortrait.preserveAspect = true;
        popupPortrait.raycastTarget = false;
        popupFacilityIcon = MakeImage(popupPortrait.transform, "FacilityIcon", Color.white,
            new Vector2(0.83f, 0.72f), new Vector2(1f, 0.97f));
        popupFacilityIcon.preserveAspect = true;
        popupFacilityIcon.raycastTarget = false;
        popupFacilityIcon.gameObject.SetActive(false);
        popupTitle = MakeText(panel.transform, "Title", new Vector2(0.43f, 0.84f),
            new Vector2(0.96f, 0.98f), 30f);
        popupTitle.text = "Upgrade Character";
        popupTitle.alignment = TextAlignmentOptions.Center;
        popupDetails = MakeText(panel.transform, "Details", new Vector2(0.43f, 0.63f),
            new Vector2(0.96f, 0.83f), 21f);
        popupDetails.alignment = TextAlignmentOptions.Center;
        popupDetails.richText = true;
        traitChangesRoot = MakeRect(panel.transform, "TraitChanges",
            new Vector2(0.43f, 0.28f), new Vector2(0.96f, 0.62f));
        cardChangesRoot = MakeRect(panel.transform, "CardChanges",
            new Vector2(0.43f, 0.28f), new Vector2(0.96f, 0.62f));
        BuildCardChangeRows();
        cardChangesRoot.gameObject.SetActive(false);
        popupStatus = MakeText(panel.transform, "Status", new Vector2(0.43f, 0.20f),
            new Vector2(0.96f, 0.27f), 17f);
        popupStatus.alignment = TextAlignmentOptions.Center;

        popupCancelButton = MakeButton(panel.transform, "Close",
            new Vector2(0.91f, 0.91f), new Vector2(0.98f, 0.99f), out TMP_Text closeLabel);
        closeLabel.text = "X";
        popupCancelButton.onClick.AddListener(CloseUpgradePopup);

        popupUpgradeButton = MakeButton(panel.transform, "Upgrade",
            new Vector2(0.57f, 0.05f), new Vector2(0.92f, 0.18f), out popupUpgradeLabel);
        SetButtonSprite(popupUpgradeButton, confirmationButtonSprite);
        SetGreenButtonColors(popupUpgradeButton);
        popupUpgradeButton.onClick.AddListener(ConfirmUpgrade);
        popupRoot.SetActive(false);
    }

    private static void AddClickShield(Image panel)
    {
        Button shield = panel.gameObject.AddComponent<Button>();
        shield.targetGraphic = panel;
        shield.transition = Selectable.Transition.None;
        shield.navigation = new Navigation { mode = Navigation.Mode.None };
    }

    private void BuildCardChangeRows()
    {
        string[] labels =
        {
            "Skill point bonus",
            "Facility priority",
            "Rainbow bonus",
            "Training bonus",
            "Recovery bonus"
        };
        for (int index = 0; index < labels.Length; index++)
        {
            float rowMin = 1f - (index + 1) / (float)labels.Length;
            float rowMax = 1f - index / (float)labels.Length;
            RectTransform row = MakeRect(cardChangesRoot, $"CardStatRow_{index}",
                new Vector2(0f, rowMin), new Vector2(1f, rowMax));
            TMP_Text label = MakeText(row, "Name",
                new Vector2(0.02f, 0.05f), new Vector2(0.55f, 0.95f), 17f);
            label.text = labels[index];
            label.alignment = TextAlignmentOptions.MidlineLeft;
            cardChangeValues[index] = MakeText(row, "Values",
                new Vector2(0.57f, 0.05f), new Vector2(0.98f, 0.95f), 17f);
            cardChangeValues[index].alignment = TextAlignmentOptions.MidlineRight;
        }
    }

    private void LoadCharacters(int request, OwnedCharacterData[] loadedCharacters)
    {
        if (!IsCurrent(request))
        {
            return;
        }

        characters.Clear();
        foreach (OwnedCharacterData character in loadedCharacters)
        {
            if (character == null || string.IsNullOrWhiteSpace(character.character_id)
                || character.tier < 1 || character.tier > 5 || character.shards < 0)
            {
                Debug.LogError("Player character response contains invalid upgrade data.", this);
                continue;
            }

            characters.Add(character);
        }

        dataLoading = false;
        RefreshGrid();
        SetStatus(characters.Count == 0 ? "No characters are available to upgrade." : string.Empty);
    }

    private void RefreshGrid()
    {
        ClearGrid();
        UpdateShredButton();
        if (showingCards)
        {
            foreach (SupportCardData card in supportCards)
            {
                AddSupportCardTile(card);
            }
            Canvas.ForceUpdateCanvases();
            PositionCardFacilityIcons();
            return;
        }

        foreach (OwnedCharacterData character in characters)
        {
            Button button = MakeButton(gridContent, "Character_" + character.character_id,
                Vector2.zero, Vector2.one, out TMP_Text label);
            label.rectTransform.anchorMin = new Vector2(0.04f, 0.15f);
            label.rectTransform.anchorMax = new Vector2(0.96f, 0.30f);
            TMP_Text stars = MakeText(button.transform, "Stars",
                new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.14f), 20f);
            stars.text = CharacterData.FormatStars(character.tier);
            stars.alignment = TextAlignmentOptions.Center;
            string characterName = string.IsNullOrWhiteSpace(character.character?.name)
                ? character.character_id
                : character.character.name;
            label.richText = false;
            label.text = characterName;
            label.fontSize = 21f;
            Image portrait = MakeImage(button.transform, "Portrait", Color.white,
                new Vector2(0.05f, 0.31f), new Vector2(0.95f, 0.96f));
            portrait.preserveAspect = true;
            portrait.raycastTarget = false;
            portrait.sprite = LoadCharacterPortrait(character.character_id);
            if (portrait.sprite == null)
            {
                Debug.LogWarning($"Missing portrait for character {character.character_id}.", this);
            }
            RightClickValuePopup.BindOwnedCharacter(button.gameObject, character, portrait.sprite);

            if (CanUpgrade(character))
            {
                Outline outline = button.gameObject.AddComponent<Outline>();
                outline.effectColor = new Color(1f, 0.72f, 0.12f, 1f);
                outline.effectDistance = new Vector2(5f, -5f);
                outline.useGraphicAlpha = false;
            }

            button.onClick.AddListener(() => ShowUpgradePopup(character));
        }
    }

    private void PopulateCardStatChanges(SupportCardData card)
    {
        SupportCardStatData stats = card.data;
        int fromIndex = card.copy_level - 1;
        int toIndex = GetCardPreviewTargetLevel(card) - 1;
        cardChangeValues[0].text = $"{stats.skill_point_bonus[fromIndex]} -> {stats.skill_point_bonus[toIndex]}";
        cardChangeValues[1].text = $"{stats.facility_priority[fromIndex]} -> {stats.facility_priority[toIndex]}";
        cardChangeValues[2].text =
            $"{stats.rainbow_bonus[fromIndex]}% -> {stats.rainbow_bonus[toIndex]}%";
        cardChangeValues[3].text =
            $"{stats.training_bonus[fromIndex]}% -> {stats.training_bonus[toIndex]}%";
        cardChangeValues[4].text = $"{stats.recovery_bonus[fromIndex]} -> {stats.recovery_bonus[toIndex]}";
    }

    private static bool HasValidProgressions(SupportCardStatData stats)
    {
        return stats != null
            && stats.skill_point_bonus != null && stats.skill_point_bonus.Length == 5
            && stats.facility_priority != null && stats.facility_priority.Length == 5
            && stats.rainbow_bonus != null && stats.rainbow_bonus.Length == 5
            && stats.training_bonus != null && stats.training_bonus.Length == 5
            && stats.recovery_bonus != null && stats.recovery_bonus.Length == 5;
    }

    private void AddSupportCardTile(SupportCardData card)
    {
        Button button = MakeButton(gridContent, "Card_" + card.id,
            Vector2.zero, Vector2.one, out TMP_Text label);
        label.rectTransform.anchorMin = new Vector2(0.04f, 0.14f);
        label.rectTransform.anchorMax = new Vector2(0.96f, 0.31f);
        label.text = $"{card.CharacterName}\n{card.title}";
        label.fontSize = 15f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 10f;
        label.fontSizeMax = 15f;

        TMP_Text copies = MakeText(button.transform, "CopyLevel",
            new Vector2(0.04f, 0.03f), new Vector2(0.96f, 0.14f), 21f);
        copies.text = card.CopyLevelDisplay;
        copies.alignment = TextAlignmentOptions.Center;

        Image portrait = MakeImage(button.transform, "Portrait", Color.white,
            new Vector2(0.05f, 0.31f), new Vector2(0.95f, 0.96f));
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        portrait.sprite = LoadSupportCardPortrait(card);
        if (portrait.sprite == null)
        {
            Debug.LogWarning($"Missing image for support card {card.id}.", this);
        }

        string facility = string.IsNullOrWhiteSpace(card.facility)
            ? card.data?.facility
            : card.facility;
        if (!string.IsNullOrWhiteSpace(facility))
        {
            Sprite facilitySprite =
                Resources.Load<Sprite>($"Images/Symbols/{facility.Trim().ToLowerInvariant()}");
            if (facilitySprite == null)
            {
                Debug.LogWarning($"Missing facility icon for {facility}.", this);
            }
            else
            {
                Image facilityIcon = MakeImage(portrait.transform, "FacilityIcon", Color.white,
                    new Vector2(0.83f, 0.72f), new Vector2(1f, 0.97f));
                facilityIcon.sprite = facilitySprite;
                facilityIcon.preserveAspect = true;
                facilityIcon.raycastTarget = false;
            }
        }

        RightClickValuePopup.BindSupportCard(button.gameObject, card, portrait.sprite);

        button.interactable = card.copy_level < 5;
        if (CanUpgrade(card))
        {
            AddUpgradeOutline(button);
        }

        button.onClick.AddListener(() => ShowCardUpgradePopup(card));
    }

    private void PositionCardFacilityIcons()
    {
        foreach (Image facilityIcon in gridContent.GetComponentsInChildren<Image>(true))
        {
            if (facilityIcon.gameObject.name != "FacilityIcon")
            {
                continue;
            }

            Image portrait = facilityIcon.transform.parent.GetComponent<Image>();
            if (portrait == null || portrait.sprite == null)
            {
                continue;
            }

            Rect portraitRect = portrait.rectTransform.rect;
            Vector2 iconSize = new Vector2(
                portraitRect.width * FacilityIconWidth,
                portraitRect.height * FacilityIconHeight);
            CardGridItem.PositionOverlayAtImageTopRight(
                portrait, facilityIcon.rectTransform, iconSize);
        }
    }

    private static Sprite LoadCharacterPortrait(string characterId)
    {
        return Resources.Load<Sprite>($"Images/Characters/{characterId}");
    }

    private static Sprite LoadSupportCardPortrait(SupportCardData card)
    {
        Sprite sprite = Resources.Load<Sprite>($"Images/Cards/{card.id}");
        if (sprite != null)
        {
            return sprite;
        }

        string tierSprite = card.tier switch
        {
            1 => "common",
            2 => "rare",
            3 => "super-rare",
            _ => null
        };
        return tierSprite == null ? null : Resources.Load<Sprite>($"Images/Cards/{tierSprite}");
    }

    private void SetPopupPortrait(Sprite sprite)
    {
        popupPortrait.sprite = sprite;
        popupPortrait.gameObject.SetActive(sprite != null);
        popupFacilityIcon.gameObject.SetActive(false);
    }

    private void SetPopupFacilityIcon(string facility)
    {
        if (string.IsNullOrWhiteSpace(facility))
        {
            return;
        }

        Sprite sprite = Resources.Load<Sprite>(
            $"Images/Symbols/{facility.Trim().ToLowerInvariant()}");
        if (sprite == null)
        {
            Debug.LogWarning($"Missing facility icon for {facility}.", this);
            return;
        }

        popupFacilityIcon.sprite = sprite;
        popupFacilityIcon.gameObject.SetActive(true);
    }

    private void PositionPopupFacilityIcon()
    {
        if (!popupFacilityIcon.gameObject.activeSelf || popupPortrait.sprite == null)
        {
            return;
        }

        Canvas.ForceUpdateCanvases();
        Rect portraitRect = popupPortrait.rectTransform.rect;
        float iconSize = Mathf.Min(
            portraitRect.width * FacilityIconWidth,
            portraitRect.height * FacilityIconHeight);
        CardGridItem.PositionOverlayAtImageTopRight(
            popupPortrait,
            popupFacilityIcon.rectTransform,
            new Vector2(iconSize, iconSize));
    }

    private void ShowUpgradePopup(OwnedCharacterData character)
    {
        if (character.tier == 5)
        {
            return;
        }

        upgradeTarget = character;
        cardUpgradeTarget = null;
        shredTarget = ShredTarget.None;
        upgradePending = false;
        string characterName = string.IsNullOrWhiteSpace(character.character?.name)
            ? character.character_id
            : character.character.name;
        SetPopupPortrait(LoadCharacterPortrait(character.character_id));
        if (popupPortrait.sprite == null)
        {
            Debug.LogWarning($"Missing portrait for character {character.character_id}.", this);
        }
        int cost = UpgradeCost(character.tier);
        int remainingShards = character.shards - cost;
        string remainingShardsText = remainingShards < 0
        ? $"<color=#C62828>{remainingShards}</color>"
        : remainingShards.ToString();
        popupTitle.text = "Upgrade Character";
        popupDetails.text = $"{characterName}\n{CharacterData.FormatStars(character.tier)}"
            + $" -> {CharacterData.FormatStars(character.tier + 1)}"
        + $"\nShards: {character.shards} -> {remainingShardsText}";
        traitChangesRoot.gameObject.SetActive(true);
        cardChangesRoot.gameObject.SetActive(false);
        PopulateTraitChanges(character);
        popupStatus.text = string.Empty;
        popupStatus.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        UpdateUpgradeButton();
        popupRoot.SetActive(true);
        popupRoot.transform.SetAsLastSibling();
        PositionPopupFacilityIcon();
    }

    private void ShowCardUpgradePopup(SupportCardData card)
    {
        if (card.copy_level >= 5)
        {
            return;
        }

        upgradeTarget = null;
        cardUpgradeTarget = card;
        shredTarget = ShredTarget.None;
        upgradePending = false;
        int upgradeCount = GetCardUpgradeCount(card);
        int targetCopyLevel = GetCardPreviewTargetLevel(card);
        string multipleSummary = upgradeCount > 0
            ? $"Multiples: {card.multiples} (use {upgradeCount}, keep {card.multiples - upgradeCount})"
            : "Multiples: 0 (need 1 to upgrade)";
        SetPopupPortrait(LoadSupportCardPortrait(card));
        SetPopupFacilityIcon(string.IsNullOrWhiteSpace(card.facility)
            ? card.data?.facility
            : card.facility);
        if (popupPortrait.sprite == null)
        {
            Debug.LogWarning($"Missing image for support card {card.id}.", this);
        }
        popupTitle.text = "Upgrade Support Card";
        popupDetails.text = $"{card.CharacterName}\n{card.title}\n{card.CopyLevelDisplay}"
            + $" -> {SupportCardData.FormatCopyLevel(targetCopyLevel)}"
            + $"\n{multipleSummary}";
        traitChangesRoot.gameObject.SetActive(false);
        cardChangesRoot.gameObject.SetActive(true);
        PopulateCardStatChanges(card);
        popupStatus.text = string.Empty;
        popupStatus.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        UpdateUpgradeButton();
        popupRoot.SetActive(true);
        popupRoot.transform.SetAsLastSibling();
        PositionPopupFacilityIcon();
    }

    private void ConfirmUpgrade()
    {
        if (shredTarget == ShredTarget.SupportCards)
        {
            ShredSupportCards();
        }
        else if (shredTarget == ShredTarget.Characters)
        {
            ShredCharacterShards();
        }
        else if (upgradeTarget != null)
        {
            UpgradeCharacter();
        }
        else if (cardUpgradeTarget != null)
        {
            UpgradeSupportCard();
        }
    }

    private void ShowShredConfirmation()
    {
        upgradeTarget = null;
        cardUpgradeTarget = null;
        upgradePending = false;
        SetPopupPortrait(null);
        traitChangesRoot.gameObject.SetActive(false);
        cardChangesRoot.gameObject.SetActive(false);
        popupStatus.text = string.Empty;
        popupStatus.color = new Color(0.12f, 0.12f, 0.12f, 1f);

        if (showingCards)
        {
            long[] dust = GetCardDustPreview();
            if (dust[1] + dust[2] + dust[3] == 0)
            {
                return;
            }

            shredTarget = ShredTarget.SupportCards;
            popupTitle.text = "Shred Excess Cards?";
            popupDetails.text = $"Tier 1 dust: {dust[1]}\nTier 2 dust: {dust[2]}"
                + $"\nTier 3 dust: {dust[3]}";
        }
        else
        {
            long shards = GetMaxTierCharacterShardPreview();
            if (shards == 0)
            {
                return;
            }

            shredTarget = ShredTarget.Characters;
            popupTitle.text = "Shred Maxed Character Shards?";
            popupDetails.text = $"Convert {shards} character-shard to the global balance?";
        }

        UpdateUpgradeButton();
        popupRoot.SetActive(true);
        popupRoot.transform.SetAsLastSibling();
    }

    private void ShredSupportCards()
    {
        if (upgradePending || shredTarget != ShredTarget.SupportCards
            || GetCardDustPreview()[1] + GetCardDustPreview()[2] + GetCardDustPreview()[3] == 0)
        {
            return;
        }

        int request = generation;
        upgradePending = true;
        UpdateUpgradeButton();
        popupStatus.text = "Shredding...";
        popupStatus.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        client.ShredExcessSupportCards(response =>
        {
            if (!IsCurrent(request))
            {
                return;
            }

            client.CurrentPlayer.stats = response.stats;
            client.ShowStatus();
            shredTarget = ShredTarget.None;
            upgradePending = false;
            popupRoot.SetActive(false);
            LoadCards(request, response.support_cards);
            SetStatus($"Shredded cards: T1 +{response.tier1_dust_added}, "
                + $"T2 +{response.tier2_dust_added}, T3 +{response.tier3_dust_added} dust.");
        }, error =>
        {
            if (!IsCurrent(request))
            {
                return;
            }

            upgradePending = false;
            UpdateUpgradeButton();
            SetPopupError("Could not shred cards: " + error);
        });
    }

    private void ShredCharacterShards()
    {
        if (upgradePending || shredTarget != ShredTarget.Characters
            || GetMaxTierCharacterShardPreview() == 0)
        {
            return;
        }

        int request = generation;
        upgradePending = true;
        UpdateUpgradeButton();
        popupStatus.text = "Shredding...";
        popupStatus.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        client.ShredMaxedCharacterShards(response =>
        {
            if (!IsCurrent(request))
            {
                return;
            }

            client.CurrentPlayer.stats = response.stats;
            client.ShowStatus();
            shredTarget = ShredTarget.None;
            upgradePending = false;
            popupRoot.SetActive(false);
            LoadCharacters(request, response.characters);
            SetStatus($"Converted {response.character_shards_added} character-shard.");
        }, error =>
        {
            if (!IsCurrent(request))
            {
                return;
            }

            upgradePending = false;
            UpdateUpgradeButton();
            SetPopupError("Could not shred character shards: " + error);
        });
    }

    private void UpgradeCharacter()
    {
        if (upgradePending || upgradeTarget == null || upgradeTarget.tier >= 5)
        {
            return;
        }

        int request = generation;
        string characterId = upgradeTarget.character_id;
        upgradePending = true;
        UpdateUpgradeButton();
        popupStatus.text = "Upgrading...";
        popupStatus.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        client.UpgradePlayerCharacter(characterId, upgraded =>
        {
            if (!IsCurrent(request))
            {
                return;
            }

            int index = characters.FindIndex(character => character.character_id == upgraded.character_id);
            if (index < 0)
            {
                upgradePending = false;
                UpdateUpgradeButton();
                SetPopupError("The upgraded character is missing from the list.");
                return;
            }

            characters[index] = upgraded;
            upgradeTarget = null;
            popupRoot.SetActive(false);
            RefreshGrid();
            SetStatus($"Upgraded {upgraded.character?.name ?? upgraded.character_id} to tier {upgraded.tier}.");
        }, error =>
        {
            if (!IsCurrent(request))
            {
                return;
            }

            upgradePending = false;
            UpdateUpgradeButton();
            SetPopupError("Could not upgrade character: " + error);
        });
    }

    private void UpgradeSupportCard()
    {
        if (upgradePending || cardUpgradeTarget == null
            || GetCardUpgradeCount(cardUpgradeTarget) < 1)
        {
            return;
        }

        int request = generation;
        string cardId = cardUpgradeTarget.id;
        upgradePending = true;
        UpdateUpgradeButton();
        popupStatus.text = "Upgrading...";
        popupStatus.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        client.UpgradeSupportCard(cardId, upgraded =>
        {
            if (!IsCurrent(request))
            {
                return;
            }

            int index = supportCards.FindIndex(card => card.id == upgraded.id);
            if (index < 0)
            {
                upgradePending = false;
                UpdateUpgradeButton();
                SetPopupError("The upgraded support card is missing from the list.");
                return;
            }

            supportCards[index] = upgraded;
            cardUpgradeTarget = null;
            popupRoot.SetActive(false);
            RefreshGrid();
            SetStatus($"Upgraded {upgraded.title} to {upgraded.CopyLevelDisplay}.");
        }, error =>
        {
            if (!IsCurrent(request))
            {
                return;
            }

            upgradePending = false;
            UpdateUpgradeButton();
            SetPopupError("Could not upgrade support card: " + error);
        });
    }

    private void CloseUpgradePopup()
    {
        if (upgradePending)
        {
            return;
        }

        upgradeTarget = null;
        cardUpgradeTarget = null;
        shredTarget = ShredTarget.None;
        popupRoot.SetActive(false);
    }

    private void PopulateTraitChanges(OwnedCharacterData character)
    {
        foreach (Transform child in traitChangesRoot)
        {
            Destroy(child.gameObject);
        }

        Traits baseTraits = character.character?.data?.base_traits ?? new Traits
        {
            power = 50,
            agility = 50,
            impact = 50,
            defense = 50,
            finesse = 50
        };
        int catalogTier = character.character?.tier ?? character.tier;
        int fromBonus = Mathf.Max(0, character.tier - catalogTier) * 10;
        int toBonus = Mathf.Max(0, character.tier + 1 - catalogTier) * 10;
        string[] traitNames = { "power", "agility", "impact", "defense", "finesse" };

        for (int index = 0; index < traitNames.Length; index++)
        {
            float rowMin = 1f - (index + 1) / (float)traitNames.Length;
            float rowMax = 1f - index / (float)traitNames.Length;
            RectTransform row = MakeRect(traitChangesRoot, traitNames[index],
                new Vector2(0f, rowMin), new Vector2(1f, rowMax));
            Image icon = MakeImage(row, "Icon", Color.white,
                new Vector2(0.22f, 0.08f), new Vector2(0.34f, 0.92f));
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.sprite = Resources.Load<Sprite>($"Images/Symbols/{traitNames[index]}");
            if (icon.sprite == null)
            {
                Debug.LogWarning($"Missing trait icon for {traitNames[index]}.", this);
            }

            TMP_Text values = MakeText(row, "Values",
                new Vector2(0.39f, 0.05f), new Vector2(0.84f, 0.95f), 20f);
            values.alignment = TextAlignmentOptions.MidlineLeft;
            values.text = $"{TraitValue(baseTraits, index) + fromBonus}"
                + $" -> {TraitValue(baseTraits, index) + toBonus}";
        }
    }

    private void UpdateUpgradeButton()
    {
        popupCancelButton.interactable = !upgradePending;
        UpdateShredButton();
        if (shredTarget != ShredTarget.None)
        {
            long[] dust = shredTarget == ShredTarget.SupportCards ? GetCardDustPreview() : null;
            bool canShred = shredTarget == ShredTarget.SupportCards
                ? dust[1] + dust[2] + dust[3] > 0
                : GetMaxTierCharacterShardPreview() > 0;
            popupUpgradeButton.interactable = canShred && !upgradePending;
            popupUpgradeLabel.text = upgradePending ? "Shredding..." : "Accept";
            return;
        }

        if (upgradeTarget != null)
        {
            int cost = UpgradeCost(upgradeTarget.tier);
            bool canUpgrade = upgradeTarget.shards >= cost && !upgradePending;
            popupUpgradeButton.interactable = canUpgrade;
            popupUpgradeLabel.text = upgradePending
                ? "Upgrading..."
                : canUpgrade ? $"Upgrade ({cost})" : "Upgrade";
            return;
        }

        if (cardUpgradeTarget != null)
        {
            int upgradeCount = GetCardUpgradeCount(cardUpgradeTarget);
            bool canUpgrade = upgradeCount > 0 && !upgradePending;
            popupUpgradeButton.interactable = canUpgrade;
            popupUpgradeLabel.text = upgradePending
                ? "Upgrading..."
                : canUpgrade
                    ? $"Upgrade ({upgradeCount})"
                    : "Upgrade";
            return;
        }

        popupUpgradeButton.interactable = false;
        popupUpgradeLabel.text = "Upgrade";
    }

    private bool IsCurrent(int request)
    {
        return generation == request && gameObject.activeInHierarchy;
    }

    private void SetPopupError(string message)
    {
        popupStatus.text = message;
        popupStatus.color = Color.red;
    }

    private void SetStatus(string message, bool isError = false)
    {
        statusText.text = message;
        statusText.color = isError ? Color.red : new Color(0.12f, 0.12f, 0.12f, 1f);
    }

    private void ClearGrid()
    {
        foreach (Transform child in gridContent)
        {
            Destroy(child.gameObject);
        }
    }

    private static int UpgradeCost(int tier)
    {
        switch (tier)
        {
            case 1: return 50;
            case 2: return 100;
            case 3: return 200;
            case 4: return 500;
            default: return 0;
        }
    }

    private static bool CanUpgrade(OwnedCharacterData character)
    {
        int cost = UpgradeCost(character.tier);
        return cost > 0 && character.shards >= cost;
    }

    private static bool CanUpgrade(SupportCardData card)
    {
        return GetCardUpgradeCount(card) > 0;
    }

    private static int GetCardUpgradeCount(SupportCardData card)
    {
        return card.copy_level < 5 && card.multiples > 0
            ? Mathf.Min(card.multiples, 5 - card.copy_level)
            : 0;
    }

    private static int GetCardPreviewTargetLevel(SupportCardData card)
    {
        int upgradeCount = GetCardUpgradeCount(card);
        return Mathf.Min(5, card.copy_level + (upgradeCount > 0 ? upgradeCount : 1));
    }

    private void OpenCharactersTab()
    {
        if (!showingCards)
        {
            return;
        }

        showingCards = false;
        int request = ++generation;
        upgradeTarget = null;
        cardUpgradeTarget = null;
        upgradePending = false;
        dataLoading = true;
        popupRoot.SetActive(false);
        UpdateTabButtons();
        ClearGrid();
        SetStatus("Loading characters...");
        client.FetchPlayerCharacters(characters => LoadCharacters(request, characters), error =>
        {
            if (IsCurrent(request))
            {
                dataLoading = false;
                UpdateShredButton();
                SetStatus("Could not load characters: " + error, true);
            }
        });
    }

    private void OpenCardsTab()
    {
        if (showingCards)
        {
            return;
        }

        showingCards = true;
        int request = ++generation;
        upgradeTarget = null;
        cardUpgradeTarget = null;
        upgradePending = false;
        dataLoading = true;
        popupRoot.SetActive(false);
        UpdateTabButtons();
        ClearGrid();
        SetStatus("Loading cards...");
        client.FetchSupportCards(cards => LoadCards(request, cards), error =>
        {
            if (IsCurrent(request))
            {
                dataLoading = false;
                UpdateShredButton();
                SetStatus("Could not load cards: " + error, true);
            }
        });
    }

    private void LoadCards(int request, SupportCardData[] loadedCards)
    {
        if (!IsCurrent(request))
        {
            return;
        }

        supportCards.Clear();
        foreach (SupportCardData card in loadedCards)
        {
            if (card == null || string.IsNullOrWhiteSpace(card.id)
                || card.tier < 1 || card.tier > 3 || card.copy_level < 1 || card.copy_level > 5
                || card.multiples < 0 || !HasValidProgressions(card.data))
            {
                Debug.LogError("Player support card response contains invalid upgrade data.", this);
                continue;
            }

            supportCards.Add(card);
        }

        dataLoading = false;
        RefreshGrid();
        SetStatus(supportCards.Count == 0 ? "No support cards are available to upgrade." : string.Empty);
    }

    private void UpdateTabButtons()
    {
        charactersTab.interactable = showingCards;
        cardsTab.interactable = !showingCards;
        ColorBlock characterColors = charactersTab.colors;
        characterColors.disabledColor = showingCards
            ? ButtonColor
            : new Color(0.65f, 0.78f, 0.9f, 1f);
        charactersTab.colors = characterColors;
        ColorBlock cardColors = cardsTab.colors;
        cardColors.disabledColor = showingCards
            ? new Color(0.65f, 0.78f, 0.9f, 1f)
            : ButtonColor;
        cardsTab.colors = cardColors;
        UpdateShredButton();
    }

    private void UpdateShredButton()
    {
        if (shredButton == null)
        {
            return;
        }

        if (showingCards)
        {
            long[] dust = GetCardDustPreview();
            shredButton.GetComponentInChildren<TMP_Text>(true).text = "Shred Excess Cards";
            shredButton.interactable =
                !dataLoading && !upgradePending && dust[1] + dust[2] + dust[3] > 0;
        }
        else
        {
            shredButton.GetComponentInChildren<TMP_Text>(true).text = "Shred Maxed Shards";
            shredButton.interactable =
                !dataLoading && !upgradePending && GetMaxTierCharacterShardPreview() > 0;
        }
    }

    private long[] GetCardDustPreview()
    {
        long[] dust = new long[4];
        foreach (SupportCardData card in supportCards)
        {
            long excess = System.Math.Max(0L, (long)card.copy_level + card.multiples - 5);
            dust[card.tier] += excess;
        }

        return dust;
    }

    private long GetMaxTierCharacterShardPreview()
    {
        long shards = 0;
        foreach (OwnedCharacterData character in characters)
        {
            if (character.tier == 5)
            {
                shards += character.shards;
            }
        }

        return shards;
    }

    private static void AddUpgradeOutline(Button button)
    {
        Outline outline = button.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 0.72f, 0.12f, 1f);
        outline.effectDistance = new Vector2(5f, -5f);
        outline.useGraphicAlpha = false;
    }

    private static void SetButtonColors(
        Button button, Color normal, Color highlighted, Color pressed, Color disabled)
    {
        ColorBlock colors = button.colors;
        colors.normalColor = normal;
        colors.highlightedColor = highlighted;
        colors.pressedColor = pressed;
        colors.selectedColor = highlighted;
        colors.disabledColor = disabled;
        button.colors = colors;
    }

    private static void SetGreenButtonColors(Button button)
    {
        SetButtonColors(button,
            new Color(0.62f, 0.86f, 0.64f, 1f),
            new Color(0.72f, 0.92f, 0.72f, 1f),
            new Color(0.51f, 0.76f, 0.53f, 1f),
            DisabledConfirmColor);
    }

    private static void SetButtonSprite(Button button, Sprite sprite)
    {
        if (sprite == null)
        {
            return;
        }

        Image image = button.GetComponent<Image>();
        if (image == null)
        {
            Debug.LogError("Cannot set the login button sprite because the button image is missing.", button);
            return;
        }

        image.sprite = sprite;
        image.type = Image.Type.Sliced;
    }

    private static int TraitValue(Traits traits, int index)
    {
        switch (index)
        {
            case 0: return traits.power;
            case 1: return traits.agility;
            case 2: return traits.impact;
            case 3: return traits.defense;
            case 4: return traits.finesse;
            default: throw new System.ArgumentOutOfRangeException(nameof(index));
        }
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
        text.enableAutoSizing = true;
        text.fontSizeMin = 12f;
        text.fontSizeMax = fontSize;
        text.color = new Color(0.12f, 0.12f, 0.12f, 1f);
        text.raycastTarget = false;
        return text;
    }

    private static Button MakeButton(
        Transform parent, string name, Vector2 min, Vector2 max, out TMP_Text label)
    {
        Image image = MakeImage(parent, name, ButtonColor, min, max);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        ColorBlock colors = button.colors;
        colors.normalColor = ButtonColor;
        colors.highlightedColor = new Color(0.80f, 0.80f, 0.80f, 1f);
        colors.disabledColor = new Color(0.72f, 0.72f, 0.72f, 0.8f);
        button.colors = colors;
        label = MakeText(image.transform, "Label", Vector2.zero, Vector2.one, 22f);
        label.text = name;
        label.alignment = TextAlignmentOptions.Center;
        return button;
    }
}

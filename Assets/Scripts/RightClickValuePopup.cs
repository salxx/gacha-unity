using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class RightClickValuePopup : MonoBehaviour, IPointerClickHandler
{
    private sealed class CharacterPopupData
    {
        public string CharacterTitle;
        public int Tier;
        public Traits BaseTraits;
        public int TierBonus;
        public Traits Growth;
        public PositionAffinity Affinity;
        public GearData Gear;
        public string[] Skills;
    }

    private sealed class CardPopupData
    {
        public SupportCardData Card;
    }

    private static readonly Color PanelColor = new Color(0.97f, 0.97f, 0.97f, 1f);
    private static readonly Color BackdropColor = new Color(0f, 0f, 0f, 0.9f);
    private static GameObject activePopup;

    private string popupTitle;
    private string popupDetails;
    private Sprite popupImage;
    private Canvas popupCanvas;
    private CharacterPopupData characterPopupData;
    private CardPopupData cardPopupData;

    public static void BindOwnedCharacter(GameObject target, OwnedCharacterData character, Sprite image)
    {
        CharacterData characterData = character.character;
        CharacterCatalogData catalog = characterData?.data;
        Traits baseTraits = catalog?.base_traits ?? characterData?.traits;
        int baseTier = characterData?.tier ?? character.tier;
        int currentTierBonus = Mathf.Max(0, character.tier - baseTier) * 10;
        string title = string.IsNullOrWhiteSpace(characterData?.name)
            ? character.character_id
            : characterData.name;
        BindCharacter(target, title, new CharacterPopupData
        {
            CharacterTitle = characterData?.title,
            Tier = character.tier,
            BaseTraits = baseTraits,
            TierBonus = currentTierBonus,
            Growth = catalog?.growth ?? characterData?.growth,
            Affinity = catalog?.affinity ?? characterData?.affinity,
            Gear = catalog?.gear ?? characterData?.gear,
            Skills = catalog?.purchasable_skills ?? characterData?.skills
        }, image);
    }

    public static void BindSupportCard(GameObject target, SupportCardData card, Sprite image)
    {
        BindCard(target, card, image);
    }

    public static void UpdateImage(GameObject target, Sprite image)
    {
        RightClickValuePopup handler = target.GetComponent<RightClickValuePopup>();
        if (handler == null)
        {
            Debug.LogError("Cannot update the details popup image because its handler is missing.", target);
            return;
        }

        handler.popupImage = image;
    }

    public static void BindReward(GameObject target, GachaReward reward, Sprite image, Canvas popupCanvas = null)
    {
        if (reward.IsSupportCard)
        {
            SupportCardData card = reward.ToSupportCard();
            card.character_name = reward.character_name;
            BindCard(target, card, image, popupCanvas);
            return;
        }

        GachaRewardData data = reward.data;
        BindCharacter(target, reward.name, new CharacterPopupData
        {
            CharacterTitle = reward.title,
            Tier = reward.Tier,
            BaseTraits = data?.base_traits,
            Growth = data?.growth,
            Affinity = data?.affinity,
            Gear = data?.gear,
            Skills = data?.purchasable_skills
        }, image, popupCanvas);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right)
        {
            return;
        }

        Canvas canvas = popupCanvas != null ? popupCanvas : GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("Cannot show item details because the clicked image is not under a Canvas.", this);
            return;
        }

        Open(canvas.transform, popupTitle, popupDetails, popupImage, characterPopupData, cardPopupData);
    }

    private static void Bind(
        GameObject target,
        string title,
        string details,
        Sprite image,
        Canvas popupCanvas = null,
        CharacterPopupData characterPopupData = null,
        CardPopupData cardPopupData = null)
    {
        RightClickValuePopup handler = target.GetComponent<RightClickValuePopup>();
        if (handler == null)
        {
            handler = target.AddComponent<RightClickValuePopup>();
        }

        handler.popupTitle = string.IsNullOrWhiteSpace(title) ? "Details" : title;
        handler.popupDetails = details;
        handler.popupImage = image;
        handler.popupCanvas = popupCanvas;
        handler.characterPopupData = characterPopupData;
        handler.cardPopupData = cardPopupData;
    }

    private static void BindCharacter(
        GameObject target,
        string name,
        CharacterPopupData characterData,
        Sprite image,
        Canvas popupCanvas = null)
    {
        Bind(target, name, string.Empty, image, popupCanvas, characterData);
    }

    private static void BindCard(
        GameObject target, SupportCardData card, Sprite image, Canvas popupCanvas = null)
    {
        Bind(target, card.title, string.Empty, image, popupCanvas, null, new CardPopupData { Card = card });
    }

    private static bool HasCardProgressions(SupportCardStatData stats)
    {
        return stats != null
            && stats.skill_point_bonus != null && stats.skill_point_bonus.Length == 5
            && stats.facility_priority != null && stats.facility_priority.Length == 5
            && stats.rainbow_bonus != null && stats.rainbow_bonus.Length == 5
            && stats.training_bonus != null && stats.training_bonus.Length == 5
            && stats.recovery_bonus != null && stats.recovery_bonus.Length == 5;
    }

    private static string CardTierName(int tier)
    {
        switch (tier)
        {
            case 1: return "Common";
            case 2: return "Rare";
            case 3: return "Super Rare";
            default: return $"Tier {tier}";
        }
    }

    private static string FormatPercent(int value)
    {
        return $"{value:+#;-#;0}%";
    }

    private static void Open(
        Transform parent,
        string title,
        string details,
        Sprite sprite,
        CharacterPopupData characterData,
        CardPopupData cardData)
    {
        if (activePopup != null)
        {
            activePopup.SetActive(false);
            Destroy(activePopup);
        }

        Image backdrop = MakeImage(parent, "RightClickDetailsPopup", BackdropColor, Vector2.zero, Vector2.one);
        activePopup = backdrop.gameObject;
        Button backdropButton = AddShield(backdrop);
        backdropButton.onClick.AddListener(Close);

        Image panel = MakeImage(backdrop.transform, "Panel", PanelColor,
            new Vector2(0.10f, 0.12f), new Vector2(0.90f, 0.88f));
        AddShield(panel);

        Image portrait = MakeImage(panel.transform, "Portrait",
            new Color(0.9f, 0.9f, 0.9f, 1f), new Vector2(0.05f, 0.10f), new Vector2(0.43f, 0.90f));
        portrait.sprite = sprite;
        portrait.preserveAspect = true;
        portrait.raycastTarget = false;
        Image cardFacilityIcon = null;
        if (cardData?.Card != null)
        {
            string facility = string.IsNullOrWhiteSpace(cardData.Card.facility)
                ? cardData.Card.data?.facility
                : cardData.Card.facility;
            if (!string.IsNullOrWhiteSpace(facility))
            {
                Sprite facilitySprite = Resources.Load<Sprite>(
                    $"Images/Symbols/{facility.Trim().ToLowerInvariant()}");
                if (facilitySprite == null)
                {
                    Debug.LogWarning($"Missing facility icon for {facility}.");
                }
                else
                {
                    cardFacilityIcon = MakeImage(portrait.transform, "FacilityIcon",
                        Color.white, new Vector2(0.83f, 0.72f), new Vector2(1f, 0.97f));
                    cardFacilityIcon.sprite = facilitySprite;
                    cardFacilityIcon.preserveAspect = true;
                    cardFacilityIcon.raycastTarget = false;
                }
            }
        }

        if (characterData != null)
        {
            BuildCharacterLayout(panel.transform, title, characterData);
        }
        else if (cardData != null)
        {
            BuildCardLayout(panel.transform, title, cardData.Card);
        }
        else
        {
            TMP_Text titleText = MakeText(panel.transform, "Title",
                new Vector2(0.48f, 0.82f), new Vector2(0.96f, 0.96f), 30f);
            titleText.text = title;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.richText = false;

            TMP_Text detailsText = MakeText(panel.transform, "Values",
                new Vector2(0.48f, 0.10f), new Vector2(0.96f, 0.80f), 22f);
            detailsText.text = details;
            detailsText.alignment = TextAlignmentOptions.TopLeft;
            detailsText.enableAutoSizing = true;
            detailsText.fontSizeMin = 14f;
            detailsText.fontSizeMax = 22f;
            detailsText.richText = false;
        }

        activePopup.transform.SetAsLastSibling();
        if (cardFacilityIcon != null)
        {
            Canvas.ForceUpdateCanvases();
            Rect portraitRect = portrait.rectTransform.rect;
            float iconSize = Mathf.Min(portraitRect.width * 0.17f, portraitRect.height * 0.25f);
            CardGridItem.PositionOverlayAtImageTopRight(
                portrait, cardFacilityIcon.rectTransform, new Vector2(iconSize, iconSize));
        }
    }

    private static void BuildCharacterLayout(Transform panel, string name, CharacterPopupData character)
    {
        TMP_Text nameText = MakeText(panel, "CharacterName",
            new Vector2(0.48f, 0.84f), new Vector2(0.96f, 0.96f), 28f);
        nameText.text = name;
        nameText.alignment = TextAlignmentOptions.Center;
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 15f;
        nameText.fontSizeMax = 28f;
        nameText.richText = false;

        TMP_Text titleText = MakeText(panel, "CharacterTitle",
            new Vector2(0.48f, 0.78f), new Vector2(0.96f, 0.84f), 19f);
        titleText.text = character.CharacterTitle ?? string.Empty;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 12f;
        titleText.fontSizeMax = 19f;
        titleText.richText = false;

        TMP_Text stars = MakeText(panel, "Stars",
            new Vector2(0.48f, 0.72f), new Vector2(0.96f, 0.78f), 24f);
        stars.text = CharacterData.FormatStars(character.Tier);
        stars.alignment = TextAlignmentOptions.Center;

        string[] traits =
        {
            "power", "agility", "impact", "defense", "finesse"
        };
        int[] traitValues = character.BaseTraits == null
            ? null
            : new[]
            {
                character.BaseTraits.power,
                character.BaseTraits.agility,
                character.BaseTraits.impact,
                character.BaseTraits.defense,
                character.BaseTraits.finesse
            };
        int[] growthValues = character.Growth == null
            ? null
            : new[]
            {
                character.Growth.power,
                character.Growth.agility,
                character.Growth.impact,
                character.Growth.defense,
                character.Growth.finesse
            };

        const float facilityLeft = 0.48f;
        const float facilityWidth = 0.48f;
        float facilityColumnWidth = facilityWidth / traits.Length;
        for (int i = 0; i < traits.Length; i++)
        {
            float left = facilityLeft + i * facilityColumnWidth;
            float right = left + facilityColumnWidth;
            Sprite facilityIconSprite = Resources.Load<Sprite>($"Images/Symbols/{traits[i]}");
            if (facilityIconSprite != null)
            {
                Image facilityIcon = MakeImage(panel, $"FacilityIcon_{traits[i]}", Color.white,
                    new Vector2(left + facilityColumnWidth * 0.20f, 0.63f),
                    new Vector2(right - facilityColumnWidth * 0.20f, 0.70f));
                facilityIcon.sprite = facilityIconSprite;
                facilityIcon.preserveAspect = true;
                facilityIcon.raycastTarget = false;
            }

            TMP_Text traitValue = MakeText(panel, $"TraitValue_{traits[i]}",
                new Vector2(left, 0.55f), new Vector2(right, 0.63f), 18f);
            traitValue.text = traitValues == null
                ? "-"
                : (traitValues[i] + character.TierBonus).ToString();
            traitValue.alignment = TextAlignmentOptions.Center;

            TMP_Text growthValue = MakeText(panel, $"GrowthValue_{traits[i]}",
                new Vector2(left, 0.47f), new Vector2(right, 0.55f), 17f);
            growthValue.text = growthValues == null ? "-" : FormatPercent(growthValues[i]);
            growthValue.alignment = TextAlignmentOptions.Center;
        }

        string[] positions = { "back", "mid", "close", "front" };
        string[] affinityValues = character.Affinity == null
            ? null
            : new[]
            {
                character.Affinity.back,
                character.Affinity.mid,
                character.Affinity.close,
                character.Affinity.front
            };
        float affinityColumnWidth = facilityWidth / positions.Length;
        for (int i = 0; i < positions.Length; i++)
        {
            float left = facilityLeft + i * affinityColumnWidth;
            float right = left + affinityColumnWidth;
            TMP_Text position = MakeText(panel, $"AffinityPosition_{positions[i]}",
                new Vector2(left, 0.36f), new Vector2(right, 0.42f), 16f);
            position.text = positions[i];
            position.alignment = TextAlignmentOptions.Center;

            TMP_Text value = MakeText(panel, $"AffinityValue_{positions[i]}",
                new Vector2(left, 0.30f), new Vector2(right, 0.36f), 18f);
            value.text = affinityValues == null ? "-" : affinityValues[i];
            value.alignment = TextAlignmentOptions.Center;
        }

        if (character.Gear != null && !string.IsNullOrWhiteSpace(character.Gear.name))
        {
            TMP_Text gearName = MakeText(panel, "GearName",
                new Vector2(0.48f, 0.23f), new Vector2(0.96f, 0.29f), 18f);
            gearName.text = character.Gear.name;
            gearName.fontStyle = FontStyles.Bold;
            gearName.alignment = TextAlignmentOptions.Center;

            if (!string.IsNullOrWhiteSpace(character.Gear.description))
            {
                TMP_Text gearDescription = MakeText(panel, "GearDescription",
                    new Vector2(0.48f, 0.16f), new Vector2(0.96f, 0.23f), 14f);
                gearDescription.text = character.Gear.description;
                gearDescription.enableAutoSizing = true;
                gearDescription.fontSizeMin = 10f;
                gearDescription.fontSizeMax = 14f;
                gearDescription.alignment = TextAlignmentOptions.Center;
            }
        }

        if (character.Skills != null && character.Skills.Length > 0)
        {
            TMP_Text skills = MakeText(panel, "Skills",
                new Vector2(0.48f, 0.10f), new Vector2(0.96f, 0.16f), 13f);
            skills.text = "Skills: " + string.Join(", ", character.Skills);
            skills.enableAutoSizing = true;
            skills.fontSizeMin = 9f;
            skills.fontSizeMax = 13f;
            skills.alignment = TextAlignmentOptions.Center;
        }
    }

    private static void BuildCardLayout(Transform panel, string name, SupportCardData card)
    {
        TMP_Text nameText = MakeText(panel, "CardName",
            new Vector2(0.48f, 0.84f), new Vector2(0.96f, 0.96f), 28f);
        nameText.text = name;
        nameText.alignment = TextAlignmentOptions.Center;
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 15f;
        nameText.fontSizeMax = 28f;
        nameText.richText = false;

        TMP_Text characterName = MakeText(panel, "CharacterName",
            new Vector2(0.48f, 0.78f), new Vector2(0.96f, 0.84f), 19f);
        characterName.text = card.CharacterName;
        characterName.alignment = TextAlignmentOptions.Center;
        characterName.enableAutoSizing = true;
        characterName.fontSizeMin = 12f;
        characterName.fontSizeMax = 19f;
        characterName.richText = false;

        TMP_Text copyLevel = MakeText(panel, "CopyLevel",
            new Vector2(0.48f, 0.72f), new Vector2(0.96f, 0.78f), 23f);
        copyLevel.text = card.CopyLevelDisplay;
        copyLevel.alignment = TextAlignmentOptions.Center;

        string facility = string.IsNullOrWhiteSpace(card.facility)
            ? card.data?.facility
            : card.facility;
        SupportCardStatData stats = card.data;
        int index = card.copy_level - 1;
        bool hasProgressions = HasCardProgressions(stats) && index >= 0 && index < 5;
        if (!hasProgressions)
        {
            Debug.LogError($"Support card {card.id} has no valid values for copy level {card.copy_level}.");
        }

        string[] labels =
        {
            "Tier",
            "Facility",
            "Facility boost",
            "Skill point bonus",
            "Facility priority",
            "Rainbow bonus",
            "Training bonus",
            "Recovery bonus"
        };
        string[] values =
        {
            CardTierName(card.tier),
            string.Empty,
            (stats?.facility_boost ?? card.facility_boost).ToString(),
            hasProgressions ? stats.skill_point_bonus[index].ToString() : "-",
            hasProgressions ? stats.facility_priority[index].ToString() : "-",
            hasProgressions ? FormatPercent(stats.rainbow_bonus[index]) : "-",
            hasProgressions ? FormatPercent(stats.training_bonus[index]) : "-",
            hasProgressions ? stats.recovery_bonus[index].ToString() : "-"
        };

        const float tableTop = 0.68f;
        const float tableBottom = 0.10f;
        const float labelRight = 0.74f;
        const float valueLeft = 0.76f;
        float rowHeight = (tableTop - tableBottom) / labels.Length;
        for (int row = 0; row < labels.Length; row++)
        {
            float top = tableTop - row * rowHeight;
            float bottom = top - rowHeight;
            TMP_Text label = MakeText(panel, $"CardStatLabel_{row}",
                new Vector2(0.49f, bottom), new Vector2(labelRight, top), 16f);
            label.text = labels[row];
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = true;
            label.fontSizeMin = 11f;
            label.fontSizeMax = 16f;
            label.richText = false;

            if (row == 1)
            {
                if (!string.IsNullOrWhiteSpace(facility))
                {
                    Sprite facilitySprite =
                        Resources.Load<Sprite>($"Images/Symbols/{facility.Trim().ToLowerInvariant()}");
                    if (facilitySprite == null)
                    {
                        Debug.LogWarning($"Missing facility icon for {facility}.");
                    }
                    else
                    {
                        Image facilityIcon = MakeImage(panel, "CardFacilityIcon", Color.white,
                            new Vector2(valueLeft + 0.05f, bottom + rowHeight * 0.12f),
                            new Vector2(0.96f - 0.05f, top - rowHeight * 0.12f));
                        facilityIcon.sprite = facilitySprite;
                        facilityIcon.preserveAspect = true;
                        facilityIcon.raycastTarget = false;
                    }
                }
            }
            else
            {
                TMP_Text value = MakeText(panel, $"CardStatValue_{row}",
                    new Vector2(valueLeft, bottom), new Vector2(0.96f, top), 16f);
                value.text = values[row];
                value.alignment = TextAlignmentOptions.Center;
                value.enableAutoSizing = true;
                value.fontSizeMin = 11f;
                value.fontSizeMax = 16f;
                value.richText = false;
            }

            if (row > 0)
            {
                MakeImage(panel, $"CardStatDivider_{row}", new Color(0.78f, 0.78f, 0.78f, 0.75f),
                    new Vector2(0.48f, top - 0.001f), new Vector2(0.96f, top + 0.001f));
            }
        }

        MakeImage(panel, "CardStatColumnDivider", new Color(0.78f, 0.78f, 0.78f, 0.75f),
            new Vector2(labelRight, tableBottom), new Vector2(labelRight + 0.002f, tableTop));
    }

    private static void Close()
    {
        if (activePopup == null)
        {
            return;
        }

        GameObject popup = activePopup;
        activePopup = null;
        popup.SetActive(false);
        Destroy(popup);
    }

    private static Button AddShield(Image image)
    {
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        button.navigation = new Navigation { mode = Navigation.Mode.None };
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

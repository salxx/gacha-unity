using System;
using System.Collections.Generic;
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
        public string[] Events;
        public string ScoreRank;
        public bool IsFinishedTrainee;
        public bool HidePositionAffinity;
        public string BattleSummary;
    }

    private sealed class CardPopupData
    {
        public SupportCardData Card;
        public string[] Skills;
        public string[] Events;
    }

    private static readonly Color PanelColor = new Color(0.97f, 0.97f, 0.97f, 1f);
    private static readonly Color BackdropColor = new Color(0f, 0f, 0f, 0.9f);
    private static GameObject activePopup;
    private static Action activePopupClosed;

    private string popupTitle;
    private string popupDetails;
    private Sprite popupImage;
    private Canvas popupCanvas;
    private CharacterPopupData characterPopupData;
    private CardPopupData cardPopupData;
    private Func<Action> onPopupOpening;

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
            Skills = catalog?.purchasable_skills ?? characterData?.skills,
            Events = catalog?.events ?? Array.Empty<string>()
        }, image);
    }

    public static void BindSupportCard(GameObject target, SupportCardData card, Sprite image)
    {
        BindCard(target, card, image);
    }

    public static void BindFinishedTrainee(
        GameObject target, FinishedTraineeData finished, Sprite image)
    {
        if (finished?.trainee == null)
        {
            Debug.LogError("Cannot bind finished trainee details because the trainee data is missing.", target);
            return;
        }

        CharacterData trainee = finished.trainee;
        BindCharacter(target, string.IsNullOrWhiteSpace(trainee.name) ? trainee.id : trainee.name,
            new CharacterPopupData
            {
                CharacterTitle = trainee.title,
                Tier = trainee.tier,
                ScoreRank = finished.has_score
                    ? FinishedTraineeRanking.GetRank(finished.score)
                    : null,
                BaseTraits = trainee.traits ?? trainee.data?.base_traits,
                Growth = trainee.growth ?? trainee.data?.growth,
                Affinity = trainee.affinity ?? trainee.data?.affinity,
                Gear = trainee.gear ?? trainee.data?.gear,
                Skills = trainee.skills ?? Array.Empty<string>(),
                Events = Array.Empty<string>(),
                IsFinishedTrainee = true
            }, image);
    }

    public static void BindBattleCombatant(
        GameObject target,
        string name,
        string characterTitle,
        int tier,
        Traits traits,
        int health,
        int maxHealth,
        string position,
        string[] skillIds,
        Sprite image,
        Func<Action> onPopupOpening)
    {
        BindCharacter(target, name, new CharacterPopupData
        {
            CharacterTitle = characterTitle,
            Tier = tier,
            BaseTraits = traits,
            Skills = skillIds ?? Array.Empty<string>(),
            Events = Array.Empty<string>(),
            IsFinishedTrainee = true,
            HidePositionAffinity = true,
            BattleSummary = $"Health: {health}/{maxHealth}\nPosition: {position}"
        }, image);
        target.GetComponent<RightClickValuePopup>().onPopupOpening = onPopupOpening;
    }

    public static void ClearBinding(GameObject target)
    {
        RightClickValuePopup handler = target != null
            ? target.GetComponent<RightClickValuePopup>()
            : null;
        if (handler == null)
        {
            return;
        }

        handler.popupTitle = null;
        handler.popupDetails = null;
        handler.popupImage = null;
        handler.characterPopupData = null;
        handler.cardPopupData = null;
        handler.onPopupOpening = null;
    }

    public static void AddClickHint(
        Transform parent,
        string name,
        string message,
        Color color,
        Vector2 anchorMin,
        Vector2 anchorMax,
        float fontSize = 15f)
    {
        if (parent == null)
        {
            Debug.LogError("Cannot add a click hint without a parent.");
            return;
        }

        Transform existing = parent.Find(name);
        TMP_Text hint = existing != null ? existing.GetComponent<TMP_Text>() : null;
        if (hint == null)
        {
            hint = MakeText(parent, name, anchorMin, anchorMax, fontSize);
        }

        hint.rectTransform.anchorMin = anchorMin;
        hint.rectTransform.anchorMax = anchorMax;
        hint.rectTransform.offsetMin = Vector2.zero;
        hint.rectTransform.offsetMax = Vector2.zero;
        hint.text = message;
        hint.color = color;
        hint.fontSize = fontSize;
        hint.enableAutoSizing = true;
        hint.fontSizeMin = Mathf.Min(10f, fontSize);
        hint.fontSizeMax = fontSize;
        hint.alignment = TextAlignmentOptions.BottomRight;
        hint.textWrappingMode = TextWrappingModes.NoWrap;
        hint.raycastTarget = false;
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
            Skills = data?.purchasable_skills,
            Events = data?.events ?? Array.Empty<string>()
        }, image, popupCanvas);
    }

    public static void ShowFinishedTrainee(
        Transform popupParent, CharacterData trainee, Sprite image, Action onContinue)
    {
        if (popupParent == null || trainee == null || onContinue == null)
        {
            Debug.LogError("Cannot show finished trainee details without a parent, trainee, and continue action.");
            return;
        }

        string name = string.IsNullOrWhiteSpace(trainee.name) ? trainee.id : trainee.name;
        CharacterCatalogData catalog = trainee.data;
        Open(popupParent, name, string.Empty, image, new CharacterPopupData
        {
            CharacterTitle = trainee.title,
            Tier = trainee.tier,
            BaseTraits = trainee.traits ?? catalog?.base_traits,
            Growth = trainee.growth ?? catalog?.growth,
            Affinity = trainee.affinity ?? catalog?.affinity,
            Gear = trainee.gear ?? catalog?.gear,
            TierBonus = 0,
            Skills = trainee.skills ?? Array.Empty<string>(),
            Events = Array.Empty<string>(),
            IsFinishedTrainee = true
        }, null, onContinue, false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Right)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(popupTitle))
        {
            return;
        }

        Canvas canvas = popupCanvas != null ? popupCanvas : GetComponentInParent<Canvas>();
        if (canvas == null)
        {
            Debug.LogError("Cannot show item details because the clicked image is not under a Canvas.", this);
            return;
        }

        Action onPopupClosed = onPopupOpening != null ? onPopupOpening() : null;
        Open(canvas.transform, popupTitle, popupDetails, popupImage, characterPopupData, cardPopupData,
            onPopupClosed: onPopupClosed);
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
        handler.onPopupOpening = null;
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
        Bind(target, card.title, string.Empty, image, popupCanvas, null, new CardPopupData
        {
            Card = card,
            Skills = MergeIds(card.skills, card.data?.skills),
            Events = MergeIds(card.events, card.data?.events)
        });
    }

    private static string[] MergeIds(string[] first, string[] second)
    {
        List<string> ids = new List<string>();
        HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
        AddIds(first, seen, ids);
        AddIds(second, seen, ids);
        return ids.ToArray();
    }

    private static void AddIds(string[] source, HashSet<string> seen, List<string> destination)
    {
        if (source == null)
        {
            return;
        }

        foreach (string id in source)
        {
            if (!string.IsNullOrWhiteSpace(id) && seen.Add(id))
            {
                destination.Add(id);
            }
        }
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
        CardPopupData cardData,
        Action onContinue = null,
        bool closeOnBackdrop = true,
        Action onPopupClosed = null)
    {
        if (activePopup != null)
        {
            Close();
        }

        Image backdrop = MakeImage(parent, "RightClickDetailsPopup", BackdropColor, Vector2.zero, Vector2.one);
        activePopup = backdrop.gameObject;
        Button backdropButton = AddShield(backdrop);
        if (closeOnBackdrop)
        {
            backdropButton.onClick.AddListener(Close);
        }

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
            BuildCharacterLayout(panel.transform, title, characterData, backdrop.gameObject, onContinue);
        }
        else if (cardData != null)
        {
            BuildCardLayout(panel.transform, title, cardData, backdrop.gameObject);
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
        activePopupClosed = onPopupClosed;
        if (cardFacilityIcon != null)
        {
            Canvas.ForceUpdateCanvases();
            Rect portraitRect = portrait.rectTransform.rect;
            float iconSize = Mathf.Min(portraitRect.width * 0.17f, portraitRect.height * 0.25f);
            CardGridItem.PositionOverlayAtImageTopRight(
                portrait, cardFacilityIcon.rectTransform, new Vector2(iconSize, iconSize));
        }
    }

    private static void BuildCharacterLayout(
        Transform panel,
        string name,
        CharacterPopupData character,
        GameObject popupRoot,
        Action onContinue)
    {
        bool showScoreRank = !string.IsNullOrWhiteSpace(character.ScoreRank);
        if (showScoreRank)
        {
            TMP_Text rankText = MakeText(panel, "ScoreRank",
                new Vector2(0.48f, 0.92f), new Vector2(0.96f, 0.98f), 32f);
            rankText.text = FinishedTraineeRanking.FormatRank(character.ScoreRank);
            rankText.alignment = TextAlignmentOptions.Center;
            rankText.enableAutoSizing = true;
            rankText.fontSizeMin = 20f;
            rankText.fontSizeMax = 32f;
            FinishedTraineeRanking.ApplyRankOutline(rankText, character.ScoreRank);
        }

        TMP_Text nameText = MakeText(panel, "CharacterName",
            new Vector2(0.48f, showScoreRank ? 0.86f : 0.88f),
            new Vector2(0.96f, showScoreRank ? 0.92f : 0.96f), 28f);
        nameText.text = name;
        nameText.alignment = TextAlignmentOptions.Center;
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 15f;
        nameText.fontSizeMax = 28f;
        nameText.richText = false;

        TMP_Text stars = MakeText(panel, "Stars",
            new Vector2(0.48f, showScoreRank ? 0.80f : 0.82f),
            new Vector2(0.96f, showScoreRank ? 0.86f : 0.88f), 24f);
        stars.text = CharacterData.FormatStars(character.Tier);
        stars.alignment = TextAlignmentOptions.Center;

        TMP_Text titleText = MakeText(panel, "CharacterTitle",
            new Vector2(0.48f, showScoreRank ? 0.74f : 0.76f),
            new Vector2(0.96f, showScoreRank ? 0.80f : 0.82f), 19f);
        titleText.text = character.CharacterTitle ?? string.Empty;
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.enableAutoSizing = true;
        titleText.fontSizeMin = 12f;
        titleText.fontSizeMax = 19f;
        titleText.richText = false;

        Transform content = MakeRect(panel, "CharacterTabContent",
            new Vector2(0.48f, 0.12f), new Vector2(0.96f, 0.66f));
        GameObject statsPage = MakePage(content, "StatsPage");
        BuildCharacterStats(statsPage.transform, character);
        GameObject skillsPage = MakePage(content, "SkillsPage");
        GameObject eventsPage = character.IsFinishedTrainee
            ? null
            : MakePage(content, "EventsPage");

        List<string> tabNames = character.IsFinishedTrainee
            ? new List<string> { "Stats", "Skills" }
            : new List<string> { "Stats", "Skills", "Events" };
        List<GameObject> pages = character.IsFinishedTrainee
            ? new List<GameObject> { statsPage, skillsPage }
            : new List<GameObject> { statsPage, skillsPage, eventsPage };
        List<Image> tabImages = new List<Image>();
        float tabWidth = 0.48f / tabNames.Count;
        for (int i = 0; i < tabNames.Count; i++)
        {
            int tabIndex = i;
            float left = 0.48f + i * tabWidth;
            Image tabImage = MakeImage(panel.transform, $"Tab_{tabNames[i]}",
                new Color(0.78f, 0.78f, 0.78f, 1f),
                new Vector2(left, 0.68f), new Vector2(left + tabWidth, 0.75f));
            Button tabButton = tabImage.gameObject.AddComponent<Button>();
            tabButton.targetGraphic = tabImage;
            tabButton.transition = Selectable.Transition.None;
            tabButton.navigation = new Navigation { mode = Navigation.Mode.None };
            tabButton.onClick.AddListener(() => SelectCharacterTab(tabIndex, pages, tabImages));

            TMP_Text tabText = MakeText(tabImage.transform, "Label", Vector2.zero, Vector2.one, 18f);
            tabText.text = tabNames[i];
            tabText.alignment = TextAlignmentOptions.Center;
            tabImages.Add(tabImage);
        }

        SelectCharacterTab(0, pages, tabImages);
        BuildSkillPage(skillsPage.transform, character.Skills, character.Events,
            character.IsFinishedTrainee, popupRoot);
        if (eventsPage != null)
        {
            BuildEventPage(eventsPage.transform, character.Events, popupRoot);
        }

        if (onContinue != null)
        {
            Image continueImage = MakeImage(panel, "ContinueButton",
                new Color(0.35f, 0.65f, 0.34f, 1f),
                new Vector2(0.78f, 0.035f), new Vector2(0.96f, 0.105f));
            Button continueButton = continueImage.gameObject.AddComponent<Button>();
            continueButton.targetGraphic = continueImage;
            continueButton.transition = Selectable.Transition.None;
            continueButton.navigation = new Navigation { mode = Navigation.Mode.None };
            TMP_Text continueText = MakeText(continueImage.transform, "Label",
                Vector2.zero, Vector2.one, 22f);
            continueText.text = "Continue";
            continueText.alignment = TextAlignmentOptions.Center;
            continueText.color = Color.white;
            continueButton.onClick.AddListener(() =>
            {
                Close();
                onContinue();
            });
        }
    }

    private static void BuildCharacterStats(Transform content, CharacterPopupData character)
    {
        string[] traits = { "power", "agility", "impact", "defense", "finesse" };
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

        float facilityColumnWidth = 1f / traits.Length;
        for (int i = 0; i < traits.Length; i++)
        {
            float left = i * facilityColumnWidth;
            float right = left + facilityColumnWidth;
            Sprite iconSprite = Resources.Load<Sprite>($"Images/Symbols/{traits[i]}");
            if (iconSprite != null)
            {
                Image icon = MakeImage(content, $"FacilityIcon_{traits[i]}", Color.white,
                    new Vector2(left + facilityColumnWidth * 0.20f, 0.82f),
                    new Vector2(right - facilityColumnWidth * 0.20f, 0.96f));
                icon.sprite = iconSprite;
                icon.preserveAspect = true;
                icon.raycastTarget = false;
            }

            TMP_Text value = MakeText(content, $"TraitValue_{traits[i]}",
                new Vector2(left, 0.72f), new Vector2(right, 0.82f), 18f);
            value.text = traitValues == null ? "-" : (traitValues[i] + character.TierBonus).ToString();
            value.alignment = TextAlignmentOptions.Center;

            TMP_Text growth = MakeText(content, $"GrowthValue_{traits[i]}",
                new Vector2(left, 0.64f), new Vector2(right, 0.72f), 16f);
            growth.text = growthValues == null ? "-" : FormatPercent(growthValues[i]);
            growth.alignment = TextAlignmentOptions.Center;
        }

        if (!character.HidePositionAffinity)
        {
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
            float affinityColumnWidth = 1f / positions.Length;
            for (int i = 0; i < positions.Length; i++)
            {
                float left = i * affinityColumnWidth;
                float right = left + affinityColumnWidth;
                TMP_Text position = MakeText(content, $"AffinityPosition_{positions[i]}",
                    new Vector2(left, 0.44f), new Vector2(right, 0.52f), 15f);
                position.text = positions[i];
                position.alignment = TextAlignmentOptions.Center;

                TMP_Text value = MakeText(content, $"AffinityValue_{positions[i]}",
                    new Vector2(left, 0.36f), new Vector2(right, 0.44f), 18f);
                value.text = affinityValues == null ? "-" : affinityValues[i];
                value.alignment = TextAlignmentOptions.Center;
            }
        }

        if (!string.IsNullOrWhiteSpace(character.BattleSummary))
        {
            TMP_Text battleSummary = MakeText(content, "BattleSummary",
                new Vector2(0.02f, 0.18f), new Vector2(0.98f, 0.34f), 18f);
            battleSummary.text = character.BattleSummary;
            battleSummary.alignment = TextAlignmentOptions.Center;
        }

        if (character.Gear != null && !string.IsNullOrWhiteSpace(character.Gear.name))
        {
            TMP_Text gearName = MakeText(content, "GearName",
                new Vector2(0.02f, 0.24f), new Vector2(0.98f, 0.33f), 18f);
            gearName.text = character.Gear.name;
            gearName.fontStyle = FontStyles.Bold;
            gearName.alignment = TextAlignmentOptions.Center;

            if (!string.IsNullOrWhiteSpace(character.Gear.description))
            {
                TMP_Text gearDescription = MakeText(content, "GearDescription",
                    new Vector2(0.02f, 0.08f), new Vector2(0.98f, 0.24f), 14f);
                gearDescription.text = character.Gear.description;
                gearDescription.enableAutoSizing = true;
                gearDescription.fontSizeMin = 10f;
                gearDescription.fontSizeMax = 14f;
                gearDescription.alignment = TextAlignmentOptions.Center;
            }
        }
    }

    private static GameObject MakePage(Transform parent, string name)
    {
        RectTransform page = MakeRect(parent, name, Vector2.zero, Vector2.one);
        page.gameObject.SetActive(false);
        return page.gameObject;
    }

    private static void SelectCharacterTab(int selectedIndex, List<GameObject> pages, List<Image> tabs)
    {
        for (int i = 0; i < pages.Count; i++)
        {
            pages[i].SetActive(i == selectedIndex);
            tabs[i].color = i == selectedIndex
                ? new Color(0.55f, 0.72f, 0.48f, 1f)
                : new Color(0.78f, 0.78f, 0.78f, 1f);
        }
    }

    private static void BuildSkillPage(
        Transform page, string[] skillIds, string[] eventIds, bool finishedTrainee, GameObject popupRoot)
    {
        RectTransform content = CreateScrollContent(page, "Skills");
        if (skillIds == null || skillIds.Length == 0)
        {
            AddContentMessage(content, "No skills available.");
            return;
        }

        AddContentMessage(content, "Loading skills...");
        GameClient client = GameClient.Instance;
        if (client == null)
        {
            Debug.LogError("Cannot load skill details because GameClient is unavailable.", popupRoot);
            ReplaceContentWithMessage(content, "Skill details could not be loaded.");
            return;
        }

        string[] ids = (string[])skillIds.Clone();
        Action<HashSet<string>> loadSkills = eventSkillIds =>
        {
            client.FetchSkillCatalog(skills =>
            {
                if (activePopup != popupRoot)
                {
                    return;
                }

                ClearContent(content);
                Dictionary<string, SkillDefinitionData> skillsById =
                    new Dictionary<string, SkillDefinitionData>(StringComparer.Ordinal);
                foreach (SkillDefinitionData skill in skills)
                {
                    if (skill != null && !string.IsNullOrWhiteSpace(skill.id))
                    {
                        skillsById[skill.id] = skill;
                    }
                }

                int displayedSkills = 0;
                foreach (string skillId in ids)
                {
                    if (eventSkillIds.Contains(skillId))
                    {
                        continue;
                    }

                    if (!skillsById.TryGetValue(skillId, out SkillDefinitionData skill))
                    {
                        Debug.LogError($"Entity references unknown skill '{skillId}'.", popupRoot);
                        AddContentMessage(content, $"Missing skill details: {skillId}");
                        continue;
                    }

                    GameObject skillItem = SkillShopController.CreateReadOnlySkillItem(
                        content, skill, false);
                    if (skillItem != null)
                    {
                        displayedSkills++;
                    }
                    else
                    {
                        AddContentMessage(content, $"Skill details are unavailable: {skill.name}");
                    }
                }

                if (displayedSkills == 0 && content.childCount == 0)
                {
                    AddContentMessage(content, "No non-event skills available.");
                }
            }, error =>
            {
                if (activePopup != popupRoot)
                {
                    return;
                }

                Debug.LogError($"Failed to load skill details: {error}", popupRoot);
                ReplaceContentWithMessage(content, "Skill details could not be loaded.");
            });
        };

        if (finishedTrainee || eventIds == null || eventIds.Length == 0)
        {
            loadSkills(new HashSet<string>(StringComparer.Ordinal));
            return;
        }

        client.FetchTrainingEventCatalog(events =>
        {
            if (activePopup != popupRoot)
            {
                return;
            }

            HashSet<string> eventSkillIds = new HashSet<string>(StringComparer.Ordinal);
            HashSet<string> entityEventIds = new HashSet<string>(eventIds, StringComparer.Ordinal);
            foreach (TrainingEventSummaryData item in events)
            {
                if (item?.skill_ids == null || !entityEventIds.Contains(item.event_id))
                {
                    continue;
                }

                foreach (string eventSkillId in item.skill_ids)
                {
                    if (!string.IsNullOrWhiteSpace(eventSkillId))
                    {
                        eventSkillIds.Add(eventSkillId);
                    }
                }
            }

            loadSkills(eventSkillIds);
        }, error =>
        {
            if (activePopup != popupRoot)
            {
                return;
            }

            Debug.LogError($"Failed to load event skills: {error}", popupRoot);
            ReplaceContentWithMessage(content, "Skill details could not be loaded.");
        });
    }

    private static void BuildEventPage(Transform page, string[] eventIds, GameObject popupRoot)
    {
        RectTransform content = CreateScrollContent(page, "Events");
        if (eventIds == null || eventIds.Length == 0)
        {
            AddContentMessage(content, "No events.");
            return;
        }

        AddContentMessage(content, "Loading events...");
        GameClient client = GameClient.Instance;
        if (client == null)
        {
            Debug.LogError("Cannot load event details because GameClient is unavailable.", popupRoot);
            ReplaceContentWithMessage(content, "Event details could not be loaded.");
            return;
        }

        string[] ids = (string[])eventIds.Clone();
        client.FetchTrainingEventCatalog(events =>
        {
            if (activePopup != popupRoot)
            {
                return;
            }

            Dictionary<string, TrainingEventSummaryData> eventsById =
                new Dictionary<string, TrainingEventSummaryData>(StringComparer.Ordinal);
            foreach (TrainingEventSummaryData item in events)
            {
                if (item != null && !string.IsNullOrWhiteSpace(item.event_id))
                {
                    eventsById[item.event_id] = item;
                }
            }

            List<TrainingEventSummaryData> selectedEvents = new List<TrainingEventSummaryData>();
            foreach (string eventId in ids)
            {
                if (!eventsById.TryGetValue(eventId, out TrainingEventSummaryData item))
                {
                    Debug.LogError($"Entity references unknown event '{eventId}'.", popupRoot);
                    continue;
                }
                selectedEvents.Add(item);
            }

            HashSet<string> eventSkillIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (TrainingEventSummaryData item in selectedEvents)
            {
                if (item.skill_ids == null)
                {
                    continue;
                }

                foreach (string skillId in item.skill_ids)
                {
                    if (!string.IsNullOrWhiteSpace(skillId))
                    {
                        eventSkillIds.Add(skillId);
                    }
                }
            }

            Action<SkillDefinitionData[]> displayEvents = skillCatalog =>
            {
                if (activePopup != popupRoot)
                {
                    return;
                }

                ClearContent(content);
                foreach (TrainingEventSummaryData item in selectedEvents)
                {
                    AddEventSummary(content, item, popupRoot, skillCatalog);
                }

                if (selectedEvents.Count == 0)
                {
                    AddContentMessage(content, "No event details are available.");
                }
            };

            if (eventSkillIds.Count == 0)
            {
                displayEvents(Array.Empty<SkillDefinitionData>());
                return;
            }

            client.FetchSkillCatalog(displayEvents, error =>
            {
                if (activePopup != popupRoot)
                {
                    return;
                }

                Debug.LogError($"Failed to load event skill details: {error}", popupRoot);
                displayEvents(Array.Empty<SkillDefinitionData>());
            });
        }, error =>
        {
            if (activePopup != popupRoot)
            {
                return;
            }

            Debug.LogError($"Failed to load event details: {error}", popupRoot);
            ReplaceContentWithMessage(content, "Event details could not be loaded.");
        });
    }

    private static RectTransform CreateScrollContent(Transform page, string name)
    {
        Image viewportImage = MakeImage(page, $"{name}Viewport",
            new Color(0f, 0f, 0f, 0f), Vector2.zero, Vector2.one);
        RectTransform viewport = viewportImage.rectTransform;
        viewport.gameObject.AddComponent<RectMask2D>();
        ScrollRect scroll = viewport.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30f;

        GameObject contentObject = new GameObject($"{name}Content", typeof(RectTransform));
        contentObject.layer = page.gameObject.layer;
        contentObject.transform.SetParent(viewport, false);
        RectTransform content = (RectTransform)contentObject.transform;
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = Vector2.one;
        content.pivot = Vector2.up;
        content.offsetMin = Vector2.zero;
        content.offsetMax = Vector2.zero;

        VerticalLayoutGroup layout = contentObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(4, 4, 4, 4);
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = contentObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        scroll.content = content;
        return content;
    }

    private static void AddContentMessage(Transform content, string message)
    {
        TMP_Text text = MakeText(content, "Message", Vector2.zero, Vector2.one, 18f);
        text.text = message;
        text.alignment = TextAlignmentOptions.Center;
        LayoutElement layout = text.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = 64f;
    }

    private static void ReplaceContentWithMessage(Transform content, string message)
    {
        ClearContent(content);
        AddContentMessage(content, message);
    }

    private static void ClearContent(Transform content)
    {
        for (int i = content.childCount - 1; i >= 0; i--)
        {
            Destroy(content.GetChild(i).gameObject);
        }
    }

    private static void AddEventSummary(
        Transform content,
        TrainingEventSummaryData summary,
        GameObject popupRoot,
        SkillDefinitionData[] skillCatalog)
    {
        string description = summary.description ?? string.Empty;
        string[] skillIds = summary.skill_ids ?? Array.Empty<string>();
        Image background = MakeImage(content, $"Event_{summary.event_id}",
            new Color(0.91f, 0.91f, 0.91f, 1f), Vector2.zero, Vector2.one);
        LayoutElement layout = background.gameObject.AddComponent<LayoutElement>();
        layout.preferredHeight = Mathf.Max(76f,
            38f + Mathf.Ceil(description.Length / 48f) * 22f);

        TMP_Text text = MakeText(background.transform, "Summary",
            new Vector2(0.03f, 0.04f), skillIds.Length == 0
                ? new Vector2(0.97f, 0.96f)
                : new Vector2(0.76f, 0.96f), 17f);
        text.text = $"<b>{summary.name}</b>\n{description}";
        text.enableAutoSizing = true;
        text.fontSizeMin = 12f;
        text.fontSizeMax = 17f;
        text.alignment = TextAlignmentOptions.MidlineLeft;

        if (skillIds.Length == 0)
        {
            return;
        }

        TMP_Text indicator = MakeText(background.transform, "SkillsIndicator",
            new Vector2(0.77f, 0.10f), new Vector2(0.97f, 0.90f), 14f);
        indicator.text = $"Skills\n{skillIds.Length}";
        indicator.fontStyle = FontStyles.Bold;
        indicator.alignment = TextAlignmentOptions.Center;
        indicator.color = new Color(0.22f, 0.42f, 0.20f, 1f);

        Dictionary<string, SkillDefinitionData> skillsById =
            new Dictionary<string, SkillDefinitionData>(StringComparer.Ordinal);
        foreach (SkillDefinitionData skill in skillCatalog ?? Array.Empty<SkillDefinitionData>())
        {
            if (skill != null && !string.IsNullOrWhiteSpace(skill.id))
            {
                skillsById[skill.id] = skill;
            }
        }

        List<SkillDefinitionData> popupSkills = new List<SkillDefinitionData>();
        HashSet<string> addedSkillIds = new HashSet<string>(StringComparer.Ordinal);
        foreach (string skillId in skillIds)
        {
            if (string.IsNullOrWhiteSpace(skillId) || !addedSkillIds.Add(skillId))
            {
                continue;
            }

            if (skillsById.TryGetValue(skillId, out SkillDefinitionData skill))
            {
                popupSkills.Add(skill);
            }
            else
            {
                popupSkills.Add(new SkillDefinitionData
                {
                    id = skillId,
                    name = skillId,
                    description = "Skill details are unavailable."
                });
            }
        }

        EventSkillHoverPopup hoverPopup = background.gameObject.AddComponent<EventSkillHoverPopup>();
        hoverPopup.Initialize(popupRoot.transform, popupSkills.ToArray());
    }

    private static void BuildCardLayout(
        Transform panel, string name, CardPopupData popupData, GameObject popupRoot)
    {
        SupportCardData card = popupData.Card;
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

        Transform content = MakeRect(panel, "CardTabContent",
            new Vector2(0.48f, 0.10f), new Vector2(0.96f, 0.64f));
        GameObject statsPage = MakePage(content, "StatsPage");
        BuildCardStats(statsPage.transform, card);
        GameObject skillsPage = MakePage(content, "SkillsPage");
        GameObject eventsPage = MakePage(content, "EventsPage");

        List<GameObject> pages = new List<GameObject> { statsPage, skillsPage, eventsPage };
        List<Image> tabImages = new List<Image>();
        string[] tabNames = { "Stats", "Skills", "Events" };
        float tabWidth = 0.48f / tabNames.Length;
        for (int i = 0; i < tabNames.Length; i++)
        {
            int tabIndex = i;
            float left = 0.48f + i * tabWidth;
            Image tabImage = MakeImage(panel, $"Tab_{tabNames[i]}",
                new Color(0.78f, 0.78f, 0.78f, 1f),
                new Vector2(left, 0.66f), new Vector2(left + tabWidth, 0.72f));
            Button tabButton = tabImage.gameObject.AddComponent<Button>();
            tabButton.targetGraphic = tabImage;
            tabButton.transition = Selectable.Transition.None;
            tabButton.navigation = new Navigation { mode = Navigation.Mode.None };
            tabButton.onClick.AddListener(() => SelectCharacterTab(tabIndex, pages, tabImages));

            TMP_Text tabText = MakeText(tabImage.transform, "Label", Vector2.zero, Vector2.one, 18f);
            tabText.text = tabNames[i];
            tabText.alignment = TextAlignmentOptions.Center;
            tabImages.Add(tabImage);
        }

        SelectCharacterTab(0, pages, tabImages);
        BuildSkillPage(skillsPage.transform, popupData.Skills, popupData.Events, false, popupRoot);
        BuildEventPage(eventsPage.transform, popupData.Events, popupRoot);
    }

    private static void BuildCardStats(Transform content, SupportCardData card)
    {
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

        const float tableTop = 0.95f;
        const float tableBottom = 0.05f;
        const float labelRight = 0.54f;
        const float valueLeft = 0.56f;
        float rowHeight = (tableTop - tableBottom) / labels.Length;
        for (int row = 0; row < labels.Length; row++)
        {
            float top = tableTop - row * rowHeight;
            float bottom = top - rowHeight;
            TMP_Text label = MakeText(content, $"CardStatLabel_{row}",
                new Vector2(0.02f, bottom), new Vector2(labelRight, top), 16f);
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
                        Image facilityIcon = MakeImage(content, "CardFacilityIcon", Color.white,
                            new Vector2(valueLeft + 0.05f, bottom + rowHeight * 0.12f),
                            new Vector2(0.98f - 0.05f, top - rowHeight * 0.12f));
                        facilityIcon.sprite = facilitySprite;
                        facilityIcon.preserveAspect = true;
                        facilityIcon.raycastTarget = false;
                    }
                }
            }
            else
            {
                TMP_Text value = MakeText(content, $"CardStatValue_{row}",
                    new Vector2(valueLeft, bottom), new Vector2(0.98f, top), 16f);
                value.text = values[row];
                value.alignment = TextAlignmentOptions.Center;
                value.enableAutoSizing = true;
                value.fontSizeMin = 11f;
                value.fontSizeMax = 16f;
                value.richText = false;
            }

            if (row > 0)
            {
                MakeImage(content, $"CardStatDivider_{row}", new Color(0.78f, 0.78f, 0.78f, 0.75f),
                    new Vector2(0.02f, top - 0.001f), new Vector2(0.98f, top + 0.001f));
            }
        }

        MakeImage(content, "CardStatColumnDivider", new Color(0.78f, 0.78f, 0.78f, 0.75f),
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
        Action onClosed = activePopupClosed;
        activePopupClosed = null;
        onClosed?.Invoke();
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

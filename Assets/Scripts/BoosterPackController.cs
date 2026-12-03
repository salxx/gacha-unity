using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Controls the booster pack unpacking presentation for support card gacha pulls.
/// Handles sliding into scene, a sneak peek animation of cards, sliding to the side,
/// and drawing cards one by one to the center for reveal.
/// </summary>
public class BoosterPackController : MonoBehaviour
{
    
    [Header("Booster References")]
    [SerializeField] private RectTransform boosterRoot;
    [SerializeField] private RectTransform boosterCover;
    [SerializeField] private RectTransform specialBoosterCover;
    [SerializeField] private Image specialBoosterImage;
    [SerializeField] private Image specialCharacterImage;
    [SerializeField] private RectTransform[] cardTransforms;
    [SerializeField] private Image[] cardImages;

    private Color specialBoosterOriginalColor;
    private Sprite specialCharacterOriginalSprite;
    private RectTransform activeBoosterCover;

    [Header("Animation Durations")]
    [SerializeField] private float slideInDuration = 0.6f;
    [SerializeField] private float sneakPeekDuration = 0.5f;
    [SerializeField] private float sneakPeekHoldDuration = 0.8f;
    [SerializeField] private float sneakPeekReturnDuration = 0.4f;
    [SerializeField] private float slideLeftDuration = 0.5f;
    [SerializeField] private float cardExitDuration = 0.3f;
    [SerializeField] private float cardDrawDuration = 0.45f;

    [Header("Positions")]
    [SerializeField] private Vector2 offscreenRightPosition = new Vector2(1200f, 0f);
    [SerializeField] private Vector2 centerPosition = Vector2.zero;
    [SerializeField] private Vector2 leftPosition = new Vector2(-400f, 0f);
    [SerializeField] private float leftRotation = -20f;
    [SerializeField] private Vector2 cardExitOffset = new Vector2(0f, 120f);
    [SerializeField] private Vector2 drawnCardCenterOffset = new Vector2(400f, 0f);
    [SerializeField] private float hiddenCardY = -20f;
    [SerializeField] private Vector3 drawnCardScale = new Vector3(1.25f, 1.25f, 1f);
    [SerializeField] private float gridSpacingX = 280f;
    [SerializeField] private float gridRowYOffset = 150f;
    [SerializeField] private Vector3 gridCardScale = Vector3.one;

    private int lastDrawnIndex = -1;
    private int activeCount;
    private float[] sneakPeekYPositions;
    private GachaReward[] cachedRewards;
    private int[] displayedTiers;

    private void Awake()
    {
        BindCardChildren();
        if (specialBoosterCover != null)
        {
            if (specialBoosterImage == null || specialCharacterImage == null)
            {
                Debug.LogError("Assign the Booster-Special Image and Character Image references.", specialBoosterCover);
            }
            else
            {
                specialBoosterOriginalColor = specialBoosterImage.color;
                specialCharacterOriginalSprite = specialCharacterImage.sprite;
            }
        }

        InitializePeekPositions();
    }

    private void BindCardChildren()
    {
        List<RectTransform> discoveredTransforms = new List<RectTransform>();
        List<Image> discoveredImages = new List<Image>();

        for (int i = 0; i < transform.childCount; i++)
        {
            Transform child = transform.GetChild(i);
            if (!child.name.StartsWith("Card"))
            {
                continue;
            }

            RectTransform cardTransform = child.GetComponent<RectTransform>();
            Image cardImage = child.GetComponentInChildren<Image>(true);
            if (cardTransform == null || cardImage == null)
            {
                Debug.LogWarning($"Booster card '{child.name}' needs a RectTransform and a child Image.", child);
                continue;
            }

            discoveredTransforms.Add(cardTransform);
            discoveredImages.Add(cardImage);
        }

        if (discoveredTransforms.Count > 0)
        {
            discoveredTransforms.Reverse();
            discoveredImages.Reverse();
            cardTransforms = discoveredTransforms.ToArray();
            cardImages = discoveredImages.ToArray();
        }
    }

    private void InitializePeekPositions()
    {
        if (sneakPeekYPositions == null && cardTransforms != null)
        {
            sneakPeekYPositions = new float[cardTransforms.Length];
            for (int i = 0; i < cardTransforms.Length; i++)
            {
                sneakPeekYPositions[i] = i * 5f;
            }
        }
    }

    public void SetupPulls(GachaReward[] rewards)
    {
        SetupPulls(rewards, null, false);
    }

    public void SetupPulls(GachaReward[] rewards, DailyFeaturedGacha featured)
    {
        SetupPulls(rewards, featured, featured != null);
    }

    public void SetupPulls(
        GachaReward[] rewards, DailyFeaturedGacha featured, bool specialSupportCardBanner)
    {
        BindCardChildren();
        InitializePeekPositions();
        bool useSpecialBooster = specialSupportCardBanner || featured != null;
        activeBoosterCover = useSpecialBooster && specialBoosterCover != null
            ? specialBoosterCover
            : boosterCover;
        if (useSpecialBooster)
        {
            if (specialBoosterCover == null || featured == null)
            {
                Debug.LogError("The special support-card banner is missing its cover or featured details.", this);
            }
            else
            {
                ConfigureSpecialBooster(featured);
            }
        }
        else
        {
            ResetSpecialBooster();
        }

        activeCount = Mathf.Min(rewards.Length, cardTransforms.Length);
        lastDrawnIndex = -1;
        cachedRewards = rewards;
        displayedTiers = new int[cardTransforms.Length];

        for (int i = 0; i < cardTransforms.Length; i++)
        {
            if (i < activeCount)
            {
                cardTransforms[i].SetParent(boosterRoot, false);
                GachaReward reward = rewards[i];
                int actualTier = reward.Tier;
                int displayedTier = actualTier;
                bool isLastCard = (i == activeCount - 1);

                if (actualTier == Tiers.SuperRare)
                {
                    // 30% chance displayed as R, unless it is the last card (which is guaranteed SR+)
                    if (!isLastCard && Random.value < 0.30f)
                    {
                        displayedTier = Tiers.Rare;
                    }
                }
                else if (actualTier == Tiers.SSR)
                {
                    if (isLastCard)
                    {
                        // The last card cannot be displayed as R; it may only be disguised as SR
                        if (Random.value < 0.30f)
                        {
                            displayedTier = Tiers.SuperRare;
                        }
                    }
                    else
                    {
                        // 30% chance displayed as either R or SR (50% chance each)
                        if (Random.value < 0.30f)
                        {
                            displayedTier = Random.value < 0.50f ? Tiers.Rare : Tiers.SuperRare;
                        }
                    }
                }

                displayedTiers[i] = displayedTier;

                Sprite cardSprite = GetCardSprite(displayedTier, reward);
                cardImages[i].sprite = cardSprite;
                cardImages[i].preserveAspect = true;
                RightClickValuePopup.BindReward(cardTransforms[i].gameObject, reward, cardSprite);
                Vector3 localPosition = cardTransforms[i].localPosition;
                cardTransforms[i].localPosition = new Vector3(localPosition.x, -10f, localPosition.z);
                cardTransforms[i].localScale = Vector3.one;
                cardTransforms[i].gameObject.SetActive(true);
            }
            else
            {
                cardTransforms[i].gameObject.SetActive(false);
            }
        }

        boosterCover.gameObject.SetActive(activeBoosterCover == boosterCover);
        if (specialBoosterCover != null)
        {
            specialBoosterCover.gameObject.SetActive(activeBoosterCover == specialBoosterCover);
        }
        activeBoosterCover.SetAsLastSibling();
        boosterRoot.anchoredPosition = offscreenRightPosition;
        gameObject.SetActive(true);
    }

    private void ConfigureSpecialBooster(DailyFeaturedGacha featured)
    {
        ResetSpecialBooster();

        if (specialBoosterImage == null || specialCharacterImage == null)
        {
            Debug.LogError("Booster-Special image references are not configured.", this);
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

        specialBoosterImage.enabled = true;
        specialCharacterImage.gameObject.SetActive(true);
        specialCharacterImage.enabled = true;
        specialCharacterImage.sprite = characterSprite;
        specialCharacterImage.color = Color.white;
        specialCharacterImage.preserveAspect = true;

        if (string.IsNullOrWhiteSpace(featured.character_color)
            || !ColorUtility.TryParseHtmlString("#" + featured.character_color, out Color characterColor))
        {
            Debug.LogError($"The featured banner has an invalid character color for {featured.character_id}.", this);
            return;
        }

        specialBoosterImage.color = characterColor;
    }

    private void ResetSpecialBooster()
    {
        if (specialBoosterImage != null)
        {
            specialBoosterImage.color = specialBoosterOriginalColor;
        }
        if (specialCharacterImage != null)
        {
            specialCharacterImage.sprite = specialCharacterOriginalSprite;
        }
    }

    public IEnumerator PlayIntroRoutine(int cardCount)
    {
        activeCount = Mathf.Min(cardCount, cardTransforms.Length);

        // Phase 1: Slide into scene
        Vector2 startPos = offscreenRightPosition;
        for (float elapsed = 0f; elapsed < slideInDuration; elapsed += Time.deltaTime)
        {
            float t = EaseOutQuad(elapsed / slideInDuration);
            boosterRoot.anchoredPosition = Vector2.Lerp(startPos, centerPosition, t);
            yield return null;
        }
        boosterRoot.anchoredPosition = centerPosition;

        yield return new WaitForSeconds(0.1f);

        // Phase 2: Sneak peek pull out
        for (float elapsed = 0f; elapsed < sneakPeekDuration; elapsed += Time.deltaTime)
        {
            float t = EaseInOutQuad(elapsed / sneakPeekDuration);
            for (int i = 0; i < activeCount; i++)
            {
                float targetY = i * 5f;
                Vector3 hiddenPosition = cardTransforms[i].localPosition;
                cardTransforms[i].localPosition = new Vector3(hiddenPosition.x,
                    Mathf.Lerp(-10f, targetY, t), hiddenPosition.z);
            }
            yield return null;
        }

        for (int i = 0; i < activeCount; i++)
        {
            float targetY = i * 5f;
            Vector3 localPosition = cardTransforms[i].localPosition;
            cardTransforms[i].localPosition = new Vector3(localPosition.x, targetY, localPosition.z);
        }

        // Hold peek
        yield return new WaitForSeconds(sneakPeekHoldDuration);

        // Sneak peek return into booster
        for (float elapsed = 0f; elapsed < sneakPeekReturnDuration; elapsed += Time.deltaTime)
        {
            float t = EaseInOutQuad(elapsed / sneakPeekReturnDuration);
            for (int i = 0; i < activeCount; i++)
            {
                float startY = i * 5f;
                Vector3 hiddenPosition = cardTransforms[i].localPosition;
                cardTransforms[i].localPosition = new Vector3(hiddenPosition.x,
                    Mathf.Lerp(startY, -10f, t), hiddenPosition.z);
            }
            yield return null;
        }

        for (int i = 0; i < activeCount; i++)
        {
            Vector3 localPosition = cardTransforms[i].localPosition;
            cardTransforms[i].localPosition = new Vector3(localPosition.x, -10f, localPosition.z);
        }

        yield return new WaitForSeconds(0.1f);

        // Phase 3: Slide booster to left
        Vector2 fromPos = centerPosition;
        for (float elapsed = 0f; elapsed < slideLeftDuration; elapsed += Time.deltaTime)
        {
            float t = EaseInOutQuad(elapsed / slideLeftDuration);
            boosterRoot.anchoredPosition = Vector2.Lerp(fromPos, leftPosition, t);
            boosterRoot.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(0f, leftRotation, t));
            yield return null;
        }
        boosterRoot.anchoredPosition = leftPosition;
        boosterRoot.localRotation = Quaternion.Euler(0f, 0f, leftRotation);

        yield return new WaitForSeconds(0.1f);
    }

    public IEnumerator DrawCardRoutine(int cardIndex)
    {
        if (cardIndex < 0 || cardIndex >= cardTransforms.Length)
        {
            yield break;
        }

        // Hide previous card if one was shown
        if (lastDrawnIndex >= 0 && lastDrawnIndex < cardTransforms.Length && lastDrawnIndex != cardIndex)
        {
            cardTransforms[lastDrawnIndex].gameObject.SetActive(false);
        }

        RectTransform card = cardTransforms[cardIndex];
        card.gameObject.SetActive(true);
        activeBoosterCover.SetAsLastSibling();

        GachaReward reward = (cachedRewards != null && cardIndex < cachedRewards.Length) ? cachedRewards[cardIndex] : null;
        int startTier = (displayedTiers != null && cardIndex < displayedTiers.Length) ? displayedTiers[cardIndex] : (reward?.Tier ?? Tiers.Rare);
        int targetTier = reward != null ? reward.Tier : startTier;

        Vector3 localPosition = card.localPosition;
        Vector2 startPos = new Vector2(localPosition.x, -10f);
        float exitDistance = card.rect.height + 10f;
        Vector2 exitPos = new Vector2(localPosition.x, startPos.y + exitDistance);

        // If the card was disguised as a lower rarity, reveal upgrade before drawing fully out
        if (startTier < targetTier)
        {
            float peekY = 30f;
            Vector2 peekPos = new Vector2(localPosition.x, peekY);

            // Come out a little (like in pre-reveal)
            float peekDuration = 0.25f;
            for (float elapsed = 0f; elapsed < peekDuration; elapsed += Time.deltaTime)
            {
                float t = EaseOutQuad(elapsed / peekDuration);
                Vector2 pos = Vector2.Lerp(startPos, peekPos, t);
                card.localPosition = new Vector3(pos.x, pos.y, localPosition.z);
                yield return null;
            }
            card.localPosition = new Vector3(peekPos.x, peekPos.y, localPosition.z);

            yield return new WaitForSeconds(0.15f);

            // Handle transition:
            // If R -> SSR: transition R -> SR -> SSR
            // Otherwise single upgrade: R -> SR or SR -> SSR
            if (startTier == Tiers.Rare && targetTier == Tiers.SSR)
            {
                // R -> SR
                cardImages[cardIndex].sprite = GetCardSprite(Tiers.SuperRare, reward);
                RightClickValuePopup.UpdateImage(cardTransforms[cardIndex].gameObject, cardImages[cardIndex].sprite);
                yield return new WaitForSeconds(0.25f);

                // SR -> SSR
                cardImages[cardIndex].sprite = GetCardSprite(Tiers.SSR, reward);
                RightClickValuePopup.UpdateImage(cardTransforms[cardIndex].gameObject, cardImages[cardIndex].sprite);
                yield return new WaitForSeconds(0.25f);
            }
            else
            {
                cardImages[cardIndex].sprite = GetCardSprite(targetTier, reward);
                RightClickValuePopup.UpdateImage(cardTransforms[cardIndex].gameObject, cardImages[cardIndex].sprite);
                yield return new WaitForSeconds(0.25f);
            }

            displayedTiers[cardIndex] = targetTier;

            // Continue pulling out of the booster to exitPos
            float remainDuration = cardExitDuration * 0.75f;
            for (float elapsed = 0f; elapsed < remainDuration; elapsed += Time.deltaTime)
            {
                float t = EaseOutQuad(elapsed / remainDuration);
                Vector2 pos = Vector2.Lerp(peekPos, exitPos, t);
                card.localPosition = new Vector3(pos.x, pos.y, localPosition.z);
                yield return null;
            }
        }
        else
        {
            for (float elapsed = 0f; elapsed < cardExitDuration; elapsed += Time.deltaTime)
            {
                float t = elapsed / cardExitDuration;
                float ease = EaseOutQuad(t);
                Vector2 position = Vector2.Lerp(startPos, exitPos, ease);
                card.localPosition = new Vector3(position.x, position.y, localPosition.z);

                yield return null;
            }
        }

        card.localPosition = new Vector3(exitPos.x, exitPos.y, localPosition.z);
        Transform revealParent = boosterRoot.parent;
        card.SetParent(revealParent, true);
        card.localRotation = Quaternion.identity;
        Vector3 detachedPosition = card.localPosition;
        Vector2 centerTarget = Vector2.zero;

        for (float elapsed = 0f; elapsed < cardDrawDuration; elapsed += Time.deltaTime)
        {
            float t = elapsed / cardDrawDuration;
            float ease = EaseOutQuad(t);
            float overshoot = 1f + 0.15f * Mathf.Sin(t * Mathf.PI);

            Vector2 position = Vector2.Lerp(new Vector2(detachedPosition.x, detachedPosition.y), centerTarget, ease);
            card.localPosition = new Vector3(position.x, position.y, detachedPosition.z);
            card.localRotation = Quaternion.identity;
            card.localScale = Vector3.Lerp(Vector3.one, drawnCardScale, ease) * overshoot;

            yield return null;
        }

        card.localPosition = new Vector3(centerTarget.x, centerTarget.y, 0f);
        card.localRotation = Quaternion.identity;
        card.localScale = drawnCardScale;
        lastDrawnIndex = cardIndex;
    }

    public void ShowCardAtCenter(int cardIndex)
    {
        if (cardIndex < 0 || cardIndex >= cardTransforms.Length)
        {
            return;
        }

        for (int i = 0; i < cardTransforms.Length; i++)
        {
            if (i == cardIndex)
            {
                if (cachedRewards != null && i < cachedRewards.Length)
                {
                    cardImages[i].sprite = GetCardSprite(cachedRewards[i].Tier, cachedRewards[i]);
                    RightClickValuePopup.UpdateImage(cardTransforms[i].gameObject, cardImages[i].sprite);
                }
                cardTransforms[i].SetParent(boosterRoot.parent, false);
                cardTransforms[i].gameObject.SetActive(true);
                cardTransforms[i].SetAsLastSibling();
                cardTransforms[i].anchoredPosition = Vector2.zero;
                cardTransforms[i].localRotation = Quaternion.identity;
                cardTransforms[i].localScale = drawnCardScale;
            }
            else
            {
                cardTransforms[i].gameObject.SetActive(false);
            }
        }

        lastDrawnIndex = cardIndex;
    }

    public void ShowSummaryGrid()
    {
        StopAllCoroutines();

        activeBoosterCover.gameObject.SetActive(false);
        boosterRoot.anchoredPosition = offscreenRightPosition;
        boosterRoot.localRotation = Quaternion.identity;

        int cols = Mathf.Max(1, Mathf.CeilToInt(activeCount / 2f));

        for (int i = 0; i < cardTransforms.Length; i++)
        {
            if (i < activeCount)
            {
                if (cachedRewards != null && i < cachedRewards.Length)
                {
                    cardImages[i].sprite = GetCardSprite(cachedRewards[i].Tier, cachedRewards[i]);
                    RightClickValuePopup.UpdateImage(cardTransforms[i].gameObject, cardImages[i].sprite);
                }

                cardTransforms[i].SetParent(boosterRoot.parent, false);
                cardTransforms[i].gameObject.SetActive(true);

                int row = i / cols;
                int col = i % cols;
                int countInThisRow = (row == 0) ? Mathf.Min(cols, activeCount) : (activeCount - cols);
                float startX = -((countInThisRow - 1) * gridSpacingX) / 2f;
                float posX = startX + col * gridSpacingX;
                float posY = (activeCount <= cols) ? 0f : (row == 0 ? gridRowYOffset : -gridRowYOffset);

                cardTransforms[i].anchoredPosition = new Vector2(posX, posY);
                cardTransforms[i].localRotation = Quaternion.identity;
                cardTransforms[i].localScale = gridCardScale;
            }
            else
            {
                cardTransforms[i].gameObject.SetActive(false);
            }
        }
    }

    public void ResetAndHide()
    {
        StopAllCoroutines();

        for (int i = 0; i < cardTransforms.Length; i++)
        {
            cardTransforms[i].SetParent(boosterRoot, false);
            Vector3 localPosition = cardTransforms[i].localPosition;
            cardTransforms[i].localPosition = new Vector3(localPosition.x, -10f, localPosition.z);
            cardTransforms[i].localRotation = Quaternion.identity;
            cardTransforms[i].localScale = Vector3.one;
            cardTransforms[i].gameObject.SetActive(false);
        }

        ResetSpecialBooster();
        activeBoosterCover = boosterCover;
        boosterCover.gameObject.SetActive(true);
        boosterCover.SetAsLastSibling();
        if (specialBoosterCover != null)
        {
            specialBoosterCover.gameObject.SetActive(false);
        }
        boosterRoot.anchoredPosition = offscreenRightPosition;
        boosterRoot.localRotation = Quaternion.identity;
        lastDrawnIndex = -1;
        cachedRewards = null;
        displayedTiers = null;
        gameObject.SetActive(false);
    }

    private Sprite GetCardSprite(int tier, GachaReward reward)
    {
        if (reward != null && tier == reward.Tier && !string.IsNullOrEmpty(reward.id))
        {
            Sprite cardSprite = Resources.Load<Sprite>($"Images/Cards/{reward.id}");
            if (cardSprite != null)
            {
                return cardSprite;
            }
        }

        string spriteName = tier switch
        {
            Tiers.Rare => "common",
            Tiers.SuperRare => "rare",
            Tiers.SSR => "super-rare",
            _ => "common"
        };
        return Resources.Load<Sprite>($"Images/Cards/{spriteName}");
    }

    private static float EaseOutQuad(float t)
    {
        return 1f - (1f - t) * (1f - t);
    }

    private static float EaseInOutQuad(float t)
    {
        return t < 0.5f ? 2f * t * t : 1f - Mathf.Pow(-2f * t + 2f, 2f) / 2f;
    }
}

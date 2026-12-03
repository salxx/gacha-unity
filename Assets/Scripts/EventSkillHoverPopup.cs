using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public sealed class EventSkillHoverPopup : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    private static EventSkillHoverPopup activeHover;

    private EventSkillHoverPopup popupOwner;
    private Transform popupParent;
    private SkillDefinitionData[] skills;
    private GameObject popup;
    private Coroutine closeRoutine;
    private bool pointerInsideTrigger;
    private bool pointerInsidePopup;

    public void Initialize(Transform parent, SkillDefinitionData[] skillDetails)
    {
        popupParent = parent;
        skills = skillDetails ?? Array.Empty<SkillDefinitionData>();
    }

    private void InitializePopupRelay(EventSkillHoverPopup owner)
    {
        popupOwner = owner;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (popupOwner != null)
        {
            popupOwner.SetPointerInsidePopup(true);
            return;
        }

        pointerInsideTrigger = true;
        CancelClose();
        if (popup == null)
        {
            ShowPopup();
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (popupOwner != null)
        {
            popupOwner.SetPointerInsidePopup(false);
            return;
        }

        pointerInsideTrigger = false;
        ScheduleClose();
    }

    private void OnDisable()
    {
        if (popupOwner == null)
        {
            ClosePopup();
        }
    }

    private void ShowPopup()
    {
        if (popupParent == null || skills.Length == 0)
        {
            return;
        }

        if (activeHover != null && activeHover != this)
        {
            activeHover.ClosePopup();
        }
        activeHover = this;

        Image background = CreateImage(popupParent, "EventSkillHoverPopup",
            new Color(0.98f, 0.98f, 0.94f, 1f));
        popup = background.gameObject;
        Button shield = popup.AddComponent<Button>();
        shield.targetGraphic = background;
        shield.interactable = false;
        shield.navigation = new Navigation { mode = Navigation.Mode.None };

        RectTransform popupRect = background.rectTransform;
        popupRect.sizeDelta = new Vector2(310f, 48f + skills.Length * 100f);
        PositionPopup(popupRect);

        VerticalLayoutGroup layout = popup.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(8, 8, 6, 8);
        layout.spacing = 4f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = popup.gameObject.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.Unconstrained;

        TMP_Text title = CreateText(popup.transform, "Title", 18f);
        title.text = "Skills from this event";
        title.alignment = TextAlignmentOptions.Center;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 28f;

        foreach (SkillDefinitionData skill in skills)
        {
            if (skill == null)
            {
                continue;
            }

            bool hasReadOnlyTemplate = skill.id != null
                && (skill.id.EndsWith("a", StringComparison.OrdinalIgnoreCase)
                    || skill.id.EndsWith("b", StringComparison.OrdinalIgnoreCase));
            GameObject skillItem = hasReadOnlyTemplate
                ? SkillShopController.CreateReadOnlySkillItem(popup.transform, skill, false)
                : null;
            if (skillItem == null)
            {
                TMP_Text fallback = CreateText(popup.transform, $"Skill_{skill.id}", 15f);
                fallback.text = $"<b>{skill.name}</b>\n{skill.description}";
                fallback.enableAutoSizing = true;
                fallback.fontSizeMin = 11f;
                fallback.fontSizeMax = 15f;
                LayoutElement fallbackLayout = fallback.gameObject.AddComponent<LayoutElement>();
                fallbackLayout.preferredHeight = 70f;
            }
        }

        EventSkillHoverPopup relay = popup.AddComponent<EventSkillHoverPopup>();
        relay.InitializePopupRelay(this);
        popup.transform.SetAsLastSibling();
    }

    private void PositionPopup(RectTransform popupRect)
    {
        RectTransform parentRect = popupParent as RectTransform;
        RectTransform triggerRect = transform as RectTransform;
        if (parentRect == null || triggerRect == null)
        {
            Debug.LogError("Cannot position the event skill popup without RectTransforms.", this);
            return;
        }

        Canvas canvas = popupParent.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? canvas.worldCamera
            : null;
        Vector3[] triggerCorners = new Vector3[4];
        triggerRect.GetWorldCorners(triggerCorners);
        Vector2 topRightScreen = RectTransformUtility.WorldToScreenPoint(camera, triggerCorners[2]);
        Vector2 topLeftScreen = RectTransformUtility.WorldToScreenPoint(camera, triggerCorners[1]);
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect, topRightScreen, camera, out Vector2 topRightLocal)
            || !RectTransformUtility.ScreenPointToLocalPointInRectangle(
                parentRect, topLeftScreen, camera, out Vector2 topLeftLocal))
        {
            Debug.LogError("Cannot convert event bounds to popup coordinates.", this);
            return;
        }

        popupRect.anchorMin = new Vector2(0.5f, 0.5f);
        popupRect.anchorMax = new Vector2(0.5f, 0.5f);
        popupRect.pivot = new Vector2(0f, 1f);
        Canvas.ForceUpdateCanvases();

        Rect parentBounds = parentRect.rect;
        float width = popupRect.rect.width;
        float height = popupRect.rect.height;
        float x = topRightLocal.x + 10f;
        if (x + width > parentBounds.xMax)
        {
            x = topLeftLocal.x - width - 10f;
        }
        x = Mathf.Clamp(x, parentBounds.xMin, parentBounds.xMax - width);
        float y = Mathf.Clamp(topRightLocal.y, parentBounds.yMin + height, parentBounds.yMax);
        popupRect.anchoredPosition = new Vector2(x, y);
    }

    private void SetPointerInsidePopup(bool inside)
    {
        pointerInsidePopup = inside;
        if (inside)
        {
            CancelClose();
        }
        else
        {
            ScheduleClose();
        }
    }

    private void ScheduleClose()
    {
        if (closeRoutine == null && isActiveAndEnabled)
        {
            closeRoutine = StartCoroutine(CloseAfterPointerLeaves());
        }
    }

    private IEnumerator CloseAfterPointerLeaves()
    {
        yield return new WaitForSecondsRealtime(0.15f);
        closeRoutine = null;
        if (!pointerInsideTrigger && !pointerInsidePopup)
        {
            ClosePopup();
        }
    }

    private void CancelClose()
    {
        if (closeRoutine != null)
        {
            StopCoroutine(closeRoutine);
            closeRoutine = null;
        }
    }

    private void ClosePopup()
    {
        CancelClose();
        pointerInsidePopup = false;
        if (popup != null)
        {
            GameObject previousPopup = popup;
            popup = null;
            Destroy(previousPopup);
        }
        if (activeHover == this)
        {
            activeHover = null;
        }
    }

    private static Image CreateImage(Transform parent, string name, Color color)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        imageObject.layer = parent.gameObject.layer;
        imageObject.transform.SetParent(parent, false);
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0f, 1f);
        return image;
    }

    private static TMP_Text CreateText(Transform parent, string name, float fontSize)
    {
        GameObject textObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(TextMeshProUGUI));
        textObject.layer = parent.gameObject.layer;
        textObject.transform.SetParent(parent, false);
        TMP_Text text = textObject.GetComponent<TMP_Text>();
        text.fontSize = fontSize;
        text.color = new Color(0.1f, 0.1f, 0.1f, 1f);
        text.raycastTarget = false;
        return text;
    }
}

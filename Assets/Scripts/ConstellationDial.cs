using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class ConstellationDial : MonoBehaviour,
    IBeginDragHandler, IDragHandler, IEndDragHandler,
    IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
{
    public int DialId { get; private set; }
    public int RotationState { get; private set; }
    public int SolvedRotation { get; private set; }
    public ConstellationRenderer constellationRenderer;
    public Image selectionGlow, frame;
    public Action<ConstellationDial> Changed;

    public Vector2 HomePosition { get; private set; }
    public Vector2 TargetPosition { get; private set; }
    public bool IsPlaced { get; private set; }

    bool inputEnabled, dragging, hovering, settling;
    float displayAngle, targetAngle;
    Vector3 homeScale;
    int homeSiblingIndex;
    Vector2 settleTarget, pointerOffset;
    RectTransform rect, parentRect;
    Image glass;
    Button rootButton;
    Shadow dragShadow;
    PuzzleManager manager;

    public void Configure(int id, DialSection section, Vector2[] positions, int[][] edges, Sprite star)
    {
        DialId = id;
        SolvedRotation = section.solvedRotation;
        rect = transform as RectTransform;
        parentRect = rect != null ? rect.parent as RectTransform : null;
        rootButton = GetComponent<Button>();
        dragShadow = GetComponent<Shadow>();
        if (dragShadow == null)
            dragShadow = gameObject.AddComponent<Shadow>();
        dragShadow.enabled = false;
        dragShadow.effectColor = new Color(.015f, .01f, .005f, .72f);
        dragShadow.effectDistance = new Vector2(0f, -7f);
        glass = transform.Find("Glass")?.GetComponent<Image>();
        homeScale = rect != null ? rect.localScale : transform.localScale;
        HomePosition = rect != null ? rect.anchoredPosition : Vector2.zero;
        homeSiblingIndex = transform.GetSiblingIndex();
        constellationRenderer.Build(positions, edges, star);
        SetState(section.scrambledRotation, true);
    }

    public void ConfigurePlacement(PuzzleManager owner, Vector2 targetPosition, Vector2 graphScale)
    {
        manager = owner;
        TargetPosition = targetPosition;
        if (constellationRenderer != null)
            constellationRenderer.geometryScale = graphScale;
    }

    public void SetInputEnabled(bool value)
    {
        inputEnabled = value && !IsPlaced;
        if (rootButton != null)
            rootButton.interactable = inputEnabled;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (!IsPlaced)
        {
            hovering = true;
            SetVisualState(0f, inputEnabled);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        if (!dragging)
        {
            hovering = false;
            SetVisualState(0f, inputEnabled);
        }
    }

    public void OnBeginDrag(PointerEventData eventData)
    {
        if (!CanMove(eventData) || !TryGetPointerAnchorPosition(eventData, out Vector2 pointerPosition))
            return;

        dragging = true;
        settling = false;
        hovering = true;
        SetVisualState(0f, true);
        pointerOffset = rect.anchoredPosition - pointerPosition;
        dragShadow.enabled = true;
        transform.SetAsLastSibling();
        manager?.SetDragHint(true);
    }

    public void OnDrag(PointerEventData eventData)
    {
        if (!dragging || !TryGetPointerAnchorPosition(eventData, out Vector2 pointerPosition))
            return;

        rect.anchoredPosition = pointerPosition + pointerOffset;
    }

    public void OnEndDrag(PointerEventData eventData)
    {
        if (!dragging)
            return;

        dragging = false;
        dragShadow.enabled = false;
        manager?.SetDragHint(false);
        if (manager == null || !manager.TryPlace(this))
            ReturnToHome();
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (!inputEnabled || IsPlaced)
            return;

        if (eventData.button == PointerEventData.InputButton.Right)
            Step(-1);
    }

    public void Step(int direction)
    {
        if (!inputEnabled || IsPlaced)
            return;

        SetState((RotationState + direction + 8) % 8, false);
        Changed?.Invoke(this);
    }

    public void SetState(int value, bool instant)
    {
        RotationState = (value % 8 + 8) % 8;
        targetAngle = -RotationState * 45f;
        if (instant)
        {
            displayAngle = targetAngle;
            if (constellationRenderer != null)
                constellationRenderer.transform.localEulerAngles = new Vector3(0, 0, displayAngle);
        }
    }

    public void LockAtTarget()
    {
        IsPlaced = true;
        inputEnabled = false;
        dragging = false;
        hovering = false;
        if (dragShadow != null)
            dragShadow.enabled = false;
        settling = true;
        settleTarget = TargetPosition;
        if (rootButton != null)
            rootButton.interactable = false;
        if (frame != null)
            frame.enabled = false;
        if (glass != null)
            glass.enabled = false;
        if (selectionGlow != null)
        {
            selectionGlow.enabled = true;
            selectionGlow.color = new Color(1f, .7f, .26f, .42f);
        }
    }

    public void ReturnToHome()
    {
        dragging = false;
        hovering = false;
        settling = true;
        settleTarget = HomePosition;
        if (constellationRenderer != null)
            constellationRenderer.SetTint(new Color(1f, .38f, .22f, 1f));
        if (!Application.isPlaying)
            FinishSettle();
    }

    public void ResetPlacement()
    {
        IsPlaced = false;
        dragging = false;
        hovering = false;
        settling = false;
        inputEnabled = false;
        if (dragShadow != null)
            dragShadow.enabled = false;
        if (rect != null)
        {
            rect.anchoredPosition = HomePosition;
            rect.localScale = homeScale;
        }
        transform.SetSiblingIndex(Mathf.Clamp(homeSiblingIndex, 0, transform.parent.childCount - 1));
        if (rootButton != null)
        {
            rootButton.enabled = true;
            rootButton.interactable = false;
        }
        if (frame != null)
            frame.enabled = true;
        if (glass != null)
            glass.enabled = true;
        if (selectionGlow != null)
            selectionGlow.enabled = true;
    }

    public void SetVisualState(float alignment, bool unlocked)
    {
        if (IsPlaced)
        {
            if (constellationRenderer != null)
                constellationRenderer.SetTint(new Color(1f, .87f, .55f, 1f));
            if (selectionGlow != null)
                selectionGlow.color = new Color(1f, .68f, .2f, .34f);
            return;
        }

        if (selectionGlow != null)
        {
            if (dragging)
                selectionGlow.color = new Color(1f, .65f, .24f, .72f);
            else if (hovering)
                selectionGlow.color = new Color(1f, .73f, .34f, .5f);
            else
                selectionGlow.color = unlocked ? new Color(.95f, .62f, .22f, .14f) : new Color(.08f, .22f, .3f, .08f);
        }

        if (frame != null)
            frame.color = !unlocked ? new Color(.72f, .67f, .55f, 1f) :
                hovering || dragging ? new Color(1f, .9f, .63f, 1f) : new Color(.84f, .7f, .44f, 1f);

        if (constellationRenderer != null)
            constellationRenderer.SetTint(unlocked ? new Color(1f, .84f, .51f, 1f) : new Color(.47f, .49f, .49f, .92f));
    }

    void Update()
    {
        displayAngle = Mathf.LerpAngle(displayAngle, targetAngle, Time.unscaledDeltaTime * 12f);
        if (constellationRenderer != null)
            constellationRenderer.transform.localEulerAngles = new Vector3(0, 0, displayAngle);

        if (rect == null)
            return;

        Vector3 scaleTarget = homeScale * (dragging ? 1.12f : hovering && inputEnabled ? 1.045f : 1f);
        rect.localScale = Vector3.Lerp(rect.localScale, scaleTarget, Time.unscaledDeltaTime * 15f);
        if (settling && !dragging)
        {
            rect.anchoredPosition = Vector2.Lerp(rect.anchoredPosition, settleTarget, Time.unscaledDeltaTime * 15f);
            if (Vector2.Distance(rect.anchoredPosition, settleTarget) < .5f)
                FinishSettle();
        }
    }

    bool CanMove(PointerEventData eventData)
    {
        return inputEnabled && !IsPlaced && eventData.button == PointerEventData.InputButton.Left && rect != null && parentRect != null;
    }

    bool TryGetPointerAnchorPosition(PointerEventData eventData, out Vector2 anchorPosition)
    {
        anchorPosition = Vector2.zero;
        if (rect == null || parentRect == null)
            return false;

        Camera eventCamera = eventData.pressEventCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRect, eventData.position, eventCamera, out Vector2 localPosition))
            return false;

        Vector2 anchor = new Vector2(Mathf.Lerp(rect.anchorMin.x, rect.anchorMax.x, rect.pivot.x),
            Mathf.Lerp(rect.anchorMin.y, rect.anchorMax.y, rect.pivot.y));
        Vector2 anchorReference = parentRect.rect.min + Vector2.Scale(parentRect.rect.size, anchor);
        anchorPosition = localPosition - anchorReference;
        return true;
    }

    void FinishSettle()
    {
        if (rect != null)
        {
            rect.anchoredPosition = settleTarget;
            rect.localScale = homeScale;
        }
        settling = false;
        if (!IsPlaced)
        {
            transform.SetSiblingIndex(Mathf.Clamp(homeSiblingIndex, 0, transform.parent.childCount - 1));
            SetVisualState(0f, inputEnabled);
        }
    }
}

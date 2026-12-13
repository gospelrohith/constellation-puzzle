using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;

public class PuzzleManager : MonoBehaviour
{
    public PuzzleDefinition puzzle;
    public ConstellationDial[] dials;
    public TargetConstellationRenderer targetMap;
    public Sprite starSprite;
    public Sprite secondScrollSprite;
    public Sprite undoArrowSprite;
    public Sprite redoArrowSprite;
    public Image successVfx;
    public GameObject successPanel;
    public Text statusText, progressText, clueText, mapHintText;
    public InputField monthInput, dayInput, timeInput;
    public Button alignButton, resetButton;
    public float positionTolerance = 26f;
    public float rotationTolerance = 8f;

    bool unlocked, solved;
    PuzzleValidator validator;
    Vector2[][] localPositions;
    Vector2[] pieceCenters;
    bool[] placedPieces;
    Coroutine completionSequence;
    RectTransform firstScrollRect, countdownRect, secondScrollRect, readButtonRect;
    Image firstScrollImage, countdownImage, secondScrollImage, readButtonImage;
    TMP_Text firstClueTMP, countdownTMP, secondTitleTMP, secondStatusTMP, secondProgressTMP, readButtonTMP;
    Button readButton;
    Button undoButton, redoButton;
    TMP_Text undoLabel, redoLabel;
    readonly List<DialSnapshot[]> undoHistory = new List<DialSnapshot[]>();
    readonly List<DialSnapshot[]> redoHistory = new List<DialSnapshot[]>();
    readonly Dictionary<Button, HistoryButtonVisualState> historyButtonVisuals = new Dictionary<Button, HistoryButtonVisualState>();
    bool readRequested;
    bool restoringHistory;

    struct DialSnapshot
    {
        public int rotation;
        public bool placed;
    }

    sealed class HistoryButtonVisualState
    {
        public RectTransform content;
        public TMP_Text label;
        public Color labelColor;
        public bool hovering;
        public bool pressed;
    }

    void Start()
    {
        if (alignButton != null)
            alignButton.onClick.AddListener(CheckCoordinates);
        if (resetButton != null)
            resetButton.onClick.AddListener(ResetPuzzle);
        if (clueText != null)
            clueText.text = "The celestial gate awakens at 21:30 on the eighth night of October.";
        ConfigurePuzzle();
        ResetPuzzle();
        BuildNarrativeUI();
        StartCoroutine(NarrativeSequence());
    }

    void ConfigurePuzzle()
    {
        int dialCount = dials.Length;
        localPositions = new Vector2[dialCount][];
        pieceCenters = new Vector2[dialCount];
        placedPieces = new bool[dialCount];

        for (int i = 0; i < dialCount; i++)
        {
            ConstellationNode[] group = System.Array.FindAll(puzzle.nodes, node => node.ownerDial == i);
            Vector2 center = Vector2.zero;
            foreach (ConstellationNode node in group)
                center += node.targetPosition;
            center /= Mathf.Max(1, group.Length);
            pieceCenters[i] = center;
        }

        Sprite guideSprite = dials.Length > 0 && dials[0].selectionGlow != null ? dials[0].selectionGlow.sprite : null;
        targetMap.Configure(puzzle, starSprite, pieceCenters, guideSprite);

        for (int i = 0; i < dialCount; i++)
        {
            ConstellationNode[] group = System.Array.FindAll(puzzle.nodes, node => node.ownerDial == i);
            float angle = puzzle.dials[i].solvedRotation * 45f * Mathf.Deg2Rad;
            localPositions[i] = new Vector2[group.Length];
            for (int j = 0; j < group.Length; j++)
                localPositions[i][j] = Rotate(group[j].targetPosition - pieceCenters[i], angle);

            List<int[]> localEdges = new List<int[]>();
            foreach (ConstellationEdge edge in puzzle.edges)
            {
                int a = System.Array.FindIndex(group, node => node.id == edge.nodeA);
                int b = System.Array.FindIndex(group, node => node.id == edge.nodeB);
                if (a >= 0 && b >= 0)
                    localEdges.Add(new[] { a, b });
            }

            ConstellationDial dial = dials[i];
            Vector2 targetPosition = targetMap.GetPieceAnchoredPosition((RectTransform)dial.transform, pieceCenters[i]);
            Vector2 pieceScale = targetMap.GetPieceGeometryScale(dial.constellationRenderer.GetComponent<RectTransform>(), dial.transform);
            dial.ConfigurePlacement(this, targetPosition, pieceScale);
            dial.Configure(i, puzzle.dials[i], localPositions[i], localEdges.ToArray(), starSprite);
            dial.Changed = OnDialChanged;
        }

        validator = new PuzzleValidator(puzzle, dials, localPositions);
    }

    static Vector2 Rotate(Vector2 value, float angle)
    {
        float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
        return new Vector2(value.x * cosine - value.y * sine, value.x * sine + value.y * cosine);
    }

    void CheckCoordinates()
    {
        int month, day;
        bool valid = int.TryParse(monthInput.text, out month) && int.TryParse(dayInput.text, out day) &&
            month == puzzle.requiredMonth && day == puzzle.requiredDay && timeInput.text.Trim() == puzzle.requiredTime;
        if (!valid)
        {
            statusText.text = "THE GATE REMAINS DORMANT";
            statusText.color = new Color(1f, .55f, .36f);
            unlocked = false;
            SetInputs(false);
            targetMap.SetActive(false);
            if (mapHintText != null)
                mapHintText.text = "ENTER THE DATE TO REVEAL THE MAP";
            Refresh();
            return;
        }

        unlocked = true;
        statusText.text = "THE STAR MAP IS OPEN";
        statusText.color = new Color(.78f, .82f, .62f);
        SetInputs(true);
        targetMap.SetActive(true);
        if (mapHintText != null)
            mapHintText.text = "DRAG THE FRAGMENTS TO THEIR STAR RINGS  •  RIGHT-CLICK TO TURN";
        Refresh();
    }

    void SetInputs(bool active)
    {
        foreach (ConstellationDial dial in dials)
            dial.SetInputEnabled(active && !solved && !dial.IsPlaced);
    }

    public void SetDragHint(bool active)
    {
        if (targetMap != null)
            targetMap.SetDragHint(active);
    }

    public bool TryPlace(ConstellationDial dial)
    {
        if (!unlocked || solved || dial == null || dial.IsPlaced)
            return false;

        float positionError = Vector2.Distance(dial.GetComponent<RectTransform>().anchoredPosition, dial.TargetPosition);
        float rotationError = Mathf.Abs(Mathf.DeltaAngle(-dial.RotationState * 45f, -dial.SolvedRotation * 45f));
        if (positionError > positionTolerance || rotationError > rotationTolerance)
        {
            if (statusText != null)
            {
                statusText.text = positionError > positionTolerance ? "FOLLOW THE STAR RINGS" : "TURN THE FRAGMENT TO MATCH";
                statusText.color = new Color(1f, .68f, .42f);
            }
            return false;
        }

        placedPieces[dial.DialId] = true;
        dial.LockAtTarget();
        targetMap.SetGuidePlaced(dial.DialId, true);
        PushHistorySnapshot();
        Refresh();
        return true;
    }

    void OnDialChanged(ConstellationDial dial)
    {
        PushHistorySnapshot();
        Refresh();
    }

    void Refresh()
    {
        RefreshHistoryButtons();
        if (validator == null)
            return;

        PuzzleValidator.Result result = validator.Evaluate(unlocked, placedPieces);
        progressText.text = "FRAGMENTS  " + result.placedPieces + " / " + dials.Length;
        foreach (ConstellationDial dial in dials)
            dial.SetVisualState(dial.RotationState == dial.SolvedRotation ? 1f : 0f, unlocked);

        if (!unlocked || solved)
            return;

        if (result.placedPieces == dials.Length)
            statusText.text = "THE CONSTELLATION IS COMPLETE";
        else if (result.placedPieces > 0)
            statusText.text = "THE CONSTELLATION TAKES SHAPE";
        else
            statusText.text = "PLACE EACH FRAGMENT IN ITS STAR RING";

        if (result.solved)
        {
            if (Application.isPlaying)
                completionSequence = StartCoroutine(CompleteSequence());
            else
                CompleteImmediately();
        }
    }

    IEnumerator CompleteSequence()
    {
        solved = true;
        SetInputs(false);
        statusText.text = "CONSTELLATION REVEALED";
        statusText.color = new Color(1f, .86f, .49f);
        foreach (ConstellationDial dial in dials)
            dial.SetVisualState(1f, true);

        if (successPanel == null)
        {
            completionSequence = null;
            yield break;
        }

        RectTransform panelRect = successPanel.GetComponent<RectTransform>();
        Image scrollImage = successPanel.GetComponent<Image>();
        Transform messageTransform = successPanel.transform.Find("Success Text");
        Graphic messageGraphic = messageTransform != null ? messageTransform.GetComponent<Graphic>() : null;
        Color scrollColor = scrollImage != null ? scrollImage.color : Color.white;
        Color messageColor = messageGraphic != null ? messageGraphic.color : Color.white;

        successPanel.SetActive(true);
        if (panelRect != null)
            panelRect.localScale = new Vector3(.02f, 1f, 1f);
        if (scrollImage != null)
        {
            Color color = scrollColor;
            color.a = 0f;
            scrollImage.color = color;
        }
        if (messageGraphic != null)
        {
            Color color = messageColor;
            color.a = 0f;
            messageGraphic.color = color;
        }

        // Let the final constellation settle before the scroll appears.
        yield return new WaitForSecondsRealtime(.32f);

        float elapsed = 0f;
        const float unfurlDuration = .48f;
        while (elapsed < unfurlDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / unfurlDuration));
            if (panelRect != null)
                panelRect.localScale = new Vector3(Mathf.Lerp(.02f, 1f, t), 1f, 1f);
            if (scrollImage != null)
            {
                Color color = scrollColor;
                color.a = scrollColor.a * t;
                scrollImage.color = color;
            }
            yield return null;
        }

        elapsed = 0f;
        const float textFadeDuration = .24f;
        while (elapsed < textFadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / textFadeDuration);
            if (messageGraphic != null)
            {
                Color color = messageColor;
                color.a = messageColor.a * t;
                messageGraphic.color = color;
            }
            yield return null;
        }

        yield return new WaitForSecondsRealtime(.9f);

        elapsed = 0f;
        const float fadeDuration = .24f;
        while (elapsed < fadeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = 1f - Mathf.Clamp01(elapsed / fadeDuration);
            if (messageGraphic != null)
            {
                Color color = messageColor;
                color.a = messageColor.a * t;
                messageGraphic.color = color;
            }
            if (scrollImage != null)
            {
                Color color = scrollColor;
                color.a = scrollColor.a * t;
                scrollImage.color = color;
            }
            yield return null;
        }

        elapsed = 0f;
        const float closeDuration = .38f;
        while (elapsed < closeDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / closeDuration));
            if (panelRect != null)
                panelRect.localScale = new Vector3(Mathf.Lerp(.02f, 1f, t), 1f, 1f);
            yield return null;
        }

        if (panelRect != null)
            panelRect.localScale = Vector3.one;
        if (scrollImage != null)
            scrollImage.color = scrollColor;
        if (messageGraphic != null)
            messageGraphic.color = messageColor;
        successPanel.SetActive(false);
        completionSequence = null;
    }

    void BuildNarrativeUI()
    {
        if (clueText == null || monthInput == null)
            return;

        Canvas canvas = monthInput.GetComponentInParent<Canvas>();
        if (canvas == null)
            return;

        Transform canvasRoot = canvas.transform;
        Transform firstScroll = canvasRoot.Find("Parchment Clue");
        TMP_FontAsset narrativeFont = Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
        if (firstScroll == null || narrativeFont == null)
        {
            Debug.LogError("Narrative UI needs the existing Parchment Clue and TMP Essential font asset.");
            return;
        }

        firstScrollRect = firstScroll as RectTransform;
        firstScrollImage = firstScroll.GetComponent<Image>();
        clueText.enabled = false;
        firstClueTMP = CreateNarrativeText("First Scroll Text", firstScrollRect, narrativeFont,
            "The celestial gate awakens at 21:30 on the eighth night\nof October.", 18f,
            FontStyles.Italic, new Color(.24f, .15f, .08f, 1f),
            new Vector2(0f, 0f), new Vector2(390f, 120f));

        Image plaqueSource = resetButton != null ? resetButton.GetComponent<Image>() : null;
        BuildHistoryControls(canvasRoot, narrativeFont);
        countdownRect = CreateNarrativePanel("Narrative Countdown Plate", canvasRoot,
            new Vector2(-350f, -35f), new Vector2(150f, 64f),
            plaqueSource != null ? plaqueSource.sprite : null, false, out countdownImage);
        countdownTMP = CreateNarrativeText("Countdown Text", countdownRect, narrativeFont,
            "10:00", 27f, FontStyles.Bold, new Color(1f, .88f, .65f, 1f),
            Vector2.zero, new Vector2(132f, 48f));

        secondScrollRect = CreateNarrativePanel("Second Scroll - Crown Reveal", canvasRoot,
            new Vector2(660f, 65f), new Vector2(360f, 150f), secondScrollSprite,
            true, out secondScrollImage);
        secondTitleTMP = CreateNarrativeText("Crown Title", secondScrollRect, narrativeFont,
            "THE CELESTIAL CROWN", 15f, FontStyles.Bold, new Color(.30f, .17f, .08f, 1f),
            new Vector2(0f, 31f), new Vector2(322f, 24f));
        secondStatusTMP = CreateNarrativeText("Reveal Status", secondScrollRect, narrativeFont,
            "CONSTELLATION REVEALED", 13f, FontStyles.Bold, new Color(.34f, .21f, .11f, 1f),
            new Vector2(0f, 2f), new Vector2(322f, 22f));
        secondProgressTMP = CreateNarrativeText("Reveal Fragments", secondScrollRect, narrativeFont,
            "FRAGMENTS  0 / 6", 12f, FontStyles.Normal, new Color(.38f, .25f, .14f, 1f),
            new Vector2(0f, -25f), new Vector2(322f, 20f));

        readButtonRect = CreateNarrativePanel("Unlock Read Button", canvasRoot,
            new Vector2(660f, -47f), new Vector2(154f, 38f),
            plaqueSource != null ? plaqueSource.sprite : null, true, out readButtonImage);
        readButton = readButtonRect.gameObject.AddComponent<Button>();
        readButton.targetGraphic = readButtonImage;
        if (resetButton != null)
            readButton.colors = resetButton.colors;
        readButton.onClick.AddListener(OnNarrativeReadPressed);
        readButtonTMP = CreateNarrativeText("Unlock Read Label", readButtonRect, narrativeFont,
            "UNLOCK / READ", 12f, FontStyles.Bold, new Color(1f, .88f, .65f, 1f),
            Vector2.zero, new Vector2(138f, 30f));

        HideFloatingInfoText(canvasRoot);
        secondScrollRect.gameObject.SetActive(false);
        readButtonRect.gameObject.SetActive(false);
    }

    void BuildHistoryControls(Transform canvasRoot, TMP_FontAsset font)
    {
        undoButton = CreateHistoryButton("Undo Control", "UNDO", undoArrowSprite,
            canvasRoot, new Vector2(-393f, -88f), true, font);
        redoButton = CreateHistoryButton("Redo Control", "REDO", redoArrowSprite,
            canvasRoot, new Vector2(-307f, -88f), false, font);
        RefreshHistoryButtons();
    }

    Button CreateHistoryButton(string objectName, string labelText, Sprite iconSprite,
        Transform parent, Vector2 position, bool iconFirst, TMP_FontAsset font)
    {
        GameObject buttonObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer),
            typeof(Image), typeof(Button));
        RectTransform buttonRect = buttonObject.GetComponent<RectTransform>();
        buttonRect.SetParent(parent, false);
        buttonRect.anchorMin = buttonRect.anchorMax = new Vector2(.5f, .5f);
        buttonRect.pivot = new Vector2(.5f, .5f);
        buttonRect.anchoredPosition = position;
        buttonRect.sizeDelta = new Vector2(82f, 34f);

        Image hitArea = buttonObject.GetComponent<Image>();
        hitArea.color = new Color(1f, 1f, 1f, 0f);
        hitArea.raycastTarget = true;

        Button button = buttonObject.GetComponent<Button>();
        ColorBlock colors = button.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1f, .9f, .68f, 1f);
        colors.pressedColor = new Color(.82f, .66f, .43f, 1f);
        colors.selectedColor = new Color(1f, .9f, .68f, 1f);
        colors.disabledColor = new Color(.48f, .49f, .47f, .58f);
        colors.fadeDuration = .12f;
        button.colors = colors;
        button.transition = Selectable.Transition.ColorTint;

        GameObject contentObject = new GameObject("Mechanical Control Content", typeof(RectTransform));
        RectTransform content = contentObject.GetComponent<RectTransform>();
        content.SetParent(buttonRect, false);
        content.anchorMin = content.anchorMax = new Vector2(.5f, .5f);
        content.pivot = new Vector2(.5f, .5f);
        content.sizeDelta = buttonRect.sizeDelta;

        GameObject iconObject = new GameObject("Brass Arrow Icon", typeof(RectTransform),
            typeof(CanvasRenderer), typeof(Image));
        RectTransform iconRect = iconObject.GetComponent<RectTransform>();
        iconRect.SetParent(content, false);
        iconRect.anchorMin = iconRect.anchorMax = new Vector2(.5f, .5f);
        iconRect.pivot = new Vector2(.5f, .5f);
        iconRect.anchoredPosition = new Vector2(iconFirst ? -25f : 25f, 0f);
        iconRect.sizeDelta = new Vector2(30f, 30f);
        Image icon = iconObject.GetComponent<Image>();
        icon.sprite = iconSprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        icon.maskable = false;
        button.targetGraphic = icon;

        float labelX = iconFirst ? 14f : -14f;
        TMP_Text label = CreateNarrativeText(labelText + " Label", content, font, labelText,
            10f, FontStyles.Bold, new Color(1f, .86f, .62f, 1f),
            new Vector2(labelX, 0f), new Vector2(42f, 22f));
        label.characterSpacing = .7f;

        if (iconFirst)
            button.onClick.AddListener(UndoLastAction);
        else
            button.onClick.AddListener(RedoLastAction);

        HistoryButtonVisualState visual = new HistoryButtonVisualState();
        visual.content = content;
        visual.label = label;
        visual.labelColor = label.color;
        historyButtonVisuals.Add(button, visual);

        EventTrigger trigger = buttonObject.AddComponent<EventTrigger>();
        trigger.triggers = new List<EventTrigger.Entry>();
        AddHistoryPointerEvent(trigger, EventTriggerType.PointerEnter, delegate { visual.hovering = button.interactable; });
        AddHistoryPointerEvent(trigger, EventTriggerType.PointerExit, delegate { visual.hovering = false; visual.pressed = false; });
        AddHistoryPointerEvent(trigger, EventTriggerType.PointerDown, delegate { visual.pressed = button.interactable; });
        AddHistoryPointerEvent(trigger, EventTriggerType.PointerUp, delegate { visual.pressed = false; });
        return button;
    }

    static void AddHistoryPointerEvent(EventTrigger trigger, EventTriggerType eventType, System.Action action)
    {
        EventTrigger.Entry entry = new EventTrigger.Entry();
        entry.eventID = eventType;
        entry.callback.AddListener(delegate(BaseEventData eventData) { action(); });
        trigger.triggers.Add(entry);
    }

    void RefreshHistoryButtons()
    {
        bool canUseHistory = unlocked && !solved;
        if (undoButton != null)
            undoButton.interactable = canUseHistory && undoHistory.Count > 1;
        if (redoButton != null)
            redoButton.interactable = canUseHistory && redoHistory.Count > 0;
    }

    void PushHistorySnapshot()
    {
        if (restoringHistory || !unlocked || dials == null)
            return;

        DialSnapshot[] current = CaptureDialSnapshot();
        if (undoHistory.Count == 0)
            undoHistory.Add(current);
        else if (SnapshotsEqual(undoHistory[undoHistory.Count - 1], current))
            return;

        undoHistory.Add(current);
        if (undoHistory.Count > 65)
            undoHistory.RemoveAt(0);
        redoHistory.Clear();
        RefreshHistoryButtons();
    }

    DialSnapshot[] CaptureDialSnapshot()
    {
        DialSnapshot[] snapshot = new DialSnapshot[dials.Length];
        for (int i = 0; i < dials.Length; i++)
        {
            snapshot[i].rotation = dials[i].RotationState;
            snapshot[i].placed = dials[i].IsPlaced;
        }
        return snapshot;
    }

    static bool SnapshotsEqual(DialSnapshot[] first, DialSnapshot[] second)
    {
        if (first.Length != second.Length)
            return false;
        for (int i = 0; i < first.Length; i++)
            if (first[i].rotation != second[i].rotation || first[i].placed != second[i].placed)
                return false;
        return true;
    }

    void UndoLastAction()
    {
        if (!unlocked || solved || undoHistory.Count < 2)
            return;
        redoHistory.Add(undoHistory[undoHistory.Count - 1]);
        undoHistory.RemoveAt(undoHistory.Count - 1);
        ApplyHistorySnapshot(undoHistory[undoHistory.Count - 1]);
    }

    void RedoLastAction()
    {
        if (!unlocked || solved || redoHistory.Count == 0)
            return;
        DialSnapshot[] next = redoHistory[redoHistory.Count - 1];
        redoHistory.RemoveAt(redoHistory.Count - 1);
        undoHistory.Add(next);
        ApplyHistorySnapshot(next);
    }

    void ApplyHistorySnapshot(DialSnapshot[] snapshot)
    {
        restoringHistory = true;
        if (targetMap != null)
            targetMap.ResetGuides();

        for (int i = 0; i < dials.Length; i++)
        {
            ConstellationDial dial = dials[i];
            dial.ResetPlacement();
            dial.SetState(snapshot[i].rotation, true);
            placedPieces[i] = snapshot[i].placed;
            if (placedPieces[i])
            {
                dial.LockAtTarget();
                if (targetMap != null)
                    targetMap.SetGuidePlaced(i, true);
            }
            dial.SetInputEnabled(unlocked && !placedPieces[i]);
        }

        restoringHistory = false;
        Refresh();
        RefreshHistoryButtons();
    }

    TMP_Text CreateNarrativeText(string objectName, RectTransform parent, TMP_FontAsset font,
        string value, float size, FontStyles style, Color color, Vector2 position, Vector2 dimensions)
    {
        GameObject textObject = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
        RectTransform rect = textObject.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;

        TextMeshProUGUI text = textObject.GetComponent<TextMeshProUGUI>();
        text.font = font;
        text.fontSize = size;
        text.fontStyle = style;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.text = value;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        return text;
    }

    RectTransform CreateNarrativePanel(string objectName, Transform parent, Vector2 position,
        Vector2 dimensions, Sprite sprite, bool blocksRaycasts, out Image image)
    {
        GameObject panel = new GameObject(objectName, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
        RectTransform rect = panel.GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(.5f, .5f);
        rect.pivot = new Vector2(.5f, .5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = dimensions;

        image = panel.GetComponent<Image>();
        image.sprite = sprite;
        image.preserveAspect = sprite != null;
        image.color = Color.white;
        image.raycastTarget = blocksRaycasts;
        return rect;
    }

    void HideFloatingInfoText(Transform canvasRoot)
    {
        Transform mapTitle = canvasRoot.Find("Map Title");
        Text title = mapTitle != null ? mapTitle.GetComponent<Text>() : null;
        if (title != null) title.enabled = false;
        if (statusText != null) statusText.enabled = false;
        if (progressText != null) progressText.enabled = false;
    }

    IEnumerator NarrativeSequence()
    {
        if (firstScrollRect == null || countdownRect == null || secondScrollRect == null ||
            firstClueTMP == null || countdownTMP == null)
            yield break;

        firstScrollRect.gameObject.SetActive(true);
        secondScrollRect.gameObject.SetActive(false);
        readButtonRect.gameObject.SetActive(false);
        firstScrollRect.localScale = new Vector3(.02f, 1f, 1f);
        countdownRect.localScale = new Vector3(.02f, 1f, 1f);
        SetAlpha(firstScrollImage, 0f);
        SetAlpha(firstClueTMP, 0f);
        SetAlpha(countdownImage, 0f);
        SetAlpha(countdownTMP, 0f);
        countdownTMP.text = "10:00";

        Coroutine firstOpen = StartCoroutine(AnimateNarrativeElement(firstScrollRect, firstScrollImage, firstClueTMP, true, .55f));
        Coroutine timerOpen = StartCoroutine(AnimateNarrativeElement(countdownRect, countdownImage, countdownTMP, true, .42f));

        float remaining = 600f;
        int shownSeconds = -1;
        while (remaining > 0f)
        {
            int seconds = Mathf.CeilToInt(remaining);
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                countdownTMP.text = string.Format("{0:00}:{1:00}", seconds / 60, seconds % 60);
            }
            yield return null;
            remaining -= Time.unscaledDeltaTime;
        }
        countdownTMP.text = "00:00";
        yield return firstOpen;
        yield return timerOpen;

        Coroutine firstClose = StartCoroutine(AnimateNarrativeElement(firstScrollRect, firstScrollImage, firstClueTMP, false, .48f));
        Coroutine timerClose = StartCoroutine(AnimateNarrativeElement(countdownRect, countdownImage, countdownTMP, false, .38f));
        yield return firstClose;
        yield return timerClose;
        firstScrollRect.gameObject.SetActive(false);
        countdownRect.gameObject.SetActive(false);

        yield return new WaitForSecondsRealtime(.22f);

        secondTitleTMP.text = "THE CELESTIAL CROWN";
        secondStatusTMP.text = "CONSTELLATION REVEALED";
        secondProgressTMP.text = progressText != null ? progressText.text : "FRAGMENTS  0 / 6";
        secondScrollRect.gameObject.SetActive(true);
        secondScrollRect.localScale = new Vector3(.02f, 1f, 1f);
        SetAlpha(secondScrollImage, 0f);
        SetAlpha(secondTitleTMP, 0f);
        SetAlpha(secondStatusTMP, 0f);
        SetAlpha(secondProgressTMP, 0f);
        yield return AnimateNarrativeElement(secondScrollRect, secondScrollImage, secondTitleTMP, true, .48f);
        yield return FadeNarrativeGraphic(secondStatusTMP, .2f, true);
        yield return new WaitForSecondsRealtime(.08f);
        yield return FadeNarrativeGraphic(secondProgressTMP, .2f, true);

        readRequested = false;
        readButtonRect.gameObject.SetActive(true);
        readButtonRect.localScale = new Vector3(.86f, .86f, 1f);
        SetAlpha(readButtonImage, 0f);
        SetAlpha(readButtonTMP, 0f);
        yield return AnimateNarrativeElement(readButtonRect, readButtonImage, readButtonTMP, true, .24f);

        while (!readRequested)
            yield return null;

        Coroutine scrollClose = StartCoroutine(AnimateNarrativeElement(secondScrollRect, secondScrollImage, secondProgressTMP, false, .38f));
        Coroutine buttonClose = StartCoroutine(AnimateNarrativeElement(readButtonRect, readButtonImage, readButtonTMP, false, .3f));
        yield return scrollClose;
        yield return buttonClose;
        secondScrollRect.gameObject.SetActive(false);
        readButtonRect.gameObject.SetActive(false);
    }

    IEnumerator AnimateNarrativeElement(RectTransform rect, Graphic background, Graphic text,
        bool opening, float duration)
    {
        float direction = opening ? 1f : 0f;
        float startScale = opening ? .02f : 1f;
        float endScale = opening ? 1f : .02f;
        Color backgroundColor = background != null ? background.color : Color.white;
        Color textColor = text != null ? text.color : Color.white;
        if (background != null && backgroundColor.a <= 0f) backgroundColor.a = 1f;
        if (text != null && textColor.a <= 0f) textColor.a = 1f;
        if (rect != null) rect.localScale = new Vector3(startScale, 1f, 1f);
        SetAlpha(background, opening ? 0f : backgroundColor.a);
        SetAlpha(text, opening ? 0f : textColor.a);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(elapsed / duration));
            float progress = opening ? t : 1f - t;
            if (rect != null)
                rect.localScale = new Vector3(Mathf.Lerp(startScale, endScale, t), opening ? 1f : Mathf.Lerp(.92f, 1f, 1f - t), 1f);
            SetAlpha(background, backgroundColor.a * progress);
            SetAlpha(text, textColor.a * progress);
            yield return null;
        }

        if (rect != null) rect.localScale = opening ? Vector3.one : new Vector3(.02f, .92f, 1f);
        SetAlpha(background, opening ? backgroundColor.a : 0f);
        SetAlpha(text, opening ? textColor.a : 0f);
    }

    IEnumerator FadeNarrativeGraphic(Graphic graphic, float duration, bool fadeIn)
    {
        if (graphic == null) yield break;
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            Color color = graphic.color;
            color.a = fadeIn ? t : 1f - t;
            graphic.color = color;
            yield return null;
        }
        Color finalColor = graphic.color;
        finalColor.a = fadeIn ? 1f : 0f;
        graphic.color = finalColor;
    }

    void OnNarrativeReadPressed()
    {
        if (!unlocked)
            CheckCoordinates();
        if (unlocked)
            readRequested = true;
    }

    static void SetAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null) return;
        Color color = graphic.color;
        color.a = alpha;
        graphic.color = color;
    }

    void CompleteImmediately()
    {
        solved = true;
        SetInputs(false);
        statusText.text = "CONSTELLATION REVEALED";
        statusText.color = new Color(1f, .86f, .49f);
        if (successPanel != null)
            successPanel.SetActive(true);
    }

    public void ResetPuzzle()
    {
        if (completionSequence != null)
        {
            StopCoroutine(completionSequence);
            completionSequence = null;
        }
        solved = false;
        unlocked = false;
        if (placedPieces != null)
            System.Array.Clear(placedPieces, 0, placedPieces.Length);
        if (monthInput != null) monthInput.text = "";
        if (dayInput != null) dayInput.text = "";
        if (timeInput != null) timeInput.text = "";
        if (dials != null)
        {
            for (int i = 0; i < dials.Length; i++)
            {
                dials[i].ResetPlacement();
                dials[i].SetState(puzzle.dials[i].scrambledRotation, true);
                dials[i].SetInputEnabled(false);
                dials[i].SetVisualState(0f, false);
            }
        }
        if (successPanel != null)
        {
            successPanel.SetActive(false);
            RectTransform panelRect = successPanel.GetComponent<RectTransform>();
            if (panelRect != null)
                panelRect.localScale = Vector3.one;
            Image scrollImage = successPanel.GetComponent<Image>();
            if (scrollImage != null)
            {
                Color color = scrollImage.color;
                color.a = 1f;
                scrollImage.color = color;
            }
            Transform messageTransform = successPanel.transform.Find("Success Text");
            Graphic messageGraphic = messageTransform != null ? messageTransform.GetComponent<Graphic>() : null;
            if (messageGraphic != null)
            {
                Color color = messageGraphic.color;
                color.a = 1f;
                messageGraphic.color = color;
            }
        }
        if (successVfx != null)
        {
            successVfx.gameObject.SetActive(false);
            successVfx.color = Color.white;
            successVfx.rectTransform.localScale = Vector3.one;
        }
        if (targetMap != null)
        {
            targetMap.SetDragHint(false);
            targetMap.ResetGuides();
            targetMap.SetActive(false);
        }
        if (mapHintText != null)
            mapHintText.text = "ENTER THE DATE TO REVEAL THE MAP";
        if (statusText != null)
        {
            statusText.text = "ENTER THE CELESTIAL DATE";
            statusText.color = new Color(.82f, .72f, .51f);
        }
        if (progressText != null)
            progressText.text = "FRAGMENTS  0 / " + (dials != null ? dials.Length : 12);

        undoHistory.Clear();
        redoHistory.Clear();
        if (dials != null && dials.Length > 0)
            undoHistory.Add(CaptureDialSnapshot());
        RefreshHistoryButtons();
    }

    void Update()
    {
        foreach (KeyValuePair<Button, HistoryButtonVisualState> pair in historyButtonVisuals)
        {
            Button button = pair.Key;
            HistoryButtonVisualState visual = pair.Value;
            if (button == null || visual.content == null || visual.label == null)
                continue;

            if (!button.interactable)
            {
                visual.hovering = false;
                visual.pressed = false;
            }

            float scale = visual.pressed ? .94f : visual.hovering ? 1.045f : 1f;
            Vector3 targetScale = Vector3.one * scale;
            visual.content.localScale = Vector3.Lerp(visual.content.localScale, targetScale, Time.unscaledDeltaTime * 18f);
            Vector2 targetPosition = visual.pressed ? new Vector2(0f, -1f) : Vector2.zero;
            visual.content.anchoredPosition = Vector2.Lerp(visual.content.anchoredPosition, targetPosition, Time.unscaledDeltaTime * 18f);

            Color targetColor = !button.interactable ? new Color(.62f, .59f, .52f, .64f) :
                visual.pressed ? new Color(.82f, .66f, .43f, 1f) :
                visual.hovering ? new Color(1f, .94f, .76f, 1f) : visual.labelColor;
            visual.label.color = Color.Lerp(visual.label.color, targetColor, Time.unscaledDeltaTime * 18f);
        }

        if (Input.GetKeyDown(KeyCode.R))
            ResetPuzzle();
    }
}

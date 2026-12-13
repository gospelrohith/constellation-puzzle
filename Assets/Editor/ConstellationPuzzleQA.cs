using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public static class ConstellationPuzzleQA
{
    [MenuItem("Constellation/Run Puzzle QA")]
    public static void Run()
    {
        try
        {
            foreach (string id in new[] { "Puzzle_01", "Puzzle_02", "Puzzle_03" })
                ValidateDefinition(AssetDatabase.LoadAssetAtPath<PuzzleDefinition>("Assets/Data/" + id + ".asset"));

            var scene = EditorSceneManager.OpenScene("Assets/Scenes/ConstellationPuzzle.unity");
            ConstellationDial[] dials = UnityEngine.Object.FindObjectsByType<ConstellationDial>(FindObjectsInactive.Exclude);
            Require(dials.Length == 12, "The scene must contain twelve constellation fragments.");
            foreach (ConstellationDial dial in dials)
                Require(dial.gameObject.activeInHierarchy && PrefabUtility.IsPartOfPrefabInstance(dial), "A fragment is hidden or is not a prefab instance.");
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (Component component in root.GetComponentsInChildren<Component>(true))
                    Require(component != null, "A scene object has a missing component: " + root.name);

            PuzzleManager manager = UnityEngine.Object.FindAnyObjectByType<PuzzleManager>();
            Require(manager != null, "PuzzleManager is missing.");
            typeof(PuzzleManager).GetMethod("Start", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(manager, null);
            Require(manager.mapHintText != null, "The scene does not reference its map hint text.");
            Require(manager.positionTolerance > 0f && manager.rotationTolerance >= 0f, "Placement tolerances are invalid.");

            EventSystem eventSystem = UnityEngine.Object.FindAnyObjectByType<EventSystem>();
            Require(eventSystem != null, "The scene is missing its event system.");
            PointerEventData leftClick = new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left };
            PointerEventData rightClick = new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Right };

            int initialRotation = manager.dials[0].RotationState;
            manager.dials[0].OnPointerClick(leftClick);
            Require(manager.dials[0].RotationState == initialRotation, "Left click still rotates a fragment instead of leaving drag as the primary interaction.");
            manager.dials[0].Step(1);
            Require(manager.dials[0].RotationState == initialRotation, "A fragment accepted rotation before the date gate opened.");

            manager.monthInput.text = "01";
            manager.dayInput.text = "01";
            manager.timeInput.text = "06:00";
            manager.alignButton.onClick.Invoke();
            Require(manager.statusText.text == "THE GATE REMAINS DORMANT" && !manager.successPanel.activeSelf, "An incorrect date unlocked the map.");

            manager.monthInput.text = "10";
            manager.dayInput.text = "08";
            manager.timeInput.text = "21:30";
            manager.alignButton.onClick.Invoke();
            Require(manager.targetMap.inactiveVeil != null && !manager.targetMap.inactiveVeil.gameObject.activeSelf, "Correct coordinates did not reveal the map.");
            Require(manager.mapHintText.text.Contains("DRAG"), "The unlocked map instructions do not describe fragment placement.");

            ConstellationDial first = manager.dials[0];
            first.OnPointerClick(rightClick);
            Require(first.RotationState == (initialRotation + 7) % 8, "Right click did not rotate the fragment one step.");
            first.OnPointerClick(rightClick);
            Require(first.RotationState == initialRotation, "Repeated right click did not reverse the previous rotation.");
            first.SetState(first.SolvedRotation, true);
            RectTransform firstRect = first.GetComponent<RectTransform>();

            firstRect.anchoredPosition = first.TargetPosition;
            first.SetState((first.SolvedRotation + 1) % 8, true);
            Require(!manager.TryPlace(first), "A fragment placed with the wrong rotation.");
            first.SetState(first.SolvedRotation, true);
            firstRect.anchoredPosition = first.HomePosition;
            Require(!manager.TryPlace(first), "A fragment placed from outside its map target tolerance.");

            firstRect.anchoredPosition = first.HomePosition;
            PointerEventData beginDrag = PointerAt(eventSystem, firstRect, first.HomePosition);
            PointerEventData moveDrag = PointerAt(eventSystem, firstRect, first.TargetPosition);
            first.OnBeginDrag(beginDrag);
            first.OnDrag(moveDrag);
            first.OnEndDrag(moveDrag);
            Require(first.IsPlaced, "A correctly aligned mouse drag did not snap and lock the fragment.");
            Require(first.frame != null && !first.frame.enabled, "A placed fragment retained its circular frame instead of integrating into the map.");
            Require(manager.progressText.text == "FRAGMENTS  1 / 12", "Progress did not count the first integrated fragment.");

            for (int i = 1; i < manager.dials.Length; i++)
            {
                ConstellationDial dial = manager.dials[i];
                dial.SetState(dial.SolvedRotation, true);
                dial.GetComponent<RectTransform>().anchoredPosition = dial.TargetPosition;
                Require(manager.TryPlace(dial) && dial.IsPlaced, "Fragment " + (i + 1) + " failed its correct-placement check.");
            }
            Require(manager.successPanel.activeSelf && manager.statusText.text == "CONSTELLATION REVEALED", "Placing all twelve fragments did not complete the puzzle.");

            manager.ResetPuzzle();
            Require(manager.monthInput.text == "" && manager.dayInput.text == "" && manager.timeInput.text == "", "Reset did not clear the date fields.");
            Require(manager.targetMap.inactiveVeil.gameObject.activeSelf && !manager.successPanel.activeSelf, "Reset did not restore the hidden map and clear success.");
            foreach (ConstellationDial dial in manager.dials)
                Require(!dial.IsPlaced && dial.GetComponent<RectTransform>().anchoredPosition == dial.HomePosition && dial.frame.enabled, "Reset did not return every piece to its tray state.");

            Debug.Log("PUZZLE QA PASSED: 3 puzzle definitions, scene references, date gate, left-drag/right-click interaction model, position and rotation rejection, all 12 placements, integration, completion, and reset. This is editor-driven QA; it does not replace a physical Game View mouse-and-keyboard test.");
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }
        catch (Exception exception)
        {
            Debug.LogError("PUZZLE QA FAILED: " + exception);
            if (Application.isBatchMode)
                EditorApplication.Exit(1);
        }
    }

    static void ValidateDefinition(PuzzleDefinition puzzle)
    {
        Require(puzzle != null, "A puzzle asset is missing.");
        Require(puzzle.nodes.Length == 24 && puzzle.dials.Length == 12 && puzzle.edges.Length >= 30, puzzle.puzzleId + " has incomplete graph data.");
        HashSet<string> ids = new HashSet<string>();
        foreach (ConstellationNode node in puzzle.nodes)
            Require(ids.Add(node.id), puzzle.puzzleId + " has a duplicate node ID.");
        ids.Clear();
        foreach (ConstellationEdge edge in puzzle.edges)
        {
            Require(ids.Add(edge.id), puzzle.puzzleId + " has a duplicate edge ID.");
            Require(Array.Exists(puzzle.nodes, node => node.id == edge.nodeA) && Array.Exists(puzzle.nodes, node => node.id == edge.nodeB), puzzle.puzzleId + " has a dangling edge.");
        }

        bool[] owners = new bool[12];
        foreach (ConstellationNode node in puzzle.nodes)
        {
            Require(node.ownerDial >= 0 && node.ownerDial < 12, puzzle.puzzleId + " has an invalid owner.");
            owners[node.ownerDial] = true;
        }
        foreach (bool hasNodes in owners)
            Require(hasNodes, puzzle.puzzleId + " leaves a fragment without nodes.");

        ConstellationDial[] puzzleDials = new ConstellationDial[12];
        Vector2[][] locals = new Vector2[12][];
        List<GameObject> roots = new List<GameObject>();
        for (int dialIndex = 0; dialIndex < 12; dialIndex++)
        {
            ConstellationNode[] group = Array.FindAll(puzzle.nodes, node => node.ownerDial == dialIndex);
            Vector2 center = Vector2.zero;
            foreach (ConstellationNode node in group)
                center += node.targetPosition;
            center /= group.Length;
            float angle = puzzle.dials[dialIndex].solvedRotation * 45f * Mathf.Deg2Rad;
            float cosine = Mathf.Cos(angle), sine = Mathf.Sin(angle);
            locals[dialIndex] = new Vector2[group.Length];
            for (int i = 0; i < group.Length; i++)
            {
                Vector2 delta = group[i].targetPosition - center;
                locals[dialIndex][i] = new Vector2(delta.x * cosine - delta.y * sine, delta.x * sine + delta.y * cosine);
            }

            GameObject root = new GameObject("QA Fragment", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image), typeof(ConstellationDial));
            roots.Add(root);
            ConstellationDial dial = root.GetComponent<ConstellationDial>();
            GameObject graph = new GameObject("QA Graph", typeof(RectTransform));
            graph.transform.SetParent(root.transform, false);
            graph.GetComponent<RectTransform>().sizeDelta = new Vector2(100f, 100f);
            dial.constellationRenderer = graph.AddComponent<ConstellationRenderer>();
            List<int[]> edges = new List<int[]>();
            foreach (ConstellationEdge edge in puzzle.edges)
            {
                int a = Array.FindIndex(group, node => node.id == edge.nodeA);
                int b = Array.FindIndex(group, node => node.id == edge.nodeB);
                if (a >= 0 && b >= 0)
                    edges.Add(new[] { a, b });
            }
            dial.Configure(dialIndex, puzzle.dials[dialIndex], locals[dialIndex], edges.ToArray(), null);
            dial.SetState(dial.SolvedRotation, true);
            puzzleDials[dialIndex] = dial;
        }

        bool[] placed = new bool[12];
        Array.Fill(placed, true);
        Require(new PuzzleValidator(puzzle, puzzleDials, locals).Evaluate(true, placed).solved, puzzle.puzzleId + " does not reach a valid completed state.");
        foreach (GameObject root in roots)
            UnityEngine.Object.DestroyImmediate(root);
    }

    static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }

    static PointerEventData PointerAt(EventSystem eventSystem, RectTransform piece, Vector2 anchoredPosition)
    {
        RectTransform parent = piece.parent as RectTransform;
        Vector2 anchor = new Vector2(Mathf.Lerp(piece.anchorMin.x, piece.anchorMax.x, piece.pivot.x),
            Mathf.Lerp(piece.anchorMin.y, piece.anchorMax.y, piece.pivot.y));
        Vector2 anchorReference = parent.rect.min + Vector2.Scale(parent.rect.size, anchor);
        Vector3 world = parent.TransformPoint(anchorReference + anchoredPosition);
        Canvas canvas = piece.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        return new PointerEventData(eventSystem)
        {
            button = PointerEventData.InputButton.Left,
            position = RectTransformUtility.WorldToScreenPoint(camera, world)
        };
    }
}

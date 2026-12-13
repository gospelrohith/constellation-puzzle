using UnityEngine;
using UnityEngine.UI;

public class TargetConstellationRenderer : MonoBehaviour
{
    public ConstellationRenderer constellationRenderer;
    public Image inactiveVeil;
    public Vector2 mapGeometryScale = new Vector2(.275f, .225f);
    public float guideSize = 31f;

    Image[] placementGuides;
    bool[] guidePlaced;
    RectTransform guideLayer;
    RectTransform graphRect;
    bool active, dragging;

    public void Configure(PuzzleDefinition puzzle, Sprite star, Vector2[] pieceCenters, Sprite guideSprite)
    {
        graphRect = constellationRenderer.GetComponent<RectTransform>();
        constellationRenderer.geometryScale = mapGeometryScale;

        Vector2[] points = new Vector2[puzzle.nodes.Length];
        for (int i = 0; i < points.Length; i++)
            points[i] = puzzle.nodes[i].targetPosition;

        int[][] edges = new int[puzzle.edges.Length][];
        for (int i = 0; i < edges.Length; i++)
            edges[i] = new[] { Index(puzzle, puzzle.edges[i].nodeA), Index(puzzle, puzzle.edges[i].nodeB) };

        constellationRenderer.Build(points, edges, star);
        BuildPlacementGuides(pieceCenters, guideSprite);
        SetActive(false);
    }

    public Vector2 GetPieceAnchoredPosition(RectTransform pieceRect, Vector2 mapPoint)
    {
        float width = graphRect != null ? graphRect.rect.width : 760f;
        Vector3 graphLocal = new Vector3(mapPoint.x * mapGeometryScale.x * width,
            mapPoint.y * mapGeometryScale.y * width, 0f);
        Vector3 worldPosition = graphRect.TransformPoint(graphLocal);
        RectTransform parent = pieceRect.parent as RectTransform;
        Vector2 parentLocal = parent.InverseTransformPoint(worldPosition);
        Vector2 anchor = new Vector2(Mathf.Lerp(pieceRect.anchorMin.x, pieceRect.anchorMax.x, pieceRect.pivot.x),
            Mathf.Lerp(pieceRect.anchorMin.y, pieceRect.anchorMax.y, pieceRect.pivot.y));
        Vector2 anchorReference = parent.rect.min + Vector2.Scale(parent.rect.size, anchor);
        return parentLocal - anchorReference;
    }

    public Vector2 GetPieceGeometryScale(RectTransform pieceGraph, Transform pieceRoot)
    {
        float mapWidth = graphRect != null ? graphRect.rect.width : 760f;
        Vector3 scale = pieceRoot.localScale;
        float scaleX = Mathf.Max(.001f, Mathf.Abs(scale.x));
        float scaleY = Mathf.Max(.001f, Mathf.Abs(scale.y));
        return new Vector2(mapGeometryScale.x * mapWidth / Mathf.Max(1f, pieceGraph.rect.width) / scaleX,
            mapGeometryScale.y * mapWidth / Mathf.Max(1f, pieceGraph.rect.width) / scaleY);
    }

    public void SetActive(bool value)
    {
        active = value;
        if (inactiveVeil != null)
            inactiveVeil.gameObject.SetActive(!value);
        if (constellationRenderer != null)
            constellationRenderer.SetTint(value ? new Color(.53f, .51f, .44f, .34f) : new Color(.42f, .49f, .58f, .38f));
        if (placementGuides != null)
            for (int i = 0; i < placementGuides.Length; i++)
                if (placementGuides[i] != null)
                    placementGuides[i].gameObject.SetActive(value && !guidePlaced[i]);
        RefreshGuides();
    }

    public void SetDragHint(bool value)
    {
        dragging = value;
        RefreshGuides();
    }

    public void SetGuidePlaced(int pieceId, bool placed)
    {
        if (placementGuides == null || pieceId < 0 || pieceId >= placementGuides.Length)
            return;
        if (placementGuides[pieceId] != null)
        {
            guidePlaced[pieceId] = placed;
            placementGuides[pieceId].gameObject.SetActive(!placed && active);
        }
    }

    public void ResetGuides()
    {
        if (placementGuides == null)
            return;
        for (int i = 0; i < placementGuides.Length; i++)
        {
            guidePlaced[i] = false;
            if (placementGuides[i] != null)
                placementGuides[i].gameObject.SetActive(active);
        }
    }

    void BuildPlacementGuides(Vector2[] pieceCenters, Sprite guideSprite)
    {
        if (guideLayer != null)
            Destroy(guideLayer.gameObject);

        GameObject layerObject = new GameObject("Map Fragment Guides", typeof(RectTransform));
        guideLayer = layerObject.GetComponent<RectTransform>();
        guideLayer.SetParent(transform, false);
        guideLayer.anchorMin = guideLayer.anchorMax = new Vector2(.5f, .5f);
        guideLayer.anchoredPosition = Vector2.zero;
        guideLayer.sizeDelta = graphRect.rect.size;
        guideLayer.SetAsFirstSibling();

        placementGuides = new Image[pieceCenters.Length];
        guidePlaced = new bool[pieceCenters.Length];
        float width = graphRect.rect.width;
        for (int i = 0; i < pieceCenters.Length; i++)
        {
            GameObject guide = new GameObject("Fragment Guide " + (i + 1).ToString("00"), typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            guide.transform.SetParent(guideLayer, false);
            RectTransform guideRect = guide.GetComponent<RectTransform>();
            guideRect.anchorMin = guideRect.anchorMax = new Vector2(.5f, .5f);
            guideRect.pivot = new Vector2(.5f, .5f);
            guideRect.anchoredPosition = Vector2.Scale(pieceCenters[i], mapGeometryScale) * width;
            guideRect.sizeDelta = Vector2.one * guideSize;
            Image image = guide.GetComponent<Image>();
            image.sprite = guideSprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
            placementGuides[i] = image;
        }
    }

    void RefreshGuides()
    {
        if (placementGuides == null)
            return;
        for (int i = 0; i < placementGuides.Length; i++)
        {
            Image guide = placementGuides[i];
            if (guide == null || !guide.gameObject.activeSelf)
                continue;
            guide.color = active
                ? dragging ? new Color(1f, .77f, .36f, .7f) : new Color(.93f, .7f, .34f, .38f)
                : new Color(.75f, .65f, .42f, .2f);
        }
    }

    static int Index(PuzzleDefinition puzzle, string id)
    {
        for (int i = 0; i < puzzle.nodes.Length; i++)
            if (puzzle.nodes[i].id == id)
                return i;
        return 0;
    }
}

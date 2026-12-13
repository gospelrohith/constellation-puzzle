using System.Collections.Generic;
using UnityEngine;

public class PuzzleValidator
{
    public struct Result
    {
        public int nodes, edges, dials, placedPieces, total;
        public float progress;
        public bool solved;
    }

    readonly PuzzleDefinition puzzle;
    readonly ConstellationDial[] dials;
    readonly Vector2[][] locals;
    readonly Dictionary<string, int> owner = new Dictionary<string, int>();

    public PuzzleValidator(PuzzleDefinition definition, ConstellationDial[] puzzleDials, Vector2[][] localPositions)
    {
        puzzle = definition;
        dials = puzzleDials;
        locals = localPositions;
        foreach (ConstellationNode node in definition.nodes)
            owner[node.id] = node.ownerDial;
    }

    Vector2 CurrentPosition(string nodeId)
    {
        int dialIndex = owner[nodeId];
        int nodeIndex = 0;
        Vector2 center = Vector2.zero;
        int count = 0;
        foreach (ConstellationNode node in puzzle.nodes)
        {
            if (node.ownerDial == dialIndex)
            {
                center += node.targetPosition;
                count++;
            }
        }
        foreach (ConstellationNode node in puzzle.nodes)
        {
            if (node.ownerDial != dialIndex)
                continue;
            if (node.id == nodeId)
                break;
            nodeIndex++;
        }

        center /= Mathf.Max(1, count);
        float angle = -dials[dialIndex].RotationState * 45f * Mathf.Deg2Rad;
        Vector2 local = locals[dialIndex][nodeIndex];
        return center + new Vector2(local.x * Mathf.Cos(angle) - local.y * Mathf.Sin(angle),
            local.x * Mathf.Sin(angle) + local.y * Mathf.Cos(angle));
    }

    public Result Evaluate(bool unlocked, bool[] placed)
    {
        Result result = new Result();
        bool[] aligned = new bool[puzzle.nodes.Length];
        for (int i = 0; i < puzzle.nodes.Length; i++)
        {
            aligned[i] = Vector2.Distance(CurrentPosition(puzzle.nodes[i].id), puzzle.nodes[i].targetPosition) <= puzzle.nodeTolerance;
            if (aligned[i])
                result.nodes++;
        }

        foreach (ConstellationEdge edge in puzzle.edges)
        {
            int a = FindNode(edge.nodeA), b = FindNode(edge.nodeB);
            if (a >= 0 && b >= 0 && aligned[a] && aligned[b] && (!edge.isSocket || owner[edge.nodeA] != owner[edge.nodeB]))
                result.edges++;
        }

        foreach (ConstellationDial dial in dials)
            if (dial.RotationState == dial.SolvedRotation)
                result.dials++;
        if (placed != null)
            foreach (bool isPlaced in placed)
                if (isPlaced)
                    result.placedPieces++;

        result.total = puzzle.nodes.Length + puzzle.edges.Length + dials.Length;
        result.progress = dials.Length == 0 ? 0f : result.placedPieces / (float)dials.Length;
        result.solved = unlocked && result.placedPieces == dials.Length &&
            result.nodes == puzzle.nodes.Length && result.edges == puzzle.edges.Length && result.dials == dials.Length;
        return result;
    }

    int FindNode(string id)
    {
        for (int i = 0; i < puzzle.nodes.Length; i++)
            if (puzzle.nodes[i].id == id)
                return i;
        return -1;
    }
}

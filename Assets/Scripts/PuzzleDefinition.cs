using System;
using UnityEngine;
[CreateAssetMenu(menuName="Constellation/Puzzle Definition")]
public class PuzzleDefinition : ScriptableObject
{
    public string puzzleId, displayName, difficulty;
    public int requiredMonth=10, requiredDay=8;
    public string requiredTime="21:30";
    [Range(.005f,.2f)] public float nodeTolerance=.025f;
    public ConstellationNode[] nodes;
    public ConstellationEdge[] edges;
    public DialSection[] dials;
}
[Serializable] public class ConstellationNode { public string id; public Vector2 targetPosition; public int ownerDial; }
[Serializable] public class ConstellationEdge { public string id,nodeA,nodeB; public bool isSocket; }
[Serializable] public class DialSection { public int dialId,solvedRotation,scrambledRotation; public string[] nodeIds; }

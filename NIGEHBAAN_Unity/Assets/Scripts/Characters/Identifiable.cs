using System.Collections.Generic;
using UnityEngine;

// Anyone MARKHOR can scan (soldiers and terrorists).
// Holds the threat-identification stage shown by the TargetHUD:
//   UNIDENTIFIED PERSON -> ANALYSING -> WEAPON DETECTED -> TERRORIST -> RISK CRITICAL -> TARGET LOCKED
//   (or FRIENDLY for our soldiers)
public class Identifiable : MonoBehaviour
{
    public static List<Identifiable> All = new List<Identifiable>();

    public enum Stage { Unseen, Detected, Analysing, WeaponSeen, Identified, RiskCritical, Locked, Friendly, Neutralised }

    public bool hostile;
    public Transform head;
    public string sector = "";             // "LEFT" or "RIGHT" side of the road (terrorists only)

    [HideInInspector] public Stage stage;
    [HideInInspector] public float stageStart;
    [HideInInspector] public MarkhorAI trackedBy;
    [HideInInspector] public float distance;          // to the MARKHOR tracking it
    [HideInInspector] public string bearing = "";

    void OnEnable() { All.Add(this); }
    void OnDisable() { All.Remove(this); }

    public void SetStage(Stage s)
    {
        if (s == Stage.Locked && stage != Stage.Locked) AudioDirector.Lock();
        stage = s;
        stageStart = Time.time;
    }

    public float StageAge { get { return Time.time - stageStart; } }

    public Vector3 AimPoint { get { return head.position - Vector3.up * 0.35f; } }   // centre of the chest
}

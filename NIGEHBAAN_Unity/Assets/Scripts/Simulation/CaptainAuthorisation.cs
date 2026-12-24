using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// The captain (the player) must authorise engagement.
// A MARKHOR with locked targets calls Request(); the HUD shows the
// AUTHORISE ENGAGEMENT button; pressing it (or Y) gives the order "Engage."
public class CaptainAuthorisation : MonoBehaviour
{
    public static CaptainAuthorisation I;
    public Transform captain;

    [HideInInspector] public List<MarkhorAI> pending = new List<MarkhorAI>();

    void Awake() { I = this; }

    public void Request(MarkhorAI ai)
    {
        if (pending.Contains(ai)) return;
        pending.Add(ai);
        EventLog.Add(ai.unitName + ": " + ai.eyes.LockedCount + " target(s) locked - awaiting authorisation", EventLog.Level.Warn);
        EventLog.Say(ai.unitName, "Targets locked. Request permission to engage.", 4f);
    }

    public bool Waiting { get { return pending.Count > 0; } }

    public int LockedWaiting
    {
        get { int n = 0; foreach (MarkhorAI ai in pending) n += ai.eyes.LockedCount; return n; }
    }

    void Update()
    {
        if (Waiting && Input.GetKeyDown(KeyCode.Y)) Authorise();
    }

    public void Authorise()
    {
        if (!Waiting) return;
        EventLog.Say("CAPTAIN", "Engage.", 2.5f);
        EventLog.Add("Engagement authorised by captain", EventLog.Level.Critical);
        foreach (MarkhorAI ai in pending) ai.authorised = true;
        pending.Clear();
    }
}

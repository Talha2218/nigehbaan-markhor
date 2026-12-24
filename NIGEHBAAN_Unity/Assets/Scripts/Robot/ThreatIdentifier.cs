using System.Collections.Generic;
using UnityEngine;

// MARKHOR's threat identification (simulated).
// Detects people within range and line of sight, then steps each one through:
//   Detected (UNIDENTIFIED PERSON) -> Analysing -> Weapon seen -> Identified (TERRORIST)
//   -> Risk critical -> Target locked
// Our own soldiers stop at FRIENDLY and are never locked.
// At most two people are analysed at once so the audience can follow on screen.
public class ThreatIdentifier : MonoBehaviour
{
    public MarkhorAI ai;
    public Transform eye;                  // camera lens on the head
    public float range = 75f;
    public float friendlyRange = 40f;      // the 360 sensor picks up friendlies all around
    public float stageSeconds = 1.25f;

    [HideInInspector] public bool scanning;
    [HideInInspector] public List<Identifiable> tracked = new List<Identifiable>();
    [HideInInspector] public float lastDetectionTime;

    void Update()
    {
        if (!scanning) return;

        // 1. detect new people (two at a time)
        int busy = 0;
        foreach (Identifiable t in tracked)
            if (t.stage == Identifiable.Stage.Detected || t.stage == Identifiable.Stage.Analysing) busy++;

        foreach (Identifiable t in Identifiable.All)
        {
            if (busy >= 2) break;
            if (t.stage != Identifiable.Stage.Unseen || t.trackedBy != null) continue;
            float d = Vector3.Distance(eye.position, t.head.position);
            bool inSector = t.hostile ? (t.sector == ai.sector && d < range) : d < friendlyRange;
            if (!inSector || !LineOfSight(t)) continue;

            t.trackedBy = ai;
            t.distance = d;
            t.bearing = Bearing(t.head.position);
            t.SetStage(Identifiable.Stage.Detected);
            tracked.Add(t);
            busy++;
            lastDetectionTime = Time.time;
            if (t.hostile)
                EventLog.Add(ai.unitName + ": unidentified person - bearing " + t.bearing + ", " + d.ToString("0") + " m", EventLog.Level.Warn);
        }

        // 2. advance each tracked person through the stages
        foreach (Identifiable t in tracked)
        {
            t.distance = Vector3.Distance(eye.position, t.head.position);
            t.bearing = Bearing(t.head.position);
            if (t.StageAge < stageSeconds) continue;
            switch (t.stage)
            {
                case Identifiable.Stage.Detected:
                    t.SetStage(Identifiable.Stage.Analysing);
                    break;
                case Identifiable.Stage.Analysing:
                    if (t.hostile)
                    {
                        t.SetStage(Identifiable.Stage.WeaponSeen);
                        EventLog.Add(ai.unitName + ": weapon detected in subject's hands", EventLog.Level.Warn);
                    }
                    else
                    {
                        t.SetStage(Identifiable.Stage.Friendly);
                        EventLog.Add(ai.unitName + ": subject identified as FRIENDLY", EventLog.Level.Good);
                    }
                    break;
                case Identifiable.Stage.WeaponSeen:
                    t.SetStage(Identifiable.Stage.Identified);
                    EventLog.Add(ai.unitName + ": subject identified as TERRORIST - risk level critical", EventLog.Level.Critical);
                    break;
                case Identifiable.Stage.Identified:
                    t.SetStage(Identifiable.Stage.RiskCritical);
                    break;
                case Identifiable.Stage.RiskCritical:
                    t.SetStage(Identifiable.Stage.Locked);
                    EventLog.Add(ai.unitName + ": target locked - bearing " + t.bearing, EventLog.Level.Critical);
                    break;
            }
        }
    }

    bool LineOfSight(Identifiable t)
    {
        // only the terrain blocks the view (rocks are low cover; heads stay visible)
        RaycastHit hit;
        if (Physics.Linecast(eye.position + Vector3.up * 0.2f, t.head.position, out hit))
            return !(hit.collider is TerrainCollider);
        return true;
    }

    // which side of the robot: uses the dot product with the robot's right vector
    public string Bearing(Vector3 p)
    {
        Vector3 d = p - ai.transform.position;
        d.y = 0;
        d.Normalize();
        float side = Vector3.Dot(ai.transform.right, d);
        float front = Vector3.Dot(ai.transform.forward, d);
        if (Mathf.Abs(side) < 0.25f) return front > 0 ? "ahead" : "behind";
        return side > 0 ? "right" : "left";
    }

    public int HostilesTracked
    {
        get { int n = 0; foreach (Identifiable t in tracked) if (t.hostile) n++; return n; }
    }

    public int LockedCount
    {
        get { int n = 0; foreach (Identifiable t in tracked) if (t.stage == Identifiable.Stage.Locked) n++; return n; }
    }

    // every hostile we have found has reached LOCKED (or is already down)
    public bool AllHostilesLocked
    {
        get
        {
            bool any = false;
            foreach (Identifiable t in tracked)
            {
                if (!t.hostile) continue;
                any = true;
                if (t.stage != Identifiable.Stage.Locked && t.stage != Identifiable.Stage.Neutralised) return false;
            }
            return any;
        }
    }
}

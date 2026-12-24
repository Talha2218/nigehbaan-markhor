using System.Collections.Generic;
using UnityEngine;

// Time-stamped mission events (shown in the event feed) and radio subtitles.
// Static, so any script can write to it:  EventLog.Add("text", EventLog.Level.Warn);
public static class EventLog
{
    public enum Level { Info, Good, Warn, Critical }

    public class Entry
    {
        public float time;
        public string text;
        public Level level;
    }

    public static List<Entry> entries = new List<Entry>();

    // current subtitle (radio line)
    public static string speaker, line;
    public static float lineUntil;

    static float missionStart;
    public static int StartSeconds = 6 * 3600 + 42 * 60;   // mission clock start (06:42 by day, 02:40 at night - set by DayNight)

    public static float MissionTime { get { return Time.time - missionStart; } }

    public static void Clear()
    {
        entries.Clear();
        speaker = line = null;
        missionStart = Time.time;
    }

    public static void Add(string text, Level level = Level.Info)
    {
        entries.Add(new Entry { time = MissionTime, text = text, level = level });
        if (entries.Count > 80) entries.RemoveAt(0);
        Debug.Log("[EVENT " + Clock(MissionTime) + "] " + text);
    }

    // a radio line: shown as a subtitle and written to the feed
    public static void Say(string who, string text, float seconds = 3.2f)
    {
        speaker = who;
        line = text;
        lineUntil = Time.time + seconds;
        AudioDirector.Radio();
        Add(who + ": \"" + text + "\"", Level.Info);
    }

    public static string Clock(float t)
    {
        int s = StartSeconds + Mathf.FloorToInt(t);
        return (s / 3600 % 24).ToString("00") + ":" + (s / 60 % 60).ToString("00") + ":" + (s % 60).ToString("00");
    }

    public static Color LevelColor(Level l)
    {
        switch (l)
        {
            case Level.Good: return new Color(0.4f, 0.9f, 0.5f);
            case Level.Warn: return new Color(1f, 0.72f, 0.2f);
            case Level.Critical: return new Color(1f, 0.3f, 0.25f);
            default: return new Color(0.8f, 0.88f, 0.95f);
        }
    }
}

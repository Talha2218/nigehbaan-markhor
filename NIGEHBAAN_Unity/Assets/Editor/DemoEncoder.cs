using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Unity.Collections;
using UnityEditor;
using UnityEditor.Media;
using UnityEngine;

// Joins the frames and audio saved by DemoRecorder into an MP4 (H.264 + AAC) with Unity's
// built-in MediaEncoder. Batch use:
//   Unity.exe -batchmode -quit -projectPath ... -executeMethod DemoEncoder.EncodeFromArgs
//             -videoIn <Video_Day folder> -videoOut <file.mp4> [-flip]
public static class DemoEncoder
{
    const int Fps = 30;

    public static void EncodeFromArgs()
    {
        string[] a = System.Environment.GetCommandLineArgs();
        string Arg(string k) { int i = System.Array.IndexOf(a, k); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        Encode(Arg("-videoIn"), Arg("-videoOut"), System.Array.IndexOf(a, "-flip") >= 0);
    }

    public static void Encode(string dir, string outPath, bool flip)
    {
        // capture times
        string[] lines = File.ReadAllLines(Path.Combine(dir, "times.txt"));
        string[] wh = lines[0].Split(' ');
        int w = int.Parse(wh[0]), h = int.Parse(wh[1]);
        var frames = new List<KeyValuePair<float, int>>();
        for (int i = 1; i < lines.Length; i++)
        {
            string[] p = lines[i].Split(' ');
            if (p.Length == 2) frames.Add(new KeyValuePair<float, int>(float.Parse(p[1], CultureInfo.InvariantCulture), int.Parse(p[0])));
        }
        frames.Sort((x, y) => x.Key.CompareTo(y.Key));

        // audio
        byte[] wav = File.ReadAllBytes(Path.Combine(dir, "audio.wav"));
        int channels = System.BitConverter.ToInt16(wav, 22);
        int rate = System.BitConverter.ToInt32(wav, 24);
        int sampleCount = System.BitConverter.ToInt32(wav, 40) / 2;
        float Sample(int i) => i < sampleCount ? System.BitConverter.ToInt16(wav, 44 + i * 2) / 32768f : 0f;

        float duration = frames[frames.Count - 1].Key;
        int total = Mathf.FloorToInt(duration * Fps);
        int perFrame = rate / Fps * channels;

        var vattr = new VideoTrackAttributes
        {
            frameRate = new MediaRational(Fps), width = (uint)w, height = (uint)h,
            includeAlpha = false, bitRateMode = VideoBitrateMode.High
        };
        var aattr = new AudioTrackAttributes
        {
            sampleRate = new MediaRational(rate), channelCount = (ushort)channels, language = "en"
        };

        var src = new Texture2D(2, 2, TextureFormat.RGBA32, false);
        int j = 0, shown = -1, row = w * 4;
        if (File.Exists(outPath)) File.Delete(outPath);
        using (var enc = new MediaEncoder(outPath, vattr, aattr))
        using (var samples = new NativeArray<float>(perFrame, Allocator.Persistent))
        using (var pixels = new NativeArray<byte>(w * h * 4, Allocator.Persistent))
        {
            var s = samples; var px = pixels;
            for (int k = 0; k < total; k++)
            {
                float t = k / (float)Fps;
                while (j + 1 < frames.Count && frames[j + 1].Key <= t) j++;
                if (frames[j].Value != shown)
                {
                    shown = frames[j].Value;
                    src.LoadImage(File.ReadAllBytes(Path.Combine(dir, shown.ToString("D5") + ".jpg")));
                    Color32[] c = src.GetPixels32();
                    for (int y = 0; y < h; y++)
                    {
                        int from = (flip ? h - 1 - y : y) * w, to = y * row;
                        for (int x = 0; x < w; x++)
                        {
                            Color32 q = c[from + x]; int o = to + x * 4;
                            px[o] = q.r; px[o + 1] = q.g; px[o + 2] = q.b; px[o + 3] = 255;
                        }
                    }
                }
                enc.AddFrame(w, h, row, TextureFormat.RGBA32, px);
                for (int i = 0; i < perFrame; i++) s[i] = Sample(k * perFrame + i);
                enc.AddSamples(s);
                if (k % 300 == 0) Debug.Log("NIGEHBAAN: encoding frame " + k + " / " + total);
            }
        }
        Debug.Log("NIGEHBAAN: video written " + outPath + "  frames=" + total + " (" + frames.Count + " captured)  audio " + rate + " Hz x" + channels);
    }
}

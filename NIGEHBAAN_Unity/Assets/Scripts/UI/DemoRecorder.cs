using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;

// Records a demo video of the game. Does nothing in normal play.
// Start the built game with:  NIGEHBAAN.exe -autoshot -record   (add -night for the night mission)
// Every 1/30 s of real time the finished screen (3D view + HUD) is copied with an
// asynchronous GPU readback and saved as a JPG by a worker thread, and everything the
// AudioListener plays is saved to audio.wav. The editor script DemoEncoder joins
// them into an MP4. Output: Video_Day or Video_Night next to the exe.
[RequireComponent(typeof(AudioListener))]
public class DemoRecorder : MonoBehaviour
{
    public static bool Active;
    const float Fps = 30f;

    string dir;
    RenderTexture rt;
    int width, height, captured;
    float startReal, nextT;

    // frames waiting for the worker thread
    readonly Queue<Frame> queue = new Queue<Frame>();
    readonly Stack<byte[]> pool = new Stack<byte[]>();
    Thread worker;
    volatile bool stopping;
    struct Frame { public int index; public float time; public byte[] pixels; }

    // audio (filled on the audio thread)
    readonly List<float> audio = new List<float>(48000 * 2 * 100);
    volatile bool audioOn;
    int channels = 2;

    void Start()
    {
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-record") < 0) { enabled = false; return; }
        dir = Path.Combine(Path.GetDirectoryName(Application.dataPath), DayNight.Night ? "Video_Night" : "Video_Day");
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);

        width = Screen.width; height = Screen.height;
        rt = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32);
        worker = new Thread(Work) { IsBackground = true };
        worker.Start();
        Active = true;
        startReal = Time.realtimeSinceStartup;
        audioOn = true;
        StartCoroutine(Capture());
    }

    IEnumerator Capture()
    {
        var eof = new WaitForEndOfFrame();
        while (true)
        {
            yield return eof;
            float t = Time.realtimeSinceStartup - startReal;
            if (t < nextT) continue;
            nextT += 1f / Fps;
            if (nextT < t) nextT = t + 1f / Fps;      // a slow frame: skip ahead instead of bursting

            ScreenCapture.CaptureScreenshotIntoRenderTexture(rt);
            int index = captured++;
            AsyncGPUReadback.Request(rt, 0, TextureFormat.RGBA32, req =>
            {
                if (req.hasError || stopping) return;
                var data = req.GetData<byte>();
                byte[] buf;
                lock (pool) buf = pool.Count > 0 ? pool.Pop() : new byte[data.Length];
                data.CopyTo(buf);
                lock (queue) { queue.Enqueue(new Frame { index = index, time = t, pixels = buf }); Monitor.Pulse(queue); }
            });
        }
    }

    // worker thread: JPG-encode and save frames, write their capture times
    void Work()
    {
        using (var times = new StreamWriter(Path.Combine(dir, "times.txt")))
        {
            times.WriteLine(width + " " + height);
            while (true)
            {
                Frame f;
                lock (queue)
                {
                    while (queue.Count == 0 && !stopping) Monitor.Wait(queue, 200);
                    if (queue.Count == 0) break;
                    f = queue.Dequeue();
                }
                byte[] jpg = ImageConversion.EncodeArrayToJPG(f.pixels, GraphicsFormat.R8G8B8A8_UNorm, (uint)width, (uint)height, 0, 88);
                File.WriteAllBytes(Path.Combine(dir, f.index.ToString("D5") + ".jpg"), jpg);
                times.WriteLine(f.index + " " + f.time.ToString("0.0000", System.Globalization.CultureInfo.InvariantCulture));
                lock (pool) pool.Push(f.pixels);
            }
        }
    }

    // everything the listener hears passes through here (audio thread); the sound is left unchanged
    void OnAudioFilterRead(float[] data, int ch)
    {
        if (!audioOn) return;
        channels = ch;
        lock (audio) audio.AddRange(data);
    }

    void OnApplicationQuit()
    {
        if (!Active) return;
        Active = false;
        audioOn = false;
        AsyncGPUReadback.WaitAllRequests();
        lock (queue) { stopping = true; Monitor.PulseAll(queue); }
        worker.Join();
        WriteWav(Path.Combine(dir, "audio.wav"));
    }

    // 16-bit PCM WAV
    void WriteWav(string path)
    {
        float[] s;
        lock (audio) s = audio.ToArray();
        int rate = AudioSettings.outputSampleRate;
        using (var w = new BinaryWriter(File.Create(path)))
        {
            int bytes = s.Length * 2;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16);
            w.Write((short)1); w.Write((short)channels); w.Write(rate);
            w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            foreach (float v in s) w.Write((short)(Mathf.Clamp(v, -1f, 1f) * 32767f));
        }
    }
}

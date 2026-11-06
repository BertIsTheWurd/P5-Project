using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using System.Threading;

public class DataTracker : MonoBehaviour
{
    public static Vector3 IRLPos;
    public static Vector3 Rot;

    [Header("Logging")]
    [Tooltip("Seconds between writes to disk. DataLog gets one row per Unity frame, whatever this is set to.")]
    public float logInterval = 0.5f;

    [Tooltip("The headset counts as not tracked once its pose has not changed for this many seconds.")]
    public float frozenAfterSeconds = 0.25f;

    [Tooltip("Column separator. Use ';' if Danish Excel puts everything in one column when opening the file.")]
    public string delimiter = ",";

    [Header("Distance walked")]
    [Tooltip("Movement (metres, floor plane only) needed before it counts as walking. Filters out head sway/jitter while standing still.")]
    public float minStepDistance = 0.05f;

    [Tooltip("A single jump bigger than this (metres) is treated as a tracking glitch/recenter and is NOT counted.")]
    public float maxStepDistance = 1.0f;

    [Header("Files")]
    [Tooltip("Sub-folder inside Application.persistentDataPath where the CSV files are saved (works in the Editor and in builds).")]
    public string folderName = "DataLogs";

    [Tooltip("Base name of the main data CSV (a timestamp is added automatically).")]
    public string fileName = "DataLog";

    [Tooltip("Base name of the separate event CSV (resets etc.).")]
    public string eventFileName = "EventLog";

    [Tooltip("Also print each logged row to the Unity console.")]
    public bool logToConsole = false;

    private StreamWriter dataWriter;
    private StreamWriter eventWriter;
    private Thread logThread;
    private volatile bool running;
    private readonly object writeLock = new object();   // protects both StreamWriters
    private readonly object snapLock = new object();    // protects snapDistance
    private double snapDistance;                        // latest total distance, written by Update
    private System.Diagnostics.Stopwatch clock;         // thread-safe time source

    // One row per Unity frame: Update queues them, the log thread writes them
    private struct PoseRow
    {
        public double time;
        public DateTime wallClock;
        public bool tracked;
        public Vector3 pos, rot;
        public float curvature;
        public double distance;
    }
    private readonly object rowLock = new object();                  // protects pendingRows
    private List<PoseRow> pendingRows = new List<PoseRow>(256);      // filled by Update
    private List<PoseRow> rowsToWrite = new List<PoseRow>(256);      // emptied by WriteQueuedRows
    private readonly StringBuilder rowText = new StringBuilder(8192);

    // Main thread only: the last pose that was different, and when it changed
    private Vector3 lastPos, lastRot;
    private double lastPoseChange = double.NegativeInfinity;

    // Distance walked (main thread only, copied to snapDistance for the log thread)
    private double totalDistance;       // metres walked in the physical playspace (XZ plane)
    private Vector2 distanceAnchor;     // last point that was counted
    private bool hasAnchor;

    /// <summary>Total physical distance walked (metres) since start or the last ResetDistance().</summary>
    public float DistanceWalked => (float)totalDistance;

    /// <summary>NEW: seconds on the same clock as the Time columns. PluxDataLogger uses this to line its CSV up with these ones.</summary>
    public double SessionTime => clock != null ? clock.Elapsed.TotalSeconds : 0.0;

    void Start()
    {
        clock = System.Diagnostics.Stopwatch.StartNew();
        Application.runInBackground = true; // Keep running when the Unity window loses focus (e.g. Quest sleeps, Air Link drops)

        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;

        string folder = GetFolder();
        Directory.CreateDirectory(folder);

        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string dataPath = Path.Combine(folder, $"{fileName}_{stamp}.csv");
        string eventPath = Path.Combine(folder, $"{eventFileName}_{stamp}.csv");

        dataWriter = new StreamWriter(dataPath, false, new UTF8Encoding(true)) { AutoFlush = true };
        eventWriter = new StreamWriter(eventPath, false, new UTF8Encoding(true)) { AutoFlush = true };

        // DistanceWalked is added as the LAST column so existing column positions stay the same
        WriteRow(dataWriter, "Time", "Clock", "Tracked", "PosX", "PosY", "PosZ", "RotX", "RotY", "RotZ", "Curvature", "DistanceWalked");
        WriteRow(eventWriter, "Time", "Clock", "Event", "Value", "DistanceWalked");   // Only the Full Bend Radius row has a Value
        // NEW: the Full Bend Radius this respondent has, once, when the scene starts
        WriteRow(eventWriter, FormatTime(), DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture), "Full Bend Radius",
            PlaySpaceCurve.FullBendRadius.ToString("F4", CultureInfo.InvariantCulture), FormatDistance(0));

        running = true;
        logThread = new Thread(LogLoop) { IsBackground = true };
        logThread.Start();

        Debug.Log("Logging data to: " + dataPath);
        Debug.Log("Logging events to: " + eventPath);
    }

    void Update()
    {
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;

        UpdateDistance(IRLPos);

        lock (snapLock) { snapDistance = totalDistance; }

        QueueRow();
    }

    // Adds this frame's row. Time uses the same clock as PluxLog, so the two files line up.
    private void QueueRow()
    {
        double now = clock.Elapsed.TotalSeconds;

        // Unchanged pose for a while = headset asleep/off. A single unchanged frame doesn't count,
        // so the pose is compared with the last different one and not just with the previous frame.
        if (IRLPos != lastPos || Rot != lastRot)
        {
            lastPos = IRLPos;
            lastRot = Rot;
            lastPoseChange = now;
        }

        PoseRow row = new PoseRow
        {
            time = now,
            wallClock = DateTime.Now,
            tracked = now - lastPoseChange < frozenAfterSeconds,
            pos = IRLPos,
            rot = Rot,
            curvature = PlaySpaceCurve.Curvature,
            distance = totalDistance
        };

        lock (rowLock) { pendingRows.Add(row); }
    }

    // Runs every frame. Only horizontal (XZ) movement counts, so head bob / crouching
    // doesn't add distance. Movement is only added once the user has moved more than
    // minStepDistance away from the last counted point, which filters head sway while
    // standing still (and turning in place during a 2:1 reset).
    private void UpdateDistance(Vector3 pos)
    {
        Vector2 flat = new Vector2(pos.x, pos.z);

        if (!hasAnchor)
        {
            distanceAnchor = flat;
            hasAnchor = true;
            return;
        }

        float step = Vector2.Distance(flat, distanceAnchor);
        if (step < minStepDistance) return;          // not enough movement yet -> wait

        if (step <= maxStepDistance)
            totalDistance += step;                   // normal walking
        // else: tracking jump/recenter -> skip the jump, but continue from the new position

        distanceAnchor = flat;
    }

    /// <summary>Sets the distance counter back to 0 (e.g. between conditions). Logged as an event.</summary>
    [ContextMenu("Reset Distance")]
    public void ResetDistance()
    {
        LogEvent("Distance reset");   // logs the distance BEFORE resetting
        totalDistance = 0;
        hasAnchor = false;
        lock (snapLock) { snapDistance = 0; }
    }

    public void TrackStartReset()
    {
        LogEvent("2to1 Reset started");
    }

    public void TrackEndReset()
    {
        LogEvent("2to1 Reset stopped");
    }

    private void LogLoop()
    {
        while (running)
        {
            WriteQueuedRows();
            Thread.Sleep(Mathf.Max(10, (int)(logInterval * 1000f)));
        }
    }
    // Writes the queued rows. Pose cells are blank when not tracked, Curvature and DistanceWalked are always filled in.
    private void WriteQueuedRows()
    {
        lock (rowLock)
        {
            List<PoseRow> filled = pendingRows;
            pendingRows = rowsToWrite;
            rowsToWrite = filled;
        }
        if (rowsToWrite.Count == 0) return;

        rowText.Clear();
        foreach (PoseRow row in rowsToWrite)
        {
            rowText.Append(row.time.ToString("F4", CultureInfo.InvariantCulture)).Append(delimiter)
                .Append(row.wallClock.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture)).Append(delimiter) // Wall-clock time
                .Append(row.tracked ? "1" : "0").Append(delimiter); // 1 = headset worn and tracked, 0 = not (pose is left blank when 0)

            AppendPoseValue(row.pos.x, row.tracked);
            AppendPoseValue(row.pos.y, row.tracked);
            AppendPoseValue(row.pos.z, row.tracked);
            AppendPoseValue(row.rot.x, row.tracked);
            AppendPoseValue(row.rot.y, row.tracked);
            AppendPoseValue(row.rot.z, row.tracked);

            rowText.Append(row.curvature.ToString("F4", CultureInfo.InvariantCulture)).Append(delimiter) // Radians per metre walked, + = the curve bends right
                .Append(FormatDistance(row.distance)) // Cumulative
                .AppendLine();
        }

        PoseRow latest = rowsToWrite[rowsToWrite.Count - 1];
        rowsToWrite.Clear();

        lock (writeLock)
        {
            if (dataWriter == null) return;
            dataWriter.Write(rowText.ToString());
        }

        if (logToConsole)
            Debug.Log($"Pos: {latest.pos} Rot: {latest.rot} Distance: {latest.distance:F2} m");   // Latest row only, once per write
    }

    private void AppendPoseValue(float value, bool tracked)
    {
        if (tracked) rowText.Append(value.ToString("F4", CultureInfo.InvariantCulture));
        rowText.Append(delimiter);
    }

    // Events get a time, the event name and the total distance at that moment
    // (so distance between e.g. resets = difference between two event rows)
    public void LogEvent(string eventText)   // CHANGED: public, PluxDataLogger logs here too
    {
        double dist;
        lock (snapLock) { dist = snapDistance; }

        lock (writeLock)
        {
            if (eventWriter == null) return;
            WriteRow(eventWriter, FormatTime(), DateTime.Now.ToString("HH:mm:ss.fff", CultureInfo.InvariantCulture),
                eventText, "", FormatDistance(dist));   // "" = the Value column
        }
    }

    private string FormatTime()
    {
        return (clock.ElapsedMilliseconds / 1000.0).ToString("F3", CultureInfo.InvariantCulture);
    }

    private static string FormatDistance(double metres)
    {
        return metres.ToString("F3", CultureInfo.InvariantCulture);
    }

    private void WriteRow(StreamWriter writer, params string[] fields)
    {
        writer.WriteLine(string.Join(delimiter, fields));
    }

    // Same location in the Editor and in a build. Unity resolves the path at runtime
    // on whichever machine/device is running, so nothing is hardcoded to one PC.
    private string GetFolder()
    {
        return Path.Combine(Application.persistentDataPath, folderName);
    }

    // Right-click the component header in the Inspector -> "Open Log Folder"
    [ContextMenu("Open Log Folder")]
    private void OpenLogFolder()
    {
        string folder = GetFolder();
        Directory.CreateDirectory(folder);
        Application.OpenURL("file://" + folder);
    }

    void OnDestroy()
    {
        CloseFiles();
    }

    void OnApplicationQuit()
    {
        CloseFiles();
    }

    private void CloseFiles()
    {
        running = false;
        if (logThread != null) { logThread.Join(1000); logThread = null; }
        WriteQueuedRows();   // Rows that came in after the log thread's last pass

        // Final total as the last event row (does nothing on the second call, writer is already null)
        lock (snapLock) { snapDistance = totalDistance; }
        LogEvent("Session ended");
        Debug.Log($"Total distance walked: {totalDistance:F2} m");

        lock (writeLock)
        {
            if (dataWriter != null) { dataWriter.Flush(); dataWriter.Close(); dataWriter = null; }
            if (eventWriter != null) { eventWriter.Flush(); eventWriter.Close(); eventWriter = null; }
        }
    }
}
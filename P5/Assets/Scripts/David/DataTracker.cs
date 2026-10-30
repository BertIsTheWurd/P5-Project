using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class DataTracker : MonoBehaviour
{
    public static Vector3 IRLPos;
    public static Vector3 Rot;

    [Header("Logging")]
    [Tooltip("Seconds between each logged row. Higher = fewer entries.")]
    public float logInterval = 0.5f;

    [Tooltip("Column separator. Use ';' if Danish Excel puts everything in one column when opening the file.")]
    public string delimiter = ",";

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
    private float timer;

    void Start()
    {
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;

        string folder = GetFolder();
        Directory.CreateDirectory(folder);

        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        string dataPath = Path.Combine(folder, $"{fileName}_{stamp}.csv");
        string eventPath = Path.Combine(folder, $"{eventFileName}_{stamp}.csv");

        dataWriter = new StreamWriter(dataPath, false, new UTF8Encoding(true)) { AutoFlush = true };
        eventWriter = new StreamWriter(eventPath, false, new UTF8Encoding(true)) { AutoFlush = true };

        WriteRow(dataWriter, "Time", "PosX", "PosY", "PosZ", "RotX", "RotY", "RotZ");
        WriteRow(eventWriter, "Time", "Event");

        Debug.Log("Logging data to: " + dataPath);
        Debug.Log("Logging events to: " + eventPath);
    }

    void FixedUpdate()
    {
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;

        // Only write a row once every logInterval seconds
        timer += Time.fixedDeltaTime;
        if (timer < logInterval) return;
        timer -= logInterval;

        LogData();
    }

    public void TrackStartReset()
    {
        Debug.Log("2to1 Reset started");
        LogEvent("2to1 Reset started");
    }

    public void TrackEndReset()
    {
        Debug.Log("2to1 Reset stopped");
        LogEvent("2to1 Reset stopped");
    }

    private void LogData()
    {
        if (dataWriter == null) return;

        WriteRow(dataWriter,
            FormatTime(),
            IRLPos.x.ToString("F4", CultureInfo.InvariantCulture),
            IRLPos.y.ToString("F4", CultureInfo.InvariantCulture),
            IRLPos.z.ToString("F4", CultureInfo.InvariantCulture),
            Rot.x.ToString("F4", CultureInfo.InvariantCulture),
            Rot.y.ToString("F4", CultureInfo.InvariantCulture),
            Rot.z.ToString("F4", CultureInfo.InvariantCulture)
        );

        if (logToConsole)
            Debug.Log($"Pos: {IRLPos} Rot: {Rot}");
    }

    // Events only get a time and the event name, no position/rotation
    private void LogEvent(string eventText)
    {
        if (eventWriter == null) return;
        WriteRow(eventWriter, FormatTime(), eventText);
    }

    private string FormatTime()
    {
        return Time.time.ToString("F3", CultureInfo.InvariantCulture);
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
        if (dataWriter != null)
        {
            dataWriter.Flush();
            dataWriter.Close();
            dataWriter = null;
        }
        if (eventWriter != null)
        {
            eventWriter.Flush();
            eventWriter.Close();
            eventWriter = null;
        }
    }
}

using System;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;

public class DataTrackerCSV : MonoBehaviour
{
    public static Vector3 IRLPos;
    public static Vector3 Rot;

    [Header("Logging")]
    [Tooltip("Seconds between each logged row. Higher = fewer entries.")]
    public float logInterval = 0.5f;

    [Tooltip("Column separator. Use ';' if Danish Excel puts everything in one column when opening the file.")]
    public string delimiter = ",";

    [Tooltip("Base name of the CSV file (a timestamp is added automatically).")]
    public string fileName = "DataLog";

    [Tooltip("Also print each logged row to the Unity console.")]
    public bool logToConsole = false;

    private StreamWriter writer;
    private float timer;
    private string filePath;

    void Start()
    {
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;

        string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        filePath = Path.Combine(Application.persistentDataPath, $"{fileName}_{stamp}.csv");

        writer = new StreamWriter(filePath, false, new UTF8Encoding(true)) { AutoFlush = true };
        WriteRow("Time", "Frame", "PosX", "PosY", "PosZ", "RotX", "RotY", "RotZ", "Event");

        Debug.Log("Logging data to: " + filePath);
    }

    void FixedUpdate()
    {
        IRLPos = LocationManager.IRLPos;
        Rot = LocationManager.IRLRot;

        // Only write a row once every logInterval seconds
        timer += Time.fixedDeltaTime;
        if (timer < logInterval) return;
        timer -= logInterval;

        LogRow("");
    }

    void TrackStartReset()
    {
        Debug.Log("2to1 Reset started");
        LogRow("2to1 Reset started");
    }

    void TrackEndReset()
    {
        Debug.Log("2to1 Reset stopped");
        LogRow("2to1 Reset stopped");
    }

    private void LogRow(string eventText)
    {
        if (writer == null) return;

        WriteRow(
            Time.time.ToString("F3", CultureInfo.InvariantCulture),
            Time.frameCount.ToString(CultureInfo.InvariantCulture),
            IRLPos.x.ToString("F4", CultureInfo.InvariantCulture),
            IRLPos.y.ToString("F4", CultureInfo.InvariantCulture),
            IRLPos.z.ToString("F4", CultureInfo.InvariantCulture),
            Rot.x.ToString("F4", CultureInfo.InvariantCulture),
            Rot.y.ToString("F4", CultureInfo.InvariantCulture),
            Rot.z.ToString("F4", CultureInfo.InvariantCulture),
            eventText
        );

        if (logToConsole)
            Debug.Log($"Pos: {IRLPos} Rot: {Rot} {eventText}");
    }

    private void WriteRow(params string[] fields)
    {
        writer.WriteLine(string.Join(delimiter, fields));
    }

    void OnDestroy()
    {
        CloseFile();
    }

    void OnApplicationQuit()
    {
        CloseFile();
    }

    private void CloseFile()
    {
        if (writer == null) return;
        writer.Flush();
        writer.Close();
        writer = null;
    }
}

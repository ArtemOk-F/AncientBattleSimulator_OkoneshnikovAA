using System.Collections.Generic;
using System.IO;
using UnityEngine;

public class DriftRecorder : MonoBehaviour
{
    [Header("Targets")]
    [Tooltip("Юниты, чьи позиции пишутся в лог. Порядок важен - первый идёт в колонке unit0, и так далее.")]
    public Unit[] units;
    [Tooltip("Метки колонок (необязательно). Если пусто, используются unit0..unitN.")]
    public string[] unitLabels;

    [Header("Recording")]
    [Tooltip("Интервал записи в игровых секундах.")]
    public float recordInterval = 0.5f;
    [Tooltip("Папка для сохранения CSV. Создаётся относительно корня проекта Unity.")]
    public string outputFolder = "DriftLogs";
    [Tooltip("Если включено, запись идёт только в режиме инференса (Python-тренер не подключён). " +
             "Защищает от создания гигантских CSV во время обучения на миллионы шагов.")]
    public bool skipDuringTraining = true;

    private StreamWriter writer;
    private float nextRecord;
    private string filePath;
    private bool active;

    void Awake()
    {
        if (skipDuringTraining && Unity.MLAgents.Academy.IsInitialized
            && Unity.MLAgents.Academy.Instance.IsCommunicatorOn)
        {
            active = false;
            return;
        }
        active = true;

        string dir = Path.Combine(Application.dataPath, "..", outputFolder);
        Directory.CreateDirectory(dir);
        string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");
        filePath = Path.Combine(dir, $"drift_{stamp}_{GetInstanceID()}.csv");

        writer = new StreamWriter(filePath, false);
        writer.Write("time");
        for (int i = 0; i < units.Length; i++)
        {
            string label = (unitLabels != null && i < unitLabels.Length && !string.IsNullOrEmpty(unitLabels[i]))
                ? unitLabels[i]
                : $"unit{i}";
            writer.Write($",{label}_x,{label}_y");
        }
        writer.WriteLine();
        writer.Flush();

        Debug.Log($"[DriftRecorder] Лог сохраняется в {filePath}");
        nextRecord = 0f;
    }

    void Update()
    {
        if (!active) return;
        if (units == null || units.Length == 0) return;
        if (Time.time < nextRecord) return;
        nextRecord = Time.time + recordInterval;

        writer.Write(Time.time.ToString("F2"));
        foreach (var u in units)
        {
            if (u == null)
            {
                writer.Write(",NaN,NaN");
                continue;
            }
            Vector3 p = u.transform.position;
            writer.Write($",{p.x:F3},{p.y:F3}");
        }
        writer.WriteLine();
        writer.Flush();
    }

    void OnDestroy()
    {
        if (writer == null) return;
        writer.Close();
        writer = null;
        Debug.Log($"[DriftRecorder] Запись остановлена. Файл: {filePath}");
    }

    void OnApplicationQuit()
    {
        OnDestroy();
    }
}

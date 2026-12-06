using UnityEngine;

public class PhalanxArena : MonoBehaviour
{
    [Header("Teams")]
    public BlueAgent[] blueTeam;
    public BlueAgent[] redTeam;

    [Header("Episode End Conditions")]
    [Tooltip("Максимальная длительность эпизода в игровых секундах.")]
    public float maxEpisodeTime = 60f;
    [Tooltip("Завершить эпизод, когда одна из команд полностью мертва.")]
    public bool endOnTeamWipe = true;

    [Header("Spawn Randomization")]
    [Tooltip("Случайный сдвиг позиции от запомненной исходной точки, в юнитах.")]
    public float positionJitter = 0f;
    [Tooltip("Случайный поворот относительно исходной ориентации, в градусах.")]
    public float rotationJitter = 0f;

    [Header("Debug")]
    public bool verboseLogs = true;

    [Header("Counter UI")]
    [Tooltip("Показывать на экране счётчик живых и павших по командам.")]
    public bool showCounter = true;
    [Tooltip("Подписи команд в счётчике.")]
    public string blueLabel = "Синие";
    public string redLabel = "Красные";
    [Tooltip("Размер шрифта счётчика.")]
    public int counterFontSize = 26;

    private Vector3[] blueInitialPos;
    private Quaternion[] blueInitialRot;
    private Vector3[] redInitialPos;
    private Quaternion[] redInitialRot;

    private float episodeStartTime;
    private bool episodeActive;

    void Awake()
    {
        CacheInitialTransforms();
    }

    void Start()
    {
        ResetEpisode();
    }

    private void CacheInitialTransforms()
    {
        if (blueTeam != null)
        {
            blueInitialPos = new Vector3[blueTeam.Length];
            blueInitialRot = new Quaternion[blueTeam.Length];
            for (int i = 0; i < blueTeam.Length; i++)
            {
                if (blueTeam[i] == null || blueTeam[i].blueUnit == null) continue;
                blueInitialPos[i] = blueTeam[i].blueUnit.transform.position;
                blueInitialRot[i] = blueTeam[i].blueUnit.transform.rotation;
            }
        }
        if (redTeam != null)
        {
            redInitialPos = new Vector3[redTeam.Length];
            redInitialRot = new Quaternion[redTeam.Length];
            for (int i = 0; i < redTeam.Length; i++)
            {
                if (redTeam[i] == null || redTeam[i].blueUnit == null) continue;
                redInitialPos[i] = redTeam[i].blueUnit.transform.position;
                redInitialRot[i] = redTeam[i].blueUnit.transform.rotation;
            }
        }
        if (verboseLogs) Debug.Log("[PhalanxArena] Исходные позиции команд закэшированы.");
    }

    void Update()
    {
        if (!episodeActive) return;

        bool blueAlive = IsTeamAlive(blueTeam);
        bool redAlive = IsTeamAlive(redTeam);
        float elapsed = Time.time - episodeStartTime;

        bool finished = false;
        string reason = "";

        if (endOnTeamWipe && (!blueAlive || !redAlive))
        {
            finished = true;
            if (!blueAlive && !redAlive) reason = "обе команды уничтожены";
            else if (!blueAlive) reason = "Синие повержены, Красные победили";
            else reason = "Красные повержены, Синие победили";
        }
        else if (elapsed >= maxEpisodeTime)
        {
            finished = true;
            reason = "таймаут эпизода";
        }

        if (finished)
        {
            if (verboseLogs) Debug.Log($"[PhalanxArena] Эпизод завершён ({elapsed:F1}s): {reason}");
            EndAllEpisodes();
            ResetEpisode();
        }
    }

    private bool IsTeamAlive(BlueAgent[] team)
    {
        if (team == null) return false;
        foreach (var a in team)
        {
            if (a == null || a.blueUnit == null || a.blueUnit.health == null) continue;
            if (!a.blueUnit.health.IsDead) return true;
        }
        return false;
    }

    private int CountAlive(BlueAgent[] team, out int total)
    {
        total = 0;
        int alive = 0;
        if (team == null) return 0;
        foreach (var a in team)
        {
            if (a == null || a.blueUnit == null || a.blueUnit.health == null) continue;
            total++;
            if (!a.blueUnit.health.IsDead) alive++;
        }
        return alive;
    }

    private GUIStyle counterStyle;

    private void OnGUI()
    {
        if (!showCounter) return;

        if (counterStyle == null)
        {
            counterStyle = new GUIStyle(GUI.skin.label);
            counterStyle.fontStyle = FontStyle.Bold;
        }
        counterStyle.fontSize = counterFontSize;

        int blueAlive = CountAlive(blueTeam, out int blueTotal);
        int redAlive = CountAlive(redTeam, out int redTotal);
        int blueDead = blueTotal - blueAlive;
        int redDead = redTotal - redAlive;
        float elapsed = episodeActive ? Time.time - episodeStartTime : 0f;

        float w = 360f, h = 132f;
        GUI.color = new Color(0f, 0f, 0f, 0.5f);
        GUI.DrawTexture(new Rect(8, 8, w, h), Texture2D.whiteTexture);
        GUI.color = Color.white;

        counterStyle.normal.textColor = new Color(0.4f, 0.7f, 1f);
        GUI.Label(new Rect(20, 14, w, 40),
                  $"{blueLabel}: живых {blueAlive}/{blueTotal}, павших {blueDead}", counterStyle);

        counterStyle.normal.textColor = new Color(1f, 0.45f, 0.45f);
        GUI.Label(new Rect(20, 54, w, 40),
                  $"{redLabel}: живых {redAlive}/{redTotal}, павших {redDead}", counterStyle);

        counterStyle.normal.textColor = Color.white;
        var small = new GUIStyle(counterStyle) { fontSize = Mathf.RoundToInt(counterFontSize * 0.7f) };
        GUI.Label(new Rect(20, 96, w, 32), $"Эпизод: {elapsed:F0} c", small);
    }

    private void EndAllEpisodes()
    {
        if (blueTeam != null) foreach (var a in blueTeam) if (a != null) a.EndEpisode();
        if (redTeam != null) foreach (var a in redTeam) if (a != null) a.EndEpisode();
    }

    private void ResetEpisode()
    {
        RestoreTeamPositions(blueTeam, blueInitialPos, blueInitialRot);
        RestoreTeamPositions(redTeam, redInitialPos, redInitialRot);

        episodeStartTime = Time.time;
        episodeActive = true;
        if (verboseLogs) Debug.Log("[PhalanxArena] Новый эпизод запущен, позиции сброшены.");
    }

    private void RestoreTeamPositions(BlueAgent[] team, Vector3[] initPos, Quaternion[] initRot)
    {
        if (team == null || initPos == null) return;
        for (int i = 0; i < team.Length; i++)
        {
            if (team[i] == null || team[i].blueUnit == null) continue;
            Vector3 pos = initPos[i];
            Quaternion rot = initRot[i];
            if (positionJitter > 0f)
            {
                Vector2 jit = Random.insideUnitCircle * positionJitter;
                pos += new Vector3(jit.x, jit.y, 0);
            }
            if (rotationJitter > 0f)
            {
                rot *= Quaternion.Euler(0, 0, Random.Range(-rotationJitter, rotationJitter));
            }
            team[i].blueUnit.transform.SetPositionAndRotation(pos, rot);
        }
    }
}

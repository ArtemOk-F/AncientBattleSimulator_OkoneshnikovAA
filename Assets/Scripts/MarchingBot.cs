using UnityEngine;

public class MarchingBot : MonoBehaviour
{
    [Header("References")]
    public Unit unit;
    public Transform startPoint;
    public Transform finishLine;

    [Header("Sprint Pattern")]
    [Tooltip("Вероятность включить спринт при очередной перепроверке.")]
    [Range(0f, 1f)] public float sprintProbability = 0.3f;
    [Tooltip("Интервал перепроверки решения о спринте, в секундах.")]
    public float sprintDecisionInterval = 1.5f;

    public event System.Action OnReachedFinish;

    private bool isSprinting;
    private float nextSprintDecision;

    void Start()
    {
        if (unit == null) unit = GetComponent<Unit>();
        ResetToStart();
    }

    void Update()
    {
        if (unit == null || unit.health == null || unit.health.IsDead) return;

        if (Time.time >= nextSprintDecision)
        {
            nextSprintDecision = Time.time + sprintDecisionInterval;
            isSprinting = Random.value < sprintProbability;
        }

        unit.Move(unit.transform.up, isSprinting);

        if (finishLine != null && unit.transform.position.x >= finishLine.position.x)
        {
            OnReachedFinish?.Invoke();
            ResetToStart();
        }
    }

    public void ResetToStart()
    {
        if (startPoint != null)
        {
            unit.transform.SetPositionAndRotation(startPoint.position, startPoint.rotation);
        }
        unit.ResetUnit();
        if (unit.health != null) unit.health.ResetHealth();
        isSprinting = false;
        nextSprintDecision = Time.time + sprintDecisionInterval;
    }
}

using UnityEngine;

public class Spear : MonoBehaviour
{
    public Unit owner;


    [Header("Spear Settings")]
    public Vector3 passiveSpearScale = new Vector3(0.1f, 0.1f, 1f);
    public Vector3 activeSpearScale = new Vector3(0.12f, 0.12f, 1f);

    [Header("Spear Perspective Scales")]
    public Vector3 upScale = new Vector3(0.14f, 0.14f, 1f);
    public Vector3 downScale = new Vector3(0.12f, 0.12f, 1f);
    public Vector3 sideScale = new Vector3(0.13f, 0.13f, 1f);

    public float returnSpeed = 10f;
    public Vector3 passiveSpearPosition = new Vector3(0.1f, 0, 0);
    public Quaternion passiveSpearRotation = Quaternion.Euler(0, 0, -90);
    public float attackDuration = 0.5f;
    public float attackSpeed = 20f;

    private enum SpearState { Passive, Attacking, Returning }
    private SpearState spearState = SpearState.Passive;

    private float attackTimer;
    private Collider2D spearCollider;

    private Vector3 attackTargetPosition;
    private Quaternion attackTargetRotation;

    private SpearDamage spearDamage;

    public int attackType = -1; 

    void Awake()
    {
        spearCollider = GetComponent<Collider2D>();
        spearDamage = GetComponent<SpearDamage>();

        var rb = GetComponent<Rigidbody2D>();
        string colliderInfo = spearCollider != null
            ? $"{spearCollider.GetType().Name} trigger={spearCollider.isTrigger} enabled={spearCollider.enabled}"
            : "NULL";
        string rbInfo = rb != null
            ? $"{rb.bodyType} simulated={rb.simulated}"
            : "NULL";
        Debug.Log($"[Spear:{transform.root.name}/{name}] Awake: collider={colliderInfo}, rb={rbInfo}, layer={LayerMask.LayerToName(gameObject.layer)}, active={gameObject.activeInHierarchy}");

        if (spearCollider != null)
            spearCollider.enabled = false;
    }

    public void SetOwner(Unit unitOwner)
    {
        owner = unitOwner;
        if (spearDamage == null)
            spearDamage = GetComponent<SpearDamage>();
        if (spearDamage != null)
            spearDamage.owner = owner;
    }

    public void ResetSpear()
    {
        Debug.Log($"[Spear:{transform.root.name}/{name}] Attack call, spearCollider.enabled={spearCollider.enabled}, owner={owner?.name}");

        transform.localPosition = passiveSpearPosition;
        transform.localRotation = passiveSpearRotation;
        transform.localScale = passiveSpearScale;
        spearState = SpearState.Passive;
        if (spearCollider != null)
            spearCollider.enabled = false;
    }



    public void Attack(Vector3 targetPosition, Quaternion targetRotation)
    {
        Debug.Log($"[Spear:{transform.root.name}/{name}] Attack call, spearCollider.enabled={spearCollider.enabled}, owner={owner?.name}");

        if (spearState != SpearState.Passive) return;

        spearState = SpearState.Attacking;
        attackTimer = attackDuration;

        attackTargetPosition = targetPosition;
        attackTargetRotation = targetRotation;

        transform.localScale = activeSpearScale;

        float angle = targetRotation.eulerAngles.z;
        if (Mathf.Abs(angle - 45f) < 10f) attackType = 0;      
        else if (Mathf.Abs(angle) < 15f) attackType = 1;     
        else if (Mathf.Abs(angle - 315f) < 10f || Mathf.Abs(angle + 45f) < 10f) attackType = 2;
        else attackType = -1;

        if (spearDamage != null)
        {
            spearDamage.attackType = attackType;
            spearDamage.owner = owner;
        }

        if (spearCollider != null)
            spearCollider.enabled = true;

        Debug.Log($"[Spear:{transform.root.name}/{name}] After enable: collider.enabled={spearCollider?.enabled}, worldPos={transform.position}, layer={LayerMask.LayerToName(gameObject.layer)}");
    }


    void Update()
    {
        switch (spearState)
        {
            case SpearState.Attacking:
                transform.localPosition = Vector3.MoveTowards(
                    transform.localPosition, attackTargetPosition, attackSpeed * Time.deltaTime);

                transform.localRotation = Quaternion.RotateTowards(
                    transform.localRotation, attackTargetRotation, attackSpeed * 100f * Time.deltaTime);

                attackTimer -= Time.deltaTime;

                if (Vector3.Distance(transform.localPosition, attackTargetPosition) < 0.01f &&
                    Quaternion.Angle(transform.localRotation, attackTargetRotation) < 1f)
                {
                    if (spearCollider != null)
                        spearCollider.enabled = false;

                    if (attackTimer <= 0f)
                        ReturnSpear();
                }
                break;

            case SpearState.Returning:
                transform.localPosition = Vector3.MoveTowards(transform.localPosition, passiveSpearPosition, returnSpeed * Time.deltaTime);
                transform.localRotation = Quaternion.RotateTowards(transform.localRotation, passiveSpearRotation, returnSpeed * 100f * Time.deltaTime);

                if (Vector3.Distance(transform.localPosition, passiveSpearPosition) < 0.01f &&
                    Quaternion.Angle(transform.localRotation, passiveSpearRotation) < 1f)
                {
                    transform.localPosition = passiveSpearPosition;
                    transform.localRotation = passiveSpearRotation;
                    transform.localScale = passiveSpearScale;
                    spearState = SpearState.Passive;
                }
                break;
        }
    }

    public void ReturnSpear()
    {
        spearState = SpearState.Returning;

        if (spearCollider != null)
            spearCollider.enabled = false;
    }
}

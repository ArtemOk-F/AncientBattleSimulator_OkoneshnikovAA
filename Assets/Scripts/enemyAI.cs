using UnityEngine;

public class EnemyAI : Unit
{
    [Header("Targets & Layers")]
    public Transform target;
    public LayerMask allyLayer;

    [Header("Distances")]
    public float stopDistance = 1.5f;
    public float avoidRadius = 1f;

    [Header("Weights")]
    public float avoidStrength = 1f;

    [Header("Обход препятствий")]
    public LayerMask wallLayer;
    public float wallCheckDistance = 0.6f;

    float shieldReactCooldown = 3f, lastShieldReactTime = -999f;
    float shieldResetTime = 2f, shieldReactTimer;
    bool shieldActive;
    bool shouldFlank;
    float flankDuration = 1.5f, flankTimer;
    int flankSide;
    private SpearDamage spearDamage;
    Vector2 targetOffset;

    void Start()
    {
        float a = Random.Range(0, 360) * Mathf.Deg2Rad;
        targetOffset = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.5f;
        flankSide = Random.Range(0, 2) * 2 - 1;
    }

    protected override void Awake()
    {
        base.Awake();
        health.OnDamageTaken += ReactToDamage;
        OnAttackBlocked += ReactToBlock;
        spearDamage = spear.GetComponent<SpearDamage>();
        if (spearDamage != null)
            spearDamage.OnBlocked += ReactToBlock;
        spear = GetComponentInChildren<Spear>();
        if (spear != null)
            spear.SetOwner(this);
    }

    void OnDestroy()
    {
        if (spearDamage != null)
            spearDamage.OnBlocked -= ReactToBlock;
    }

    void OnEnable()
    {
        health.OnDamageTaken += ReactToDamage;
        OnAttackBlocked += ReactToBlock;
    }

    void OnDisable()
    {
        health.OnDamageTaken -= ReactToDamage;
        OnAttackBlocked -= ReactToBlock;
    }

    protected override void Update()
    {
        base.Update();

        if (shieldActive && (shieldReactTimer -= Time.deltaTime) <= 0)
        { shield.SetShieldPosition(0); shieldActive = false; }

        if (target == null) return;
        var player = target.GetComponent<Unit>(); if (!player) return;
        float dist = Vector2.Distance(transform.position, target.position);
        bool blocked = IsBlockedByShield(player);
        bool allyInFront = IsAllyInFront();
        bool mustMove = dist > stopDistance || blocked || shouldFlank || allyInFront;

        if (mustMove)
        {
            Vector2 toTar = ((Vector2)target.position + targetOffset - (Vector2)transform.position).normalized;
            Vector2 move = toTar;

            if (dist > stopDistance * 1.8f)
            {
                move = toTar;
            }
            else if (blocked || shouldFlank)
            {
                Vector2 side = new Vector2(-toTar.y, toTar.x).normalized * flankSide;
                Vector2 flankDir = Vector2.Lerp(toTar, side, 1f).normalized;

                if (!IsWallInDirection(flankDir))
                {
                    move = flankDir;
                }
                else
                {
                    flankSide = -flankSide;
                    Vector2 altSide = new Vector2(-toTar.y, toTar.x).normalized * flankSide;
                    Vector2 altDir = Vector2.Lerp(toTar, altSide, 1f).normalized;
                    move = IsWallInDirection(altDir) ? toTar : altDir;
                }
            }

            float flankSpeedMultiplier = (shouldFlank ? 0.5f : 1f);
            move = (move * avoidStrength).normalized * flankSpeedMultiplier;

            bool shouldSprint = dist > stopDistance * 2.5f;
            Move(move, shouldSprint);
        }

        if (shouldFlank && (flankTimer -= Time.deltaTime) <= 0)
        {
            shouldFlank = false;
        }

        RotateTowardsTarget();
        if (dist < attackRange * 11f && !blocked)
        {
            Attack(1);
        }
    }

    void ReactToDamage()
    {
        if (Time.time - lastShieldReactTime < shieldReactCooldown) return;
        lastShieldReactTime = Time.time;
        shield.SetShieldPosition(1);
        shieldActive = true;
        shieldReactTimer = shieldResetTime;
    }

    void ReactToBlock()
    {
        shouldFlank = true;
        flankTimer = flankDuration;
        flankSide = -flankSide;
        Debug.Log("Все атаки исчерпаны — флангую");
    }

    bool IsWallInDirection(Vector2 dir)
    {
        RaycastHit2D hit = Physics2D.Raycast(transform.position, dir, wallCheckDistance, wallLayer);
        return hit.collider != null;
    }

    bool IsAllyInFront()
    {
        Vector2 forward = transform.up;
        RaycastHit2D hit = Physics2D.Raycast(transform.position, forward, stopDistance, allyLayer);
        return hit.collider != null && hit.collider.gameObject != gameObject;
    }

    bool IsBlockedByShield(Unit p)
    {
        if (!p.shield) return false;
        Vector2 toMe = (Vector2)transform.position - (Vector2)p.transform.position;
        return Vector2.Angle(p.shield.transform.up, toMe) < 45f;
    }

    void RotateTowardsTarget()
    {
        if (health != null && health.IsDead) return;
        Vector2 dir = ((Vector2)target.position - (Vector2)transform.position).normalized;
        float ang = Vector2.SignedAngle(transform.up, dir);
        float z = Mathf.LerpAngle(transform.eulerAngles.z, transform.eulerAngles.z + ang, Time.deltaTime * rotateSpeed);
        transform.eulerAngles = new Vector3(0, 0, z);
    }
}

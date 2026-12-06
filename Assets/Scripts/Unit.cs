using UnityEngine;
using System;

public class Unit : MonoBehaviour
{
    [Header("References")]
    public Spear spear;
    public Shield shield;
    public Health health;

    [Header("Team")]
    public int team = 0;

    [Header("Movement")]
    public float moveSpeed = 3f;
    public float sprintMultiplier = 2f;
    public float rotateSpeed = 100f;

    [Header("Stamina")]
    public float maxStamina = 5f;
    public float staminaRegenRate = 1f;
    public float staminaConsumptionRate = 1f;
    [HideInInspector] public float currentStamina;

    [HideInInspector] public bool isExhausted = false;

    [Header("Attack")]
    public float attackRange = 1f;
    public float attackCooldown = 1f;
    private float lastAttackTime;

    public event System.Action OnAttackBlocked;

    private bool isSprinting = false;

    protected virtual void Awake()
    {
        currentStamina = maxStamina;
        isSprinting = false;
        isExhausted = false;
        if (spear != null)
            spear.SetOwner(this);
    }

    protected virtual void Update()
    {
        if (currentStamina <= 0.1f)
        {
            isExhausted = true;
        }
        else if (currentStamina >= maxStamina * 0.5f)
        {
            isExhausted = false;
        }
    }

    protected virtual void LateUpdate()
    {
        if (!isSprinting && currentStamina < maxStamina)
        {
            currentStamina = Mathf.Min(maxStamina, currentStamina + staminaRegenRate * Time.deltaTime);
        }
        isSprinting = false;
    }

    public void ResetUnit()
    {
        spear?.ResetSpear();
        shield?.ResetShield();
        currentStamina = maxStamina;
        isExhausted = false;
        lastAttackTime = -attackCooldown;
    }

    public void Move(Vector2 direction, bool sprint)
    {
        if (health != null && health.IsDead) return;

        float speed = moveSpeed;
        float moveDir = Vector2.Dot(direction.normalized, transform.up);

        if (moveDir > 0.5f)
            speed *= 1.0f;
        else if (moveDir < -0.5f)
            speed *= 0.5f;

        bool canSprint = sprint && direction.sqrMagnitude > 0.01f && !isExhausted;

        if (canSprint)
        {
            speed *= sprintMultiplier;
            currentStamina = Mathf.Max(0f, currentStamina - staminaConsumptionRate * Time.deltaTime);
            isSprinting = true;
        }

        transform.Translate(direction * speed * Time.deltaTime, Space.World);
    }

    public void Rotate(float angle)
    {
        if (health != null && health.IsDead) return;
        transform.Rotate(0, 0, angle * rotateSpeed * Time.deltaTime);
    }

    public void Attack(int attackType)
    {
        if (health != null && health.IsDead) return;
        if (Time.time < lastAttackTime + attackCooldown) return;
        lastAttackTime = Time.time;

        Vector3 attackPosition = Vector3.zero;
        Quaternion attackRotation = Quaternion.identity;

        if (attackType == 0 && shield?.GetShieldPosition() == 0)
        {
            attackPosition = new Vector3(0f, attackRange * 0.65f, 0);
            attackRotation = Quaternion.Euler(0, 0, 45);
        }
        else if (attackType == 1 && shield?.GetShieldPosition() != 2)
        {
            attackPosition = new Vector3(attackRange * 0.1f, attackRange, 0);
            attackRotation = Quaternion.Euler(0, 0, 5);
        }
        else if (attackType == 2)
        {
            attackPosition = new Vector3(attackRange * 0.65f, attackRange * 0.45f, 0);
            attackRotation = Quaternion.Euler(0, 0, -35);
        }
        else
        {
            return;
        }

        spear?.Attack(attackPosition, attackRotation);
    }

    public void NotifyAttackBlocked()
    {
        OnAttackBlocked?.Invoke();
    }
}

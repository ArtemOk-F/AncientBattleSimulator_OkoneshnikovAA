using UnityEngine;
using System;

public class SpearDamage : MonoBehaviour
{
    public Unit owner;
    public event Action OnBlocked;
    public int attackType;

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (owner == null)
        {
            owner = GetComponentInParent<Unit>();
            if (owner == null) return;
        }
        var targetUnit = other.GetComponentInParent<Unit>();
        if (targetUnit == null) return;
        if (targetUnit == owner) return;

        if (targetUnit.team == owner.team) return;

        if (targetUnit.shield != null)
        {
            Vector2 attackDir = (transform.position - targetUnit.transform.position).normalized;
            Vector2 shieldForward = targetUnit.shield.transform.up;
            float dot = Vector2.Dot(attackDir, shieldForward);
            if (dot > 0.7f)
            {
                OnBlocked?.Invoke();
                owner.NotifyAttackBlocked();
                return;
            }
        }

        var health = targetUnit.GetComponent<Health>();
        if (health == null) return;

        const int damage = 1;
        health.TakeDamage(damage);
    }
}

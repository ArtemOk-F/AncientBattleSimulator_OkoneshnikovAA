using UnityEngine;
using System;

public class Health : MonoBehaviour
{
    [Header("Настройки здоровья")]
    public int maxHealth = 3;
    private int currentHealth;
    private bool isDead = false;

    public event Action OnDamageTaken;
    public event Action OnDeath;

    public int Max => maxHealth;
    public int Current => currentHealth;
    public bool IsDead => isDead;

    private void Awake()
    {
        currentHealth = maxHealth;
        isDead = false;
    }

    public void ResetHealth()
    {
        currentHealth = maxHealth;
        isDead = false;
        SetCollidersEnabled(true);
        OnDamageTaken?.Invoke();
    }

    private void SetCollidersEnabled(bool enabled)
    {
        var colliders = GetComponentsInChildren<Collider2D>(includeInactive: true);
        foreach (var c in colliders) c.enabled = enabled;
    }


    public void TakeDamage(int amount)
    {
        if (isDead) return;
        currentHealth -= amount;
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);

        Debug.Log($"{gameObject.name} получил урон. Текущее здоровье: {currentHealth}");

        OnDamageTaken?.Invoke();

        if (currentHealth <= 0 && !isDead)
        {
            Die();
        }
    }

    private void Die()
    {
        if (isDead) return;
        isDead = true;

        Debug.Log($"{gameObject.name} погиб!");

        SetCollidersEnabled(false);

        OnDeath?.Invoke();
    }

    public void SetDead()
    {
        if (!isDead)
        {
            currentHealth = 0;
            Die();
        }
    }
}

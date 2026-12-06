using UnityEngine;

public class Shield : MonoBehaviour
{
    public Unit owner;

    [Header("Shield Positioning")]
    public float shieldDistance = 0.5f;
    private int shieldPosition = 0;

    [Header("Shield Switch Settings")]
    public float switchCooldown = 0.5f;      
    private float lastSwitchTime = -Mathf.Infinity;

    private void UpdateShieldPosition()
    {
        Vector3 position = Vector3.zero;
        Quaternion rotation = Quaternion.identity;

        switch (shieldPosition)
        {
            case 0:
                position = new Vector3(-shieldDistance, 0.1f, 0);
                rotation = Quaternion.Euler(0, 0, 90);
                break;
            case 1:
                position = new Vector3(-shieldDistance * 0.7f, shieldDistance * 0.7f, 0);
                rotation = Quaternion.Euler(0, 0, 45);
                break;
            case 2:
                position = new Vector3(0, shieldDistance, 0);
                rotation = Quaternion.identity;
                break;
        }

        transform.localPosition = position;
        transform.localRotation = rotation;
    }

    public int GetShieldPosition()
    {
        return shieldPosition;
    }

    public void ResetShield()
    {
        SetShieldPosition(0);
    }

    public void SetShieldPosition(int newPosition)
    {
        if (owner != null && owner.health != null && owner.health.IsDead) return;
        if (Time.time - lastSwitchTime < switchCooldown) return;

        lastSwitchTime = Time.time;
        shieldPosition = newPosition;
        UpdateShieldPosition();
    }
}

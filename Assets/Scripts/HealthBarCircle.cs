using UnityEngine;
using UnityEngine.UI;

public class HealthBarCircle : MonoBehaviour
{
    [Header("UI компонент круга")]
    public Image healthCircle;

    [Header("Связь с компонентом здоровья")]
    public Health health;
    public Image StaminaCircle;
    public Unit playerUnit;

    private void Update()
    {
        if (playerUnit == null || StaminaCircle == null) return;

        float t = playerUnit.currentStamina / playerUnit.maxStamina;

        StaminaCircle.fillAmount = Mathf.Clamp01(t);
    }


    private void Start()
    {
        if (health != null)
        {
            health.OnDamageTaken += UpdateHealthBar;
            UpdateHealthBar();
        }
    }

    private void OnDestroy()
    {
        if (health != null)
        {
            health.OnDamageTaken -= UpdateHealthBar;
        }
    }

    public void UpdateHealthBar()
    {
        if (healthCircle != null && health != null)
        {
            healthCircle.fillAmount = (float)health.Current / health.Max;
        }
    }

}

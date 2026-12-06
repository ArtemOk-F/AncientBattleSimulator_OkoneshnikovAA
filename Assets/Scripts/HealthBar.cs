using UnityEngine;
using UnityEngine.UI;

public class HealthBar : MonoBehaviour
{
    public Health health; // —сылка на компонент здоровь€
    public Image fillImage; // —сылка на внутренний Fill Image

    private void Update()
    {
        if (health != null && fillImage != null)
        {
            fillImage.fillAmount = (float)health.Current / health.Max;
        }

    }
}

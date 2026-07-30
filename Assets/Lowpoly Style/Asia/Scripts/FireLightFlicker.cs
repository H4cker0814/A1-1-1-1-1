using UnityEngine;

/// <summary>
/// Restores the light-flicker component referenced by the Asia temple prefabs.
/// The original asset package shipped the prefab references without the script.
/// </summary>
[RequireComponent(typeof(Light))]
public class FireLightFlicker : MonoBehaviour
{
    public float MinLightIntensity = 0.5f;
    public float MaxLightIntensity = 2.3f;
    public float AccelerateTime = 0.15f;

    Light fireLight;
    float targetIntensity;
    float intensityVelocity;

    void Awake()
    {
        fireLight = GetComponent<Light>();
        ChooseTarget();
    }

    void Update()
    {
        if (fireLight == null)
            return;

        float smoothTime = Mathf.Max(0.01f, AccelerateTime);
        fireLight.intensity = Mathf.SmoothDamp(
            fireLight.intensity, targetIntensity, ref intensityVelocity, smoothTime);

        if (Mathf.Abs(fireLight.intensity - targetIntensity) < 0.05f)
            ChooseTarget();
    }

    void ChooseTarget()
    {
        targetIntensity = Random.Range(MinLightIntensity, MaxLightIntensity);
    }
}

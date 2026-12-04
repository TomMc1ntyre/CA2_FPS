using UnityEngine;

// CA2 (visual): makes a light flicker/pulse and/or an object gently grow and shrink.
public class Pulse : MonoBehaviour
{
    public Light TargetLight;
    public float LightMin = 0.6f;
    public float LightMax = 2.5f;
    public float ScaleAmount = 0f;     // 0.1 = grows 10%
    public float Speed = 3f;

    private Vector3 _baseScale;

    void Start()
    {
        _baseScale = transform.localScale;
    }

    void Update()
    {
        float wave = (Mathf.Sin(Time.time * Speed) + 1f) * 0.5f;   // 0..1
        if (TargetLight != null) TargetLight.intensity = Mathf.Lerp(LightMin, LightMax, wave);
        if (ScaleAmount > 0f) transform.localScale = _baseScale * (1f + wave * ScaleAmount);
    }
}

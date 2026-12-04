using UnityEngine;

// CA2 (visual): small screen shake. The Gun calls AddShake() on every shot.
public class CameraShake : MonoBehaviour
{
    public float MaxOffset = 0.08f;
    public float Recovery = 6f;

    private Vector3 _startPos;
    private float _trauma;   // 0..1, how much shake is left

    void Start()
    {
        _startPos = transform.localPosition;
    }

    public void AddShake(float amount)
    {
        _trauma = Mathf.Clamp01(_trauma + amount);
    }

    void LateUpdate()
    {
        if (_trauma <= 0f)
        {
            transform.localPosition = _startPos;
            return;
        }
        float shake = _trauma * _trauma;   // squared feels smoother
        transform.localPosition = _startPos + Random.insideUnitSphere * MaxOffset * shake;
        _trauma = Mathf.Max(0f, _trauma - Recovery * Time.unscaledDeltaTime);
    }
}

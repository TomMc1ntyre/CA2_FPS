using UnityEngine;

// CA2 (visual): makes an object float up and down and sway a little, like a hovering drone.
// Put it on a child "Visual" object so the collider and NavMeshAgent on the parent stay still.
public class Hover : MonoBehaviour
{
    public float BobHeight = 0.15f;
    public float BobSpeed = 2.5f;
    public float SwayAngle = 4f;

    private Vector3 _startPos;
    private Quaternion _startRot;
    private float _phase;

    void Start()
    {
        _startPos = transform.localPosition;
        _startRot = transform.localRotation;
        _phase = Random.Range(0f, 10f);   // so a group of drones does not bob in sync
    }

    void Update()
    {
        float t = Time.time * BobSpeed + _phase;
        transform.localPosition = _startPos + Vector3.up * Mathf.Sin(t) * BobHeight;
        transform.localRotation = _startRot * Quaternion.Euler(Mathf.Sin(t * 0.7f) * SwayAngle, 0f, Mathf.Cos(t * 0.5f) * SwayAngle);
    }
}

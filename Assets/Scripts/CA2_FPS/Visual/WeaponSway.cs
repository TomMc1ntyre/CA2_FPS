using UnityEngine;
using UnityEngine.InputSystem;

// CA2 (visual): the held gun lags behind the mouse (sway) and bobs while walking.
// It sits on a "WeaponHolder" object; the Gun's recoil moves the gun model inside it.
public class WeaponSway : MonoBehaviour
{
    public float SwayAmount = 0.0025f;
    public float MaxSway = 0.06f;
    public float SwaySmooth = 8f;
    public float BobAmount = 0.025f;
    public float BobSpeed = 9f;
    public CharacterController Body;     // used to know if the player is walking

    private Vector3 _startPos;
    private float _bobTimer;

    void Start()
    {
        _startPos = transform.localPosition;
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;
        if (Mouse.current == null) return;

        // sway: move the gun against the mouse movement
        Vector2 delta = Mouse.current.delta.ReadValue();
        Vector3 sway = new Vector3(-delta.x, -delta.y, 0) * SwayAmount;
        sway = Vector3.ClampMagnitude(sway, MaxSway);

        // bob: a figure-of-eight while moving on the ground
        Vector3 bob = Vector3.zero;
        if (Body != null && Body.isGrounded)
        {
            Vector3 flat = Body.velocity;
            flat.y = 0f;
            float speed = flat.magnitude;
            if (speed > 0.5f)
            {
                _bobTimer += Time.deltaTime * BobSpeed * Mathf.Clamp(speed / 5f, 0.6f, 1.6f);
                bob = new Vector3(Mathf.Cos(_bobTimer) * BobAmount, Mathf.Abs(Mathf.Sin(_bobTimer)) * BobAmount, 0);
            }
        }

        transform.localPosition = Vector3.Lerp(transform.localPosition, _startPos + sway + bob, Time.deltaTime * SwaySmooth);
    }
}

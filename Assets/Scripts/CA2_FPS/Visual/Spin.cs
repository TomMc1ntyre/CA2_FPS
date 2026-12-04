using UnityEngine;

// CA2 (visual): spins an object around an axis (fans, rotors, the reactor rings).
public class Spin : MonoBehaviour
{
    public Vector3 DegreesPerSecond = new Vector3(0, 90, 0);

    void Update()
    {
        transform.Rotate(DegreesPerSecond * Time.deltaTime, Space.Self);
    }
}

using UnityEngine;

// CA2: health and ammo pickups (optional extension in the brief).
// Same idea as the class ItemBehaviour/HealthBehaviour, but using a trigger
// so the player walks through it instead of bumping into it.
public enum PickupType { Health, Ammo }

public class Pickup : MonoBehaviour
{
    public PickupType Type = PickupType.Health;
    public int Amount = 25;
    public AudioClip PickupSound;
    [Tooltip("0 = one use. More than 0 = comes back after this many seconds (stops the player running out of ammo).")]
    public float RespawnTime = 0f;

    private bool _available = true;
    private Vector3 _startPos;

    void Start()
    {
        _startPos = transform.position;
    }

    void Update()
    {
        // spin and bob so the player notices it
        transform.Rotate(0, 90f * Time.deltaTime, 0, Space.World);
        transform.position = _startPos + Vector3.up * Mathf.Sin(Time.time * 3f) * 0.15f;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!_available || !other.CompareTag("Player") || GameManager.Instance == null) return;

        if (Type == PickupType.Health)
        {
            if (GameManager.Instance.Health >= GameManager.Instance.MaxHealth) return;   // do not waste it
            GameManager.Instance.HealPlayer(Amount);
            GameManager.Instance.ShowMessage("+" + Amount + " health", 1.5f);
        }
        else
        {
            Gun gun = other.GetComponentInChildren<Gun>();
            if (gun == null) return;
            gun.AddAmmo(Amount);
            GameManager.Instance.ShowMessage("+" + Amount + " ammo", 1.5f);
        }

        if (PickupSound != null) AudioSource.PlayClipAtPoint(PickupSound, transform.position);

        if (RespawnTime > 0f) StartCoroutine(Respawn());
        else Destroy(gameObject);
    }

    // hide the pickup, wait, then show it again
    System.Collections.IEnumerator Respawn()
    {
        _available = false;
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = false;
        yield return new WaitForSeconds(RespawnTime);
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = true;
        _available = true;
    }
}

using UnityEngine;

// CA2: the mission objective. It is protected by a shield until the final wave is cleared,
// then the player shoots it until it is destroyed and the mission is complete.
public class ReactorCore : MonoBehaviour, IDamageable
{
    public int MaxHealth = 15;
    public GameObject Shield;               // visible shield bubble
    public Transform SpinningPart;
    public Renderer CoreRenderer;
    public GameObject ExplosionEffectPrefab;
    public AudioClip HitSound;
    public AudioClip ExplodeSound;

    private int _health;
    private bool _shielded = true;
    private AudioSource _audio;

    void Start()
    {
        _health = MaxHealth;
        _audio = GetComponent<AudioSource>();
    }

    void Update()
    {
        if (SpinningPart != null) SpinningPart.Rotate(0, 60f * Time.deltaTime, 0);
    }

    public void DropShield()
    {
        _shielded = false;
        if (Shield != null) Shield.SetActive(false);
    }

    public void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection)
    {
        if (_shielded || _health <= 0) return;

        _health -= amount;
        if (HitSound != null && _audio != null) _audio.PlayOneShot(HitSound);

        // the core glows brighter red the more damaged it is
        if (CoreRenderer != null)
        {
            float damage = 1f - (float)_health / MaxHealth;
            CoreRenderer.material.SetColor("_EmissionColor", Color.Lerp(Color.cyan, Color.red, damage) * 1.8f);
        }

        if (GameManager.Instance != null)
            GameManager.Instance.SetObjective("Destroy the reactor core (" + Mathf.Max(_health, 0) + " HP)");

        if (_health <= 0) Explode();
    }

    void Explode()
    {
        if (ExplosionEffectPrefab != null)
            Destroy(Instantiate(ExplosionEffectPrefab, transform.position + Vector3.up, Quaternion.identity), 4f);
        if (ExplodeSound != null) AudioSource.PlayClipAtPoint(ExplodeSound, transform.position);

        if (GameManager.Instance != null)
        {
            GameManager.Instance.AddScore(1000);
            GameManager.Instance.MissionComplete();
        }
        gameObject.SetActive(false);
    }
}

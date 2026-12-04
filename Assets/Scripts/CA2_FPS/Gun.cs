using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

// CA2: Hitscan gun using Physics.Raycast.
// In class (Chapter 8) the player fired bullet Prefabs with Instantiate() and a Rigidbody.
// For an FPS a raycast is more reliable: the hit is instant and cannot miss through walls,
// and the RaycastHit tells us exactly what was hit and where.
public class Gun : MonoBehaviour
{
    [Header("Shooting")]
    public int Damage = 1;
    public float Range = 100f;
    public float FireRate = 0.15f;          // seconds between shots
    public float HitForce = 8f;             // push applied to Rigidbodies that are hit
    public LayerMask ShootableLayers = ~0;  // everything by default

    [Header("Ammunition")]
    public int MagazineSize = 12;
    public int ReserveAmmo = 48;
    public float ReloadTime = 1.2f;

    [Header("Effects (optional)")]
    public ParticleSystem MuzzleFlash;
    public GameObject ImpactEffectPrefab;
    public Transform GunModel;              // kicked back a little for recoil
    public CameraShake Shake;               // small screen shake on each shot
    public AudioClip ShootSound;
    public AudioClip ReloadSound;
    public AudioClip EmptySound;

    // read by the HUD
    public int CurrentAmmo { get; private set; }
    public bool IsReloading { get; private set; }

    private float _nextFireTime;
    private AudioSource _audio;
    private Vector3 _gunRestPosition;

    void Start()
    {
        CurrentAmmo = MagazineSize;
        _audio = GetComponent<AudioSource>();
        if (GunModel != null) _gunRestPosition = GunModel.localPosition;
        UpdateHUD();
    }

    void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing)
            return;

        Mouse mouse = Mouse.current;
        Keyboard kb = Keyboard.current;
        if (mouse == null || kb == null) return;

        // click to fire, or hold the left mouse button for automatic fire
        bool trigger = mouse.leftButton.isPressed || mouse.leftButton.wasPressedThisFrame;
        if (trigger && Time.time >= _nextFireTime && !IsReloading)
        {
            _nextFireTime = Time.time + FireRate;
            if (CurrentAmmo > 0) Shoot();
            else
            {
                PlaySound(EmptySound);
                StartCoroutine(Reload());   // auto reload when empty
            }
        }

        if (kb.rKey.wasPressedThisFrame) StartCoroutine(Reload());

        // ease the gun model back after recoil
        if (GunModel != null)
            GunModel.localPosition = Vector3.Lerp(GunModel.localPosition, _gunRestPosition, Time.deltaTime * 12f);
    }

    void Shoot()
    {
        CurrentAmmo--;
        UpdateHUD();

        if (MuzzleFlash != null) MuzzleFlash.Play();
        PlaySound(ShootSound);
        if (GunModel != null) GunModel.localPosition -= Vector3.forward * 0.06f;   // recoil kick
        if (Shake != null) Shake.AddShake(0.22f);

        // ray from the centre of the camera, straight ahead
        Ray ray = new Ray(transform.position, transform.forward);

        if (Physics.Raycast(ray, out RaycastHit hit, Range, ShootableLayers, QueryTriggerInteraction.Ignore))
        {
            // 1. damage anything that can take damage (enemy, reactor core)
            IDamageable target = hit.collider.GetComponentInParent<IDamageable>();
            if (target != null)
                target.TakeDamage(Damage, hit.point, ray.direction);

            // 2. apply physical force to whatever was hit (crates, barrels, dead enemies)
            if (hit.rigidbody != null && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForceAtPosition(ray.direction * HitForce, hit.point, ForceMode.Impulse);

            // 3. impact particles facing out of the surface
            if (ImpactEffectPrefab != null)
            {
                GameObject fx = Instantiate(ImpactEffectPrefab, hit.point, Quaternion.LookRotation(hit.normal));
                Destroy(fx, 2f);   // managing object build-up, like BulletBehaviour in class
            }
        }
    }

    IEnumerator Reload()
    {
        if (IsReloading || CurrentAmmo == MagazineSize || ReserveAmmo <= 0)
            yield break;

        IsReloading = true;
        UpdateHUD();
        PlaySound(ReloadSound);

        yield return new WaitForSeconds(ReloadTime);

        int needed = MagazineSize - CurrentAmmo;
        int taken = Mathf.Min(needed, ReserveAmmo);
        CurrentAmmo += taken;
        ReserveAmmo -= taken;

        IsReloading = false;
        UpdateHUD();
    }

    // called by AmmoPickup
    public void AddAmmo(int amount)
    {
        ReserveAmmo += amount;
        UpdateHUD();
    }

    void UpdateHUD()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.UpdateAmmo(CurrentAmmo, ReserveAmmo, IsReloading);
    }

    void PlaySound(AudioClip clip)
    {
        if (clip != null && _audio != null) _audio.PlayOneShot(clip);
    }
}

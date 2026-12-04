using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// CA2: Enemy AI as a finite state machine (Patrol -> Chase -> Attack -> Dead).
// Builds on the class EnemyBehaviour (Chapter 9):
//  - the patrol route, the Locations list and the modulo (%) loop are the same idea
//  - the trigger-based "seek" is replaced by detection by range AND line of sight
//  - the enemy now attacks, takes damage from the gun and dies with physics.
public enum EnemyState { Patrol, Chase, Attack, Dead }

[RequireComponent(typeof(NavMeshAgent))]
public class EnemyAI : MonoBehaviour, IDamageable
{
    [Header("Patrol")]
    public Transform PatrolRoute;               // empty object with child points (like class Patrol_Route)
    public List<Transform> Locations = new List<Transform>();
    public float PatrolSpeed = 2f;

    [Header("Detection")]
    public float DetectionRange = 14f;
    public float LoseSightRange = 22f;          // a bit bigger, so the enemy does not flicker between states

    [Header("Chase and attack")]
    public float ChaseSpeed = 4.5f;
    public float AttackRange = 2.2f;
    public int AttackDamage = 10;
    public float AttackCooldown = 1.5f;

    [Header("Health")]
    public int MaxHealth = 3;
    public int ScoreValue = 100;

    [Header("Effects (optional)")]
    public Renderer BodyRenderer;               // flashes white when hit
    public Transform Visual;                    // the model; squashes when hit
    public AudioClip AttackSound;
    public AudioClip HitSound;
    public AudioClip DeathSound;
    public GameObject DeathEffectPrefab;

    public EnemyState State { get; private set; } = EnemyState.Patrol;
    public System.Action<EnemyAI> OnDied;       // spawn triggers listen to this

    private NavMeshAgent _agent;
    private Transform _player;
    private int _locationIndex = 0;
    private int _health;
    private float _nextAttackTime;
    private AudioSource _audio;
    private Color _baseColor;
    private float _flashTimer;
    private float _squash;                      // 1 = just hit, fades to 0
    private Vector3 _visualScale = Vector3.one;

    void Start()
    {
        _agent = GetComponent<NavMeshAgent>();
        _audio = GetComponent<AudioSource>();
        _health = MaxHealth;

        GameObject playerObject = GameObject.FindWithTag("Player");
        if (playerObject != null) _player = playerObject.transform;

        if (BodyRenderer != null) _baseColor = BodyRenderer.material.color;
        if (Visual != null) _visualScale = Visual.localScale;

        InitializePatrolRoute();
        // an enemy with no route (for example one spawned by a trigger) hunts the player straight away
        if (Locations.Count == 0) ChangeState(EnemyState.Chase);
        else ChangeState(EnemyState.Patrol);
    }

    // same as class: fill the list with the child points of the route
    void InitializePatrolRoute()
    {
        if (PatrolRoute == null) return;
        foreach (Transform child in PatrolRoute)
            Locations.Add(child);
    }

    void Update()
    {
        UpdateHitFlash();

        if (State == EnemyState.Dead || _player == null) return;
        if (GameManager.Instance != null && GameManager.Instance.State != GameState.Playing) return;

        float distance = Vector3.Distance(transform.position, _player.position);

        // the state machine: each state decides when to move to another state
        switch (State)
        {
            case EnemyState.Patrol:
                Patrol();
                if (distance < DetectionRange && CanSeePlayer())
                    ChangeState(EnemyState.Chase);
                break;

            case EnemyState.Chase:
                _agent.destination = _player.position;
                if (distance <= AttackRange)
                    ChangeState(EnemyState.Attack);
                else if (distance > LoseSightRange && Locations.Count > 0)
                    ChangeState(EnemyState.Patrol);
                break;

            case EnemyState.Attack:
                FacePlayer();
                if (Time.time >= _nextAttackTime)
                {
                    _nextAttackTime = Time.time + AttackCooldown;
                    PlaySound(AttackSound);
                    if (GameManager.Instance != null)
                        GameManager.Instance.DamagePlayer(AttackDamage);
                }
                if (distance > AttackRange * 1.3f)
                    ChangeState(EnemyState.Chase);
                break;
        }
    }

    void ChangeState(EnemyState newState)
    {
        State = newState;
        switch (newState)
        {
            case EnemyState.Patrol:
                _agent.isStopped = false;
                _agent.speed = PatrolSpeed;
                MoveToNextPatrolLocation();
                break;
            case EnemyState.Chase:
                _agent.isStopped = false;
                _agent.speed = ChaseSpeed;
                break;
            case EnemyState.Attack:
                _agent.isStopped = true;   // stand still and hit the player
                break;
        }
    }

    void Patrol()
    {
        if (!_agent.pathPending && _agent.remainingDistance < 0.3f)
            MoveToNextPatrolLocation();
    }

    // same as class: modulo wraps the index back to 0
    void MoveToNextPatrolLocation()
    {
        if (Locations.Count == 0) return;   // defensive programming
        _agent.destination = Locations[_locationIndex].position;
        _locationIndex = (_locationIndex + 1) % Locations.Count;
    }

    // line of sight: a ray from the enemy's eyes to the player must not hit a wall first
    bool CanSeePlayer()
    {
        Vector3 eyes = transform.position + Vector3.up * 1.5f;
        Vector3 target = _player.position + Vector3.up * 1.0f;
        if (Physics.Linecast(eyes, target, out RaycastHit hit, ~0, QueryTriggerInteraction.Ignore))
            return hit.collider.CompareTag("Player");
        return true;
    }

    void FacePlayer()
    {
        Vector3 direction = _player.position - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(direction), Time.deltaTime * 8f);
    }

    // IDamageable: called by the Gun when a raycast hits this enemy
    public void TakeDamage(int amount, Vector3 hitPoint, Vector3 hitDirection)
    {
        if (State == EnemyState.Dead) return;

        _health -= amount;
        _flashTimer = 0.1f;
        _squash = 1f;
        PlaySound(HitSound);

        if (_health <= 0)
        {
            Die(hitPoint, hitDirection);
        }
        else if (State == EnemyState.Patrol)
        {
            ChangeState(EnemyState.Chase);   // getting shot alerts the enemy
        }
    }

    void Die(Vector3 hitPoint, Vector3 hitDirection)
    {
        State = EnemyState.Dead;
        _agent.enabled = false;

        // stop the hover animation so the body can fall
        Hover hover = GetComponentInChildren<Hover>();
        if (hover != null) hover.enabled = false;
        PlaySound(DeathSound);

        // physics on death: switch the Rigidbody from kinematic to dynamic and knock it over
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.AddForceAtPosition(hitDirection.normalized * 6f + Vector3.up * 2f, hitPoint, ForceMode.Impulse);
        }

        if (DeathEffectPrefab != null)
            Destroy(Instantiate(DeathEffectPrefab, transform.position + Vector3.up, Quaternion.identity), 3f);

        if (GameManager.Instance != null) GameManager.Instance.EnemyKilled(ScoreValue);
        OnDied?.Invoke(this);

        Destroy(gameObject, 4f);
    }

    void UpdateHitFlash()
    {
        // cartoon squash and stretch when hit
        if (Visual != null)
        {
            _squash = Mathf.MoveTowards(_squash, 0f, Time.deltaTime * 5f);
            float s = _squash * 0.25f;
            Visual.localScale = Vector3.Scale(_visualScale, new Vector3(1f + s, 1f - s, 1f + s));
        }

        if (BodyRenderer == null) return;
        if (_flashTimer > 0f)
        {
            _flashTimer -= Time.deltaTime;
            BodyRenderer.material.color = Color.white;
        }
        else
        {
            BodyRenderer.material.color = State == EnemyState.Dead ? _baseColor * 0.3f : _baseColor;
        }
    }

    void PlaySound(AudioClip clip)
    {
        if (clip != null && _audio != null) _audio.PlayOneShot(clip);
    }

    // shows the detection and attack ranges in the Scene view
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, DetectionRange);
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, AttackRange);
    }
}

using System.Collections.Generic;
using UnityEngine;

// CA2: trigger zone that starts an enemy wave.
// When the player walks in: the door behind can lock, enemies spawn at the spawn points,
// and the objective changes. When every enemy of the wave is dead, the exit door opens.
public class EnemySpawnTrigger : MonoBehaviour
{
    [Header("Wave")]
    public GameObject EnemyPrefab;
    public Transform[] SpawnPoints;
    public int EnemiesPerPoint = 1;
    public float DelayBetweenSpawns = 0.6f;

    [Header("Doors")]
    public Door LockBehind;                 // closes when the wave starts (can be empty)
    public Door OpenWhenCleared;            // opens when the wave is dead (can be empty)

    [Header("Objective text")]
    public string WaveObjective = "Destroy all security drones";
    public string ClearedObjective = "Move to the next area";
    public string ClearedMessage = "Area clear - door unlocked";

    [Header("Extra (optional)")]
    public ReactorCore CoreToUnlock;        // the final wave drops the core's shield

    private bool _triggered;
    private readonly List<EnemyAI> _alive = new List<EnemyAI>();
    private int _toSpawn;

    void OnTriggerEnter(Collider other)
    {
        if (_triggered || !other.CompareTag("Player")) return;
        _triggered = true;

        if (LockBehind != null)
        {
            LockBehind.OpenOnPlayerEnter = false;   // locked: no going back until the wave is dead
            LockBehind.Close();
        }

        _toSpawn = SpawnPoints.Length * EnemiesPerPoint;
        int index = 0;
        for (int i = 0; i < EnemiesPerPoint; i++)
        {
            foreach (Transform point in SpawnPoints)
            {
                // spread the spawns out a little in time so they do not all appear at once
                StartCoroutine(SpawnAfter(point, index * DelayBetweenSpawns));
                index++;
            }
        }

        UpdateObjective();
        if (GameManager.Instance != null) GameManager.Instance.ShowMessage("WARNING: drones incoming!", 2.5f);
    }

    System.Collections.IEnumerator SpawnAfter(Transform point, float delay)
    {
        yield return new WaitForSeconds(delay);
        Vector3 offset = new Vector3(Random.Range(-1f, 1f), 0, Random.Range(-1f, 1f));
        GameObject enemyObject = Instantiate(EnemyPrefab, point.position + offset, point.rotation);
        EnemyAI enemy = enemyObject.GetComponent<EnemyAI>();
        enemy.OnDied += HandleEnemyDied;   // listen for this enemy dying
        _alive.Add(enemy);
        _toSpawn--;
    }

    void HandleEnemyDied(EnemyAI enemy)
    {
        _alive.Remove(enemy);
        UpdateObjective();

        if (_alive.Count == 0 && _toSpawn == 0)
        {
            if (OpenWhenCleared != null) OpenWhenCleared.Open();
            if (CoreToUnlock != null) CoreToUnlock.DropShield();
            if (GameManager.Instance != null)
            {
                GameManager.Instance.SetObjective(ClearedObjective);
                GameManager.Instance.ShowMessage(ClearedMessage, 3f);
            }
        }
    }

    void UpdateObjective()
    {
        int remaining = _alive.Count + _toSpawn;
        if (remaining > 0 && GameManager.Instance != null)
            GameManager.Instance.SetObjective(WaveObjective + " (" + remaining + " left)");
    }
}

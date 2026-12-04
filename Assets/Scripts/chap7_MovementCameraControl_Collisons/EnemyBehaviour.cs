using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class EnemyBehaviour : MonoBehaviour
{

    //patrol route and locations
    public Transform PatrolRoute;
    public List<Transform> Locations;
    private int _locationIndex = 0;
    
    //navmesh agent
    private NavMeshAgent _agent;

    //player
    public Transform Player;

    //enemy Lives
    private int _lives = 3;

    //Getter Setter for _lives
    public int EnemyLives
    {
        get { return _lives; }
        private set
        {
            _lives = value;
            //check if _lives is 0
            if (_lives <= 0)
            {
                Destroy(this.gameObject);
                Debug.Log("Enemy dead.");
            }
        }
    }


    void Start()
    {
        //get the player transform;
        Player = GameObject.Find("Player").transform;

        _agent = GetComponent<NavMeshAgent>();
        
        InitializePatrolRoute();
        MoveToNextPatrolLocation();

        
    }

    
    void Update()
    {
        if (_agent.remainingDistance < 0.2f && !_agent.pathPending)
        {
            MoveToNextPatrolLocation();
        }
    }

    void MoveToNextPatrolLocation()
    {
        if (Locations.Count == 0)
            return; // defensive programming

        _agent.destination = Locations[_locationIndex].position;
        _locationIndex = (_locationIndex + 1) % Locations.Count; //%Modulo wraps Locations.Count back to 0
    }


    //adding the List of child Patrol Points
    void InitializePatrolRoute()
    {
        foreach (Transform child in PatrolRoute)
        {
            Locations.Add(child);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.name == "Player")

        {
            // change NavMest destination, when player is detected
            _agent.destination = Player.position;
            Debug.Log("Player detected - attack!");
        }
    }

    //Chapter 9: detecting bullet collisions
    //every time a bullet hits the enemy it loses one life (the EnemyLives setter destroys it at 0)
    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.name == "Bullet(Clone)")
        {
            EnemyLives -= 1;
            Debug.Log("Enemy Hit");
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.name == "Player")
        {   
            //enemy resumes Patrol finds next Location
            MoveToNextPatrolLocation();
            Debug.Log("Player out of range, resume patrol");
        }
    }
}




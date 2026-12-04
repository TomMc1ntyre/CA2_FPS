using UnityEngine;

public class HealthBehaviour : MonoBehaviour
{
    //variable for GameManager, instance of GameBehaviour
    public GameBehaviour GameManager;

    private void Start()
    {
        GameManager = GameObject.Find("GameManager").GetComponent<GameBehaviour>();

    }

    //this event will be triggered when colliding with a RigidBody
    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.name == "Player")
        {
            Destroy(this.transform.gameObject);
            //Debug.Log("Item collected!");
          
            //update GameManager
            GameManager.Health += 10;
        }
    }
}


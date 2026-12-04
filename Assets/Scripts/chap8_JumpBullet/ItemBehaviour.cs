using UnityEngine;

public class ItemBehaviour : MonoBehaviour
{
    //variable for GameManager, instance of GameBehaviour
    public GameBehaviour GameManager;

    private void Start()
    {
        //you could also drag this into the inspector
        GameManager = GameObject.Find("GameManager").GetComponent<GameBehaviour>();

    }

    //this event will be triggered when colliding with a RigidBody
    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.name == "Player")
        {
            Destroy(this.transform.gameObject);
            Debug.Log("Item collected!");
          
            //update GameManager
            GameManager.Items += 1;
        }
    }
}


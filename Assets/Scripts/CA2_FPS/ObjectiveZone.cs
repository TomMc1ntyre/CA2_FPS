using UnityEngine;

// CA2: simple trigger zone that changes the objective text and shows a message once.
public class ObjectiveZone : MonoBehaviour
{
    public string Objective = "Find the door to the warehouse";
    public string Message = "";

    private bool _done;

    void OnTriggerEnter(Collider other)
    {
        if (_done || !other.CompareTag("Player") || GameManager.Instance == null) return;
        _done = true;
        GameManager.Instance.SetObjective(Objective);
        if (Message != "") GameManager.Instance.ShowMessage(Message, 3f);
    }
}

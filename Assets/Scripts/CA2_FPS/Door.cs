using UnityEngine;

// CA2: a sliding door. It can open by itself when the player walks into its trigger zone,
// or be opened and closed by other scripts (for example when a wave of enemies is cleared).
public class Door : MonoBehaviour
{
    public Transform DoorPanel;             // the part that moves
    public Vector3 OpenOffset = new Vector3(0, 4f, 0);
    public float Speed = 3f;
    public bool OpenOnPlayerEnter = true;   // false = locked until Open() is called
    public bool StartOpen = false;
    public AudioClip DoorSound;

    public bool IsOpen { get; private set; }

    private Vector3 _closedPosition;
    private Vector3 _openPosition;
    private AudioSource _audio;

    void Start()
    {
        _audio = GetComponent<AudioSource>();
        _closedPosition = DoorPanel.localPosition;
        _openPosition = _closedPosition + OpenOffset;
        IsOpen = StartOpen;
        if (StartOpen) DoorPanel.localPosition = _openPosition;
    }

    void Update()
    {
        Vector3 target = IsOpen ? _openPosition : _closedPosition;
        DoorPanel.localPosition = Vector3.MoveTowards(DoorPanel.localPosition, target, Speed * Time.deltaTime);
    }

    // trigger zone: the BoxCollider on this object has Is Trigger ticked
    void OnTriggerEnter(Collider other)
    {
        if (OpenOnPlayerEnter && other.CompareTag("Player")) Open();
    }

    public void Open()
    {
        if (IsOpen) return;
        IsOpen = true;
        if (DoorSound != null && _audio != null) _audio.PlayOneShot(DoorSound);
    }

    public void Close()
    {
        if (!IsOpen) return;
        IsOpen = false;
        if (DoorSound != null && _audio != null) _audio.PlayOneShot(DoorSound);
    }
}

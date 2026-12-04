using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerBehaviour : MonoBehaviour
{
    public float MoveSpeed = 10f;
    public float RotateSpeed = 75f;

    private float _vInput;
    private float _hInput;
    
    private Rigidbody _rb;

    //jumping variables
    public float JumpVelocity = 5f;
    private bool _isJumping;

    //jumping variablesfor Ground check
    public float DistanceToGround = 0.1f;
    public LayerMask GroundLayer;
    private CapsuleCollider _col;


    //shooting variables
   // this is where the Prefab we will  Instatiate (clone)
    public GameObject Bullet;
    public float BulletSpeed = 100f;
    private bool _isShooting;

    private GameBehaviour _gameManager;




//a method that checks if player is grounded



// Start is called once before the first execution of Update after the MonoBehaviour is created
void Start()
    {
    
        //acquire access to rb
        _rb = GetComponent<Rigidbody>();

        // get CapsuleCollider
        _col = GetComponent<CapsuleCollider>();

        //retrieve the _gameManager
        _gameManager = GameObject.Find("GameManager").GetComponent<GameBehaviour>();

        
    }

    // onMove gets fired when the keys that are bound in the Input actions are
    // pressed or released. This send a Vector2 variable
    void OnMove(InputValue value)
    {
        Vector2 move = value.Get<Vector2>();
        _vInput = move.y * MoveSpeed;
        _hInput = move.x * RotateSpeed;
        //Debug.LogFormat("X:{0}, Y:{1} ", _vInput, _hInput);
    }


    //if player touches enemy HP gets deducted 1 in gameManager
    void OnCollisionEnter(Collision collision)
    {
        if (collision.gameObject.name == "Enemy")
        {
            _gameManager.Health -= 1; // calls public Health var that triggers the GM setter 
        }
    }

    //isPlayer touching the Grounded LayerMask
    private bool IsGrounded()
    {
        //bottom of the player'capsule collider
        Vector3 capsuleBottom = new Vector3(_col.bounds.center.x, 
            _col.bounds.min.y, _col.bounds.center.z);

        return Physics.CheckCapsule(_col.bounds.center, capsuleBottom,
        DistanceToGround, GroundLayer,
        QueryTriggerInteraction.Ignore);
    }

    //FixedUpdate for Physics calculations
    void FixedUpdate()
    {
        //this moves and rotates the Player
       Vector3 rotation = Vector3.up * _hInput;
        Quaternion angleRot = Quaternion.Euler(rotation * Time.fixedDeltaTime);
        _rb.MovePosition(this.transform.position + this.transform.forward * _vInput * Time.fixedDeltaTime);
        _rb.MoveRotation(_rb.rotation * angleRot);

        //this makes the Player jump
        //with additonal GroundCheck 
        if (IsGrounded() && _isJumping)
            _rb.AddForce(Vector3.up * JumpVelocity, ForceMode.Impulse);
        _isJumping = false;


        //this is a shooting Check
        if (_isShooting)
        {
            GameObject newBullet = Instantiate(Bullet,
            this.transform.position + new Vector3(1, 0, 0),
            this.transform.rotation);
            //get Bullet's RB
            Rigidbody BulletRB = newBullet.GetComponent<Rigidbody>();
            //drive Bullet forward via its RB
            BulletRB.linearVelocity = this.transform.forward * BulletSpeed;
        }
        _isShooting = false;

    }



    //this updates the position using Transform object of Player Object
    void Update()
    {
        //updating private jump Flag -> note |= operator
        _isJumping |= Keyboard.current.spaceKey.wasPressedThisFrame;
        //updating isShooting Flag based on left Mouse Button
        _isShooting |= Mouse.current.leftButton.wasPressedThisFrame;
        
        
    }

}

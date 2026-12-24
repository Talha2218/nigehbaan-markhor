using UnityEngine;

// Manual driving for one MARKHOR unit.
//   W / S        forward / back
//   A / D        step left / right
//   Q / E        turn left / right
//   Left Shift   fast mode
//   Left Ctrl    crouch (slow, low body for inspection)
//   Space        stop and hold position (press again to release)
//   R            return to the start point
// A CharacterController handles slopes, steps and collisions with rocks and vehicles.
[RequireComponent(typeof(CharacterController))]
public class MarkhorController : MonoBehaviour
{
    public string unitName = "MARKHOR-1";
    public float walkSpeed = 2.2f;
    public float fastSpeed = 4.5f;
    public float crouchSpeed = 1.0f;
    public float turnSpeed = 90f;          // degrees per second
    public float acceleration = 6f;
    public float gravity = 20f;

    public bool controlled = true;         // only the selected unit reads the keyboard

    [HideInInspector] public bool holding;     // Space: hold position
    [HideInInspector] public bool crouching;
    [HideInInspector] public bool fast;
    [HideInInspector] public Vector3 planarVelocity;   // read by MarkhorGait
    [HideInInspector] public float turnRate;           // -1..1, read by MarkhorGait

    // Set by MarkhorAI / the test run to "press keys" instead of the keyboard.
    [HideInInspector] public bool demoDrive;
    // While scripted, the AI moves the transform itself (e.g. down the Humvee ramp)
    // and only sets planarVelocity so the legs still animate.
    [HideInInspector] public bool scripted;
    [HideInInspector] public Vector3 demoInput;
    [HideInInspector] public float demoTurn;
    [HideInInspector] public bool demoFast, demoCrouch;

    CharacterController cc;
    float verticalSpeed;
    Vector3 startPos;
    Quaternion startRot;

    public float Speed { get { return planarVelocity.magnitude; } }

    public string State
    {
        get
        {
            if (holding) return "HOLDING";
            if (Speed < 0.1f && Mathf.Abs(turnRate) < 0.1f) return crouching ? "CROUCHED" : "STANDBY";
            if (crouching) return "CROUCH-WALK";
            return fast ? "FAST" : "WALKING";
        }
    }

    void Awake()
    {
        cc = GetComponent<CharacterController>();
        startPos = transform.position;
        startRot = transform.rotation;
    }

    void Update()
    {
        if (scripted) return;
        Vector3 input = Vector3.zero;
        float turn = 0;

        if (demoDrive)
        {
            input = demoInput;
            turn = demoTurn;
            fast = demoFast;
            crouching = demoCrouch;
        }
        else if (controlled)
        {
            if (Input.GetKeyDown(KeyCode.Space)) holding = !holding;
            if (Input.GetKeyDown(KeyCode.R)) ReturnToStart();
            crouching = Input.GetKey(KeyCode.LeftControl);
            fast = Input.GetKey(KeyCode.LeftShift) && !crouching;

            if (!holding)
            {
                if (Input.GetKey(KeyCode.W)) input.z += 1;
                if (Input.GetKey(KeyCode.S)) input.z -= 1;
                if (Input.GetKey(KeyCode.D)) input.x += 1;
                if (Input.GetKey(KeyCode.A)) input.x -= 1;
                if (Input.GetKey(KeyCode.E)) turn += 1;
                if (Input.GetKey(KeyCode.Q)) turn -= 1;
            }
        }

        // turning
        turnRate = Mathf.MoveTowards(turnRate, turn, 4f * Time.deltaTime);
        transform.Rotate(0, turnRate * turnSpeed * Time.deltaTime, 0);

        // moving (walking backwards and sideways is slower, like a real animal)
        float maxSpeed = crouching ? crouchSpeed : (fast ? fastSpeed : walkSpeed);
        input = Vector3.ClampMagnitude(input, 1f);
        if (input.z < 0) input.z *= 0.6f;
        input.x *= 0.6f;
        Vector3 wanted = transform.TransformDirection(input) * maxSpeed;
        planarVelocity = Vector3.MoveTowards(planarVelocity, wanted, acceleration * Time.deltaTime);

        // gravity keeps the robot on the slope
        if (cc.isGrounded) verticalSpeed = -2f;
        else verticalSpeed -= gravity * Time.deltaTime;

        Vector3 move = planarVelocity + Vector3.up * verticalSpeed;
        cc.Move(move * Time.deltaTime);

        // if we walked into a rock, do not keep pushing
        Vector3 real = cc.velocity; real.y = 0;
        if (real.magnitude < planarVelocity.magnitude * 0.3f) planarVelocity = real;
    }

    // Move instantly (the CharacterController must be off while teleporting).
    public void Teleport(Vector3 pos, Quaternion rot, bool setAsStart)
    {
        cc.enabled = false;
        transform.SetPositionAndRotation(pos, rot);
        cc.enabled = !scripted;
        planarVelocity = Vector3.zero;
        verticalSpeed = 0;
        if (setAsStart) { startPos = pos; startRot = rot; }
    }

    public void SetScripted(bool on)
    {
        scripted = on;
        cc.enabled = !on;
        if (!on) verticalSpeed = 0;
    }

    public void ReturnToStart()
    {
        cc.enabled = false;               // a CharacterController must be off to teleport
        transform.SetPositionAndRotation(startPos, startRot);
        cc.enabled = true;
        planarVelocity = Vector3.zero;
        verticalSpeed = 0;
        holding = false;
    }
}

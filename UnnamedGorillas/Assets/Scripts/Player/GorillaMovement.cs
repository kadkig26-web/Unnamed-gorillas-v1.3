using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class GorillaMovement : MonoBehaviour
{
    public Transform head;
    public Transform leftController;
    public Transform rightController;

    public Transform leftHand;
    public Transform rightHand;

    public CapsuleCollider bodyCollider;

    public LayerMask climbableLayers;
    public float handRadius = 0.05f;
    public float headRadius = 0.15f;
    [Range(0f, 1f)] public float slip = 0.03f;

    public float maxArmLength = 1.5f;
    public float unstickDistance = 1f;

    public float jumpThreshold = 0.35f;
    public float jumpMultiplier = 1.4f;   // was 1.1: more speed from every push
    public float maxJumpSpeed = 9.5f;     // was 6.5: higher top speed
    public int velocitySamples = 8;

    public bool locked;
    const float Skin = 0.005f;

    class Hand
    {
        public Vector3 last;
        public bool touching;
    }

    readonly Hand left = new Hand();
    readonly Hand right = new Hand();
    Rigidbody rb;
    Vector3[] history;
    int historyIndex;

    void Start()
    {
        rb = GetComponent<Rigidbody>();
        rb.freezeRotation = true;
        history = new Vector3[Mathf.Max(1, velocitySamples)];
        left.last = Target(leftController);
        right.last = Target(rightController);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        if (locked)
        {
            rb.linearVelocity = Vector3.zero;
            rb.useGravity = true;
            rb.constraints = RigidbodyConstraints.FreezeAll;
            left.last = Target(leftController);
            right.last = Target(rightController);
            if (leftHand) leftHand.SetPositionAndRotation(left.last, leftController.rotation);
            if (rightHand) rightHand.SetPositionAndRotation(right.last, rightController.rotation);
            UpdateBody();
            return;
        }
        rb.constraints = RigidbodyConstraints.FreezeRotation;

        Vector3 leftPush = HandPush(left, leftController, dt, out bool leftHit);
        Vector3 rightPush = HandPush(right, rightController, dt, out bool rightHit);

        bool both = (leftHit || left.touching) && (rightHit || right.touching);
        Vector3 push = both ? (leftPush + rightPush) * 0.5f : leftPush + rightPush;

        push = Sweep(head.position, push, headRadius, out _);
        transform.position += push;

        FinishHand(left, leftController, leftHand, leftHit);
        FinishHand(right, rightController, rightHand, rightHit);

        history[historyIndex] = push / dt;
        historyIndex = (historyIndex + 1) % history.Length;

        bool grounded = left.touching || right.touching;
        rb.useGravity = !grounded;

        if (grounded)
        {
            Vector3 average = Vector3.zero;
            foreach (Vector3 v in history) average += v;
            average /= history.Length;

            rb.linearVelocity = average.magnitude > jumpThreshold
                ? Vector3.ClampMagnitude(average * jumpMultiplier, maxJumpSpeed)
                : Vector3.zero;
        }

        UpdateBody();
    }

    public void ResetHands()
    {
        left.last = Target(leftController);
        right.last = Target(rightController);
        left.touching = false;
        right.touching = false;
        if (history != null)
            for (int i = 0; i < history.Length; i++) history[i] = Vector3.zero;
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (rb) rb.linearVelocity = Vector3.zero;
    }

    public void Turn(float angle)
    {
        Vector3 pivot = head.position;
        Quaternion turn = Quaternion.AngleAxis(angle, Vector3.up);

        transform.RotateAround(pivot, Vector3.up, angle);
        rb.linearVelocity = turn * rb.linearVelocity;
        if (history != null)
            for (int i = 0; i < history.Length; i++) history[i] = turn * history[i];

        left.last = pivot + Sweep(pivot, turn * (left.last - pivot), handRadius, out _);
        right.last = pivot + Sweep(pivot, turn * (right.last - pivot), handRadius, out _);
    }

    Vector3 Target(Transform controller)
    {
        Vector3 offset = controller.position - head.position;
        return head.position + Vector3.ClampMagnitude(offset, maxArmLength);
    }

    Vector3 HandPush(Hand hand, Transform controller, float dt, out bool hit)
    {
        Vector3 target = Target(controller);
        Vector3 move = target - hand.last;

        if (hand.touching) move += Physics.gravity * (2f * dt * dt);

        Vector3 resolved = hand.last + Sweep(hand.last, move, handRadius, out hit);
        return hit ? resolved - target : Vector3.zero;
    }

    void FinishHand(Hand hand, Transform controller, Transform visual, bool hitBefore)
    {
        Vector3 target = Target(controller);
        Vector3 resolved = hand.last + Sweep(hand.last, target - hand.last, handRadius, out bool hit);
        hand.touching = hit || hitBefore;

        if (Vector3.Distance(resolved, target) > unstickDistance &&
            !Physics.Linecast(head.position, target, climbableLayers, QueryTriggerInteraction.Ignore))
        {
            resolved = target;
            hand.touching = false;
        }

        hand.last = resolved;
        if (visual) visual.SetPositionAndRotation(resolved, controller.rotation);
    }

    Vector3 Sweep(Vector3 start, Vector3 move, float radius, out bool hit)
    {
        hit = false;
        float distance = move.magnitude;
        if (distance < 0.00001f) return move;

        Vector3 direction = move / distance;
        if (!Physics.SphereCast(start, radius, direction, out RaycastHit info,
                distance + Skin, climbableLayers, QueryTriggerInteraction.Ignore))
            return move;

        hit = true;
        Vector3 stop = direction * Mathf.Max(info.distance - Skin, 0f);
        Vector3 slide = Vector3.ProjectOnPlane(move - stop, info.normal) * slip;

        float slideLength = slide.magnitude;
        if (slideLength > 0.00001f && Physics.SphereCast(start + stop, radius, slide / slideLength,
                out RaycastHit second, slideLength + Skin, climbableLayers, QueryTriggerInteraction.Ignore))
            slide = slide.normalized * Mathf.Max(second.distance - Skin, 0f);

        return stop + slide;
    }

    void UpdateBody()
    {
        if (!bodyCollider) return;
        Transform body = bodyCollider.transform;
        body.position = head.position + Vector3.down * (bodyCollider.height * 0.5f);
        body.rotation = Quaternion.Euler(0f, head.eulerAngles.y, 0f);
    }
}

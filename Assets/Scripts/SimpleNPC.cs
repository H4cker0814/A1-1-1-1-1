using UnityEngine;

/// <summary>
/// Lightweight NPC behaviour: wanders between random points around its
/// spawn position, playing the walk animation while moving and idle
/// (or an extra flavour state such as Eating / Waving) while resting.
/// Works for both people and animals by cross-fading animator state names.
/// </summary>
[RequireComponent(typeof(Animator))]
public class SimpleNPC : MonoBehaviour
{
    public float wanderRadius = 8f;
    public float walkSpeed = 1.4f;
    public float turnSpeed = 4f;
    public Vector2 idleTimeRange = new Vector2(2f, 6f);
    [Tooltip("Chance (0-1) of playing the extra idle state instead of the normal idle.")]
    [Range(0f, 1f)] public float extraIdleChance = 0.35f;

    public string walkState = "Walk";
    public string idleState = "Idle";
    public string extraIdleState = "";
    [Tooltip("If false the NPC never walks (e.g. penned animals that only idle/eat).")]
    public bool canWalk = true;
    [Tooltip("Max height the NPC may rise in a single frame; larger jumps are treated as props and ignored.")]
    public float maxStepUp = 0.5f;

    Animator animator;
    Vector3 home;
    Vector3 target;
    float idleUntil;
    bool walking;

    void Start()
    {
        animator = GetComponent<Animator>();
        home = transform.position;
        idleUntil = Time.time + Random.Range(0.3f, idleTimeRange.y);
        PlayIdle();
    }

    void Update()
    {
        if (walking)
        {
            Vector3 flat = target - transform.position;
            flat.y = 0f;
            if (flat.magnitude < 0.35f)
            {
                walking = false;
                idleUntil = Time.time + Random.Range(idleTimeRange.x, idleTimeRange.y);
                PlayIdle();
                return;
            }

            Quaternion look = Quaternion.LookRotation(flat.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, look, turnSpeed * Time.deltaTime);
            Vector3 step = transform.forward * walkSpeed * Time.deltaTime;
            Vector3 pos = transform.position + step;

            float groundY = SampleGround(pos);
            // Terrain only rises a few centimetres per frame while walking; a large
            // jump means the ray landed on a prop/roof, so refuse to climb onto it
            // (prevents the NPC from launching into the sky near buildings).
            if (groundY - transform.position.y > maxStepUp)
                groundY = transform.position.y;
            pos.y = groundY;
            transform.position = pos;
        }
        else if (canWalk && Time.time >= idleUntil)
        {
            Vector2 rnd = Random.insideUnitCircle * wanderRadius;
            Vector3 candidate = home + new Vector3(rnd.x, 0f, rnd.y);
            candidate.y = SampleGround(candidate);
            // reject targets on steep slopes/props
            if (Mathf.Abs(candidate.y - home.y) < 2.5f)
            {
                target = candidate;
                walking = true;
                if (HasState(walkState)) animator.CrossFadeInFixedTime(walkState, 0.25f);
            }
            else
            {
                idleUntil = Time.time + 1f;
            }
        }
    }

    void PlayIdle()
    {
        string state = idleState;
        if (!string.IsNullOrEmpty(extraIdleState) && Random.value < extraIdleChance)
            state = extraIdleState;
        if (HasState(state)) animator.CrossFadeInFixedTime(state, 0.25f);
    }

    bool HasState(string state)
    {
        return animator != null && animator.HasState(0, Animator.StringToHash(state));
    }

    static readonly RaycastHit[] groundHits = new RaycastHit[16];

    float SampleGround(Vector3 pos)
    {
        // Cast downward and pick the closest surface that does NOT belong to this
        // NPC. The people prefabs carry a CharacterController, and a plain raycast
        // would hit their own collider first (~1.9m up), snapping them upward every
        // frame until they flew off into the sky.
        int count = Physics.RaycastNonAlloc(pos + Vector3.up * 30f, Vector3.down, groundHits, 100f, ~0, QueryTriggerInteraction.Ignore);
        float bestY = pos.y;
        float bestDist = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            Transform t = groundHits[i].collider.transform;
            if (t == transform || t.IsChildOf(transform)) continue; // skip our own body
            if (groundHits[i].distance < bestDist)
            {
                bestDist = groundHits[i].distance;
                bestY = groundHits[i].point.y;
                found = true;
            }
        }
        return found ? bestY : transform.position.y;
    }
}

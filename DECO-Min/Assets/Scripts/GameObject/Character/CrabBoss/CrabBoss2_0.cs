using UnityEngine;

public enum CrabBoss2Attack
{
    RightSlam,
    LeftRocket,
    JumpSequence
}

public enum CrabBoss2State
{
    Inactive,
    Approach,
    Rest,
    Attack1,
    Attack2,
    Attack3,
    Recovery
}

public static class CrabBoss2AttackSelector
{
    // Kept for the existing edit-mode tests and for callers that name the right hand first.
    public static CrabBoss2Attack SelectAttack(bool hasRightHand, bool hasLeftHand, int randomIndex)
    {
        return Select(hasLeftHand, hasRightHand, randomIndex);
    }

    public static CrabBoss2Attack Select(bool hasLeftHand, bool hasRightHand, int randomIndex)
    {
        if (!hasLeftHand && !hasRightHand)
        {
            return CrabBoss2Attack.JumpSequence;
        }

        if (!hasLeftHand)
        {
            return CrabBoss2Attack.RightSlam;
        }

        if (!hasRightHand)
        {
            return CrabBoss2Attack.LeftRocket;
        }

        return randomIndex % 2 == 0 ? CrabBoss2Attack.RightSlam : CrabBoss2Attack.LeftRocket;
    }
}

[System.Serializable]
public class CrabBoss2HandState
{
    [SerializeField, Min(1)] private int maxHealth = 100;
    [SerializeField] private int currentHealth = 100;
    [SerializeField] private bool isDestroyed;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDestroyed => isDestroyed;

    public CrabBoss2HandState() { }

    public CrabBoss2HandState(int health)
    {
        maxHealth = Mathf.Max(1, health);
        currentHealth = maxHealth;
    }

    public void ApplyDamage(int damage)
    {
        if (isDestroyed || damage <= 0)
        {
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - damage);
        isDestroyed = currentHealth == 0;
    }

    public void Destroy()
    {
        currentHealth = 0;
        isDestroyed = true;
    }

    public void Restore()
    {
        currentHealth = Mathf.Max(1, maxHealth);
        isDestroyed = false;
    }

    public void Normalize()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        isDestroyed = currentHealth == 0;
    }
}

[System.Serializable]
public class CrabBoss2HealthState
{
    [SerializeField, Min(1)] private int maxHealth = 1000;
    [SerializeField] private int currentHealth = 1000;
    [SerializeField] private bool isDestroyed;

    public int MaxHealth => maxHealth;
    public int CurrentHealth => currentHealth;
    public bool IsDestroyed => isDestroyed;

    public void ApplyDamage(int damage)
    {
        if (isDestroyed || damage <= 0)
        {
            return;
        }

        currentHealth = Mathf.Max(0, currentHealth - damage);
        isDestroyed = currentHealth == 0;
    }

    public void Restore()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = maxHealth;
        isDestroyed = false;
    }

    public void Normalize()
    {
        maxHealth = Mathf.Max(1, maxHealth);
        currentHealth = Mathf.Clamp(currentHealth, 0, maxHealth);
        isDestroyed = currentHealth == 0;
    }
}

/// <summary>
/// Standalone 2.0 boss behavior. This deliberately does not inherit any 1.0 boss logic.
/// </summary>
public class CrabBoss2_0 : Character
{
    private enum Phase
    {
        Inactive,
        Rest,
        RightWindUp,
        RightTelegraph,
        RightSlam,
        RightRecovery,
        LeftPullBack,
        LeftTelegraph,
        LeftThrust,
        LeftRecovery,
        FinalJumpRise,
        FinalJumpTravel,
        LandingRecovery
    }

    [Header("Hand Status")]
    [SerializeField] private CrabBoss2HandState leftHandState = new CrabBoss2HandState();
    [SerializeField] private CrabBoss2HandState rightHandState = new CrabBoss2HandState();
    [SerializeField] private CrabBoss2HealthState bodyHealth = new CrabBoss2HealthState();
    [SerializeField] private Animator animator;

    [SerializeField, HideInInspector] private CrabHand leftHand;
    [SerializeField, HideInInspector] private CrabHand rightHand;

    private const string ResultSceneName = "Result";

    private bool defeatAnimationFinished;
    private GameObject leftArmModel;
    private GameObject rightArmModel;

    [SerializeField, HideInInspector, Min(0f)] private float approachSpeed = 8f;
    [SerializeField, HideInInspector, Min(0f)] private float attackRange = 12f;
    [SerializeField, HideInInspector, Min(0f)] private float turnSpeed = 360f;
    [SerializeField, HideInInspector, Min(0f)] private float restDuration = 1f;

    [SerializeField, HideInInspector, Min(0f)] private float rightWindUpDuration = 0.8f;
    [SerializeField, HideInInspector, Min(0f)] private float rightTelegraphDuration = 2f;
    [SerializeField, HideInInspector, Min(0f)] private float rightSlamDuration = 0.4f;
    [SerializeField, HideInInspector, Min(0f)] private float rightRecoveryDuration = 3f;
    [SerializeField, HideInInspector, Min(0f)] private float rightReturnDuration = 1f;
    [SerializeField, HideInInspector] private Vector3 rightSlamColliderLocalOffset = new Vector3(7.5f, 0f, 0f);

    [SerializeField, HideInInspector, Min(0f)] private float leftPullBackDuration = 0.4f;
    [SerializeField, HideInInspector, Min(0f)] private float leftTelegraphDuration = 3f;
    [SerializeField, HideInInspector, Min(0f)] private float leftThrustDuration = 0.25f;
    [SerializeField, HideInInspector, Min(0f)] private float leftRecoveryDuration = 3f;
    [SerializeField, HideInInspector, Min(0f)] private float leftReturnDuration = 1f;
    [SerializeField, HideInInspector, Min(0f)] private float leftPullBackDistance = 2f;
    [SerializeField, HideInInspector, Min(0f)] private float leftAttackRadius = 2.5f;

    [SerializeField, HideInInspector, Min(0f)] private float finalJumpWindUpDuration = 0.5f;
    [SerializeField, HideInInspector, Min(0f)] private float finalJumpHeight = 6f;
    [SerializeField, HideInInspector, Min(0f)] private float finalJumpTravelDuration = 3f;
    [SerializeField, HideInInspector, Min(0f)] private float landingRecoveryDuration = 3f;
    [SerializeField, HideInInspector, Min(0f)] private float landingReturnDuration = 1f;
    [SerializeField, HideInInspector, Min(0f)] private float landingDamageRadius = 8f;
    [SerializeField, HideInInspector, Min(0f)] private float landingMinDamage = 1f;
    [SerializeField, HideInInspector, Min(0f)] private float landingMaxDamage = 100f;

    private Rigidbody bossRigidbody;
    private Transform playerTransform;
    private Phase phase = Phase.Inactive;
    private bool isActive;
    private CrabBoss2State currentState = CrabBoss2State.Inactive;
    private float phaseTimer;
    private Vector3 phaseStartPosition;
    private Vector3 lockedTargetPosition;
    private Vector3 leftHandDefaultLocalPosition;
    private Vector3 rightHandDefaultLocalPosition;
    private Quaternion leftHandDefaultLocalRotation;
    private Quaternion rightHandDefaultLocalRotation;
    private Vector3 leftThrustStartLocalPosition;
    private Vector3 leftThrustTargetLocalPosition;
    private Vector3 leftThrustStartWorldPosition;
    private Vector3 previousLeftHandPosition;
    private bool leftThrustHit;
    private bool defaultsCached;

    public bool IsActive => isActive;
    public CrabBoss2State CurrentState => currentState;
    public bool CanDamageBody => leftHandState != null && rightHandState != null &&
                                 leftHandState.IsDestroyed && rightHandState.IsDestroyed;
    public int BodyCurrentHealth => bodyHealth != null ? bodyHealth.CurrentHealth : 0;

    private void Awake()
    {
        SetActive(false);
    }

    private void OnEnable()
    {
        SetActive(false);
    }

    protected override void Start()
    {
        base.Start();
        bossRigidbody = GetComponent<Rigidbody>();
        EnsureHandStates();
        EnsureHandReferences();
        leftHandState.Normalize();
        rightHandState.Normalize();
        bodyHealth.Normalize();
        ApplyHandStates();
        StopPhysicsMotion();
    }

    protected override void Update()
    {
        StopPhysicsMotion();

        if (!isActive)
        {
            if (phase != Phase.Inactive)
            {
                SetPhase(Phase.Inactive);
            }
            return;
        }

        if (phase == Phase.Inactive)
        {
            SetPhase(Phase.Rest);
        }

        phaseTimer += Time.deltaTime;
        RunPhase();
    }

    protected override void FixedUpdate()
    {
        StopPhysicsMotion();
    }

    public void SetActive(bool active)
    {
        if (isActive == active || (active && bodyHealth != null && bodyHealth.IsDestroyed))
        {
            return;
        }

        isActive = active;
        if (!isActive)
        {
            RestoreHandTransforms();
            SetPhase(Phase.Inactive);
        }
    }

    public void DamageLeftHand(int damage)
    {
        EnsureHandStates();
        leftHandState.ApplyDamage(damage);
        ApplyHandStates();
    }

    public void DamageRightHand(int damage)
    {
        EnsureHandStates();
        rightHandState.ApplyDamage(damage);
        ApplyHandStates();
    }

    public void DestroyLeftHand()
    {
        EnsureHandStates();
        leftHandState.Destroy();
        ApplyHandStates();
    }

    public void DestroyRightHand()
    {
        EnsureHandStates();
        rightHandState.Destroy();
        ApplyHandStates();
    }

    public void RestoreLeftHand()
    {
        EnsureHandStates();
        leftHandState.Restore();
        ApplyHandStates();
    }

    public void RestoreRightHand()
    {
        EnsureHandStates();
        rightHandState.Restore();
        ApplyHandStates();
    }

    public void DamageBody(int damage)
    {
        EnsureHandStates();
        if (!CanDamageBody || bodyHealth.IsDestroyed)
        {
            return;
        }

        bodyHealth.ApplyDamage(damage);
        if (bodyHealth.IsDestroyed && Application.isPlaying)
        {
            PlayDefeatAnimation();
        }
    }

    private void PlayDefeatAnimation()
    {
        SetActive(false);
        defeatAnimationFinished = false;
        if (animator == null)
        {
            Debug.LogError("CrabBoss defeat animator is missing.", this);
            return;
        }

        var events = animator.GetComponent<CrabBossDefeatAnimationEvents>();
        if (events == null)
        {
            events = animator.gameObject.AddComponent<CrabBossDefeatAnimationEvents>();
        }

        events.Initialize(this);
        animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        animator.SetTrigger("Dead");
    }

    internal void OnDefeatFallFinished()
    {
        if (!bodyHealth.IsDestroyed || defeatAnimationFinished)
        {
            return;
        }

        defeatAnimationFinished = true;
        LoadResultScene();
    }

    private void LoadResultScene()
    {
        FadeSceneTransition.Load(ResultSceneName);
    }

    public void RestoreBodyHealth()
    {
        EnsureHandStates();
        bodyHealth.Restore();
    }

    private void RunPhase()
    {
        switch (phase)
        {
            case Phase.Rest:
                UpdateRest();
                break;
            case Phase.RightWindUp:
                UpdateRightWindUp();
                break;
            case Phase.RightTelegraph:
                UpdateRightTelegraph();
                break;
            case Phase.RightSlam:
                UpdateRightSlam();
                break;
            case Phase.RightRecovery:
                UpdateRightRecovery();
                break;
            case Phase.LeftPullBack:
                UpdateLeftPullBack();
                break;
            case Phase.LeftTelegraph:
                UpdateLeftTelegraph();
                break;
            case Phase.LeftThrust:
                UpdateLeftThrust();
                break;
            case Phase.LeftRecovery:
                UpdateLeftRecovery();
                break;
            case Phase.FinalJumpRise:
                UpdateFinalJumpRise();
                break;
            case Phase.FinalJumpTravel:
                UpdateFinalJumpTravel();
                break;
            case Phase.LandingRecovery:
                UpdateLandingRecovery();
                break;
        }
    }

    private void UpdateRest()
    {
        MoveTowardPlayer();
        if (IsPlayerOutsideAttackRange())
        {
            currentState = CrabBoss2State.Approach;
            phaseTimer = 0f;
            return;
        }

        currentState = CrabBoss2State.Rest;
        if (phaseTimer < restDuration)
        {
            return;
        }

        CrabBoss2Attack attack = CrabBoss2AttackSelector.Select(HasLeftHand(), HasRightHand(), Random.Range(0, 2));
        SetPhase(attack == CrabBoss2Attack.RightSlam ? Phase.RightWindUp :
            attack == CrabBoss2Attack.LeftRocket ? Phase.LeftPullBack : Phase.FinalJumpRise);
    }

    private void UpdateRightWindUp()
    {
        if (rightHand != null)
        {
            float progress = Progress(rightWindUpDuration);
            rightHand.transform.localRotation = Quaternion.Slerp(
                rightHandDefaultLocalRotation,
                rightHandDefaultLocalRotation * Quaternion.Euler(-55f, 0f, 0f),
                progress);
        }

        if (phaseTimer >= rightWindUpDuration)
        {
            SetPhase(Phase.RightTelegraph);
        }
    }

    private void UpdateRightTelegraph()
    {
        if (phaseTimer >= rightTelegraphDuration)
        {
            SetPhase(Phase.RightSlam);
        }
    }

    private void UpdateRightSlam()
    {
        if (rightHand != null)
        {
            float progress = Progress(rightSlamDuration);
            Quaternion strike = rightHandDefaultLocalRotation * Quaternion.Euler(120f, 0f, 0f);
            rightHand.transform.localRotation = Quaternion.Slerp(
                rightHandDefaultLocalRotation * Quaternion.Euler(-55f, 0f, 0f), strike, progress);
        }

        if (phaseTimer >= rightSlamDuration)
        {
            SpawnRightSlamCollider();
            SetPhase(Phase.RightRecovery);
        }
    }

    private void UpdateRightRecovery()
    {
        if (rightHand != null)
        {
            float returnProgress = Progress(rightReturnDuration);
            rightHand.transform.localRotation = Quaternion.Slerp(
                rightHandDefaultLocalRotation * Quaternion.Euler(120f, 0f, 0f),
                rightHandDefaultLocalRotation,
                returnProgress);
        }

        if (phaseTimer >= rightRecoveryDuration)
        {
            SetPhase(Phase.Rest);
        }
    }

    private void UpdateLeftPullBack()
    {
        TurnToward(lockedTargetPosition - transform.position);
        if (leftHand != null)
        {
            leftHand.transform.localPosition = Vector3.Lerp(
                leftHandDefaultLocalPosition,
                leftHandDefaultLocalPosition + Vector3.back * leftPullBackDistance,
                Progress(leftPullBackDuration));
        }

        if (phaseTimer >= leftPullBackDuration)
        {
            SetPhase(Phase.LeftTelegraph);
        }
    }

    private void UpdateLeftTelegraph()
    {
        TurnToward(lockedTargetPosition - transform.position);
        if (phaseTimer >= leftTelegraphDuration)
        {
            if (leftHand != null)
            {
                leftThrustStartLocalPosition = leftHand.transform.localPosition;
                leftThrustStartWorldPosition = leftHand.transform.position;
                leftThrustTargetLocalPosition = transform.InverseTransformPoint(lockedTargetPosition);
                leftThrustTargetLocalPosition.y = leftHandDefaultLocalPosition.y;
            }
            previousLeftHandPosition = leftHand.transform.position;
            leftThrustHit = false;
            SetPhase(Phase.LeftThrust);
        }
    }

    private void UpdateLeftThrust()
    {
        if (leftHand != null)
        {
            leftHand.transform.localPosition = Vector3.Lerp(
                leftThrustStartLocalPosition,
                leftThrustTargetLocalPosition,
                Progress(leftThrustDuration));

            Vector3 currentPosition = leftHand.transform.position;

            if (!leftThrustHit && playerTransform != null)
            {
                float distance = DistanceToSegment(
                    playerTransform.position,
                    previousLeftHandPosition,
                    currentPosition);

                if (distance <= leftAttackRadius)
                {
                    leftThrustHit = true;
                    Player player = playerTransform.GetComponent<Player>();

                    if (player != null)
                    {
                        player.TryDamage(10);
                    }
                    Debug.Log("左腕ロケットパンチ命中");
                }
            }

            previousLeftHandPosition = currentPosition;
        }

        if (phaseTimer >= leftThrustDuration)
        {
            SetPhase(Phase.LeftRecovery);
        }
    }

    private void UpdateLeftRecovery()
    {
        if (leftHand != null)
        {
            leftHand.transform.localPosition = Vector3.Lerp(leftThrustTargetLocalPosition, leftHandDefaultLocalPosition, Progress(leftReturnDuration));
        }

        if (phaseTimer >= leftRecoveryDuration)
        {
            SetPhase(Phase.Rest);
        }
    }

    private void UpdateFinalJumpRise()
    {
        TurnTowardPlayer();
        if (phaseTimer >= finalJumpWindUpDuration)
        {
            phaseStartPosition = transform.position;
            lockedTargetPosition = GetPlayerPosition();
            SetPhase(Phase.FinalJumpTravel);
        }
    }

    private void UpdateFinalJumpTravel()
    {
        float progress = Progress(finalJumpTravelDuration);
        Vector3 ground = Vector3.Lerp(phaseStartPosition, lockedTargetPosition, progress);
        transform.position = ground + Vector3.up * (Mathf.Sin(progress * Mathf.PI) * finalJumpHeight);
        if (phaseTimer >= finalJumpTravelDuration)
        {
            transform.position = lockedTargetPosition;
            ApplyLandingDamage();
            SetPhase(Phase.LandingRecovery);
        }
    }

    private void UpdateLandingRecovery()
    {
        if (phaseTimer >= landingRecoveryDuration + landingReturnDuration)
        {
            SetPhase(Phase.Rest);
        }
    }

    private void SetPhase(Phase nextPhase)
    {
        phase = nextPhase;
        phaseTimer = 0f;
        currentState = GetStateForPhase(nextPhase);

        if (nextPhase == Phase.LeftPullBack ||
            nextPhase == Phase.RightTelegraph)
        {
            lockedTargetPosition = GetPlayerPosition();
        }

        if (nextPhase == Phase.Rest)
        {
            RestoreHandTransforms();
        }

        // 右手アニメーション
        if (animator != null)
        {
            switch (nextPhase)
            {
                case Phase.RightWindUp:
                    animator.SetTrigger("Rise");
                    break;

                case Phase.RightSlam:
                    animator.SetTrigger("Swim");
                    break;

                case Phase.RightRecovery:
                    animator.SetTrigger("Return");
                    break;
                case Phase.LeftPullBack:
                    animator.SetTrigger("Pull");
                    break;

                case Phase.LeftThrust:
                    animator.SetTrigger("Punch");
                    break;

                case Phase.LeftRecovery:
                    animator.SetTrigger("Back");
                    break;
                case Phase.FinalJumpTravel:
                    animator.SetTrigger("Jump");
                    break;

                case Phase.LandingRecovery:
                    animator.SetTrigger("Land");
                    break;
            }
        }
    }

    private CrabBoss2State GetStateForPhase(Phase currentPhase)
    {
        switch (currentPhase)
        {
            case Phase.Inactive:
                return CrabBoss2State.Inactive;
            case Phase.Rest:
                return IsPlayerOutsideAttackRange() ? CrabBoss2State.Approach : CrabBoss2State.Rest;
            case Phase.RightWindUp:
            case Phase.RightTelegraph:
            case Phase.RightSlam:
                return CrabBoss2State.Attack1;
            case Phase.LeftPullBack:
            case Phase.LeftTelegraph:
            case Phase.LeftThrust:
                return CrabBoss2State.Attack2;
            case Phase.FinalJumpRise:
            case Phase.FinalJumpTravel:
                return CrabBoss2State.Attack3;
            default:
                return CrabBoss2State.Recovery;
        }
    }

    private void MoveTowardPlayer()
    {
        Vector3 target = GetPlayerPosition();
        Vector3 flatOffset = target - transform.position;
        flatOffset.y = 0f;
        if (flatOffset.sqrMagnitude <= attackRange * attackRange)
        {
            TurnToward(flatOffset);
            return;
        }

        Vector3 next = Vector3.MoveTowards(transform.position, target, approachSpeed * Time.deltaTime);
        next.y = transform.position.y;
        transform.position = next;
        TurnToward(flatOffset);
    }

    private bool IsPlayerOutsideAttackRange()
    {
        Vector3 offset = GetPlayerPosition() - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude > attackRange * attackRange;
    }

    private void TurnTowardPlayer()
    {
        Vector3 direction = GetPlayerPosition() - transform.position;
        direction.y = 0f;
        TurnToward(direction);
    }

    private void TurnToward(Vector3 direction)
    {
        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
    }

    private void SpawnRightSlamCollider()
    {
        GameObject prefab = Resources.Load<GameObject>("Prefab/CrabBoss/Atk1Collider");
        if (prefab == null)
        {
            Debug.LogWarning("CrabBoss2.0：Prefab/CrabBoss/Atk1Collider が見つかりません。", this);
            return;
        }

        Vector3 position = transform.TransformPoint(rightSlamColliderLocalOffset);
        Instantiate(prefab, position, transform.rotation);
    }

    private void CheckLeftThrustHit()
    {
        if (playerTransform == null)
        {
            return;
        }

        float distance = DistanceToSegment(playerTransform.position, leftThrustStartWorldPosition, lockedTargetPosition);
        if (distance <= leftAttackRadius)
        {
            Player player = playerTransform.GetComponent<Player>();

            if (player != null)
            {
                player.TryDamage(10);
            }

            Debug.Log("CrabBoss2.0：左腕ロケットパンチがプレイヤーに命中しました。", this);
        }
    }

    private void ApplyLandingDamage()
    {
        if (playerTransform == null)
        {
            return;
        }

        float distance = Vector3.Distance(playerTransform.position, lockedTargetPosition);
        if (distance > landingDamageRadius)
        {
            return;
        }

        Player player = playerTransform.GetComponent<Player>();

        if (player != null)
        {
            player.TryDamage(10);
        }

        float damage = Mathf.Lerp(landingMaxDamage, landingMinDamage, distance / Mathf.Max(0.01f, landingDamageRadius));
        Debug.Log("CrabBoss2.0：ジャンプ着地攻撃のダメージ: " + damage, this);
    }

    private float Progress(float duration)
    {
        return duration <= 0f ? 1f : Mathf.Clamp01(phaseTimer / duration);
    }

    private Vector3 GetPlayerPosition()
    {
        if (playerTransform == null)
        {
            Player player = FindFirstObjectByType<Player>();
            if (player != null)
            {
                playerTransform = player.transform;
            }
        }
        return playerTransform != null ? playerTransform.position : transform.position;
    }

    private bool HasLeftHand()
    {
        return !leftHandState.IsDestroyed && leftHand != null && leftHand.gameObject.activeSelf;
    }

    private bool HasRightHand()
    {
        return !rightHandState.IsDestroyed && rightHand != null && rightHand.gameObject.activeSelf;
    }

    private void ApplyHandStates()
    {
        EnsureHandStates();
        EnsureHandReferences();
        SetHandActive(leftHand, leftArmModel, !leftHandState.IsDestroyed);
        SetHandActive(rightHand, rightArmModel, !rightHandState.IsDestroyed);
    }

    private void SetHandActive(CrabHand hand, GameObject armModel, bool active)
    {
        if (hand != null && hand.gameObject.activeSelf != active)
        {
            hand.gameObject.SetActive(active);
        }

        if (armModel != null && armModel.activeSelf != active)
        {
            armModel.SetActive(active);
        }
    }

    private void EnsureHandReferences()
    {
        if (animator != null && (leftArmModel == null || rightArmModel == null))
        {
            foreach (Transform part in animator.GetComponentsInChildren<Transform>(true))
            {
                switch (part.name)
                {
                    case "club_L":
                        leftArmModel = part.gameObject;
                        break;
                    case "club_R":
                        rightArmModel = part.gameObject;
                        break;
                }
            }
        }

        if (leftHand == null || rightHand == null)
        {
            CrabHand[] hands = GetComponentsInChildren<CrabHand>(true);
            foreach (CrabHand hand in hands)
            {
                string handName = hand.name.ToLowerInvariant();
                if (leftHand == null && handName.Contains("left"))
                {
                    leftHand = hand;
                }
                else if (rightHand == null && handName.Contains("right"))
                {
                    rightHand = hand;
                }
            }

            foreach (CrabHand hand in hands)
            {
                if (leftHand == null)
                {
                    leftHand = hand;
                }
                else if (rightHand == null && hand != leftHand)
                {
                    rightHand = hand;
                }
            }
        }

        if (!defaultsCached && leftHand != null && rightHand != null)
        {
            leftHandDefaultLocalPosition = leftHand.transform.localPosition;
            rightHandDefaultLocalPosition = rightHand.transform.localPosition;
            leftHandDefaultLocalRotation = leftHand.transform.localRotation;
            rightHandDefaultLocalRotation = rightHand.transform.localRotation;
            defaultsCached = true;
        }
    }

    private void EnsureHandStates()
    {
        if (leftHandState == null)
        {
            leftHandState = new CrabBoss2HandState();
        }
        if (rightHandState == null)
        {
            rightHandState = new CrabBoss2HandState();
        }
        if (bodyHealth == null)
        {
            bodyHealth = new CrabBoss2HealthState();
        }
    }

    private void RestoreHandTransforms()
    {
        if (!defaultsCached)
        {
            return;
        }
        if (leftHand != null)
        {
            leftHand.transform.localPosition = leftHandDefaultLocalPosition;
            leftHand.transform.localRotation = leftHandDefaultLocalRotation;
        }
        if (rightHand != null)
        {
            rightHand.transform.localPosition = rightHandDefaultLocalPosition;
            rightHand.transform.localRotation = rightHandDefaultLocalRotation;
        }
    }

    private void StopPhysicsMotion()
    {
        if (bossRigidbody == null)
        {
            bossRigidbody = GetComponent<Rigidbody>();
        }
        if (bossRigidbody != null)
        {
            bossRigidbody.isKinematic = true;
            bossRigidbody.useGravity = false;
            //bossRigidbody.linearVelocity = Vector3.zero;
            //bossRigidbody.angularVelocity = Vector3.zero;
        }
    }

    private static float DistanceToSegment(Vector3 point, Vector3 start, Vector3 end)
    {
        Vector3 segment = end - start;
        float lengthSquared = segment.sqrMagnitude;
        if (lengthSquared <= 0.0001f)
        {
            return Vector3.Distance(point, start);
        }
        float progress = Mathf.Clamp01(Vector3.Dot(point - start, segment) / lengthSquared);
        return Vector3.Distance(point, start + segment * progress);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.CompareTag("PlayerAttack"))
        {
            if (!leftHandState.IsDestroyed)
                DamageLeftHand(5);
            else if (!rightHandState.IsDestroyed)
                DamageRightHand(5);
            else
                DamageBody(10);

            Destroy(other.gameObject);
        }
    }
}

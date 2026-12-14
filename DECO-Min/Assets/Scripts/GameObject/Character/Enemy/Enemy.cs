using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Serialization;

public enum EnemyDamageModel
{
    Seal,
    Health
}

public enum EnemyRemovalReason
{
    None,
    Defeated,
    Despawned
}

public enum EnemyAwareness
{
    Unaware,
    Alert,
    Engaged
}

public enum EnemyLifecycle
{
    Inactive,
    Spawn,
    Combat,
    Return,
    WaitDespawn,
    Dead
}

/// <summary>
/// 敵キャラクターの共通処理を管理する基底クラス
/// </summary>
public partial class Enemy : Character, IDamageable
{
    [Header("ステート")]
    [Space(2)]
    [SerializeField, FormerlySerializedAs("initState")]
    private EnemyState _initState = null;

    [Header("共通参照")]
    [Space(2)]
    [SerializeField]
    protected Transform _target = null;
    [SerializeField]
    protected NavMeshAgent _agent = null;
    [SerializeField]
    protected LayerMask _targetLayer;

    [Header("接地判定")]
    [Space(2)]
    [SerializeField, FormerlySerializedAs("groundCheckPos")]
    private Vector3 _groundCheckPos = Vector3.zero;
    [SerializeField, FormerlySerializedAs("groundLayer")]
    private LayerMask _groundLayer;
    [SerializeField]
    private float _groundCheckDistance = 0.2f;

    [Header("索敵共通")]
    [Space(2)]
    [SerializeField]
    protected float _alertDistance = 8.0f;
    [SerializeField]
    protected float _lostDistance = 12.0f;
    [SerializeField, Range(1.0f, 360.0f)]
    private float _viewAngle = 120.0f;
    [SerializeField, Min(0.0f)]
    private float _eyeHeight = 1.4f;
    [SerializeField]
    private LayerMask _visionBlockMask = ~0;
    [SerializeField, Min(0.0f)]
    private float _alertConfirmTime = 0.8f;
    [SerializeField, Min(0.0f)]
    private float _sightMemoryDuration = 1.5f;

    [SerializeField] private string _effectKey = "Hakken";

    [Header("Move Area")]
    [Space(2)]
    [SerializeField]
    private bool _useMoveArea = false;
    [SerializeField]
    private Transform _moveAreaCenter = null;
    [SerializeField]
    private Vector3 _moveAreaOffset = Vector3.zero;
    [SerializeField]
    private Vector3 _moveAreaSize = new Vector3(16.0f, 8.0f, 16.0f);
    [SerializeField]
    private float _returnToSpawnDelay = 5.0f;
    [SerializeField]
    private float _navMeshSearchDistance = 3.0f;

    [Header("Enemy Separation")]
    [SerializeField]
    private float _enemySeparationRadius = 0.3f;

    [Header("Home")]
    [SerializeField]
    private float _maxChaseDistanceFromHome = 18.0f;
    [SerializeField]
    private float _returnImpossibleTime = 8.0f;

    [Header("攻撃共通")]
    [Space(2)]
    [SerializeField]
    protected int _attackDamage = 10;
    [SerializeField]
    protected float _attackCooldown = 1.5f;

    protected float _cooldownTimer;

    [Header("Damage")]
    [SerializeField]
    private EnemyDamageModel _damageModel = EnemyDamageModel.Seal;

    [Header("Mission")]
    [SerializeField]
    private EnemyData _enemyData;

    [Header("ダウン共通")]
    [Space(2)]
    [SerializeField]
    private int _maxSealHealth = 3;
    [SerializeField]
    private string _sealAttackTag = "PlayerAttack";
    [SerializeField]
    private string _finisherTag = "PlayerFinisher";
    [SerializeField]
    private bool _treatSealAttackAsFinisherWhenDown = true;

    [Header("Seal")]
    [FormerlySerializedAs("_itemPrefab")]
    [FormerlySerializedAs("_mySealPrefab")]
    [SerializeField]
    private GameObject _sealPrefab;

    [Header("アニメーション")]
    public Animator _animator;

    private bool _isGrounded;
    private int _currentSealHealth;
    private bool _isDown;
    private bool _isDead;
    private bool _isDespawning;
    private bool _isPopulationReturning;
    private float _populationReturnTimer;
    private float _populationStallTimer;
    private Vector3 _populationStallAnchor;
    private bool _populationDirectMove;
    private bool _hasNotifiedRemoved;
    private Vector3 _spawnPosition;
    private Quaternion _spawnRotation;
    private float _outsideMoveAreaTimer;
    private bool _isUsingDirectMovement;
    private bool _hasSpawnPose;
    private EnemyRemovalReason _removalReason;
    private EnemyAwareness _awareness = EnemyAwareness.Unaware;
    private float _awarenessTimer;
    private float _lostSightTimer;
    private EnemyLifecycle _lifecycle = EnemyLifecycle.Combat;
    private EnemySpawnArea _spawnArea;
    private bool _isCommittedAttack;
    private float _waitDespawnTimer;
    private float _leashSampleTimer;
    private float _storedAgentSpeed;
    private bool _insideLeash = true;
    private SphereCollider _separationProbe;
    private bool _releasePlayerCollisionWhenClear;
    private readonly List<IgnoredBodyCollider> _ignoredPlayerColliders = new List<IgnoredBodyCollider>();

    private struct IgnoredBodyCollider
    {
        public Collider Collider;
        public LayerMask ExcludeLayers;
    }

    public bool IsGrounded => _isGrounded;
    public bool IsDown => _isDown;
    public bool IsDead => _isDead;
    public bool IsDespawning => _isDespawning;
    public bool IsPopulationReturning => _isPopulationReturning;
    public Vector3 HomePosition => _spawnPosition;
    public Quaternion HomeRotation => _spawnRotation;
    public float ReturnImpossibleTime => _returnImpossibleTime;
    public EnemyRemovalReason RemovalReason => _removalReason;
    public EnemyAwareness Awareness => _awareness;
    public EnemyLifecycle Lifecycle => _lifecycle;
    public bool HasLeash => _spawnArea != null;
    public bool IsCommittedAttack => _isCommittedAttack;
    public bool BlocksCombatTransition =>
        _lifecycle == EnemyLifecycle.Inactive
        || _lifecycle == EnemyLifecycle.Return
        || _lifecycle == EnemyLifecycle.WaitDespawn
        || _lifecycle == EnemyLifecycle.Dead;
    protected virtual bool BlocksPopulationReturn =>
        _isDown || _isFinishing || _isDisappearing || _isCommittedAttack;
    public event Action<Enemy> Died;
    public event Action<Enemy> Removed;

    protected override void Start()
    {
        InitializeRuntimeStatus();
        base.Start();

        InitializeEnemyReferences();
        SetupEnemyColliders();
        SetSpawnPose(transform.position, transform.rotation);
        ResetRuntimeStatus();

        if (_initState != null)
        {
            ChangeEnemyState(Instantiate(_initState));
        }

        ValidateSealPrefab();
    }

    protected override void Update()
    {
        if (_isPopulationReturning)
        {
            TickPopulationReturn();
            return;
        }

        if (IsCombatAIFrozen)
        {
            FreezeMotion();
        }

        TickPerception();
        base.Update();
        UpdateMoveAreaReturn();
        TickLeashSample();
        TickWaitDespawn();
        TickStunState();

        if (IsCombatAIFrozen)
        {
            FreezeMotion();
        }
    }

    protected override void FixedUpdate()
    {
        if (IsCombatAIFrozen)
        {
            FreezeMotion();
        }

        UpdateGroundCheck();

        base.FixedUpdate();

        if (IsCombatAIFrozen)
        {
            FreezeMotion();
        }
    }

    /// <summary>
    /// 敵が使用する共通参照を初期化する
    /// </summary>
    protected virtual void InitializeEnemyReferences()
    {
        if (_agent == null)
        {
            TryGetComponent(out _agent);
        }

        if (_target == null)
        {
            GameObject targetObject = GameObject.FindGameObjectWithTag("Player");

            if (targetObject != null)
            {
                _target = targetObject.transform;
            }
        }
    }

    /// <summary>
    /// 接地判定を更新する
    /// </summary>
    protected virtual void UpdateGroundCheck()
    {
        _isGrounded = Physics.Raycast(
            transform.position + _groundCheckPos,
            Vector3.down,
            _groundCheckDistance,
            _groundLayer
        );
    }

    /// <summary>
    /// 敵用ステートを変更する
    /// </summary>
    public void ChangeEnemyState(EnemyState nextState)
    {
        if (nextState == null || _isPopulationReturning)
        {
            if (nextState != null)
            {
                Destroy(nextState);
            }

            return;
        }

        if (IsCombatAIFrozen || stateMachine == null)
        {
            Destroy(nextState);
            return;
        }

        nextState.Initialize(this, stateMachine);
        stateMachine.ChangeState(nextState);
    }

    /// <summary>
    /// ターゲットが存在するか確認する
    /// </summary>
    public bool HasTarget()
    {
        return _target != null;
    }

    /// <summary>
    /// ターゲットとの距離を取得する
    /// </summary>
    public float GetDistanceToTarget()
    {
        if (_target == null)
        {
            return float.MaxValue;
        }

        return Vector3.Distance(transform.position, _target.position);
    }

    /// <summary>
    /// ターゲットが指定距離内にいるか確認する
    /// </summary>
    public bool IsTargetInDistance(float distance)
    {
        return GetDistanceToTarget() <= distance;
    }

    /// <summary>
    /// ターゲットが警戒距離内にいるか確認する
    /// </summary>
    public bool IsTargetInAlertDistance()
    {
        return IsTargetInDistance(_alertDistance);
    }

    /// <summary>
    /// ターゲットを見失ったか確認する
    /// </summary>
    public bool IsTargetLost()
    {
        return GetDistanceToTarget() >= _lostDistance;
    }

    public bool IsTargetInFieldOfView()
    {
        if (_target == null)
        {
            return false;
        }

        Vector3 toTarget = GetTargetAimPoint() - GetEyePosition();
        toTarget.y = 0.0f;

        if (toTarget.sqrMagnitude <= 0.0001f)
        {
            return true;
        }

        float halfAngle = _viewAngle * 0.5f;
        return Vector3.Angle(GetFlatForward(), toTarget) <= halfAngle;
    }

    public bool HasLineOfSightToTarget()
    {
        if (_target == null)
        {
            return false;
        }

        Vector3 origin = GetEyePosition();
        Vector3 targetPoint = GetTargetAimPoint();
        Vector3 delta = targetPoint - origin;
        float distance = delta.magnitude;

        if (distance <= 0.05f)
        {
            return true;
        }

        Vector3 direction = delta / distance;
        const float skin = 0.05f;
        RaycastHit[] hits = Physics.RaycastAll(
            origin + direction * skin,
            direction,
            Mathf.Max(0.0f, distance - skin),
            _visionBlockMask,
            QueryTriggerInteraction.Ignore);

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || IsOwnCollider(hit.collider))
            {
                continue;
            }

            return IsTargetCollider(hit.collider);
        }

        return true;
    }

    public Vector3 GetTargetAimPoint()
    {
        if (_target == null)
        {
            return transform.position;
        }

        Collider targetCollider = _target.GetComponent<Collider>();

        if (targetCollider == null)
        {
            targetCollider = _target.GetComponentInChildren<Collider>();
        }

        if (targetCollider != null)
        {
            return targetCollider.bounds.center;
        }

        return _target.position + Vector3.up * 1.0f;
    }

    /// <summary>
    /// ターゲット方向の水平ベクトルを取得する
    /// </summary>
    public Vector3 GetDirectionToTarget()
    {
        if (_target == null)
        {
            return Vector3.zero;
        }

        Vector3 direction = _target.position - transform.position;
        direction.y = 0.0f;

        return direction.normalized;
    }

    /// <summary>
    /// ターゲットの方向を向く
    /// </summary>
    public void LookAtTarget(float rotateSpeed = 10.0f)
    {
        Vector3 direction = GetDirectionToTarget();

        if (direction == Vector3.zero)
        {
            return;
        }

        Quaternion targetRotation = Quaternion.LookRotation(direction);

        transform.rotation = Quaternion.Slerp(
            transform.rotation,
            targetRotation,
            Time.deltaTime * rotateSpeed
        );
    }

    /// <summary>
    /// NavMeshAgentの目的地を設定する
    /// </summary>
    public bool SetMoveDestination(Vector3 destination)
    {
        if (IsStationary || _isUsingDirectMovement || !EnsureAgentOnNavMesh())
        {
            return false;
        }

        if (!NavMesh.SamplePosition(destination, out NavMeshHit hit, _navMeshSearchDistance, NavMesh.AllAreas))
        {
            return false;
        }

        _agent.isStopped = false;
        return _agent.SetDestination(hit.position);
    }

    /// <summary>
    /// 敵の移動を停止する
    /// </summary>
    public void StopMove()
    {
        if (!CanControlAgent)
        {
            return;
        }

        _agent.isStopped = true;
    }

    /// <summary>
    /// 敵の移動を再開する
    /// </summary>
    public void ResumeMove()
    {
        if (!CanControlAgent)
        {
            return;
        }

        _agent.isStopped = false;
    }

    /// <summary>
    /// NavMeshAgentで直線移動する
    /// </summary>
    public void MoveDirect(Vector3 moveValue)
    {
        if (CanControlAgent && !_isUsingDirectMovement)
        {
            _agent.Move(moveValue);
            return;
        }

        transform.position += moveValue;
    }

    public bool IsAgentFollowingPath()
    {
        if (!CanControlAgent || _agent.isStopped)
        {
            return false;
        }

        if (_agent.pathPending)
        {
            return true;
        }

        return _agent.hasPath && _agent.pathStatus != NavMeshPathStatus.PathInvalid;
    }

    public void StepToward(Vector3 destination, float speed)
    {
        if (IsStationary || _isUsingDirectMovement)
        {
            return;
        }

        Vector3 offset = destination - transform.position;
        offset.y = 0.0f;

        if (offset.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        Vector3 step = Vector3.ClampMagnitude(offset, Mathf.Max(0.1f, speed) * Time.deltaTime);

        if (CanControlAgent)
        {
            if (_agent.hasPath || _agent.pathPending)
            {
                _agent.ResetPath();
            }

            _agent.isStopped = false;
            _agent.Move(step);
            return;
        }

        transform.position += step;
    }

    /// <summary>
    /// NavMeshAgentが目的地に到着したか確認する
    /// </summary>
    public bool IsArrived()
    {
        if (!CanControlAgent || _agent.pathPending)
        {
            return false;
        }

        return _agent.remainingDistance <= _agent.stoppingDistance;
    }

    public void SetSpawnPose(Vector3 position, Quaternion rotation)
    {
        _spawnPosition = position;
        _spawnRotation = rotation;
        _hasSpawnPose = true;
    }

    public void BindSpawnArea(EnemySpawnArea spawnArea)
    {
        _spawnArea = spawnArea;
    }

    public void SetCommittedAttack(bool isCommitted)
    {
        _isCommittedAttack = isCommitted;
    }

    public void PrepareInactive()
    {
        if (_isDead)
        {
            return;
        }

        _lifecycle = EnemyLifecycle.Inactive;
        _isCommittedAttack = false;
        StopMove();
        gameObject.SetActive(false);
    }

    public void ActivateAtSpawn(Transform player)
    {
        if (_spawnArea == null)
        {
            return;
        }

        _lifecycle = EnemyLifecycle.Spawn;
        gameObject.SetActive(true);
        ResetRuntimeStatus();
        transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
        RestoreAgentAtSpawn();
        SetTarget(player);
        _waitDespawnTimer = 0.0f;
        _leashSampleTimer = 0.0f;
        _insideLeash = true;
        _lifecycle = EnemyLifecycle.Combat;
        RestartCombatState();
    }

    public void OnReturnStateEntered()
    {
        if (_spawnArea == null || _isDead)
        {
            return;
        }

        if (_lifecycle != EnemyLifecycle.Return && _agent != null)
        {
            _storedAgentSpeed = _agent.speed;

            if (_spawnArea.ReturnMoveSpeed > 0.0f)
            {
                _agent.speed = _spawnArea.ReturnMoveSpeed;
            }
        }

        _lifecycle = EnemyLifecycle.Return;
        _waitDespawnTimer = 0.0f;
        _isCommittedAttack = false;
        ClearAwareness();
        SetTarget(null);
    }

    private void TickLeashSample()
    {
        if (_spawnArea == null || _isDead || _lifecycle == EnemyLifecycle.Inactive)
        {
            return;
        }

        _leashSampleTimer -= Time.deltaTime;

        if (_leashSampleTimer > 0.0f)
        {
            return;
        }

        _leashSampleTimer = _spawnArea.LeashCheckInterval;
        Transform player = _target != null ? _target : _spawnArea.Player;
        bool enemyInside = _spawnArea.IsInsideLeash(transform.position);
        bool playerInside = player == null || _spawnArea.IsInsideLeash(player.position);
        _insideLeash = enemyInside && playerInside;
    }

    public bool CanResumeFromLeashReturn()
    {
        return _spawnArea != null
            && _lifecycle == EnemyLifecycle.Return
            && _spawnArea.ResumeCombatDuringReturn
            && _spawnArea.IsPlayerInsideSpawn();
    }

    public void MarkCombatResumed()
    {
        if (IsCombatAIFrozen)
        {
            return;
        }

        _lifecycle = EnemyLifecycle.Combat;
        _waitDespawnTimer = 0.0f;
        RestoreAgentSpeed();

        if (_spawnArea != null)
        {
            SetTarget(_spawnArea.Player);
        }
    }

    public bool IsWithinReturnCompleteDistance()
    {
        float distance = _spawnArea != null ? _spawnArea.ReturnCompleteDistance : 1.0f;
        return Vector3.Distance(transform.position, _spawnPosition) <= distance;
    }

    public void CompleteLeashReturn()
    {
        if (_spawnArea == null || _isDead || _lifecycle == EnemyLifecycle.Dead || IsCombatAIFrozen)
        {
            return;
        }

        EndDirectMovement();
        StopMove();

        if (_agent != null && _agent.enabled)
        {
            _agent.ResetPath();
        }

        transform.rotation = _spawnRotation;
        _isCommittedAttack = false;
        _isDown = false;
        ClearAwareness();
        SetTarget(null);
        ResetAttackCooldown();
        RestoreAgentSpeed();

        if (_spawnArea.ResetHPOnReturn)
        {
            ResetSealHealth();

            if (characterStatus != null)
            {
                characterStatus.currentHealth = characterStatus.maxHealth;
            }
        }

        if (_spawnArea.IsPlayerInsideSpawn())
        {
            MarkCombatResumed();
            RestartCombatState();
            return;
        }

        _lifecycle = EnemyLifecycle.WaitDespawn;
        _waitDespawnTimer = 0.0f;
    }

    public void DeactivatePooled()
    {
        if (_isDead)
        {
            return;
        }

        _lifecycle = EnemyLifecycle.Inactive;
        _isCommittedAttack = false;
        _waitDespawnTimer = 0.0f;
        StopAllCoroutines();
        CancelInvoke();
        EndDirectMovement();
        StopMove();
        ClearAwareness();
        SetTarget(null);

        if (_agent != null)
        {
            if (_agent.enabled)
            {
                _agent.ResetPath();
            }

            _agent.enabled = false;
        }

        if (stateMachine != null)
        {
            stateMachine.Shutdown();
        }

        _spawnArea?.NotifyEnemyDeactivated();
        gameObject.SetActive(false);
    }

    protected virtual void RestartCombatState()
    {
        if (_initState != null)
        {
            ChangeEnemyState(Instantiate(_initState));
        }
    }

    private void TickWaitDespawn()
    {
        if (_spawnArea == null || _lifecycle != EnemyLifecycle.WaitDespawn || _isDead)
        {
            return;
        }

        if (_spawnArea.IsPlayerInsideSpawn())
        {
            _waitDespawnTimer = 0.0f;
            MarkCombatResumed();
            RestartCombatState();
            return;
        }

        _waitDespawnTimer += Time.deltaTime;

        if (_waitDespawnTimer >= _spawnArea.DespawnDelay)
        {
            DeactivatePooled();
        }
    }

    private void RestoreAgentAtSpawn()
    {
        if (_agent == null)
        {
            TryGetComponent(out _agent);
        }

        if (_agent == null)
        {
            return;
        }

        if (IsStationary)
        {
            _agent.enabled = false;
            return;
        }

        _agent.enabled = true;
        _agent.Warp(_spawnPosition);
        _agent.ResetPath();
        _agent.isStopped = true;
        RestoreAgentSpeed();
    }

    private void RestoreAgentSpeed()
    {
        if (_agent != null && _storedAgentSpeed > 0.0f)
        {
            _agent.speed = _storedAgentSpeed;
        }
    }

    public void ResetRuntimeStatus()
    {
        if (characterStatus != null)
        {
            characterStatus.currentHealth = characterStatus.maxHealth;
        }

        _cooldownTimer = 0.0f;
        _outsideMoveAreaTimer = 0.0f;
        _isDown = false;
        _isDead = false;
        _isDespawning = false;
        _hasNotifiedRemoved = false;
        _removalReason = EnemyRemovalReason.None;
        ClearAwareness();
        ResetSealHealth();
        ClearStunState();
    }

    protected bool IsPositionInMoveArea(Vector3 position)
    {
        if (!_useMoveArea)
        {
            return true;
        }

        Vector3 center = GetMoveAreaCenter();
        Vector3 halfSize = _moveAreaSize * 0.5f;
        Vector3 local = position - center;

        return Mathf.Abs(local.x) <= halfSize.x
            && Mathf.Abs(local.y) <= halfSize.y
            && Mathf.Abs(local.z) <= halfSize.z;
    }

    public bool IsTargetInMoveArea()
    {
        return _target == null || IsPositionInMoveArea(_target.position);
    }

    public bool IsSelfInsideMoveArea()
    {
        return IsPositionInMoveArea(transform.position);
    }

    public bool HasMoveArea => _useMoveArea;

    public void ClearAwarenessForState()
    {
        ClearAwareness();
    }

    public bool TryGetRandomMoveAreaPoint(out Vector3 point)
    {
        point = transform.position;

        if (!_useMoveArea)
        {
            return false;
        }

        Vector3 center = GetMoveAreaCenter();
        Vector3 halfSize = _moveAreaSize * 0.5f;

        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector3 desired = center + new Vector3(
                UnityEngine.Random.Range(-halfSize.x, halfSize.x),
                0.0f,
                UnityEngine.Random.Range(-halfSize.z, halfSize.z));
            desired.y = center.y;

            if (TrySampleMoveAreaPoint(desired, out point))
            {
                return true;
            }
        }

        return TrySampleMoveAreaPoint(center, out point);
    }

    private bool TrySampleMoveAreaPoint(Vector3 desired, out Vector3 point)
    {
        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, _navMeshSearchDistance, NavMesh.AllAreas)
            && IsPositionInMoveArea(hit.position))
        {
            point = hit.position;
            return true;
        }

        point = transform.position;
        return false;
    }

    public bool IsTargetWithinHomeChaseDistance()
    {
        if (_isCommittedAttack)
        {
            return true;
        }

        if (_spawnArea != null)
        {
            return _insideLeash;
        }

        if (_target == null || _maxChaseDistanceFromHome <= 0.0f)
        {
            return true;
        }

        return Vector3.Distance(_spawnPosition, _target.position) <= _maxChaseDistanceFromHome;
    }

    public bool SetHomeDestination()
    {
        return SetMoveDestination(_spawnPosition);
    }

    public bool IsAtHome()
    {
        return Vector3.Distance(transform.position, _spawnPosition) <= GetArrivalDistance();
    }

    public bool TryCorrectToNearbyNavMeshPosition()
    {
        if (IsStationary) return false;
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, _navMeshSearchDistance, NavMesh.AllAreas))
        {
            if (_agent != null && _agent.enabled)
            {
                _agent.Warp(hit.position);
            }
            else
            {
                transform.position = hit.position;
            }

            return true;
        }

        if (NavMesh.SamplePosition(_spawnPosition, out hit, _navMeshSearchDistance, NavMesh.AllAreas))
        {
            if (_agent != null && _agent.enabled)
            {
                _agent.Warp(hit.position);
            }
            else
            {
                transform.position = hit.position;
            }

            return true;
        }

        return false;
    }

    public void BeginDirectMovement()
    {
        if (_isUsingDirectMovement)
        {
            return;
        }

        _isUsingDirectMovement = true;

        if (_agent != null && _agent.enabled)
        {
            if (_agent.isOnNavMesh)
            {
                _agent.isStopped = true;
                _agent.ResetPath();
            }

            _agent.enabled = false;
        }
    }

    public void EndDirectMovement()
    {
        if (!_isUsingDirectMovement)
        {
            return;
        }

        _isUsingDirectMovement = false;
        EnsureAgentOnNavMesh();
    }

    protected virtual void ReturnToSpawn()
    {
        _isUsingDirectMovement = false;
        transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);

        if (EnsureAgentOnNavMesh())
        {
            _agent.ResetPath();
            _agent.isStopped = true;
        }

        _outsideMoveAreaTimer = 0.0f;
    }

    public virtual void BeginReturnToHome()
    {
        ReturnToSpawn();
    }

    public bool BeginPopulationReturn()
    {
        if (_isDead || _isDespawning || _isPopulationReturning || BlocksPopulationReturn)
        {
            return false;
        }

        _isPopulationReturning = true;
        _populationReturnTimer = 0.0f;
        _populationStallTimer = 0.0f;
        _populationStallAnchor = transform.position;
        _populationDirectMove = false;
        _lifecycle = EnemyLifecycle.Return;
        _isCommittedAttack = false;
        ClearAwareness();
        stateMachine?.Shutdown();
        TickPopulationReturn();
        return _isPopulationReturning && !_isDespawning;
    }

    private void FinishPopulationReturn()
    {
        if (HasTarget() && IsTargetWithinHomeChaseDistance())
        {
            _isPopulationReturning = false;
            _lifecycle = EnemyLifecycle.Combat;
            RestartCombatState();
            return;
        }

        Despawn();
    }

    private void TickPopulationReturn()
    {
        if (_isDead || _isDespawning)
        {
            return;
        }

        _populationReturnTimer += Time.deltaTime;

        if (TryGetComponent(out Rigidbody body) && !body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        if (_isDown || _isFinishing || _isDisappearing)
        {
            _isPopulationReturning = false;
            _lifecycle = EnemyLifecycle.Combat;
            EnterDown();
            return;
        }

        if (IsStationary)
        {
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            FinishPopulationReturn();
            return;
        }

        if (_populationReturnTimer >= Mathf.Max(0.5f, _returnImpossibleTime))
        {
            transform.SetPositionAndRotation(_spawnPosition, _spawnRotation);
            FinishPopulationReturn();
            return;
        }

        Vector3 offset = _spawnPosition - transform.position;
        offset.y = 0.0f;

        if (offset.sqrMagnitude <= 1.0f)
        {
            transform.rotation = _spawnRotation;
            FinishPopulationReturn();
            return;
        }

        if (!_populationDirectMove && TryMoveAlongNavMeshHome())
        {
            if (EnemyMotionStall.HasProgress(_populationStallAnchor, transform.position))
            {
                _populationStallTimer = 0.0f;
                _populationStallAnchor = transform.position;
                return;
            }

            _populationStallTimer = EnemyMotionStall.Advance(_populationStallTimer, Time.deltaTime);

            if (!EnemyMotionStall.ShouldGiveUp(_populationStallTimer, EnemyMotionStall.ShortGiveUpSeconds))
            {
                return;
            }

            _populationDirectMove = true;
        }

        float speed = _agent != null && _agent.speed > 0.1f ? _agent.speed : 3.5f;
        StepToward(_spawnPosition, speed);
    }

    private bool TryMoveAlongNavMeshHome()
    {
        if (IsStationary || _agent == null || !_agent.updatePosition)
        {
            return false;
        }

        return SetMoveDestination(_spawnPosition);
    }

    public virtual void Despawn()
    {
        if (_isDead || _isDespawning)
        {
            return;
        }

        _isDespawning = true;
        _removalReason = EnemyRemovalReason.Despawned;
        CleanupForRemoval();
        Destroy(gameObject);
    }

    protected virtual bool UsesWarpMoveAreaReturn => true;

    private void UpdateMoveAreaReturn()
    {
        if (!UsesWarpMoveAreaReturn || !_useMoveArea || _isDead || IsCombatAIFrozen)
        {
            return;
        }

        if (IsPositionInMoveArea(transform.position))
        {
            _outsideMoveAreaTimer = 0.0f;
            return;
        }

        _outsideMoveAreaTimer += Time.deltaTime;

        if (_outsideMoveAreaTimer >= _returnToSpawnDelay)
        {
            ReturnToSpawn();
        }
    }

    private Vector3 GetMoveAreaCenter()
    {
        if (_moveAreaCenter != null)
        {
            return _moveAreaCenter.position + _moveAreaOffset;
        }

        Vector3 center = _hasSpawnPose ? _spawnPosition : transform.position;
        return center + _moveAreaOffset;
    }

    /// <summary>
    /// 攻撃クールダウンをリセットする
    /// </summary>
    public void ResetAttackCooldown()
    {
        _cooldownTimer = 0.0f;
    }

    /// <summary>
    /// 攻撃クールダウンの時間を進める
    /// </summary>
    public bool UpdateAttackCooldown()
    {
        _cooldownTimer += Time.deltaTime;

        return _cooldownTimer >= _attackCooldown;
    }

    protected virtual void EnterDown()
    {
        _isDown = true;
        _isCommittedAttack = false;
        ClearAwareness();
        StopMove();
    }

    protected virtual void RecoverFromDown()
    {
        _isDown = false;
        ResetSealHealth();
        ResumeMove();
    }

    public void SetTarget(Transform target)
    {
        _target = target;
    }

    protected virtual void Die()
    {
        if (_isDead || _isDespawning)
        {
            return;
        }

        _isDead = true;
        _lifecycle = EnemyLifecycle.Dead;
        _isCommittedAttack = false;
        StopMove();
        _removalReason = EnemyRemovalReason.Defeated;
        ReportMissionKill();
        Died?.Invoke(this);
        Destroy(gameObject);
    }

    protected virtual void OnDestroy()
    {
        ReleaseVisionDebugView();
        NotifyRemoved();
    }

    private void CleanupForRemoval()
    {
        StopAllCoroutines();
        CancelInvoke();
        StopMove();

        if (stateMachine != null)
        {
            stateMachine.Shutdown();
        }

        if (_agent != null && _agent.enabled)
        {
            _agent.isStopped = true;
            _agent.ResetPath();
        }

        Collider[] colliders = GetComponentsInChildren<Collider>();
        foreach (Collider targetCollider in colliders)
        {
            targetCollider.enabled = false;
        }

        ParticleSystem[] particles = GetComponentsInChildren<ParticleSystem>();
        foreach (ParticleSystem particle in particles)
        {
            particle.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        AudioSource[] audioSources = GetComponentsInChildren<AudioSource>();
        foreach (AudioSource audioSource in audioSources)
        {
            audioSource.Stop();
        }
    }

    private void NotifyRemoved()
    {
        if (_hasNotifiedRemoved)
        {
            return;
        }

        _hasNotifiedRemoved = true;
        Removed?.Invoke(this);
    }

    private float GetArrivalDistance()
    {
        if (_agent != null)
        {
            return Mathf.Max(0.2f, _agent.stoppingDistance + 0.2f);
        }

        return 0.5f;
    }

    private void InitializeRuntimeStatus()
    {
        if (characterStatus != null)
        {
            characterStatus = Instantiate(characterStatus);
        }
    }

    private void ResetSealHealth()
    {
        _currentSealHealth = Mathf.Max(1, _maxSealHealth);
    }

    public void TakeDamage(int damage)
    {
        ApplyIncomingDamage(damage);
    }

    protected virtual void ApplyIncomingDamage(int damage)
    {
        if (_isDead || _isDespawning || IsCombatAIFrozen || damage <= 0)
        {
            return;
        }

        if (_damageModel == EnemyDamageModel.Health)
        {
            ApplyHealthDamage(damage);
            return;
        }

        TakeSealHit();
    }

    private void ApplyHealthDamage(int damage)
    {
        if (characterStatus == null)
        {
            return;
        }

        characterStatus.currentHealth -= damage;

        if (characterStatus.currentHealth <= 0.0f)
        {
            Die();
        }
    }

    private void TakeSealHit()
    {
        if (_isDown)
        {
            return;
        }

        _currentSealHealth = Mathf.Max(0, _currentSealHealth - 1);

        if (_currentSealHealth <= 0)
        {
            EnterDown();
        }
    }

    /// <summary>
    /// 対象にダメージを与えられるか確認し、可能ならダメージを与える
    /// </summary>
    public bool TryAttackDamage(Collider targetCollider)
    {
        if (targetCollider == null)
        {
            return false;
        }

        Player player = targetCollider.GetComponent<Player>();

        if (player != null)
        {
            return player.TryDamage(_attackDamage);
        }

        IDamageable damageable = targetCollider.GetComponent<IDamageable>();

        if (damageable == null)
        {
            damageable = targetCollider.GetComponentInParent<IDamageable>();
        }

        if (damageable == null || ReferenceEquals(damageable, this))
        {
            return false;
        }

        damageable.TakeDamage(_attackDamage);
        return true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other == null || _isDead || _isDespawning)
        {
            return;
        }

        HandleIncomingAttack(other);
    }

    protected virtual void HandleIncomingAttack(Collider other)
    {
        if (_isDead || _isDespawning || _isFinishing || _isDisappearing || _isStunned)
        {
            return;
        }

        if (!IsPlayerAttack(other))
        {
            return;
        }

        Destroy(other.gameObject);

        if (_isDown)
        {
            if (_treatSealAttackAsFinisherWhenDown)
            {
                TryFinishWhileDown();
            }

            return;
        }

        TakeSealHit();
    }

    private bool IsFinisherAttack(Collider targetCollider)
    {
        if (HasTag(targetCollider, _finisherTag))
        {
            return true;
        }

        return targetCollider.GetComponent<EnemyFinisherMarker>() != null
            || targetCollider.GetComponentInParent<EnemyFinisherMarker>() != null;
    }

    private bool HasTag(Collider targetCollider, string tagName)
    {
        return !string.IsNullOrEmpty(tagName) && targetCollider.gameObject.tag == tagName;
    }

    private void ReportMissionKill()
    {
        if (_enemyData == null)
        {
            return;
        }

        Missionmanager mission = Missionmanager.Instance;

        if (mission == null || mission.targetObject == null)
        {
            return;
        }

        mission.AddKill(_enemyData);
    }

    protected virtual float GetPerceptionRange()
    {
        return _alertDistance;
    }

    protected virtual float GetAlertConfirmTime()
    {
        return _alertConfirmTime;
    }

    protected virtual float GetForcedPerceptionRange()
    {
        return 0.0f;
    }

    private void TickPerception()
    {
        if (_isDead || _isDespawning || _isDown || IsCombatAIFrozen)
        {
            return;
        }

        if (!HasTarget())
        {
            ClearAwareness();
            return;
        }

        if (_awareness == EnemyAwareness.Engaged)
        {
            UpdateEngagedPerception();
            return;
        }

        if (!CanSeeTarget())
        {
            ClearAwareness();
            return;
        }

        if (_awareness == EnemyAwareness.Unaware)
        {
            _awareness = EnemyAwareness.Alert;
            _awarenessTimer = 0.0f;

            if(EffectPoolManager.Instance)
            {
                var effPosition = GetEyePosition() + (Vector3.up * 0.75f);
                EffectPoolManager.Instance.Play(_effectKey, effPosition, Quaternion.LookRotation(Camera.main.transform.position - effPosition));
            }

            return;
        }

        _awarenessTimer += Time.deltaTime;

        if (_awarenessTimer >= GetAlertConfirmTime())
        {
            _awareness = EnemyAwareness.Engaged;
            _lostSightTimer = 0.0f;
        }
    }

    private void UpdateEngagedPerception()
    {
        if (!IsTargetWithinHomeChaseDistance() || IsTargetLost())
        {
            ClearAwareness();
            return;
        }

        if (HasLineOfSightToTarget())
        {
            _lostSightTimer = 0.0f;
            return;
        }

        _lostSightTimer += Time.deltaTime;

        if (_lostSightTimer >= _sightMemoryDuration)
        {
            ClearAwareness();
        }
    }

    private bool CanSeeTarget()
    {
        return IsInPerceptionDistance() && IsTargetInFieldOfView() && HasLineOfSightToTarget();
    }

    private bool IsInPerceptionDistance()
    {
        if (!HasTarget() || !IsTargetWithinHomeChaseDistance())
        {
            return false;
        }

        float forcedRange = GetForcedPerceptionRange();

        if (forcedRange > 0.0f && IsTargetInDistance(forcedRange))
        {
            return true;
        }

        return IsTargetInDistance(GetPerceptionRange());
    }

    private void ClearAwareness()
    {
        _awareness = EnemyAwareness.Unaware;
        _awarenessTimer = 0.0f;
        _lostSightTimer = 0.0f;
    }

    private Vector3 GetEyePosition()
    {
        return transform.position + Vector3.up * _eyeHeight;
    }

    private Vector3 GetFlatForward()
    {
        Vector3 forward = transform.forward;
        forward.y = 0.0f;

        if (forward.sqrMagnitude <= 0.0001f)
        {
            return Vector3.forward;
        }

        return forward.normalized;
    }

    private bool IsOwnCollider(Collider targetCollider)
    {
        if (targetCollider == null)
        {
            return false;
        }

        Transform hitTransform = targetCollider.transform;
        return hitTransform == transform || hitTransform.IsChildOf(transform);
    }

    private bool IsTargetCollider(Collider targetCollider)
    {
        if (_target == null || targetCollider == null)
        {
            return false;
        }

        Transform hitTransform = targetCollider.transform;
        return hitTransform == _target
            || hitTransform.IsChildOf(_target)
            || _target.IsChildOf(hitTransform);
    }

    public float SeparationRadius => Mathf.Max(0.05f, _enemySeparationRadius);

    public bool IsSeparationProbe(Collider collider)
    {
        return _separationProbe != null && collider == _separationProbe;
    }

    public virtual bool IsStationary => false;

    public void PushHorizontal(Vector3 offset)
    {
        if (IsStationary) return;
        offset.y = 0.0f;

        if (offset.sqrMagnitude <= 0.0000001f)
        {
            return;
        }

        if (_isUsingDirectMovement || _agent == null || !_agent.enabled || !_agent.isOnNavMesh)
        {
            transform.position += offset;
            return;
        }

        _agent.Move(offset);
    }

    public void IgnorePlayerBodyCollision()
    {
        _releasePlayerCollisionWhenClear = false;
        ApplyPlayerCollisionExclude();
    }

    public void ReleasePlayerBodyCollision()
    {
        if (_ignoredPlayerColliders.Count == 0)
        {
            return;
        }

        _releasePlayerCollisionWhenClear = true;
    }

    private void LateUpdate()
    {
        UpdateVisionDebugView();
        SeparateFromNearbyEnemies();

        if (_releasePlayerCollisionWhenClear && !IsPlayerOverlappingBody())
        {
            _releasePlayerCollisionWhenClear = false;
            RestorePlayerBodyCollision();
        }
    }

    private void SetupEnemyColliders()
    {
        int enemyLayer = LayerMask.NameToLayer("Enemy");

        if (enemyLayer < 0)
        {
            return;
        }

        int enemyBit = 1 << enemyLayer;
        Collider[] colliders = GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider body = colliders[i];

            if (body == null || body.gameObject.name == "EnemySeparation")
            {
                continue;
            }

            body.gameObject.layer = enemyLayer;
            LayerMask exclude = body.excludeLayers;
            exclude.value |= enemyBit;
            body.excludeLayers = exclude;
        }

        Transform existing = transform.Find("EnemySeparation");
        GameObject probeObject = existing != null ? existing.gameObject : new GameObject("EnemySeparation");

        if (existing == null)
        {
            probeObject.transform.SetParent(transform, false);
        }

        probeObject.layer = enemyLayer;
        _separationProbe = probeObject.GetComponent<SphereCollider>();

        if (_separationProbe == null)
        {
            _separationProbe = probeObject.AddComponent<SphereCollider>();
        }

        _separationProbe.isTrigger = true;
        _separationProbe.radius = SeparationRadius;
        _separationProbe.center = Vector3.zero;
        LayerMask include = default;
        include.value = enemyBit;
        _separationProbe.includeLayers = include;
    }

    private void SeparateFromNearbyEnemies()
    {
        if (_isDead || _isDespawning || _separationProbe == null)
        {
            return;
        }

        int enemyLayer = LayerMask.NameToLayer("Enemy");

        if (enemyLayer < 0)
        {
            return;
        }

        float radius = SeparationRadius;
        Collider[] hits = Physics.OverlapSphere(
            _separationProbe.transform.position + _separationProbe.center,
            radius,
            1 << enemyLayer,
            QueryTriggerInteraction.Collide);

        for (int i = 0; i < hits.Length; i++)
        {
            Collider hit = hits[i];

            if (hit == null || hit == _separationProbe)
            {
                continue;
            }

            Enemy other = hit.GetComponentInParent<Enemy>();

            if (other == null || other == this || other.IsDead || other.IsDespawning || !other.IsSeparationProbe(hit))
            {
                continue;
            }

            if (IsStationary || (!other.IsStationary && GetInstanceID() < other.GetInstanceID()))
            {
                continue;
            }

            Vector3 offset = transform.position - other.transform.position;
            offset.y = 0.0f;
            float distance = offset.magnitude;
            float needed = radius + other.SeparationRadius;

            if (distance >= needed)
            {
                continue;
            }

            Vector3 direction = distance <= 0.0001f ? Vector3.right : offset / distance;
            float push = (needed - distance) * (other.IsStationary ? 1.0f : 0.5f);
            PushHorizontal(direction * push);
            other.PushHorizontal(-direction * push);
        }
    }

    private void ApplyPlayerCollisionExclude()
    {
        if (_ignoredPlayerColliders.Count > 0)
        {
            return;
        }

        int playerLayer = LayerMask.NameToLayer("Player");

        if (playerLayer < 0)
        {
            return;
        }

        int playerBit = 1 << playerLayer;
        Collider[] colliders = GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider body = colliders[i];

            if (body == null || body == _separationProbe)
            {
                continue;
            }

            _ignoredPlayerColliders.Add(new IgnoredBodyCollider
            {
                Collider = body,
                ExcludeLayers = body.excludeLayers
            });

            LayerMask exclude = body.excludeLayers;
            exclude.value |= playerBit;
            body.excludeLayers = exclude;
        }
    }

    private void RestorePlayerBodyCollision()
    {
        for (int i = 0; i < _ignoredPlayerColliders.Count; i++)
        {
            IgnoredBodyCollider state = _ignoredPlayerColliders[i];

            if (state.Collider != null)
            {
                state.Collider.excludeLayers = state.ExcludeLayers;
            }
        }

        _ignoredPlayerColliders.Clear();
    }

    private bool IsPlayerOverlappingBody()
    {
        int playerLayer = LayerMask.NameToLayer("Player");

        if (playerLayer < 0)
        {
            return false;
        }

        Collider[] hits = Physics.OverlapSphere(
            transform.position + Vector3.up * 0.4f,
            0.75f,
            1 << playerLayer,
            QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            if (hits[i] != null && !IsOwnCollider(hits[i]))
            {
                return true;
            }
        }

        return false;
    }

    protected virtual void OnDrawGizmosSelected()
    {
        DrawVisionFanGizmo(Color.cyan);
    }

    protected void DrawVisionFanGizmo(Color color)
    {
        Vector3 eye = transform.position + Vector3.up * _eyeHeight;
        Vector3 forward = transform.forward;
        forward.y = 0.0f;

        if (forward.sqrMagnitude <= 0.0001f)
        {
            forward = Vector3.forward;
        }
        else
        {
            forward.Normalize();
        }

        float range = Mathf.Max(0.1f, _alertDistance);
        Quaternion left = Quaternion.AngleAxis(-_viewAngle * 0.5f, Vector3.up);
        Quaternion right = Quaternion.AngleAxis(_viewAngle * 0.5f, Vector3.up);

        Gizmos.color = color;
        Gizmos.DrawLine(eye, eye + left * forward * range);
        Gizmos.DrawLine(eye, eye + right * forward * range);
        Gizmos.DrawLine(eye, eye + forward * range);
    }

    protected void DrawMoveAreaGizmo(Color color)
    {
        if (!_useMoveArea)
        {
            return;
        }

        Gizmos.color = color;
        Gizmos.DrawWireCube(GetMoveAreaCenter(), _moveAreaSize);
    }

    private bool CanControlAgent =>
        _agent != null && _agent.isActiveAndEnabled && _agent.isOnNavMesh;

    protected bool EnsureAgentOnNavMesh()
    {
        if (IsStationary || _isUsingDirectMovement || _agent == null)
        {
            return false;
        }

        PrepareAgentBody();

        if (_agent.isActiveAndEnabled && _agent.isOnNavMesh)
        {
            return true;
        }

        if (!TrySampleNavPosition(transform.position, out Vector3 position)
            && !TrySampleNavPosition(_spawnPosition, out position))
        {
            return false;
        }

        if (!_agent.enabled)
        {
            transform.position = position;
            _agent.enabled = true;
        }

        if (!_agent.isOnNavMesh || !_agent.Warp(position))
        {
            _agent.enabled = false;
            transform.position = position;
            _agent.enabled = true;
        }

        if (!_agent.isOnNavMesh)
        {
            return false;
        }

        _agent.ResetPath();
        _agent.isStopped = true;
        return true;
    }

    private bool TrySampleNavPosition(Vector3 desired, out Vector3 position)
    {
        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, _navMeshSearchDistance, NavMesh.AllAreas))
        {
            position = hit.position;
            return true;
        }

        position = desired;
        return false;
    }

    private void PrepareAgentBody()
    {
        if (!TryGetComponent(out Rigidbody body))
        {
            return;
        }

        if (!body.isKinematic)
        {
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            body.isKinematic = true;
        }

        body.useGravity = false;

        if (_isStunned || _isFinishing || _isDisappearing)
        {
            return;
        }

        RigidbodyConstraints constraints = body.constraints;
        constraints &= ~(RigidbodyConstraints.FreezePositionX
            | RigidbodyConstraints.FreezePositionY
            | RigidbodyConstraints.FreezePositionZ);
        constraints |= RigidbodyConstraints.FreezeRotation;
        body.constraints = constraints;
    }
}

public static class EnemyMotionStall
{
    public const float ProgressDistance = 0.05f;
    public const float GiveUpSeconds = 2.0f;
    public const float ShortGiveUpSeconds = 1.0f;
    public const float PathGraceSeconds = 0.35f;

    public static bool HasProgress(Vector3 from, Vector3 to)
    {
        Vector3 delta = to - from;
        delta.y = 0.0f;
        return delta.sqrMagnitude >= ProgressDistance * ProgressDistance;
    }

    public static float Advance(float stallSeconds, float deltaTime)
    {
        return stallSeconds + Mathf.Max(0.0f, deltaTime);
    }

    public static bool ShouldGiveUp(float stallSeconds, float limit)
    {
        return stallSeconds >= limit;
    }
}

using UnityEngine;

[CreateAssetMenu(menuName = "State/Player/Move")]
public class PlayerMove : PlayerState
{
    [Header("Transition State")]
    [SerializeField] private PlayerState _attackState;
    [Tooltip("剥離行動"),SerializeField] private PlayerState _peelState;
    [Tooltip("剥離行動のクールダウン"),SerializeField] private float _peelCooldown = 1.0f;

    [Header("移動速度")]
    [Tooltip("移動速度です。")]
    public float moveSpeed = 3.0f;

    [Header("ジャンプ力")]
    [Tooltip("ジャンプ力です。")]
    public float jumpForce = 5.0f;

    [Header("歩きのエフェクト設定")]
    [SerializeField] private string _walkEffectKey = "Walk";
    [SerializeField] private float _walkEffectInterval = 0.25f;
    private float _walkEffectTimer = 0.0f;


    public override void Update()
    {
        if (player.isGrounded)
        {   // ジャンプ中には遷移しないステート群

            // Attack
            if (player.playerInputData.AttackPressed && player.Status.CurrentSealCount > 0)
                player.ChangePlayerState(Instantiate(_attackState));

            // Peel
            if (player.playerInputData.PeelScrollPressed && player.TryPeelAction(_peelCooldown))
            {
                player.ChangePlayerState(Instantiate(_peelState));
            }

            // Finisher
            if (player.playerInputData.FinisherPressed)
            {
                Enemy enemy = Enemy.SelectFinisherTarget(player.transform);

                if (enemy != null && enemy.TryPerformFinisher(player.transform) && player._animator != null)
                {
                    player._animator.SetTrigger("Finish");
                }
            }
        }
    }

    public override void FixedUpdate()
    {
        Move();

        if (player.isGrounded && player.playerInputData.HasJumpBuffered(0.05f))
        {
            player.playerInputData.JumpPressedTime = -Mathf.Infinity;
            player.baseVelocity = new Vector3(
                player.baseVelocity.x,
                jumpForce,
                player.baseVelocity.z);

            if (player._animator != null)
            {
                player._animator.SetTrigger("Jump");
            }

            _walkEffectTimer = 0f;
            return;
        }

        if (player._animator != null)
        {
            player._animator.ResetTrigger("Jump");
        }

        UpdateWalkEffect();
    }

    private void Move()
    {
        Vector3 input =
            new Vector3(
                player.playerInputData.Move.x,
                0.0f,
                player.playerInputData.Move.y);

        input.Normalize();

        Vector3 velocity =
            (input.z * player.cameraForward + input.x * Vector3.Cross(Vector3.up, player.cameraForward)) * moveSpeed;

        if (velocity.sqrMagnitude > 0.0001f)
        {
            player.transform.rotation = Quaternion.Lerp(
                player.transform.rotation,
                Quaternion.LookRotation(velocity, Vector3.up),
                Time.fixedDeltaTime * moveSpeed * input.magnitude
            );

            if (player._animator != null) player._animator.SetBool("IsRun", true);
        }
        else
        {
            if (player._animator != null) player._animator.SetBool("IsRun", false);
        }

        player.baseVelocity = new Vector3(velocity.x, player.baseVelocity.y, velocity.z);
    }

    private void UpdateWalkEffect()
    {
        Vector3 velocity = player.baseVelocity;
        float horizontalSpeedSquared = velocity.x * velocity.x + velocity.z * velocity.z;

        if (!player.isGrounded || horizontalSpeedSquared <= 0.0001f)
        {
            _walkEffectTimer = 0f;
            return;
        }

        _walkEffectTimer -= Time.fixedDeltaTime;
        if (_walkEffectTimer > 0f)
        {
            return;
        }

        _walkEffectTimer = _walkEffectInterval;

        EffectPoolManager manager = EffectPoolManager.Instance;
        if (manager != null)
        {
            manager.Play(_walkEffectKey, player.transform.position + (player.transform.up * -0.5f), player.transform.rotation * Quaternion.Euler(0f, 65f, 0f));
        }
    }

    public override void Exit()
    {
        _walkEffectTimer = 0f;
        player.baseVelocity = Vector3.zero;
    }
}

using UnityEngine;

public class PlatformMovementAnimations : MonoBehaviour
{
    private static readonly int IsMoving = Animator.StringToHash("IsWalking");
    private static readonly int VelocityY = Animator.StringToHash("VelocityY");
    private static readonly int IsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int IsGliding = Animator.StringToHash("IsGliding");
    private Animator _animator;
    private PlatformMovement _platformMovement;
    private Rigidbody2D _rb;
    private TrailRenderer _trailRenderer;

    private bool ShouldTrailBeVisible => _platformMovement.IsGliding || _platformMovement.IsDashing;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _platformMovement = GetComponent<PlatformMovement>();
        _rb = GetComponent<Rigidbody2D>();
        _trailRenderer = GetComponent<TrailRenderer>();
    }

    private void OnEnable()
    {
        _platformMovement.OnMoveInputChange += HandleMoveInputChange;
    }

    private void OnDisable()
    {
        _platformMovement.OnMoveInputChange -= HandleMoveInputChange;
    }

    private void Update()
    {
        _animator.SetFloat(VelocityY, _rb.linearVelocityY);
        _animator.SetBool(IsGrounded, _platformMovement.IsGrounded);
        _animator.SetBool(IsGliding, _platformMovement.IsGliding);

        _trailRenderer.emitting = ShouldTrailBeVisible;
    }

    private void HandleMoveInputChange(Vector2 moveInput)
    {
        _animator.SetBool(IsMoving, moveInput.x != 0);
        if (moveInput.x != 0)
        {
            var localScale = transform.localScale;
            localScale.x = Mathf.Sign(moveInput.x);
            transform.localScale = localScale;
        }
    }
}
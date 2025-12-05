using System;
using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlatformMovement : MonoBehaviour
{
    [Header("Input References")] 
    [SerializeField]
    private InputActionReference moveAction;
    [SerializeField] 
    private InputActionReference jumpAction;
    [SerializeField] 
    private InputActionReference dashAction;
    
    [Header("Walk Settings")]
    [SerializeField]
    private float walkSpeed = 4f;
    [SerializeField] 
    private float acceleration = 5f;
    [SerializeField] 
    private float deceleration = 15f;

    [Header("Jump Settings")] 
    [SerializeField]
    private float jumpHeight = 2.5f;
    [SerializeField] 
    private LayerMask groundLayer;
    [SerializeField] 
    private int numberOfJumps = 2;
    [SerializeField] 
    private float inAirControl = 0.3f;
    [SerializeField] 
    private float jumpCancelDivider = 2f;
    [SerializeField]
    private float coyoteTime = 0.3f;
    [SerializeField]
    private float jumpBufferTime = 0.15f;

    [Header("Wall Slide Settings")] 
    [SerializeField]
    private bool wallSlideEnabled = true;
    [SerializeField]
    private float defaultFallMaxVelocity = 15f;
    [SerializeField] 
    private float wallSlideVelocity = 1f;

    [Header("Wall Jump Settings")] 
    [SerializeField]
    private bool wallJumpEnabled = true;
    [SerializeField] 
    private float horizontalVelocityApplied = 7f;
    
    [Header("Gliding Settings")]
    [SerializeField]
    private bool glidingEnabled = true;
    [SerializeField] 
    private float glidingVelocityY = 1f;
    [SerializeField]
    private float glidingVelocityX = 3f;
    [SerializeField] 
    private float maxGlidingTime = 3f;
    [SerializeField]
    private float glidingTriggerTime = 0.4f;
    
    [Header("Dash Settings")]
    [SerializeField]
    private bool dashEnabled = true;
    [SerializeField] 
    private float dashVelocity = 12f;
    [SerializeField] 
    private float dashDuration = 0.4f;

    public Action<Vector2> OnMoveInputChange;
    public bool IsGrounded => _isGrounded;
    public bool IsGliding => _isGliding;
    public bool IsDashing => _isDashing;

    private bool HasCoyoteTimePassed => _coyoteTimer > coyoteTime;
    
    private Rigidbody2D _rb;
    private Collider2D _collider;
    private Vector2 _moveInput;
    private bool _isGrounded;
    private bool _isNextToTheWall;
    private int _jumpsLeft;
    private bool _isJumpButtonPressed;
    private bool _isGliding;
    private float _glidingTimeLeft;
    private float _glidingTriggerTimer;
    private float _coyoteTimer;
    private bool _isDashing;
    private bool _canDash = true;
    private float _jumpBufferTimer;
    
    private void Awake()
    {
        _rb = GetComponent<Rigidbody2D>();
        _collider = GetComponent<Collider2D>();
    }

    private void OnEnable()
    {
        moveAction.action.performed += HandleWalkInput;
        moveAction.action.canceled += HandleWalkInput;
        jumpAction.action.performed += HandleJumpInput;
        jumpAction.action.canceled += HandleJumpCancel;
        dashAction.action.performed += HandleDashInput;
    }

    private void OnDisable()
    {
        moveAction.action.performed -= HandleWalkInput;
        moveAction.action.canceled -= HandleWalkInput;
        jumpAction.action.performed -= HandleJumpInput;
        jumpAction.action.canceled -= HandleJumpCancel;
        dashAction.action.performed -= HandleDashInput;
    }

    private void HandleDashInput(InputAction.CallbackContext ctx)
    {
        if (_canDash && dashEnabled && !_isDashing && _moveInput.magnitude != 0)
        {
            var direction = _moveInput.normalized;
            StartCoroutine(Dash(direction));
        }
    }

    private IEnumerator Dash(Vector2 direction)
    {
        _isDashing = true;
        _canDash = false;
        _rb.linearVelocity = direction * dashVelocity;
        yield return new WaitForSeconds(dashDuration);
        _isDashing = false;
        _rb.linearVelocity = Vector2.zero;
    }

    private void HandleJumpCancel(InputAction.CallbackContext ctx)
    {
        _isJumpButtonPressed = false;
        if (_rb.linearVelocityY > 0)
        {
            _rb.linearVelocityY /= jumpCancelDivider;
        }
    }

    private void HandleJumpInput(InputAction.CallbackContext ctx)
    {
        _isJumpButtonPressed = true;
        _jumpBufferTimer = jumpBufferTime;

        TryJump();
    }

    private void TryJump()
    {
        if (!HasCoyoteTimePassed || _jumpsLeft > 0 || (wallJumpEnabled && _isNextToTheWall))
        {
            Jump();
            _jumpBufferTimer = 0;
            if (!_isGrounded && _isNextToTheWall && wallJumpEnabled)
            {
                _rb.linearVelocityX = -Mathf.Sign(transform.localScale.x) * horizontalVelocityApplied;
            }
        }
    }

    private void Jump()
    {
        var actualGravity = Mathf.Abs(Physics2D.gravity.y) * _rb.gravityScale;
        _rb.linearVelocityY = Mathf.Sqrt(2 * jumpHeight * actualGravity);
        _jumpsLeft--;
    }
    
    private void HandleWalkInput(InputAction.CallbackContext ctx)
    {
        _moveInput = ctx.ReadValue<Vector2>();
        OnMoveInputChange?.Invoke(_moveInput);
    }

    private void Update()
    {
        _isNextToTheWall = WallCheck();
        _isGrounded = GroundCheck();
        if (_isGrounded  && _rb.linearVelocityY <= 0)
        {
            ResetDash();
            ResetCoyoteTime();
            ResetJumps();
            ResetGlider();
            ConsumeJumpBuffer();
        }
        
        HandleGliding();
        HandleWalking();
        HandleWallSlide();
        UpdateCoyoteTime();
        UpdateJumpBuffer();
        LateJumpDecrease();
    }

    private void LateJumpDecrease()
    {
        if (_jumpsLeft == numberOfJumps && HasCoyoteTimePassed)
        {
            _jumpsLeft--;
        }
        
    }

    private void UpdateCoyoteTime()
    {
        if (!_isGrounded && !HasCoyoteTimePassed)
        {
            _coyoteTimer += Time.deltaTime;
        }
    }

    private void UpdateJumpBuffer()
    {
        if (_jumpBufferTimer > 0)
        {
            _jumpBufferTimer -= Time.deltaTime;
        }
    }

    private void ConsumeJumpBuffer()
    {
        if (_jumpBufferTimer > 0)
        {
            TryJump();
        }
    }
    
    private void HandleGliding()
    {
        if (glidingEnabled && !_isGliding && _isJumpButtonPressed)
        {
            _glidingTriggerTimer += Time.deltaTime;
            if (_glidingTriggerTimer > glidingTriggerTime)
            {
                _isGliding = true;
                _glidingTriggerTimer = 0;
            }
        }

        if (_isGliding && _rb.linearVelocityY < 0)
        {
            _rb.linearVelocityY = Mathf.Max(_rb.linearVelocityY, -glidingVelocityY);
            _rb.linearVelocityX = Mathf.Sign(transform.localScale.x) * glidingVelocityX;
            _glidingTimeLeft -= Time.deltaTime;
            if (_glidingTimeLeft <= 0)
            {
                _isGliding = false;
            }
        }

        if (!_isJumpButtonPressed || _isGrounded)
        {
            _isGliding = false;
            _glidingTriggerTimer = 0;
        }
    }

    private void HandleWallSlide()
    {
        var slideVelocity = (_isNextToTheWall && wallSlideEnabled) ? -wallSlideVelocity : -defaultFallMaxVelocity;
        if (_rb.linearVelocityY < 0)
        {
            _rb.linearVelocityY = Mathf.Max(_rb.linearVelocityY, slideVelocity);
        }
    }

    private void HandleWalking()
    {
        var change = _moveInput.x != 0 ? acceleration : deceleration;
        var control = _isGrounded ? 1 : inAirControl;
        _rb.linearVelocityX = Mathf.Lerp(
            _rb.linearVelocityX, _moveInput.x * walkSpeed, Time.deltaTime * change * control);
    }

    private void ResetJumps()
    {
        _jumpsLeft = numberOfJumps;
    }

    private void ResetGlider()
    {
        _glidingTimeLeft = maxGlidingTime;
    }

    private void ResetCoyoteTime()
    {
        _coyoteTimer = 0;
    }

    private void ResetDash()
    {
        _canDash = true;
    }

    private bool GroundCheck()
    {
        var colliderBottomCenter = new Vector2(
            _collider.bounds.center.x, 
            _collider.bounds.min.y);

        return Physics2D.OverlapBox(
            colliderBottomCenter,
            new Vector2(_collider.bounds.size.x - 0.1f, 0.1f), 0, groundLayer);
    }

    private bool WallCheck()
    {
        var sidePosition = transform.localScale.x < 0 ? _collider.bounds.min.x : _collider.bounds.max.x;
        var colliderSideCenter = new Vector2(sidePosition, _collider.bounds.center.y);
        return Physics2D.OverlapCircle(colliderSideCenter, 0.1f, groundLayer);
    }
}

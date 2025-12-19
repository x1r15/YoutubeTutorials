using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class FpsMovement : MonoBehaviour
{
    public enum MovementState
    {
        Walking,
        Sprinting,
        Crouching
    }

    [Header("Speed")]
    [SerializeField] private float walkSpeed = 5f;
    [SerializeField] private float sprintSpeed = 8f;
    [SerializeField] private float crouchSpeed = 2f;
    [SerializeField] private float speedSmoothTime = 0.1f;
    [SerializeField] [Range(0f, 1f)] private float airControlMultiplier = 0.5f;

    [Header("Jump and Fall")]
    [SerializeField] private float jumpForce = 7f;
    [SerializeField] private float gravity = -12f;
    [SerializeField] private float initialFallVelocity = -2f;
    [SerializeField] private float coyoteTime = 0.15f;
    [SerializeField] private float jumpBufferTime = 0.1f;

    [Header("Ground Check")]
    [SerializeField] private float groundCheckDistance = 0.1f;
    [SerializeField] private LayerMask groundLayers = ~0;

    [Header("Crouching")]
    [SerializeField] private float standingHeight = 2f;
    [SerializeField] private float crouchHeight = 1f;
    [SerializeField] private float crouchTransitionSpeed = 10f;
    [SerializeField] private float cameraOffset = 0.4f;

    [Header("References")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private InputActionReference moveAction;
    [SerializeField] private InputActionReference jumpAction;
    [SerializeField] private InputActionReference crouchAction;
    [SerializeField] private InputActionReference sprintAction;

    public event Action<MovementState> OnStateChanged;

    private CharacterController _characterController;
    private Vector2 _moveInput;
    private float _verticalVelocity;
    private MovementState _currentState = MovementState.Walking;
    private bool _sprintHeld;

    private float _currentSpeed;
    private float _speedVelocity;
    private float _lastGroundedTime;
    private float _jumpBufferTimer;
    private bool _isGrounded;

    public MovementState CurrentState => _currentState;

    private float TargetSpeed => _currentState switch
    {
        MovementState.Crouching => crouchSpeed,
        MovementState.Sprinting => sprintSpeed,
        _ => walkSpeed
    };

    private float TargetHeight => _currentState switch
    {
        MovementState.Crouching => crouchHeight,
        _ => standingHeight
    };

    private void Awake()
    {
        _characterController = GetComponent<CharacterController>();
    }

    private void OnEnable()
    {
        moveAction.action.performed += OnMove;
        moveAction.action.canceled += OnMove;
        jumpAction.action.performed += OnJump;
        crouchAction.action.performed += OnCrouch;
        sprintAction.action.performed += OnSprintPressed;
        sprintAction.action.canceled += OnSprintReleased;
    }

    private void OnDisable()
    {
        moveAction.action.performed -= OnMove;
        moveAction.action.canceled -= OnMove;
        jumpAction.action.performed -= OnJump;
        crouchAction.action.performed -= OnCrouch;
        sprintAction.action.performed -= OnSprintPressed;
        sprintAction.action.canceled -= OnSprintReleased;
    }

    private void Update()
    {
        UpdateGroundedState();
        HandleJumpBuffer();
        HandleGravity();
        HandleMovement();
        HandleHeightTransition();
    }

    private void UpdateGroundedState()
    {
        _isGrounded = CheckGrounded();

        if (_isGrounded)
        {
            _lastGroundedTime = Time.time;
        }
    }

    private bool CheckGrounded()
    {
        if (_characterController.isGrounded) return true;

        float radius = _characterController.radius;
        Vector3 origin = transform.position + Vector3.up * radius;

        return Physics.SphereCast(origin, radius * 0.95f, Vector3.down, out _, groundCheckDistance, groundLayers);
    }

    private bool CanJump()
    {
        return Time.time - _lastGroundedTime <= coyoteTime;
    }

    private void HandleJumpBuffer()
    {
        if (_jumpBufferTimer > 0)
        {
            _jumpBufferTimer -= Time.deltaTime;

            if (_isGrounded && _jumpBufferTimer > 0)
            {
                ExecuteJump();
                _jumpBufferTimer = 0;
            }
        }
    }

    private void OnMove(InputAction.CallbackContext ctx)
    {
        _moveInput = ctx.ReadValue<Vector2>();
    }

    private void OnJump(InputAction.CallbackContext ctx)
    {
        if (CanJump())
        {
            ExecuteJump();
        }
        else
        {
            _jumpBufferTimer = jumpBufferTime;
        }
    }

    private void ExecuteJump()
    {
        _verticalVelocity = jumpForce;
        _lastGroundedTime = float.MinValue;
    }

    private void OnCrouch(InputAction.CallbackContext ctx)
    {
        switch (_currentState)
        {
            case MovementState.Crouching when CanStandUp():
                SetState(_sprintHeld ? MovementState.Sprinting : MovementState.Walking);
                break;
            case MovementState.Walking:
            case MovementState.Sprinting:
                SetState(MovementState.Crouching);
                break;
        }
    }

    private void OnSprintPressed(InputAction.CallbackContext ctx)
    {
        _sprintHeld = true;
        if (_currentState == MovementState.Walking)
        {
            SetState(MovementState.Sprinting);
        }
    }

    private void OnSprintReleased(InputAction.CallbackContext ctx)
    {
        _sprintHeld = false;
        if (_currentState == MovementState.Sprinting)
        {
            SetState(MovementState.Walking);
        }
    }

    private void SetState(MovementState newState)
    {
        if (_currentState == newState) return;

        _currentState = newState;
        OnStateChanged?.Invoke(_currentState);
    }

    private bool CanStandUp()
    {
        float heightDifference = standingHeight - _characterController.height;
        if (heightDifference <= 0) return true;

        float radius = _characterController.radius;
        Vector3 origin = transform.position + Vector3.up * (_characterController.height - radius);

        return !Physics.SphereCast(origin, radius, Vector3.up, out _, heightDifference);
    }

    private void HandleGravity()
    {
        if (_isGrounded && _verticalVelocity < 0)
        {
            _verticalVelocity = initialFallVelocity;
        }

        _verticalVelocity += gravity * Time.deltaTime;
    }

    private void HandleMovement()
    {
        _currentSpeed = Mathf.SmoothDamp(_currentSpeed, TargetSpeed, ref _speedVelocity, speedSmoothTime);

        var move = cameraTransform.TransformDirection(new Vector3(_moveInput.x, 0, _moveInput.y)).normalized;
        var speedMultiplier = _isGrounded ? 1f : airControlMultiplier;
        var finalMove = move * (_currentSpeed * speedMultiplier);
        finalMove.y = _verticalVelocity;

        var collisions = _characterController.Move(finalMove * Time.deltaTime);
        if ((collisions & CollisionFlags.Above) != 0)
        {
            _verticalVelocity = initialFallVelocity;
        }
    }

    private void HandleHeightTransition()
    {
        var currentHeight = _characterController.height;
        var targetHeight = TargetHeight;

        if (Mathf.Abs(currentHeight - targetHeight) < 0.01f)
        {
            _characterController.height = targetHeight;
            return;
        }

        var newHeight = Mathf.Lerp(currentHeight, targetHeight, Time.deltaTime * crouchTransitionSpeed);
        _characterController.height = newHeight;
        _characterController.center = Vector3.up * (newHeight * 0.5f);

        var cameraTargetPosition = cameraTransform.localPosition;
        cameraTargetPosition.y = targetHeight - cameraOffset;
        cameraTransform.localPosition = Vector3.Lerp(
            cameraTransform.localPosition, cameraTargetPosition, Time.deltaTime * crouchTransitionSpeed);
    }
}

using System;
using Godot;
using Gravebound.Actors;

namespace Gravebound.Core;

public partial class SpectatorCamera : Camera3D
{
    public const float MinSpeed = 2.0f;
    public const float MaxSpeed = 180.0f;
    public const float DefaultSpeed = 18.0f;
    public const float SpeedStepFactor = 1.15f;
    private const float MouseSensitivity = 0.0025f;
    private const float MaxPitchRad = 1.48352986f; // 85 deg

    public event Action<float>? SpeedChanged;

    public float CurrentSpeed => _currentSpeed;
    public bool IsLooking => _isLooking;

    private float _currentSpeed = DefaultSpeed;
    private float _yaw;
    private float _pitch;
    private Vector3 _velocity;
    private bool _isLooking;
    private bool _isActive;

    public override void _Ready()
    {
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;
        Fov = 52.0f;
        SetActive(_isActive);
    }

    public override void _ExitTree()
    {
        ReleaseLook();
    }

    public override void _Notification(int what)
    {
        if (what == NotificationApplicationFocusOut ||
            what == NotificationWMWindowFocusOut ||
            what == NotificationPaused)
        {
            ReleaseLook();
        }
    }

    public void SetActive(bool active)
    {
        _isActive = active;
        Current = active;
        SetProcess(active);
        SetProcessInput(active);
        SetProcessUnhandledInput(active);

        if (!active)
        {
            _velocity = Vector3.Zero;
            ReleaseLook();
        }
    }

    public void ActivateFromTransform(Transform3D startTransform, float fov = 52.0f)
    {
        Fov = fov;
        GlobalTransform = startTransform;
        _velocity = Vector3.Zero;

        Vector3 euler = startTransform.Basis.GetEuler(EulerOrder.Yxz);
        _pitch = Mathf.Clamp(euler.X, -MaxPitchRad, MaxPitchRad);
        _yaw = euler.Y;
        ApplyLookRotation();

        SetActive(true);
        SpeedChanged?.Invoke(_currentSpeed);
    }

    public void ReleaseLook()
    {
        _isLooking = false;
        if (Input.MouseMode == Input.MouseModeEnum.Captured)
        {
            Input.MouseMode = Input.MouseModeEnum.Visible;
        }
    }

    public void AdjustSpeedByFactor(float factor)
    {
        SetSpeed(_currentSpeed * factor);
    }

    public void SetSpeed(float speed)
    {
        float clamped = Mathf.Clamp(speed, MinSpeed, MaxSpeed);
        if (!Mathf.IsEqualApprox(_currentSpeed, clamped))
        {
            _currentSpeed = clamped;
            SpeedChanged?.Invoke(_currentSpeed);
        }
        else
        {
            _currentSpeed = clamped;
            SpeedChanged?.Invoke(_currentSpeed);
        }
    }

    public override void _Input(InputEvent @event)
    {
        if (!_isActive)
        {
            return;
        }

        if (_isLooking &&
            @event is InputEventMouseButton mouseButton &&
            mouseButton.ButtonIndex == MouseButton.Right &&
            !mouseButton.Pressed)
        {
            ReleaseLook();
            GetViewport()?.SetInputAsHandled();
            return;
        }

        if (_isLooking && @event is InputEventMouseMotion motion)
        {
            _yaw -= motion.Relative.X * MouseSensitivity;
            _pitch = Mathf.Clamp(_pitch - motion.Relative.Y * MouseSensitivity, -MaxPitchRad, MaxPitchRad);
            ApplyLookRotation();
            GetViewport()?.SetInputAsHandled();
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (!_isActive || HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        if (@event is InputEventMouseButton mouseButton)
        {
            if (mouseButton.ButtonIndex == MouseButton.Right)
            {
                if (mouseButton.Pressed)
                {
                    _isLooking = true;
                    Input.MouseMode = Input.MouseModeEnum.Captured;
                }
                else
                {
                    ReleaseLook();
                }
                GetViewport()?.SetInputAsHandled();
                return;
            }

            if (mouseButton.Pressed)
            {
                if (mouseButton.ButtonIndex == MouseButton.WheelUp)
                {
                    AdjustSpeedByFactor(SpeedStepFactor);
                    GetViewport()?.SetInputAsHandled();
                }
                else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
                {
                    AdjustSpeedByFactor(1.0f / SpeedStepFactor);
                    GetViewport()?.SetInputAsHandled();
                }
            }
        }
    }

    public override void _Process(double delta)
    {
        if (!_isActive)
        {
            return;
        }

        if (HeroController.IsModalUiOpen(GetTree()))
        {
            if (_isLooking)
            {
                ReleaseLook();
            }
            _velocity = Vector3.Zero;
            return;
        }

        Vector3 inputDir = Vector3.Zero;
        Vector3 forward = -GlobalBasis.Z;
        Vector3 right = GlobalBasis.X;

        if (IsKeyDown(Key.W) || IsKeyDown(Key.Up)) inputDir += forward;
        if (IsKeyDown(Key.S) || IsKeyDown(Key.Down)) inputDir -= forward;
        if (IsKeyDown(Key.D) || IsKeyDown(Key.Right)) inputDir += right;
        if (IsKeyDown(Key.A) || IsKeyDown(Key.Left)) inputDir -= right;
        if (IsKeyDown(Key.E) || IsKeyDown(Key.Space)) inputDir += Vector3.Up;
        if (IsKeyDown(Key.Q) || IsKeyDown(Key.Shift)) inputDir -= Vector3.Up;

        if (inputDir.LengthSquared() > 0.001f)
        {
            inputDir = inputDir.Normalized();
        }

        float dt = (float)delta;
        Vector3 targetVel = inputDir * _currentSpeed;
        float alpha = 1.0f - Mathf.Exp(-14.0f * dt);
        _velocity = _velocity.Lerp(targetVel, alpha);
        if (_velocity.LengthSquared() < 0.00001f && inputDir == Vector3.Zero)
        {
            _velocity = Vector3.Zero;
        }

        GlobalPosition += _velocity * dt;
    }

    private void ApplyLookRotation()
    {
        GlobalBasis = Basis.FromEuler(new Vector3(_pitch, _yaw, 0.0f), EulerOrder.Yxz);
    }

    private static bool IsKeyDown(Key key)
    {
        return Input.IsKeyPressed(key) || Input.IsPhysicalKeyPressed(key);
    }
}

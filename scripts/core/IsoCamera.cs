using Godot;
using Gravebound.Actors;
using Gravebound.Combat;

namespace Gravebound.Core;

public partial class IsoCamera : Node3D
{
    [Export] public Node3D? Target { get; set; }
    [Export] public float FollowSpeed { get; set; } = 10.0f;
    [Export] public float YawDegrees { get; set; } = 45.0f;
    [Export] public float MinPitchDegrees { get; set; } = 20.0f;
    [Export] public float MaxPitchDegrees { get; set; } = 52.0f;
    [Export] public float MinZoom { get; set; } = 3.0f;
    [Export] public float MaxZoom { get; set; } = 20.0f;
    [Export] public float Distance { get; set; } = 13.0f;
    [Export] public float ZoomSpeed { get; set; } = 1.5f;
    [Export] public float MinTargetHeight { get; set; } = 1.15f;
    [Export] public float MaxTargetHeight { get; set; } = 0.8f;

    private Camera3D? _camera;
    private float _targetDistance;
    private int _snapPhysicsTicksRemaining;

    public override void _Ready()
    {
        // IsoCamera smoothly tracks Target.GetGlobalTransformInterpolated() in _Process.
        // Disabling physics interpolation on the camera rig avoids double-interpolation stutter.
        PhysicsInterpolationMode = PhysicsInterpolationModeEnum.Off;

        _camera = GetNodeOrNull<Camera3D>("Camera3D");
        float minZoom = Mathf.Min(MinZoom, MaxZoom);
        float maxZoom = Mathf.Max(MinZoom, MaxZoom);
        Distance = Mathf.Clamp(Distance, minZoom, maxZoom);
        _targetDistance = Distance;

        if (Target == null)
        {
            Target = GetTree().GetFirstNodeInGroup("Hero") as Node3D;
        }

        SnapToTarget();
    }

    public override void _PhysicsProcess(double delta)
    {
        if (_snapPhysicsTicksRemaining > 0)
        {
            _snapPhysicsTicksRemaining--;
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (HeroController.IsModalUiOpen(GetTree()))
        {
            return;
        }

        if (@event is InputEventMouseButton mouseButton && mouseButton.Pressed)
        {
            float minZoom = Mathf.Min(MinZoom, MaxZoom);
            float maxZoom = Mathf.Max(MinZoom, MaxZoom);

            if (mouseButton.ButtonIndex == MouseButton.WheelUp)
            {
                _targetDistance = Mathf.Clamp(_targetDistance - ZoomSpeed, minZoom, maxZoom);
                GetViewport().SetInputAsHandled();
            }
            else if (mouseButton.ButtonIndex == MouseButton.WheelDown)
            {
                _targetDistance = Mathf.Clamp(_targetDistance + ZoomSpeed, minZoom, maxZoom);
                GetViewport().SetInputAsHandled();
            }
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;

        if (!Mathf.IsEqualApprox(Distance, _targetDistance))
        {
            float zoomAlpha = 1.0f - Mathf.Exp(-14.0f * dt);
            Distance = Mathf.Lerp(Distance, _targetDistance, zoomAlpha);
            if (Mathf.Abs(Distance - _targetDistance) < 0.0005f)
            {
                Distance = _targetDistance;
            }
            ApplyOrientation();
        }

        if (Target != null && IsInstanceValid(Target))
        {
            Vector3 desiredPosition = GetTargetPosition();
            if (GlobalPosition.DistanceSquaredTo(desiredPosition) > 0.000001f)
            {
                float followAlpha = 1.0f - Mathf.Exp(-FollowSpeed * dt);
                GlobalPosition = GlobalPosition.Lerp(desiredPosition, followAlpha);
            }
        }
    }

    public void SnapToTarget()
    {
        if (Target == null || !IsInstanceValid(Target))
        {
            Target = GetTree()?.GetFirstNodeInGroup("Hero") as Node3D;
        }

        if (Target != null && IsInstanceValid(Target))
        {
            if (Target.IsInsideTree())
            {
                Target.ResetPhysicsInterpolation();
            }
            _snapPhysicsTicksRemaining = 2;
            GlobalPosition = GetTargetPosition(useDirectPosition: true);
        }

        ApplyOrientation();
    }

    public Camera3D? GetCamera3D() => _camera;

    public void SetCameraActive(bool active)
    {
        SetProcess(active);
        SetProcessUnhandledInput(active);
        if (_camera != null && IsInstanceValid(_camera))
        {
            _camera.Current = active;
        }
    }

    private Vector3 GetTargetPosition(bool useDirectPosition = false)
    {
        if (Target == null || !IsInstanceValid(Target))
        {
            return GlobalPosition;
        }

        float zoomFactor = CombatMath.ComputeZoomFactor(Distance, MinZoom, MaxZoom);
        float currentTargetHeight = Mathf.Lerp(MinTargetHeight, MaxTargetHeight, zoomFactor);
        Vector3 targetOrigin = (useDirectPosition || _snapPhysicsTicksRemaining > 0)
            ? Target.GlobalPosition
            : Target.GetGlobalTransformInterpolated().Origin;
        return targetOrigin + new Vector3(0.0f, currentTargetHeight, 0.0f);
    }

    private void ApplyOrientation()
    {
        float zoomFactor = CombatMath.ComputeZoomFactor(Distance, MinZoom, MaxZoom);
        float currentPitch = Mathf.Lerp(MinPitchDegrees, MaxPitchDegrees, zoomFactor);

        RotationDegrees = new Vector3(-currentPitch, YawDegrees, 0.0f);

        if (_camera != null)
        {
            _camera.Position = new Vector3(0.0f, 0.0f, Distance);
        }
    }
}

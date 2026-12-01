using Godot;

/// <summary>
/// Move a câmera entre enquadramentos fixos ou de acompanhamento,
/// com transição suave entre eles.
/// </summary>
public partial class CameraDirector : Node3D
{
	[Export]
	public Camera3D Camera;

	[Export]
	public float DefaultBlendSpeed = 2.2f;

	private Vector3 _positionTarget;
	private Vector3 _lookTarget;
	private Vector3 _smoothedLook;
	private float _blendSpeed = 2.2f;
	private float _fovTarget = -1.0f;

	private Node3D _followNode;
	private Vector3 _followOffset;
	private Vector3 _followLookOffset;

	private bool _hasTarget;

	public override void _Ready()
	{
		if (Camera == null)
			Camera = GetNodeOrNull<Camera3D>("Camera3D");

		if (Camera == null)
			GD.PrintErr("CameraDirector: Camera3D não encontrada.");
		else
			_fovTarget = Camera.Fov;
	}

	public void Snap(Vector3 position, Vector3 lookAt, float fov = -1.0f)
	{
		_followNode = null;
		_positionTarget = position;
		_lookTarget = lookAt;
		_smoothedLook = lookAt;
		_hasTarget = true;

		GlobalPosition = position;

		if (fov > 0.0f && Camera != null)
		{
			_fovTarget = fov;
			Camera.Fov = fov;
		}

		ApplyLook();
	}

	public void SetShot(
		Vector3 position,
		Vector3 lookAt,
		float blendSpeed = -1.0f,
		float fov = -1.0f)
	{
		_followNode = null;
		_positionTarget = position;
		_lookTarget = lookAt;
		_blendSpeed = blendSpeed > 0.0f ? blendSpeed : DefaultBlendSpeed;

		if (fov > 0.0f)
			_fovTarget = fov;

		if (!_hasTarget)
		{
			_smoothedLook = lookAt;
			_hasTarget = true;
		}
	}

	/// <summary>Enquadramento que acompanha um nó (usado durante caminhadas).</summary>
	public void FollowShot(
		Node3D target,
		Vector3 offset,
		Vector3 lookOffset,
		float blendSpeed = -1.0f)
	{
		_followNode = target;
		_followOffset = offset;
		_followLookOffset = lookOffset;
		_blendSpeed = blendSpeed > 0.0f ? blendSpeed : DefaultBlendSpeed;

		if (!_hasTarget)
		{
			_smoothedLook = target.GlobalPosition + lookOffset;
			_hasTarget = true;
		}
	}

	public override void _Process(double delta)
	{
		if (!_hasTarget || Camera == null)
			return;

		if (_followNode != null)
		{
			_positionTarget = _followNode.GlobalPosition + _followOffset;
			_lookTarget = _followNode.GlobalPosition + _followLookOffset;
		}

		float weight = 1.0f - Mathf.Exp(-_blendSpeed * (float)delta);

		GlobalPosition = GlobalPosition.Lerp(_positionTarget, weight);
		_smoothedLook = _smoothedLook.Lerp(_lookTarget, weight);

		if (_fovTarget > 0.0f && Camera != null)
			Camera.Fov = Mathf.Lerp(Camera.Fov, _fovTarget, weight);

		ApplyLook();
	}

	private void ApplyLook()
	{
		if (Camera == null)
			return;

		Vector3 direction = _smoothedLook - GlobalPosition;

		if (direction.LengthSquared() < 0.0001f)
			return;

		Camera.LookAt(_smoothedLook, Vector3.Up);
	}
}

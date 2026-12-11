using System;
using Godot;

/// <summary>Fade preto de transição entre cenas dos menus.</summary>
public partial class MenuFade : ColorRect
{
	private Tween _tween;

	public override void _Ready()
	{
		SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
		Color = new Color(0.0f, 0.0f, 0.0f, 0.0f);
		MouseFilter = MouseFilterEnum.Ignore;
	}

	public void FadeOut(Action done)
	{
		MouseFilter = MouseFilterEnum.Stop;
		_tween?.Kill();

		_tween = CreateTween();
		_tween
			.TweenProperty(this, "color:a", 1.0f, 0.3f)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.In);

		if (done != null)
			_tween.TweenCallback(Callable.From(done));
	}

	public void FadeIn()
	{
		_tween?.Kill();

		_tween = CreateTween();
		_tween
			.TweenProperty(this, "color:a", 0.0f, 0.25f)
			.SetTrans(Tween.TransitionType.Cubic)
			.SetEase(Tween.EaseType.Out);

		_tween.TweenCallback(Callable.From(() => MouseFilter = MouseFilterEnum.Ignore));
	}
}

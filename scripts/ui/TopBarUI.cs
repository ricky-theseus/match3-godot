using Godot;

/// <summary>
/// 顶部栏 UI：计数器显示 + 缩放动画。
/// 对 TargetTracker 的增强，添加视觉反馈。
/// </summary>
public partial class TopBarUI : Node
{
    private Label _counterLabel;
    private int _collectedCount;
    private int _totalCount;

    /// <summary>
    /// 初始化，绑定 Label 并设置目标总数。
    /// </summary>
    public void Init(Label counterLabel, int totalCount)
    {
        _counterLabel = counterLabel;
        _totalCount = totalCount;
        _collectedCount = 0;
        UpdateDisplay();
        GD.Print("[TopBarUI] 初始化完成，目标总数: " + _totalCount);
    }

    /// <summary>
    /// 更新已收集计数，刷新显示并播放缩放动画。
    /// </summary>
    public void UpdateCount(int collected)
    {
        _collectedCount = collected;
        UpdateDisplay();
        PlayScaleAnimation();
    }

    /// <summary>
    /// 更新 Label 文本，格式 "X / 33"。
    /// </summary>
    private void UpdateDisplay()
    {
        if (_counterLabel != null)
        {
            _counterLabel.Text = $"{_collectedCount} / {_totalCount}";
        }
    }

    /// <summary>
    /// 缩放动画：scale 1.0 → 1.3 (0.1s) → 1.0 (0.1s)。
    /// </summary>
    private void PlayScaleAnimation()
    {
        if (_counterLabel == null) return;

        var tween = _counterLabel.CreateTween();
        tween.TweenProperty(_counterLabel, "scale", new Vector2(1.3f, 1.3f), 0.1f);
        tween.TweenProperty(_counterLabel, "scale", new Vector2(1.0f, 1.0f), 0.1f);
    }
}

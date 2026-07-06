using Godot;

/// <summary>
/// 顶部栏 UI：计数器显示 + 步数显示 + 缩放动画。
/// </summary>
public partial class TopBarUI : Node
{
    private Label _counterLabel;
    private Label _stepsLabel;
    private int _collectedCount;
    private int _totalCount;

    /// <summary>
    /// 初始化，绑定 Label 并设置目标总数。
    /// </summary>
    public void Init(Label counterLabel, Label stepsLabel, int totalCount)
    {
        _counterLabel = counterLabel;
        _stepsLabel = stepsLabel;
        _totalCount = totalCount;
        _collectedCount = 0;
        UpdateDisplay();
        GD.Print("[TopBarUI] 初始化完成，目标总数: " + _totalCount);
    }

    /// <summary>
    /// 更新目标总数（切换关卡时使用）。
    /// </summary>
    public void SetTotalCount(int totalCount)
    {
        _totalCount = totalCount;
        UpdateDisplay();
    }

    /// <summary>
    /// 更新已收集计数和剩余步数，刷新显示并播放缩放动画。
    /// </summary>
    public void UpdateCount(int collected, int remainingSteps)
    {
        _collectedCount = collected;
        UpdateDisplay();
        UpdateSteps(remainingSteps);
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

    private void UpdateSteps(int remaining)
    {
        if (_stepsLabel != null)
        {
            _stepsLabel.Text = $"步数: {remaining}";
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

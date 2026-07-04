using Godot;

/// <summary>
/// Combo 浮动文字反馈效果。
/// chainCount >= 2 时显示 "Combo xN"，向上飘动并淡出。
/// </summary>
public partial class FeedbackUI : Node
{
    private Label _comboLabel;

    /// <summary>
    /// 初始化，绑定用于显示 Combo 文字的 Label。
    /// </summary>
    public void Init(Label comboLabel)
    {
        _comboLabel = comboLabel;
        if (_comboLabel != null)
        {
            _comboLabel.Visible = false;
            _comboLabel.HorizontalAlignment = HorizontalAlignment.Center;
            _comboLabel.VerticalAlignment = VerticalAlignment.Center;
        }
        GD.Print("[FeedbackUI] 初始化完成");
    }

    /// <summary>
    /// 显示 "Combo xN" 浮动文字。
    /// 动画：从屏幕中央偏上出现，向上飘动 100px (1.5s)，最后 0.5s 淡出。
    /// </summary>
    public void ShowCombo(int chainCount)
    {
        if (_comboLabel == null || chainCount < 2) return;

        // 设置文字内容
        _comboLabel.Text = $"Combo x{chainCount}";

        // 重置状态：可见、完全不透明
        _comboLabel.Modulate = new Color(1f, 1f, 1f, 1f);
        _comboLabel.Visible = true;

        // 获取视口尺寸，计算起始位置（屏幕中央偏上）
        var viewportSize = _comboLabel.GetViewportRect().Size;
        var startPos = new Vector2(viewportSize.X / 2f - _comboLabel.Size.X / 2f, viewportSize.Y * 0.35f);
        var endPos = startPos + new Vector2(0f, -100f);

        _comboLabel.Position = startPos;

        // 创建 Tween 动画
        var tween = _comboLabel.CreateTween();

        // 向上飘动 1.0s（总 1.5s 中前 1.0s 移动）
        tween.TweenProperty(_comboLabel, "position", endPos, 1.0f)
            .SetEase(Tween.EaseType.Out)
            .SetTrans(Tween.TransitionType.Cubic);

        // 最后 0.5s 淡出
        tween.TweenProperty(_comboLabel, "modulate:a", 0f, 0.5f);

        // 动画完成后隐藏
        tween.TweenCallback(Callable.From(() =>
        {
            _comboLabel.Visible = false;
        }));

        GD.Print("[FeedbackUI] 显示 Combo x" + chainCount);
    }
}

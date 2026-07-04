using Godot;

/// <summary>
/// 目标追踪器：显示并更新剩余目标公文包数量。
/// </summary>
public partial class TargetTracker : Node
{
    private Label _targetLabel;
    private int _collectedCount;
    private int _totalCount;

    public override void _Ready()
    {
        _targetLabel = GetNode<Label>("TargetLabel");
        _collectedCount = 0;
        _totalCount = 33; // 默认值，后续由 GameManager 设置
    }

    /// <summary>
    /// 设置目标总数并刷新显示。
    /// </summary>
    public void SetTotal(int total)
    {
        _totalCount = total;
        _collectedCount = 0;
        UpdateDisplay();
    }

    /// <summary>
    /// 增加已收集计数并刷新显示。
    /// </summary>
    public void OnTargetCollected()
    {
        _collectedCount++;
        UpdateDisplay();
    }

    /// <summary>
    /// 更新 Label 文本显示。
    /// </summary>
    private void UpdateDisplay()
    {
        if (_targetLabel != null)
        {
            _targetLabel.Text = $"目标: {_collectedCount}/{_totalCount}";
        }
    }

    /// <summary>
    /// 获取当前已收集数量。
    /// </summary>
    public int CollectedCount => _collectedCount;

    /// <summary>
    /// 获取目标总数。
    /// </summary>
    public int TotalCount => _totalCount;

    /// <summary>
    /// 是否已完成所有目标收集。
    /// </summary>
    public bool IsComplete => _collectedCount >= _totalCount;
}

using System;
using Godot;

/// <summary>
/// 胜利界面：半透明遮罩 + 居中面板，显示统计信息和操作按钮。
/// 所有子节点在 _Ready 中动态创建。
/// </summary>
public partial class WinPanel : Control
{
    private Label _titleLabel;
    private Label _statsLabel;
    private Button _restartButton;
    private Button _nextLevelButton;
    private ColorRect _overlay;
    private PanelContainer _panel;

    /// <summary>
    /// 重新开始按钮回调。
    /// </summary>
    public Action OnRestartRequested;

    /// <summary>
    /// 下一关按钮回调。
    /// </summary>
    public Action OnNextLevelRequested;

    /// <summary>
    /// 初始化，获取或创建子节点。
    /// </summary>
    public void Init()
    {
        GD.Print("[WinPanel] 初始化完成");
    }

    public override void _Ready()
    {
        CreateUI();
        Visible = false;
    }

    /// <summary>
    /// 动态创建所有 UI 子节点。
    /// </summary>
    private void CreateUI()
    {
        // 全屏锚点设置
        SetAnchorsPreset(LayoutPreset.FullRect);

        // 半透明黑色遮罩
        _overlay = new ColorRect();
        _overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        _overlay.Color = new Color(0f, 0f, 0f, 0.6f);
        AddChild(_overlay);

        // 居中面板容器
        _panel = new PanelContainer();
        _panel.SetAnchorsPreset(LayoutPreset.Center);
        _panel.CustomMinimumSize = new Vector2(320f, 240f);
        _panel.Position = new Vector2(-160f, -120f); // 偏移使面板居中
        AddChild(_panel);

        // 使用 VBoxContainer 垂直排列内容
        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 16);
        _panel.AddChild(vbox);

        // 标题
        _titleLabel = new Label();
        _titleLabel.Text = "关卡完成!";
        _titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _titleLabel.AddThemeFontSizeOverride("font_size", 28);
        vbox.AddChild(_titleLabel);

        // 统计信息
        _statsLabel = new Label();
        _statsLabel.Text = "";
        _statsLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _statsLabel.AddThemeFontSizeOverride("font_size", 18);
        vbox.AddChild(_statsLabel);

        // 按钮容器（水平排列）
        var buttonContainer = new HBoxContainer();
        buttonContainer.AddThemeConstantOverride("separation", 16);
        buttonContainer.Alignment = BoxContainer.AlignmentMode.Center;
        vbox.AddChild(buttonContainer);

        // 重新开始按钮
        _restartButton = new Button();
        _restartButton.Text = "重新开始";
        _restartButton.CustomMinimumSize = new Vector2(120f, 40f);
        _restartButton.Pressed += () => OnRestartRequested?.Invoke();
        buttonContainer.AddChild(_restartButton);

        // 下一关按钮
        _nextLevelButton = new Button();
        _nextLevelButton.Text = "下一关";
        _nextLevelButton.CustomMinimumSize = new Vector2(120f, 40f);
        _nextLevelButton.Pressed += () => OnNextLevelRequested?.Invoke();
        buttonContainer.AddChild(_nextLevelButton);
    }

    /// <summary>
    /// 显示胜利面板。
    /// </summary>
    public void Show(int totalSteps, int chainCount, bool isGameComplete = false)
    {
        if (_titleLabel != null)
        {
            _titleLabel.Text = isGameComplete ? "恭喜通关!" : "关卡完成!";
        }
        if (_statsLabel != null)
        {
            _statsLabel.Text = isGameComplete
                ? "你已通过全部关卡！"
                : $"总步数: {totalSteps}\n最大连锁: {chainCount}";
        }
        if (_nextLevelButton != null)
        {
            _nextLevelButton.Visible = !isGameComplete;
        }
        Visible = true;
        GD.Print($"[WinPanel] 显示胜利界面 ({(isGameComplete ? "通关" : "关卡完成")})");
    }

    /// <summary>
    /// 隐藏胜利面板。
    /// </summary>
    public new void Hide()
    {
        Visible = false;
        GD.Print("[WinPanel] 隐藏胜利界面");
    }
}

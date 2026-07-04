using System;
using Godot;

/// <summary>
/// 暂停菜单：半透明遮罩 + 居中面板，包含继续和重新开始按钮。
/// 所有子节点在 _Ready 中动态创建，默认隐藏。
/// </summary>
public partial class PauseMenu : Control
{
    private Button _resumeButton;
    private Button _restartButton;
    private ColorRect _overlay;
    private PanelContainer _panel;

    /// <summary>
    /// 继续游戏回调。
    /// </summary>
    public Action OnResumeRequested;

    /// <summary>
    /// 重新开始回调。
    /// </summary>
    public Action OnRestartRequested;

    /// <summary>
    /// 初始化。
    /// </summary>
    public void Init()
    {
        GD.Print("[PauseMenu] 初始化完成");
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
        _overlay.Color = new Color(0f, 0f, 0f, 0.5f);
        AddChild(_overlay);

        // 居中面板容器
        _panel = new PanelContainer();
        _panel.SetAnchorsPreset(LayoutPreset.Center);
        _panel.CustomMinimumSize = new Vector2(260f, 180f);
        _panel.Position = new Vector2(-130f, -90f); // 偏移使面板居中
        AddChild(_panel);

        // 使用 VBoxContainer 垂直排列内容
        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 20);
        vbox.Alignment = BoxContainer.AlignmentMode.Center;
        _panel.AddChild(vbox);

        // 标题
        var titleLabel = new Label();
        titleLabel.Text = "游戏暂停";
        titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        titleLabel.AddThemeFontSizeOverride("font_size", 24);
        vbox.AddChild(titleLabel);

        // 按钮容器
        var buttonContainer = new VBoxContainer();
        buttonContainer.AddThemeConstantOverride("separation", 12);
        buttonContainer.Alignment = BoxContainer.AlignmentMode.Center;
        vbox.AddChild(buttonContainer);

        // 继续按钮
        _resumeButton = new Button();
        _resumeButton.Text = "继续";
        _resumeButton.CustomMinimumSize = new Vector2(160f, 40f);
        _resumeButton.Pressed += () => OnResumeRequested?.Invoke();
        buttonContainer.AddChild(_resumeButton);

        // 重新开始按钮
        _restartButton = new Button();
        _restartButton.Text = "重新开始";
        _restartButton.CustomMinimumSize = new Vector2(160f, 40f);
        _restartButton.Pressed += () => OnRestartRequested?.Invoke();
        buttonContainer.AddChild(_restartButton);
    }

    /// <summary>
    /// 显示暂停菜单。
    /// </summary>
    public new void Show()
    {
        Visible = true;
        GD.Print("[PauseMenu] 显示暂停菜单");
    }

    /// <summary>
    /// 隐藏暂停菜单。
    /// </summary>
    public new void Hide()
    {
        Visible = false;
        GD.Print("[PauseMenu] 隐藏暂停菜单");
    }
}

using System;
using Godot;

public partial class LosePanel : Control
{
    private Label _titleLabel;
    private Button _restartButton;
    private ColorRect _overlay;
    private PanelContainer _panel;

    public Action OnRestartRequested;

    public override void _Ready()
    {
        CreateUI();
        Visible = false;
    }

    private void CreateUI()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);

        _overlay = new ColorRect();
        _overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        _overlay.Color = new Color(0f, 0f, 0f, 0.6f);
        AddChild(_overlay);

        _panel = new PanelContainer();
        _panel.SetAnchorsPreset(LayoutPreset.Center);
        _panel.CustomMinimumSize = new Vector2(320f, 200f);
        _panel.Position = new Vector2(-160f, -100f);
        AddChild(_panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 16);
        _panel.AddChild(vbox);

        _titleLabel = new Label();
        _titleLabel.Text = "挑战失败!";
        _titleLabel.HorizontalAlignment = HorizontalAlignment.Center;
        _titleLabel.AddThemeFontSizeOverride("font_size", 28);
        vbox.AddChild(_titleLabel);

        var descLabel = new Label();
        descLabel.Text = "步数用完了，再试一次吧";
        descLabel.HorizontalAlignment = HorizontalAlignment.Center;
        descLabel.AddThemeFontSizeOverride("font_size", 16);
        vbox.AddChild(descLabel);

        var buttonContainer = new HBoxContainer();
        buttonContainer.Alignment = BoxContainer.AlignmentMode.Center;
        vbox.AddChild(buttonContainer);

        _restartButton = new Button();
        _restartButton.Text = "重新开始";
        _restartButton.CustomMinimumSize = new Vector2(120f, 40f);
        _restartButton.Pressed += () => OnRestartRequested?.Invoke();
        buttonContainer.AddChild(_restartButton);
    }

    public void ShowPanel()
    {
        Visible = true;
        GD.Print("[LosePanel] 显示失败界面");
    }

    public new void Hide()
    {
        Visible = false;
        GD.Print("[LosePanel] 隐藏失败界面");
    }
}

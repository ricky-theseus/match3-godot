using Godot;

public partial class DebugOverlay : Node
{
    private Label _label;
    private Node2D _boardNode;
    private Node2D _cameraRig;

    public override void _Ready()
    {
        _label = new Label();
        _label.Name = "DebugOverlayLabel";
        _label.HorizontalAlignment = HorizontalAlignment.Left;
        _label.Position = new Vector2(10, 10);
        _label.AddThemeFontSizeOverride("font_size", 16);
        AddChild(_label);

        _cameraRig = GetNode<Node2D>("/root/Game/CameraRig");
        _boardNode = GetNode<Node2D>("/root/Game/CameraRig/BoardNode");
    }

    public override void _Process(double delta)
    {
        if (_boardNode == null || _cameraRig == null) return;

        Vector2 bnGlobal = _boardNode.GlobalPosition;
        Vector2 crGlobal = _cameraRig.GlobalPosition;

        _label.Text = $"CameraRig: ({crGlobal.X:F0}, {crGlobal.Y:F0})\n" +
                      $"BoardNode local: ({_boardNode.Position.X:F0}, {_boardNode.Position.Y:F0})\n" +
                      $"BoardNode global: ({bnGlobal.X:F0}, {bnGlobal.Y:F0})\n" +
                      $"Grid(0,0) screen: ({bnGlobal.X + 25:F0}, {bnGlobal.Y + 25:F0})";
    }
}

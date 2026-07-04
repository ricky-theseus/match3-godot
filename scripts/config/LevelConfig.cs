using Godot;


/// <summary>
/// 关卡配置系统。负责加载和解析关卡数据 JSON 文件，
/// 将原始数据转换为 LevelData 结构化对象。
/// </summary>
public partial class LevelConfig : Node
{
    private LevelData _currentLevel;

    /// <summary>
    /// 异步加载关卡数据。
    /// </summary>
    public LevelData LoadLevel(int id)
    {
        string path = $"res://assets/levels/level_{id}.json";

        if (!ResourceLoader.Exists(path))
        {
            // 尝试用 FileAccess 加载
            if (!FileAccess.FileExists(path))
            {
                GD.PrintErr($"[LevelConfig] 关卡文件不存在: {path}");
                return null;
            }
        }

        // 使用 FileAccess 读取 JSON 文本
        var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        if (file == null)
        {
            GD.PrintErr($"[LevelConfig] 无法打开文件: {path}");
            return null;
        }

        string jsonText = file.GetAsText();
        file.Close();

        // 解析 JSON
        var json = new Json();
        Error err = json.Parse(jsonText);
        if (err != Error.Ok)
        {
            GD.PrintErr($"[LevelConfig] JSON 解析失败: {json.GetErrorMessage()}");
            return null;
        }

        if (json.Data.VariantType != Variant.Type.Dictionary)
        {
            GD.PrintErr("[LevelConfig] JSON 数据为空或格式错误");
            return null;
        }
        var data = json.Data.AsGodotDictionary();

        _currentLevel = ParseLevelData(data);
        GD.Print($"[LevelConfig] 关卡 {_currentLevel.LevelId} 加载完成 ({_currentLevel.Rows}x{_currentLevel.Cols}, 目标: {_currentLevel.TargetCount})");
        return _currentLevel;
    }

    /// <summary>
    /// 获取当前已加载的关卡配置。
    /// </summary>
    public LevelData GetConfig()
    {
        return _currentLevel;
    }

    private LevelData ParseLevelData(Godot.Collections.Dictionary data)
    {
        var level = new LevelData
        {
            LevelId = ((Variant)data["levelId"]).AsInt32(),
            MaxSteps = data.ContainsKey("maxSteps") ? ((Variant)data["maxSteps"]).AsInt32() : 999,
        };

        // 解析棋盘尺寸
        if (data.ContainsKey("boardSize"))
        {
            var boardSize = data["boardSize"].AsGodotDictionary();
            level.Rows = ((Variant)boardSize["rows"]).AsInt32();
            level.Cols = ((Variant)boardSize["cols"]).AsInt32();
        }
        else
        {
            level.Rows = GameConstants.BoardRows;
            level.Cols = GameConstants.BoardCols;
        }

        // 解析目标数量
        level.TargetCount = data.ContainsKey("targetCount")
            ? ((Variant)data["targetCount"]).AsInt32()
            : 0;

        // 解析目标位置
        if (data.ContainsKey("targetPositions"))
        {
            var positions = data["targetPositions"].AsGodotArray();
            foreach (var pos in positions)
            {
                var dict = pos.AsGodotDictionary();
                int row = ((Variant)dict["row"]).AsInt32();
                int col = ((Variant)dict["col"]).AsInt32();
                level.TargetPositions.Add(new GridPosition(row, col));
            }
        }

        // 解析胜利条件
        if (data.ContainsKey("winCondition"))
        {
            var winCond = data["winCondition"].AsGodotDictionary();
            level.WinConditionType = ((Variant)winCond["type"]).AsString();
        }

        return level;
    }
}

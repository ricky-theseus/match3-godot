using System.Collections.Generic;
using Godot;


/// <summary>
/// 元素工厂系统。根据元素类型创建对应的棋盘元素实例。
/// 维护类型到预制体/贴图的映射表。
/// 4种普通元素共用同一个预制体，通过类型参数区分外观。
/// </summary>
public partial class ElementFactory : Node
{
    // 贴图路径映射
    private static readonly Dictionary<GameConstants.ElementType, string> TextureMap = new()
    {
        [GameConstants.ElementType.Pudding] = "res://assets/textures/elements/royal_leaves_jichu1.png",
        [GameConstants.ElementType.Pillow] = "res://assets/textures/elements/royal_leaves_jichu2.png",
        [GameConstants.ElementType.Leaf] = "res://assets/textures/elements/royal_leaves_jichu3.png",
        [GameConstants.ElementType.Lamp] = "res://assets/textures/elements/royal_leaves_jichu4.png",
        [GameConstants.ElementType.Suitcase] = "res://assets/textures/targets/candy_7_0_1.png",
        [GameConstants.ElementType.RocketH] = "res://assets/textures/powerups/boost_candy_hv.png",
        [GameConstants.ElementType.RocketV] = "res://assets/textures/powerups/boost_candy_hv.png",
        [GameConstants.ElementType.Bomb] = "res://assets/textures/powerups/boost_candy_bomb.png",
        [GameConstants.ElementType.SpiralBomb] = "res://assets/textures/powerups/royal_leaves_feiji.png",
    };

    private static readonly Dictionary<GameConstants.ElementType, string> MohuTextureMap = new()
    {
        [GameConstants.ElementType.RocketH] = "res://assets/textures/effects/royal_leaves_heng_mohu.png",
        [GameConstants.ElementType.RocketV] = "res://assets/textures/effects/royal_leaves_shu_mohu.png",
        [GameConstants.ElementType.Bomb] = "res://assets/textures/effects/royal_leaves_zhadan_mohu.png",
        [GameConstants.ElementType.SpiralBomb] = "res://assets/textures/effects/royal_leaves_feiji_mohu.png",
    };

    // 缓存已加载的贴图
    private Dictionary<GameConstants.ElementType, Texture2D> _textureCache = new();
    private Dictionary<GameConstants.ElementType, Texture2D> _mohuCache = new();

    public override void _Ready()
    {
        // 预加载所有贴图
        foreach (var kvp in TextureMap)
        {
            var tex = GD.Load<Texture2D>(kvp.Value);
            if (tex != null)
            {
                _textureCache[kvp.Key] = tex;
            }
            else
            {
                GD.PrintErr($"[ElementFactory] 贴图加载失败: {kvp.Value}");
            }
        }
        foreach (var kvp in MohuTextureMap)
        {
            var tex = GD.Load<Texture2D>(kvp.Value);
            if (tex != null)
            {
                _mohuCache[kvp.Key] = tex;
            }
            else
            {
                GD.PrintErr($"[ElementFactory] 莫胡贴图加载失败: {kvp.Value}");
            }
        }
        GD.Print($"[ElementFactory] 预制体映射已建立 ({_textureCache.Count} 种, {_mohuCache.Count} 莫胡)");
    }

    /// <summary>
    /// 根据类型创建元素实例，挂载到指定父容器。
    /// </summary>
    public ItemBase CreateItem(GameConstants.ElementType type, int row, int col, Node parent)
    {
        // 创建 ItemBase 节点
        var item = new ItemBase();
        item.Name = $"Item_{type}_{row}_{col}";

        // 创建 Sprite2D 子节点用于显示
        var sprite = new Sprite2D();
        sprite.Name = "Sprite";

        if (_textureCache.TryGetValue(type, out var texture))
        {
            sprite.Texture = texture;
            // 缩放贴图以适应格子大小
            if (texture.GetWidth() > 0 && texture.GetHeight() > 0)
            {
                float scaleX = GameConstants.CellSize / texture.GetWidth();
                float scaleY = GameConstants.CellSize / texture.GetHeight();
                sprite.Scale = new Vector2(scaleX, scaleY);
            }
        }
        else
        {
            GD.PrintErr($"[ElementFactory] 未找到类型 {type} 的贴图");
        }

        // 横向火箭的 Sprite 旋转 90 度以区分
        if (type == GameConstants.ElementType.RocketH)
        {
            sprite.Rotation = Mathf.DegToRad(90f);
        }

        item.AddChild(sprite);
        item.Init(type, row, col);

        parent.AddChild(item);
        return item;
    }

    public Texture2D GetMohuTexture(GameConstants.ElementType type)
    {
        _mohuCache.TryGetValue(type, out var tex);
        return tex;
    }

    public Texture2D GetNormalTexture(GameConstants.ElementType type)
    {
        _textureCache.TryGetValue(type, out var tex);
        return tex;
    }

    /// <summary>
    /// 回收元素（销毁节点）。
    /// 简化版实现，后续可升级为对象池。
    /// </summary>
    public void ReturnItemToPool(ItemBase item)
    {
        if (item != null && item.GetParent() != null)
        {
            item.GetParent().RemoveChild(item);
            item.QueueFree();
        }
    }
}

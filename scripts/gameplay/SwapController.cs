using System;
using System.Threading.Tasks;
using Godot;


/// <summary>
/// 交换控制器。处理触摸/鼠标输入，检测滑动方向，验证交换合法性。
/// 继承 Node2D，通过 _UnhandledInput 接收输入事件。
/// </summary>
public partial class SwapController : Node2D
{
    private BoardManager _board;
    private MatchDetector _matchDetector;
    private EffectSystem _effectSystem;
    private PowerupSystem _powerupSystem;
    private ElementFactory _elementFactory;

    private bool _isEnabled;
    private bool _isTouching;
    private bool _isTouchingPowerup;
    private bool _isProcessingSwap;
    private Vector2 _touchStartPos;
    private GridPosition _touchStartGrid;

    private Func<GridPosition, GridPosition, bool, Task> _onValidSwap; // (posA, posB, isPowerupCombo) -> Task

    /// <summary>
    /// 初始化，注入依赖。
    /// </summary>
    public void Init(BoardManager board, MatchDetector matchDetector, EffectSystem effectSystem, PowerupSystem powerupSystem, ElementFactory elementFactory)
    {
        _board = board;
        _matchDetector = matchDetector;
        _effectSystem = effectSystem;
        _powerupSystem = powerupSystem;
        _elementFactory = elementFactory;
        _isEnabled = false;
        _isTouching = false;
        _isTouchingPowerup = false;
        _isProcessingSwap = false;
        GD.Print("[SwapController] 初始化完成");
    }

    /// <summary>
    /// 设置有效交换回调。
    /// </summary>
    public void SetOnValidSwap(Func<GridPosition, GridPosition, bool, Task> callback)
    {
        _onValidSwap = callback;
    }

    /// <summary>
    /// 启用输入处理。
    /// </summary>
    public void Enable()
    {
        _isEnabled = true;
        GD.Print("[SwapController] 已启用");
    }

    /// <summary>
    /// 禁用输入处理。
    /// </summary>
    public void Disable()
    {
        _isEnabled = false;
        _isTouching = false;
        _isTouchingPowerup = false;
        GD.Print("[SwapController] 已禁用");
    }

    /// <summary>
    /// 未处理输入回调。处理触摸和鼠标事件。
    /// </summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        // 触摸事件（移动端）
        if (@event is InputEventScreenTouch screenTouch)
        {
            if (screenTouch.Pressed)
            {
                HandleTouchStart(screenTouch.Position);
            }
            else
            {
                HandleTouchEnd(screenTouch.Position);
            }
            return;
        }

        // 鼠标事件（桌面测试）
        if (@event is InputEventMouseButton mouseButton)
        {
            if (mouseButton.ButtonIndex != MouseButton.Left)
                return;

            if (mouseButton.Pressed)
            {
                HandleTouchStart(mouseButton.Position);
            }
            else
            {
                HandleTouchEnd(mouseButton.Position);
            }
            return;
        }
    }

    /// <summary>
    /// 处理触摸/点击开始。
    /// </summary>
    private void HandleTouchStart(Vector2 screenPos)
    {
        if (!_isEnabled || _isProcessingSwap)
            return;

        var localPos = ToLocal(screenPos);
        var (row, col) = GameConstants.WorldToGrid(localPos);

        // 检查位置合法性
        if (!_board.IsInBounds(row, col))
            return;

        _touchStartPos = screenPos;
        _touchStartGrid = new GridPosition(row, col);
        _isTouching = true;
        _isTouchingPowerup = false;

        var item = _board.GetElement(row, col);
        if (item != null && IsPowerupType(item.ElementType))
        {
            _isTouchingPowerup = true;
            var mohuTex = _elementFactory.GetMohuTexture(item.ElementType);
            if (mohuTex != null)
            {
                var sprite = item.GetSprite();
                if (sprite != null)
                    sprite.Texture = mohuTex;
            }
        }

        GD.Print($"[SwapController] 触摸开始: 屏幕({screenPos.X:F1},{screenPos.Y:F1}) 网格({row},{col})");
    }

    /// <summary>
    /// 处理触摸/点击释放。
    /// </summary>
    private void HandleTouchEnd(Vector2 screenPos)
    {
        if (!_isTouching)
            return;

        _isTouching = false;

        if (!_isEnabled || _isProcessingSwap)
            return;

        // 计算滑动向量
        Vector2 delta = screenPos - _touchStartPos;
        float distance = delta.Length();

        if (distance < GameConstants.SwapThreshold)
        {
            // 未超过阈值，检查是否为道具点击触发
            var item = _board.GetElement(_touchStartGrid.Row, _touchStartGrid.Col);
            if (item != null && IsPowerupType(item.ElementType))
            {
                GD.Print($"[SwapController] 道具点击触发: ({_touchStartGrid.Row},{_touchStartGrid.Col}) 类型={item.ElementType}");
                // 启动异步处理（不 await）
                _ = ProcessPowerupTapAsync(_touchStartGrid);
            }
            else
            {
                GD.Print("[SwapController] 滑动距离不足，忽略");
            }
            return;
        }

        // 判断主方向
        GridPosition targetGrid;
        if (Mathf.Abs(delta.X) > Mathf.Abs(delta.Y))
        {
            // 水平方向
            int colOffset = delta.X > 0 ? 1 : -1;
            targetGrid = new GridPosition(_touchStartGrid.Row, _touchStartGrid.Col + colOffset);
        }
        else
        {
            // 垂直方向
            int rowOffset = delta.Y > 0 ? 1 : -1;
            targetGrid = new GridPosition(_touchStartGrid.Row + rowOffset, _touchStartGrid.Col);
        }

        // 合法性检查
        if (!_board.IsInBounds(targetGrid.Row, targetGrid.Col))
        {
            GD.Print("[SwapController] 目标位置越界，忽略");
            return;
        }

        var startItem = _board.GetElement(_touchStartGrid.Row, _touchStartGrid.Col);
        var targetItem = _board.GetElement(targetGrid.Row, targetGrid.Col);

        if (startItem == null || targetItem == null)
        {
            GD.Print("[SwapController] 起始或目标位置无元素，忽略");
            return;
        }

        if (!startItem.IsMovable || !targetItem.IsMovable)
        {
            GD.Print("[SwapController] 元素不可移动，忽略");
            return;
        }

        // 如果是道具触摸，先还原贴图再交换
        if (_isTouchingPowerup && startItem != null)
        {
            var normalTex = _elementFactory.GetNormalTexture(startItem.ElementType);
            if (normalTex != null)
            {
                var sprite = startItem.GetSprite();
                if (sprite != null)
                    sprite.Texture = normalTex;
            }
            _isTouchingPowerup = false;
        }

        GD.Print($"[SwapController] 滑动交换: ({_touchStartGrid.Row},{_touchStartGrid.Col}) -> ({targetGrid.Row},{targetGrid.Col})");

        // 启动异步交换验证（不 await）
        _ = ProcessSwapAsync(_touchStartGrid, targetGrid);
    }

    /// <summary>
    /// 异步处理道具点击触发。
    /// </summary>
    private async Task ProcessPowerupTapAsync(GridPosition pos)
    {
        if (_isProcessingSwap)
            return;

        _isProcessingSwap = true;

        try
        {
            if (_onValidSwap != null)
                await _onValidSwap(pos, pos, true);
        }
        finally
        {
            _isProcessingSwap = false;
        }
    }

    /// <summary>
    /// 异步处理交换验证流程。
    /// </summary>
    private async Task ProcessSwapAsync(GridPosition posA, GridPosition posB)
    {
        if (_isProcessingSwap)
            return;

        _isProcessingSwap = true;

        try
        {
            var itemA = _board.GetElement(posA.Row, posA.Col);
            var itemB = _board.GetElement(posB.Row, posB.Col);

            bool aIsPowerup = itemA != null && IsPowerupType(itemA.ElementType);
            bool bIsPowerup = itemB != null && IsPowerupType(itemB.ElementType);

            // 双道具组合：不交换数据，直接组合触发
            if (aIsPowerup && bIsPowerup)
            {
                GD.Print($"[SwapController] 道具组合: ({posA.Row},{posA.Col}) + ({posB.Row},{posB.Col})");
                if (_onValidSwap != null)
                    await _onValidSwap(posA, posB, true);
                return;
            }

            // 保存交换前的元素引用
            var _itemA = itemA;
            var _itemB = itemB;

            // 数据交换
            _board.SwapElements(posA, posB);

            // 播放交换动画（用保存的元素引用，避免死后查找到错误元素）
            await _effectSystem.PlaySwapAnimation(_itemA, _itemB, posA, posB);

            // 检测匹配
            var matches = _matchDetector.DetectAllMatches();

            // 单道具+普通交换：道具一定触发（在交换后的位置）
            if (matches.Count > 0 || aIsPowerup || bIsPowerup)
            {
                GD.Print("[SwapController] 有效交换");
                if (_onValidSwap != null)
                    await _onValidSwap(posA, posB, false);
            }
            else
            {
                // 无效交换：回退
                GD.Print("[SwapController] 无效交换，回退");
                await _effectSystem.PlaySwapAnimation(_itemB, _itemA, posA, posB);
                _board.SwapElements(posA, posB);
            }
        }
        finally
        {
            _isProcessingSwap = false;
        }
    }

    /// <summary>
    /// 判断是否为道具类型。
    /// </summary>
    private bool IsPowerupType(GameConstants.ElementType type)
    {
        return type is GameConstants.ElementType.RocketH
            or GameConstants.ElementType.RocketV
            or GameConstants.ElementType.Bomb
            or GameConstants.ElementType.SpiralBomb;
    }
}

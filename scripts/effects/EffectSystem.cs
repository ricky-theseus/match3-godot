using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;


/// <summary>
/// 特效系统。负责播放棋盘上所有动画效果：消除、收集、重力、填充、交换、回退、道具特效。
/// 所有动画方法返回 Task，使用 Godot Tween API 实现。
/// </summary>
public partial class EffectSystem : Node
{
    private BoardView _boardView;
    private Node2D _topBarTarget; // 行李箱飞行目标位置

    // 爆炸特效贴图缓存
    private Texture2D _explosionTexture;

    /// <summary>
    /// 初始化特效系统。注入依赖。
    /// </summary>
    public void Init(BoardView boardView, Node2D topBarTarget)
    {
        _boardView = boardView;
        _topBarTarget = topBarTarget;

        // 预加载爆炸特效贴图
        _explosionTexture = GD.Load<Texture2D>("res://assets/textures/raw/efx_candy_27.png");
        if (_explosionTexture == null)
        {
            // 回退到变化特效
            _explosionTexture = GD.Load<Texture2D>("res://assets/textures/raw/efx_candychange1.png");
        }

        GD.Print("[EffectSystem] 初始化完成");
    }

    // ==================== 消除动画 ====================

    /// <summary>
    /// 消除动画：元素先放大到 1.2x，再缩小到 0 并淡出。
    /// 同时在消除位置播放爆炸精灵特效（放大+旋转+淡出）。
    /// </summary>
    public async Task PlayEliminationAnimation(List<GridPosition> positions)
    {
        if (positions.Count == 0) return;

        var tasks = new List<Task>();

        foreach (var pos in positions)
        {
            var item = _boardView.GetItemNode(pos.Row, pos.Col);
            if (item == null) continue;

            // --- 原元素缩小淡出（保留现有逻辑） ---
            var tween = CreateTween();
            tween.SetParallel(false);

            // 阶段1：放大到 1.2x（占一半时间）
            tween.TweenProperty(item, "scale", new Vector2(1.2f, 1.2f),
                GameConstants.AnimationDurations.Elimination * 0.5);

            // 阶段2：缩小到 0 + 淡出（并行）
            tween.TweenProperty(item, "scale", Vector2.Zero,
                GameConstants.AnimationDurations.Elimination * 0.5);
            tween.SetParallel(true);
            tween.TweenProperty(item, "modulate:a", 0f,
                GameConstants.AnimationDurations.Elimination * 0.5);

            tasks.Add(TweenToCompletion(tween));

            // --- 新增：在消除位置创建临时爆炸精灵 ---
            if (_explosionTexture != null)
            {
                Vector2 worldPos = GameConstants.GridToWorld(pos.Row, pos.Col);
                var explosionSprite = new Sprite2D
                {
                    Texture = _explosionTexture,
                    Position = worldPos,
                    Scale = Vector2.Zero,
                    Modulate = new Color(1, 1, 1, 1)
                };
                // 添加为 EffectSystem 所在父节点的子节点，确保显示在棋盘上方
                GetParent().AddChild(explosionSprite);

                var explosionTween = CreateTween();
                explosionTween.SetParallel(true);

                double explosionDuration = GameConstants.AnimationDurations.Elimination;

                // 快速放大到 2.0x
                explosionTween.TweenProperty(explosionSprite, "scale",
                    new Vector2(2.0f, 2.0f), explosionDuration * 0.4)
                    .SetTrans(Tween.TransitionType.Back)
                    .SetEase(Tween.EaseType.Out);

                // 旋转 0 → 90 度（Godot 使用弧度）
                explosionTween.TweenProperty(explosionSprite, "rotation",
                    Mathf.DegToRad(90f), explosionDuration);

                // 淡出
                explosionTween.TweenProperty(explosionSprite, "modulate:a",
                    0f, explosionDuration * 0.7)
                    .SetDelay(explosionDuration * 0.3);

                // 动画完成后销毁临时精灵
                explosionTween.TweenCallback(Callable.From(() => explosionSprite.QueueFree()))
                    .SetDelay(explosionDuration * 0.3);
            }
        }

        await Task.WhenAll(tasks);
    }

    // ==================== 收集动画 ====================

    /// <summary>
    /// 收集动画：行李箱飞向顶部栏位置。
    /// </summary>
    public async Task PlayCollectionAnimation(List<GridPosition> targets)
    {
        if (targets.Count == 0) return;

        var tasks = new List<Task>();
        Vector2 targetPos = _topBarTarget != null ? _topBarTarget.GlobalPosition : new Vector2(480, 48);

        foreach (var pos in targets)
        {
            var item = _boardView.GetItemNode(pos.Row, pos.Col);
            if (item == null) continue;

            var tween = CreateTween();
            tween.TweenProperty(item, "global:position", targetPos,
                GameConstants.AnimationDurations.Collection)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.In);

            tasks.Add(TweenToCompletion(tween));
        }

        await Task.WhenAll(tasks);
    }

    // ==================== 重力下落动画 ====================

    /// <summary>
    /// 重力下落动画：元素从旧位置平滑移动到新位置。
    /// 下落时施加 Y 轴拉伸（水平略缩、垂直略拉），模拟运动模糊效果。
    /// 下落即将结束时恢复原始缩放。
    /// </summary>
    public async Task PlayGravityAnimation(List<MoveData> moves)
    {
        if (moves.Count == 0) return;

        var tasks = new List<Task>();
        double gravityDuration = GameConstants.AnimationDurations.Gravity;

        foreach (var move in moves)
        {
            var item = move.Item;
            if (item == null) continue;

            Vector2 fromPos = GameConstants.GridToWorld(move.From.Row, move.From.Col);
            Vector2 toPos = GameConstants.GridToWorld(move.To.Row, move.To.Col);

            // 确保元素在起始位置
            item.Position = fromPos;

            // 位置移动 Tween：全程平滑下落
            var moveTween = CreateTween();
            moveTween.TweenProperty(item, "position", toPos, gravityDuration)
                .SetTrans(Tween.TransitionType.Bounce)
                .SetEase(Tween.EaseType.Out);

            // 缩放变化 Tween：先拉伸，后恢复，模拟运动模糊
            var scaleTween = CreateTween();
            scaleTween.SetParallel(false);

            // 阶段1（10%时间）：快速施加拉伸，水平略缩、垂直略拉
            scaleTween.TweenProperty(item, "scale",
                new Vector2(0.85f, 1.15f), gravityDuration * 0.1);

            // 阶段2（70%时间）：保持拉伸状态（通过 tween 到相同值实现等待）
            scaleTween.TweenProperty(item, "scale",
                new Vector2(0.85f, 1.15f), gravityDuration * 0.7);

            // 阶段3（20%时间）：恢复原始缩放
            scaleTween.TweenProperty(item, "scale",
                Vector2.One, gravityDuration * 0.2)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.Out);

            tasks.Add(TweenToCompletion(moveTween));
            tasks.Add(TweenToCompletion(scaleTween));
        }

        await Task.WhenAll(tasks);
    }

    // ==================== 填充动画 ====================

    /// <summary>
    /// 填充动画：新元素从顶部外滑入到目标位置。
    /// 滑入时施加轻微垂直拉伸，逐渐恢复为正常缩放，模拟运动模糊。
    /// </summary>
    public async Task PlayFillAnimation(List<NewItemData> newItems)
    {
        if (newItems.Count == 0) return;

        var tasks = new List<Task>();
        double fillDuration = GameConstants.AnimationDurations.Fill;

        foreach (var newItem in newItems)
        {
            var item = newItem.Item;
            if (item == null) continue;

            Vector2 targetPos = GameConstants.GridToWorld(newItem.Position.Row, newItem.Position.Col);

            // 初始位置：从棋盘顶部外滑入（y 为负值）
            float startY = -(GameConstants.CellSize * (newItem.Position.Row + 1));
            item.Position = new Vector2(targetPos.X, startY);

            // 初始缩放：轻微垂直拉伸
            item.Scale = new Vector2(0.9f, 1.1f);

            // 位置移动 Tween
            var moveTween = CreateTween();
            moveTween.TweenProperty(item, "position", targetPos, fillDuration);

            // 缩放恢复 Tween：从拉伸逐渐恢复为正常
            var scaleTween = CreateTween();
            scaleTween.TweenProperty(item, "scale", Vector2.One, fillDuration)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.Out);

            tasks.Add(TweenToCompletion(moveTween));
            tasks.Add(TweenToCompletion(scaleTween));
        }

        await Task.WhenAll(tasks);
    }

    // ==================== 交换动画 ====================

    /// <summary>
    /// 交换动画：两个元素互换位置（通过网格位置查找元素）。
    /// </summary>
    public async Task PlaySwapAnimation(GridPosition posA, GridPosition posB)
    {
        var itemA = _boardView.GetItemNode(posA.Row, posA.Col);
        var itemB = _boardView.GetItemNode(posB.Row, posB.Col);
        await PlaySwapAnimation(itemA, itemB, posA, posB);
    }

    /// <summary>
    /// 交换动画：两个元素互换位置（直接传入元素引用，不通过网格查找）。
    /// </summary>
    public async Task PlaySwapAnimation(ItemBase itemA, ItemBase itemB, GridPosition posA, GridPosition posB)
    {
        if (itemA == null || itemB == null) return;

        Vector2 posATarget = GameConstants.GridToWorld(posA.Row, posA.Col);
        Vector2 posBTarget = GameConstants.GridToWorld(posB.Row, posB.Col);

        var tween = CreateTween();
        tween.SetParallel(true);
        tween.TweenProperty(itemA, "position", posBTarget,
            GameConstants.AnimationDurations.Swap);
        tween.TweenProperty(itemB, "position", posATarget,
            GameConstants.AnimationDurations.Swap);

        await TweenToCompletion(tween);
    }

    // ==================== 回退动画 ====================

    /// <summary>
    /// 回退动画：同交换，两个元素互换回原位。
    /// </summary>
    public async Task PlayRollbackAnimation(GridPosition posA, GridPosition posB)
    {
        // 回退逻辑与交换完全一致
        await PlaySwapAnimation(posA, posB);
    }

    // ==================== 火箭特效 ====================

    /// <summary>
    /// 火箭特效：对指定位置的元素播放缩放+淡出效果。
    /// </summary>
    public async Task PlayRocketEffect(List<GridPosition> positions, bool isHorizontal)
    {
        if (positions.Count == 0) return;

        var tasks = new List<Task>();

        foreach (var pos in positions)
        {
            var item = _boardView.GetItemNode(pos.Row, pos.Col);
            if (item == null) continue;

            var tween = CreateTween();
            tween.SetParallel(false);

            // 缩放脉冲
            tween.TweenProperty(item, "scale", new Vector2(1.5f, 1.5f),
                GameConstants.AnimationDurations.RocketEffect * 0.3);
            tween.TweenProperty(item, "scale", Vector2.Zero,
                GameConstants.AnimationDurations.RocketEffect * 0.7);
            tween.SetParallel(true);
            tween.TweenProperty(item, "modulate:a", 0f,
                GameConstants.AnimationDurations.RocketEffect * 0.7);

            tasks.Add(TweenToCompletion(tween));
        }

        await Task.WhenAll(tasks);
    }

    // ==================== 炸弹特效 ====================

    /// <summary>
    /// 炸弹特效：中心元素缩放爆炸效果。
    /// 同时在炸弹中心创建大型爆炸精灵图（放大到3.0x + 旋转 + 慢速淡出）。
    /// </summary>
    public async Task PlayBombEffect(GridPosition center)
    {
        var item = _boardView.GetItemNode(center.Row, center.Col);
        if (item == null) return;

        // 原元素爆炸动画
        var tween = CreateTween();
        tween.SetParallel(false);

        // 快速放大
        tween.TweenProperty(item, "scale", new Vector2(2.0f, 2.0f),
            GameConstants.AnimationDurations.BombEffect * 0.4);
        // 缩小+淡出（并行）
        tween.TweenProperty(item, "scale", Vector2.Zero,
            GameConstants.AnimationDurations.BombEffect * 0.6);
        tween.SetParallel(true);
        tween.TweenProperty(item, "modulate:a", 0f,
            GameConstants.AnimationDurations.BombEffect * 0.6);

        // 新增：大型爆炸精灵特效
        Task explosionTask = Task.CompletedTask;
        if (_explosionTexture != null)
        {
            Vector2 worldPos = GameConstants.GridToWorld(center.Row, center.Col);
            var explosionSprite = new Sprite2D
            {
                Texture = _explosionTexture,
                Position = worldPos,
                Scale = Vector2.Zero,
                Modulate = new Color(1, 1, 1, 1)
            };
            GetParent().AddChild(explosionSprite);

            double bombDuration = GameConstants.AnimationDurations.BombEffect * 1.5f; // 更慢更长
            var explosionTween = CreateTween();
            explosionTween.SetParallel(true);

            // 放大到 3.0x（比消除的更大）
            explosionTween.TweenProperty(explosionSprite, "scale",
                new Vector2(3.0f, 3.0f), bombDuration * 0.5)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.Out);

            // 旋转 0 → 180 度
            explosionTween.TweenProperty(explosionSprite, "rotation",
                Mathf.DegToRad(180f), bombDuration);

            // 慢速淡出
            explosionTween.TweenProperty(explosionSprite, "modulate:a",
                0f, bombDuration * 0.6)
                .SetDelay(bombDuration * 0.4);

            // 动画完成后销毁
            explosionTween.TweenCallback(Callable.From(() => explosionSprite.QueueFree()))
                .SetDelay(bombDuration * 0.4);

            explosionTask = TweenToCompletion(explosionTween);
        }

        await Task.WhenAll(TweenToCompletion(tween), explosionTask);
    }

    // ==================== 螺旋炸弹特效 ====================

    /// <summary>
    /// 螺旋炸弹特效：多个位置依次缩放+淡出。
    /// </summary>
    public async Task PlaySpiralBombEffect(List<GridPosition> positions)
    {
        if (positions.Count == 0) return;

        var tasks = new List<Task>();

        foreach (var pos in positions)
        {
            var item = _boardView.GetItemNode(pos.Row, pos.Col);
            if (item == null) continue;

            var tween = CreateTween();
            tween.SetParallel(false);

            tween.TweenProperty(item, "scale", new Vector2(1.8f, 1.8f),
                GameConstants.AnimationDurations.SpiralBombEffect * 0.3);
            tween.TweenProperty(item, "scale", Vector2.Zero,
                GameConstants.AnimationDurations.SpiralBombEffect * 0.7);
            tween.SetParallel(true);
            tween.TweenProperty(item, "modulate:a", 0f,
                GameConstants.AnimationDurations.SpiralBombEffect * 0.7);

            tasks.Add(TweenToCompletion(tween));
        }

        await Task.WhenAll(tasks);
    }

    // ==================== 工具方法 ====================

    /// <summary>
    /// 将 Tween 的完成事件转换为 Task，便于 await。
    /// 包含超时保护（默认 5 秒），防止 Tween 被中断时 Task 永远不完成。
    /// </summary>
    private async Task TweenToCompletion(Tween tween, float maxWaitSeconds = 5f)
    {
        if (tween == null || !tween.IsValid())
            return;

        var tcs = new TaskCompletionSource<bool>();
        tween.Finished += () => tcs.TrySetResult(true);

        // 如果 tween 已经完成（非运行中且仍有效）
        if (!tween.IsRunning() && tween.IsValid())
        {
            tcs.TrySetResult(true);
        }

        var delayTask = Task.Delay(TimeSpan.FromSeconds(maxWaitSeconds));
        var completedTask = await Task.WhenAny(tcs.Task, delayTask);

        // 超时则强制完成
        if (completedTask == delayTask)
        {
            GD.PrintErr("[EffectSystem] Tween 动画超时，强制完成");
            if (tween.IsValid()) tween.Kill();
        }
    }
}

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
    private Node2D _topBarTarget;
    private Texture2D _explosionTexture;
    private List<Texture2D>[] _particleTexturesByType;
    private System.Random _rng;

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
            _explosionTexture = GD.Load<Texture2D>("res://assets/textures/raw/efx_candychange1.png");
        }

        // 预加载粒子破碎贴图（按元素类型分组：Pudding/Pillow/Leaf/Lamp → 1_1/1_2/1_3/1_4）
        _particleTexturesByType = new List<Texture2D>[4];
        for (int i = 0; i < 4; i++)
            _particleTexturesByType[i] = new List<Texture2D>();
        string[][] particleGroups =
        {
            new[] { "particle_die_candy_1_1_01", "particle_die_candy_1_1_02", "particle_die_candy_1_1_03", "particle_die_candy_1_1_04" },
            new[] { "particle_die_candy_1_2_01", "particle_die_candy_1_2_02", "particle_die_candy_1_2_03", "particle_die_candy_1_2_04" },
            new[] { "particle_die_candy_1_3_01", "particle_die_candy_1_3_02", "particle_die_candy_1_3_03", "particle_die_candy_1_3_04" },
            new[] { "particle_die_candy_1_4_01", "particle_die_candy_1_4_02", "particle_die_candy_1_4_03", "particle_die_candy_1_4_04" },
        };
        int totalLoaded = 0;
        for (int group = 0; group < 4; group++)
        {
            foreach (var name in particleGroups[group])
            {
                var tex = GD.Load<Texture2D>($"res://assets/textures/effects/{name}.png");
                if (tex != null)
                {
                    _particleTexturesByType[group].Add(tex);
                    totalLoaded++;
                }
            }
        }
        GD.Print($"[EffectSystem] 粒子破碎贴图加载完成: {totalLoaded} 个 (4 组)");

        _rng = new System.Random();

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

            // --- 粒子破碎爆炸特效：4 个碎片向不同方向飞散（颜色匹配元素类型）---
            int typeIdx = GetParticleTypeIndex(item.ElementType);
            var particleGroup = typeIdx >= 0 && typeIdx < _particleTexturesByType.Length ? _particleTexturesByType[typeIdx] : null;
            if (particleGroup != null && particleGroup.Count > 0)
            {
                Vector2 worldPos = GameConstants.GridToWorld(pos.Row, pos.Col);
                double explosionDuration = GameConstants.AnimationDurations.Elimination * 1.2;
                var particleTex = particleGroup[_rng.Next(particleGroup.Count)];

                for (int i = 0; i < 4; i++)
                {
                    float angle = Mathf.DegToRad(i * 90f + _rng.Next(0, 30));
                    Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * 30f;

                    var particle = new Sprite2D
                    {
                        Texture = particleTex,
                        Position = worldPos,
                        Scale = new Vector2(0.8f, 0.8f),
                        Rotation = Mathf.DegToRad(_rng.Next(0, 360)),
                        Modulate = new Color(1, 1, 1, 1)
                    };
                    GetParent().AddChild(particle);

                    var particleTween = CreateTween();
                    particleTween.SetParallel(true);
                    particleTween.TweenProperty(particle, "position",
                        worldPos + offset, explosionDuration * 0.6)
                        .SetTrans(Tween.TransitionType.Quad)
                        .SetEase(Tween.EaseType.Out);
                    particleTween.TweenProperty(particle, "scale",
                        Vector2.Zero, explosionDuration * 0.6);
                    particleTween.TweenProperty(particle, "rotation",
                        particle.Rotation + Mathf.DegToRad(180f), explosionDuration * 0.6);
                    particleTween.TweenProperty(particle, "modulate:a",
                        0f, explosionDuration * 0.6);
                    particleTween.TweenCallback(Callable.From(() => particle.QueueFree()))
                        .SetDelay(explosionDuration * 0.6);
                    tasks.Add(TweenToCompletion(particleTween));
                }

                // 中心爆炸闪光（保留原爆炸精灵作为闪光中心）
                if (_explosionTexture != null)
                {
                    var centerFlash = new Sprite2D
                    {
                        Texture = _explosionTexture,
                        Position = worldPos,
                        Scale = Vector2.Zero,
                        Modulate = new Color(1, 1, 1, 0.8f)
                    };
                    GetParent().AddChild(centerFlash);

                    var flashTween = CreateTween();
                    flashTween.SetParallel(true);
                    flashTween.TweenProperty(centerFlash, "scale",
                        new Vector2(1.2f, 1.2f), explosionDuration * 0.2)
                        .SetTrans(Tween.TransitionType.Back)
                        .SetEase(Tween.EaseType.Out);
                    flashTween.TweenProperty(centerFlash, "modulate:a",
                        0f, explosionDuration * 0.5)
                        .SetDelay(explosionDuration * 0.1);
                    flashTween.TweenCallback(Callable.From(() => centerFlash.QueueFree()))
                        .SetDelay(explosionDuration * 0.6);
                    tasks.Add(TweenToCompletion(flashTween));
                }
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
            tween.TweenProperty(item, "global_position", targetPos,
                GameConstants.AnimationDurations.Collection)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.In);

            tasks.Add(TweenToCompletion(tween));
        }

        await Task.WhenAll(tasks);
    }

    /// <summary>
    /// 收集动画重载：直接传入 ItemBase 引用（收集后节点已从网格分离但仍挂载在场景树中）。
    /// </summary>
    public async Task PlayCollectionAnimation(List<ItemBase> items)
    {
        if (items.Count == 0) return;

        var tasks = new List<Task>();
        Vector2 targetPos = _topBarTarget != null ? _topBarTarget.GlobalPosition : new Vector2(480, 48);

        foreach (var item in items)
        {
            if (item == null) continue;

            var tween = CreateTween();
            tween.TweenProperty(item, "global_position", targetPos,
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

            // 位置移动 Tween：加速下落，消除弹跳停顿感
            var moveTween = CreateTween();
            moveTween.TweenProperty(item, "position", toPos, gravityDuration)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.In);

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
        float staggerDelay = 0.025f; // 每格 25ms 级联延迟

        for (int i = 0; i < newItems.Count; i++)
        {
            var newItem = newItems[i];
            var item = newItem.Item;
            if (item == null) continue;

            Vector2 targetPos = GameConstants.GridToWorld(newItem.Position.Row, newItem.Position.Col);

            // 初始位置：从棋盘顶部外滑入（y 为负值）
            float startY = -(GameConstants.CellSize * (newItem.Position.Row + 1));
            item.Position = new Vector2(targetPos.X, startY);

            // 初始缩放：轻微垂直拉伸
            item.Scale = new Vector2(0.9f, 1.1f);

            float delay = staggerDelay * i;

            // 位置移动 Tween（带级联延迟）
            var moveTween = CreateTween();
            moveTween.TweenProperty(item, "position", targetPos, fillDuration)
                .SetDelay(delay);

            // 缩放恢复 Tween
            var scaleTween = CreateTween();
            scaleTween.TweenProperty(item, "scale", Vector2.One, fillDuration)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.Out)
                .SetDelay(delay);

            tasks.Add(TweenToCompletion(moveTween));
            tasks.Add(TweenToCompletion(scaleTween));
        }

        await Task.WhenAll(tasks);
    }

    /// <summary>
    /// 合并执行重力和填充动画（同步启动，消除两批次的卡顿感）。
    /// </summary>
    public async Task PlayGravityAndFillAnimation(List<MoveData> moves, List<NewItemData> newItems)
    {
        var tasks = new List<Task>();
        if (moves.Count > 0)
            tasks.Add(PlayGravityAnimation(moves));
        if (newItems.Count > 0)
            tasks.Add(PlayFillAnimation(newItems));
        if (tasks.Count > 0)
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
    /// 火箭特效：普通元素缩放+淡出，行李箱只做闪光效果（保留视觉用于后续飞行动画）。
    /// </summary>
    public async Task PlayRocketEffect(List<GridPosition> positions, bool isHorizontal)
    {
        if (positions.Count == 0) return;

        var tasks = new List<Task>();

        foreach (var pos in positions)
        {
            var item = _boardView.GetItemNode(pos.Row, pos.Col);
            if (item == null) continue;

            if (item.ElementType == GameConstants.ElementType.Suitcase)
            {
                // 行李箱：闪光+抖动，保留视觉用于后续飞行动画
                var tween = CreateTween();
                tween.SetParallel(false);
                tween.TweenProperty(item, "modulate", new Color(2, 2, 2, 1),
                    GameConstants.AnimationDurations.RocketEffect * 0.3);
                tween.TweenProperty(item, "modulate", Color.FromHsv(0, 0, 1, 1),
                    GameConstants.AnimationDurations.RocketEffect * 0.7);
                tasks.Add(TweenToCompletion(tween));
            }
            else
            {
                // 普通元素：缩放脉冲+淡出
                var tween = CreateTween();
                tween.SetParallel(false);
                tween.TweenProperty(item, "scale", new Vector2(1.5f, 1.5f),
                    GameConstants.AnimationDurations.RocketEffect * 0.3);
                tween.TweenProperty(item, "scale", Vector2.Zero,
                    GameConstants.AnimationDurations.RocketEffect * 0.7);
                tween.SetParallel(true);
                tween.TweenProperty(item, "modulate:a", 0f,
                    GameConstants.AnimationDurations.RocketEffect * 0.7);
                tasks.Add(TweenToCompletion(tween));
            }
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
    /// 螺旋炸弹特效：起飞→抛物线飞行→撞击爆炸。
    /// 炸弹从当前位置起飞，飞向随机目标位置并撞击。
    /// </summary>
    /// <summary>
    /// 螺旋炸弹十字爆炸特效：炸弹原地清除上下左右格，产生十字爆炸。
    /// </summary>
    public async Task PlaySpiralBombCrossEffect(GridPosition center)
    {
        if (_explosionTexture == null) return;
        (int, int)[] crossDirs = { (-1, 0), (1, 0), (0, -1), (0, 1) };
        var tasks = new List<Task>();
        foreach (var (dr, dc) in crossDirs)
        {
            int cr = center.Row + dr;
            int cc = center.Col + dc;
            Vector2 crossWorld = GameConstants.GridToWorld(cr, cc);
            var crossSprite = new Sprite2D
            {
                Texture = _explosionTexture,
                Position = crossWorld,
                Scale = Vector2.Zero,
                Modulate = new Color(0.5f, 0.5f, 1.0f, 0.8f)
            };
            GetParent().AddChild(crossSprite);
            var tween = CreateTween();
            tween.SetParallel(true);
            tween.TweenProperty(crossSprite, "scale",
                new Vector2(1.5f, 1.5f), 0.25);
            tween.TweenProperty(crossSprite, "modulate:a",
                0f, 0.35).SetDelay(0.15);
            tween.TweenCallback(Callable.From(() => crossSprite.QueueFree()))
                .SetDelay(0.45);
            tasks.Add(TweenToCompletion(tween));
        }
        await Task.WhenAll(tasks);
    }

    public async Task PlaySpiralBombEffect(GridPosition center, GridPosition targetPos)
    {
        var bombNode = _boardView.GetItemNode(center.Row, center.Col);
        double totalDuration = GameConstants.AnimationDurations.SpiralBombEffect;
        double takeoffPct = 0.25;
        double flyPct = 0.35;
        double crashPct = 0.40;

        // —— 阶段1：起飞：上升 + 旋转 ——
        if (bombNode != null)
        {
            var takeoffTween = CreateTween();
            takeoffTween.SetParallel(true);
            takeoffTween.TweenProperty(bombNode, "position",
                bombNode.Position + new Vector2(0, -80), totalDuration * takeoffPct)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.Out);
            takeoffTween.TweenProperty(bombNode, "scale",
                new Vector2(1.3f, 1.3f), totalDuration * takeoffPct);
            takeoffTween.TweenProperty(bombNode, "rotation",
                Mathf.DegToRad(360f), totalDuration * takeoffPct);
            await TweenToCompletion(takeoffTween);
        }

        Vector2 targetWorld = GameConstants.GridToWorld(targetPos.Row, targetPos.Col);

        // —— 阶段2：抛物线飞行 ——
        if (bombNode != null)
        {
            var flyTween = CreateTween();
            flyTween.SetParallel(true);
            // 先飞到最高点（略微高于目标），再俯冲到目标
            var controlPoint = (bombNode.Position + targetWorld) * 0.5f + new Vector2(0, -120);
            flyTween.TweenMethod(Callable.From((Vector2 p) => bombNode.Position = p),
                bombNode.Position, targetWorld, totalDuration * flyPct)
                .SetTrans(Tween.TransitionType.Quad)
                .SetEase(Tween.EaseType.InOut)
                .SetDelay(totalDuration * 0.05);
            flyTween.TweenProperty(bombNode, "rotation",
                Mathf.DegToRad(720f), totalDuration * flyPct)
                .SetDelay(totalDuration * 0.05);
            await TweenToCompletion(flyTween);
        }

        // —— 阶段3：撞击爆炸 ——
        var tasks = new List<Task>();

        // 撞击爆炸精灵
        if (_explosionTexture != null)
        {
            Vector2 worldPos = targetWorld;
            var explosionSprite = new Sprite2D
            {
                Texture = _explosionTexture,
                Position = worldPos,
                Scale = Vector2.Zero,
                Modulate = new Color(1, 1, 1, 1)
            };
            GetParent().AddChild(explosionSprite);

            var explosionTween = CreateTween();
            explosionTween.SetParallel(true);
            explosionTween.TweenProperty(explosionSprite, "scale",
                new Vector2(3.0f, 3.0f), totalDuration * crashPct * 0.5)
                .SetTrans(Tween.TransitionType.Back)
                .SetEase(Tween.EaseType.Out);
            explosionTween.TweenProperty(explosionSprite, "rotation",
                Mathf.DegToRad(180f), totalDuration * crashPct);
            explosionTween.TweenProperty(explosionSprite, "modulate:a",
                0f, totalDuration * crashPct * 0.6)
                .SetDelay(totalDuration * crashPct * 0.4);
            explosionTween.TweenCallback(Callable.From(() => explosionSprite.QueueFree()))
                .SetDelay(totalDuration * crashPct * 0.6);
            tasks.Add(TweenToCompletion(explosionTween));
        }

        // 撞击时炸弹本体放大消失
        if (bombNode != null)
        {
            var crashTween = CreateTween();
            crashTween.SetParallel(true);
            crashTween.TweenProperty(bombNode, "scale",
                new Vector2(0f, 0f), totalDuration * crashPct * 0.3);
            crashTween.TweenProperty(bombNode, "modulate:a",
                0f, totalDuration * crashPct * 0.3);
            tasks.Add(TweenToCompletion(crashTween));
        }

        // 落点元素闪烁
        var targetItem = _boardView.GetItemNode(targetPos.Row, targetPos.Col);
        if (targetItem != null)
        {
            if (targetItem.ElementType == GameConstants.ElementType.Suitcase)
            {
                var tween = CreateTween();
                tween.TweenProperty(targetItem, "modulate", new Color(2, 2, 2, 1),
                    totalDuration * crashPct * 0.3);
                tween.TweenProperty(targetItem, "modulate", Color.FromHsv(0, 0, 1, 1),
                    totalDuration * crashPct * 0.7);
                tasks.Add(TweenToCompletion(tween));
            }
            else
            {
                var tween = CreateTween();
                tween.SetParallel(false);
                tween.TweenProperty(targetItem, "scale", new Vector2(1.8f, 1.8f),
                    totalDuration * crashPct * 0.3);
                tween.TweenProperty(targetItem, "scale", Vector2.Zero,
                    totalDuration * crashPct * 0.7);
                tween.SetParallel(true);
                tween.TweenProperty(targetItem, "modulate:a", 0f,
                    totalDuration * crashPct * 0.7);
                tasks.Add(TweenToCompletion(tween));
            }
        }

        await Task.WhenAll(tasks);
    }

    /// <summary>
    /// 将元素类型映射到粒子贴图组索引（0=Pudding/1_1, 1=Pillow/1_2, 2=Leaf/1_3, 3=Lamp/1_4）。
    /// 非普通元素返回随机组。
    /// </summary>
    private int GetParticleTypeIndex(GameConstants.ElementType type)
    {
        switch (type)
        {
            case GameConstants.ElementType.Pudding: return 0;
            case GameConstants.ElementType.Pillow: return 1;
            case GameConstants.ElementType.Leaf: return 2;
            case GameConstants.ElementType.Lamp: return 3;
            default: return _rng.Next(4);
        }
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

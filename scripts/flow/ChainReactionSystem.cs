using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;


/// <summary>
/// 连锁反应系统依赖集合。
/// </summary>
public class ChainDeps
{
    public MatchDetector MatchDetector;
    public TargetTriggerSystem TargetTrigger;
    public PowerupSystem PowerupSystem;
    public GravityFillSystem GravityFill;
    public BoardManager Board;
    public EffectSystem EffectSystem;
    public ElementFactory Factory;
}

/// <summary>
/// 连锁反应系统。核心循环编排器，纯逻辑类。
/// 负责消除 → 道具生成 → 目标触发 → 重力填充 的完整循环。
/// </summary>
public class ChainReactionSystem
{
    private ChainDeps _deps;
    private bool _isProcessing;

    /// <summary>
    /// 初始化，注入依赖。
    /// </summary>
    public void Init(ChainDeps deps)
    {
        _deps = deps;
        _isProcessing = false;
        GD.Print("[ChainReactionSystem] 初始化完成");
    }

    /// <summary>
    /// 执行完整消除流程。
    /// 先处理交换位置的道具触发，然后进入标准消除循环。
    /// 返回连锁次数。
    /// </summary>
    public async Task<int> ProcessEliminationFlow(GridPosition? swapPosA = null, GridPosition? swapPosB = null)
    {
        // 防止重入
        if (_isProcessing)
        {
            GD.PrintErr("[ChainReactionSystem] 正在处理中，忽略重复调用");
            return 0;
        }

        _isProcessing = true;

        try
        {
            // [0] 道具预触发阶段
            if (swapPosA.HasValue && swapPosB.HasValue)
            {
                await HandlePowerupPreTrigger(swapPosA.Value, swapPosB.Value);
            }

            // [1] 标准消除循环
            int chainCount = 0;

            while (chainCount < GameConstants.MaxChainReaction)
            {
                var matches = _deps.MatchDetector.DetectAllMatches();
                if (matches.Count == 0)
                    break;

                chainCount++;
                GD.Print($"[ChainReactionSystem] 第 {chainCount} 次连锁消除");

                // 检测道具生成（优先级：T/L型 > 4连 > 2x2）
                (GameConstants.ElementType? PowerupType, GridPosition Position)? powerupGen = null;

                // 先检测 T/L 型
                powerupGen = _deps.PowerupSystem.DetectTLMatch(matches);

                // 再检测 4连（遍历每个匹配组）
                if (powerupGen == null)
                {
                    foreach (var matchGroup in matches)
                    {
                        powerupGen = _deps.PowerupSystem.DetectPowerupGeneration(matchGroup);
                        if (powerupGen != null)
                            break;
                    }
                }

                // 最后检测 2x2
                if (powerupGen == null)
                {
                    powerupGen = _deps.PowerupSystem.Detect2x2Match(matches);
                }

                // 收集所有消除位置（去重 + 邻域补全短尾/阶形）
                var eliminatedSet = _deps.MatchDetector.ExpandMatches(matches);
                var eliminatedPositions = new List<GridPosition>(eliminatedSet);

                // 播放消除动画
                await _deps.EffectSystem.PlayEliminationAnimation(eliminatedPositions);

                // 记录非行李箱消除位置（行李箱消除不触发其他行李箱）
                var nonLuggageEliminated = new List<GridPosition>();
                foreach (var pos in eliminatedPositions)
                {
                    var item = _deps.Board.GetElement(pos.Row, pos.Col);
                    if (item == null || item.ElementType != GameConstants.ElementType.Suitcase)
                    {
                        nonLuggageEliminated.Add(pos);
                    }
                }
                GD.Print($"[ChainReactionSystem] 非行李箱消除 {nonLuggageEliminated.Count} 个位置");

                // 从棋盘移除元素
                foreach (var pos in eliminatedPositions)
                {
                    _deps.Board.RemoveElement(pos.Row, pos.Col);
                }

                // 放置生成的道具（需防御 PowerupType 为 null 的情况）
                if (powerupGen.HasValue && powerupGen.Value.PowerupType.HasValue)
                {
                    var genPos = powerupGen.Value.Position;
                    var genType = powerupGen.Value.PowerupType.Value;
                    var powerupItem = _deps.Factory.CreateItem(genType, genPos.Row, genPos.Col, _deps.Board.ElementContainer);
                    _deps.Board.SetElement(genPos.Row, genPos.Col, powerupItem);
                    GD.Print($"[ChainReactionSystem] 生成道具: {genType} 位置({genPos.Row},{genPos.Col})");
                }

                // 触发相邻目标（只有非行李箱消除才能触发行李箱）
                GD.Print($"[ChainReactionSystem] 标准循环触发检测: nonLuggageEliminated={nonLuggageEliminated.Count}个位置");
                var triggered = _deps.TargetTrigger.FindTriggeredTargets(nonLuggageEliminated);
                if (triggered.Count > 0)
                {
                    GD.Print($"[ChainReactionSystem] 标准循环触发 {triggered.Count} 个行李箱");
                    // GDD 顺序: 先收集（保存节点引用）→ 再动画 → 最后清理节点
                    var triggeredItems = _deps.TargetTrigger.CollectTargets(triggered);
                    await _deps.EffectSystem.PlayCollectionAnimation(triggeredItems);
                    foreach (var item in triggeredItems)
                    {
                        _deps.Factory.ReturnItemToPool(item);
                    }
                }

                // 重力 + 填充（并行执行，消除两批次卡顿）
                var gravityResult = _deps.GravityFill.ApplyGravityAndFill();
                await _deps.EffectSystem.PlayGravityAndFillAnimation(gravityResult.Moves, gravityResult.NewItems);
            }

            GD.Print($"[ChainReactionSystem] 消除流程结束，连锁次数: {chainCount}");
            return chainCount;
        }
        finally
        {
            _isProcessing = false;
        }
    }

    /// <summary>
    /// 处理交换位置的道具预触发。
    /// 如果交换位置有道具，先触发道具效果再进入标准循环。
    /// </summary>
    private async Task HandlePowerupPreTrigger(GridPosition posA, GridPosition posB)
    {
        var itemA = _deps.Board.GetElement(posA.Row, posA.Col);
        var itemB = _deps.Board.GetElement(posB.Row, posB.Col);

        bool aIsPowerup = itemA != null && IsPowerupType(itemA.ElementType);
        bool bIsPowerup = itemB != null && IsPowerupType(itemB.ElementType);

        if (!aIsPowerup && !bIsPowerup)
            return;

        GD.Print($"[ChainReactionSystem] 道具预触发: A={aIsPowerup} B={bIsPowerup}");

        if (posA != posB && aIsPowerup && bIsPowerup)
        {
            var typeA = itemA.ElementType;
            var typeB = itemB.ElementType;

            GD.Print($"[ChainReactionSystem] 道具组合: {typeA} + {typeB}");

            var affectedA = _deps.PowerupSystem.GetAffectedPositions(typeA, posA);
            var affectedB = _deps.PowerupSystem.GetAffectedPositions(typeB, posB);

            var allAffected = new HashSet<GridPosition>(affectedA);
            foreach (var pos in affectedB)
            {
                allAffected.Add(pos);
            }

            // 识别范围内行李箱（在移除前记录）
            var suitcasePositions = new List<GridPosition>();
            foreach (var pos in allAffected)
            {
                var item = _deps.Board.GetElement(pos.Row, pos.Col);
                if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                    suitcasePositions.Add(pos);
            }

            await PlayPowerupEffect(typeA, posA);
            await PlayPowerupEffect(typeB, posB);

            // 先收集行李箱（DetachElement + 计数）
            List<ItemBase> collectedSuitcases = null;
            if (suitcasePositions.Count > 0)
            {
                collectedSuitcases = _deps.TargetTrigger.CollectTargets(suitcasePositions);
                GD.Print($"[ChainReactionSystem] 组合道具直接收集 {collectedSuitcases.Count} 个行李箱");
            }

            // 执行道具效果（移除范围内普通元素，行李箱已分离所以跳过）
            var removedA = _deps.PowerupSystem.ExecutePowerupEffect(typeA, posA);
            var removedB = _deps.PowerupSystem.ExecutePowerupEffect(typeB, posB);

            // 播放行李箱飞行动画（组合道具不触发相邻检查）
            if (collectedSuitcases != null && collectedSuitcases.Count > 0)
            {
                await _deps.EffectSystem.PlayCollectionAnimation(collectedSuitcases);
                foreach (var item in collectedSuitcases)
                {
                    _deps.Factory.ReturnItemToPool(item);
                }
            }

            var gravityResult = _deps.GravityFill.ApplyGravityAndFill();
            await _deps.EffectSystem.PlayGravityAndFillAnimation(gravityResult.Moves, gravityResult.NewItems);
        }
        else if (aIsPowerup)
        {
            // 只有 A 是道具
            await ExecuteSinglePowerup(itemA.ElementType, posA);
        }
        else
        {
            // 只有 B 是道具
            await ExecuteSinglePowerup(itemB.ElementType, posB);
        }
    }

    /// <summary>
    /// 执行单个道具效果。
    /// 道具范围内行李箱直接收集（特效 → 计数+飞行动画），不触发相邻检查。
    /// </summary>
    private async Task ExecuteSinglePowerup(GameConstants.ElementType powerupType, GridPosition powerupPos)
    {
        GD.Print($"[ChainReactionSystem] 触发单个道具: {powerupType} 位置({powerupPos.Row},{powerupPos.Col})");

        if (powerupType == GameConstants.ElementType.SpiralBomb)
        {
            await ExecuteSpiralBomb(powerupPos);
            return;
        }

        var affected = _deps.PowerupSystem.GetAffectedPositions(powerupType, powerupPos);

        // 识别范围内行李箱（在移除前记录）
        var suitcasePositions = new List<GridPosition>();
        foreach (var pos in affected)
        {
            var item = _deps.Board.GetElement(pos.Row, pos.Col);
            if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                suitcasePositions.Add(pos);
        }

        // 播放道具特效动画（所有元素都参与，行李箱被闪光但不消失）
        await PlayPowerupEffect(powerupType, powerupPos);

        // 先收集行李箱（DetachElement + 计数，保留节点用于飞行动画）
        List<ItemBase> collectedSuitcases = null;
        if (suitcasePositions.Count > 0)
        {
            collectedSuitcases = _deps.TargetTrigger.CollectTargets(suitcasePositions);
            GD.Print($"[ChainReactionSystem] 道具直接收集 {collectedSuitcases.Count} 个行李箱");
        }

        // 执行道具效果（移除范围内普通元素，行李箱已分离所以跳过）
        var removed = _deps.PowerupSystem.ExecutePowerupEffect(powerupType, powerupPos);

        // 播放行李箱飞行动画（Path-B：不触发相邻检查）
        if (collectedSuitcases != null && collectedSuitcases.Count > 0)
        {
            await _deps.EffectSystem.PlayCollectionAnimation(collectedSuitcases);
            foreach (var item in collectedSuitcases)
            {
                _deps.Factory.ReturnItemToPool(item);
            }
        }

        var gravityResult = _deps.GravityFill.ApplyGravityAndFill();
        await _deps.EffectSystem.PlayGravityAndFillAnimation(gravityResult.Moves, gravityResult.NewItems);
    }

    /// <summary>
    /// 螺旋炸弹特殊两阶段流程：十字爆炸 → 起飞 → 飞落目标 → 降落爆炸。
    /// </summary>
    private async Task ExecuteSpiralBomb(GridPosition powerupPos)
    {
        GD.Print($"[ChainReactionSystem] 螺旋炸弹两阶段: 位置({powerupPos.Row},{powerupPos.Col})");

        var allAffected = _deps.PowerupSystem.GetAffectedPositions(GameConstants.ElementType.SpiralBomb, powerupPos);
        int crossCount = allAffected.Count > 1 ? allAffected.Count - 1 : 0;
        var crossPositions = allAffected.GetRange(0, crossCount);
        var targetPos = allAffected.Count > 0 ? allAffected[allAffected.Count - 1] : powerupPos;

        GD.Print($"[ChainReactionSystem] 十字格 {crossCount} 个, 飞落目标 ({targetPos.Row},{targetPos.Col})");

        // 识别十字格内的行李箱
        var crossSuitcases = new List<GridPosition>();
        foreach (var pos in crossPositions)
        {
            var item = _deps.Board.GetElement(pos.Row, pos.Col);
            if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                crossSuitcases.Add(pos);
        }

        // 识别目标格的行李箱
        var targetItem = _deps.Board.GetElement(targetPos.Row, targetPos.Col);
        bool targetIsSuitcase = targetItem != null && targetItem.ElementType == GameConstants.ElementType.Suitcase;

        // === 阶段 1：十字爆炸 ===
        await _deps.EffectSystem.PlaySpiralBombCrossEffect(powerupPos);

        // 收集十字格行李箱（保留节点用于飞行）
        List<ItemBase> collectedCross = null;
        if (crossSuitcases.Count > 0)
            collectedCross = _deps.TargetTrigger.CollectTargets(crossSuitcases);

        // 清除十字格元素（含连锁道具触发）
        foreach (var pos in crossPositions)
        {
            var item = _deps.Board.GetElement(pos.Row, pos.Col);
            if (item == null) continue;
            if (item.IsEliminable)
            {
                _deps.Board.RemoveElement(pos.Row, pos.Col);
            }
            else if (IsPowerupType(item.ElementType))
            {
                _deps.Board.RemoveElement(pos.Row, pos.Col);
                _deps.PowerupSystem.ExecutePowerupEffect(item.ElementType, pos, 1);
            }
        }

        // 收集目标格行李箱
        List<ItemBase> collectedTarget = null;
        if (targetIsSuitcase)
            collectedTarget = _deps.TargetTrigger.CollectTargets(new List<GridPosition> { targetPos });

        // === 阶段 2：起飞 + 飞行 + 降落 ===
        await _deps.EffectSystem.PlaySpiralBombEffect(powerupPos, targetPos);

        // 清除目标格元素（含连锁触发）
        var landItem = _deps.Board.GetElement(targetPos.Row, targetPos.Col);
        if (landItem != null)
        {
            if (landItem.IsEliminable)
            {
                _deps.Board.RemoveElement(targetPos.Row, targetPos.Col);
            }
            else if (IsPowerupType(landItem.ElementType))
            {
                _deps.Board.RemoveElement(targetPos.Row, targetPos.Col);
                _deps.PowerupSystem.ExecutePowerupEffect(landItem.ElementType, targetPos, 1);
            }
        }

        // 移除螺旋炸弹自身
        _deps.Board.RemoveElement(powerupPos.Row, powerupPos.Col);

        // 播放行李箱飞行动画
        if (collectedCross != null && collectedCross.Count > 0)
        {
            await _deps.EffectSystem.PlayCollectionAnimation(collectedCross);
            foreach (var item in collectedCross) _deps.Factory.ReturnItemToPool(item);
        }
        if (collectedTarget != null && collectedTarget.Count > 0)
        {
            await _deps.EffectSystem.PlayCollectionAnimation(collectedTarget);
            foreach (var item in collectedTarget) _deps.Factory.ReturnItemToPool(item);
        }

        var gravityResult = _deps.GravityFill.ApplyGravityAndFill();
        await _deps.EffectSystem.PlayGravityAndFillAnimation(gravityResult.Moves, gravityResult.NewItems);
    }

    /// <summary>
    /// 根据道具类型播放对应特效动画。
    /// </summary>
    private async Task PlayPowerupEffect(GameConstants.ElementType powerupType, GridPosition pos)
    {
        switch (powerupType)
        {
            case GameConstants.ElementType.RocketH:
            {
                var positions = _deps.PowerupSystem.GetAffectedPositions(powerupType, pos);
                await _deps.EffectSystem.PlayRocketEffect(positions, true);
                break;
            }
            case GameConstants.ElementType.RocketV:
            {
                var positions = _deps.PowerupSystem.GetAffectedPositions(powerupType, pos);
                await _deps.EffectSystem.PlayRocketEffect(positions, false);
                break;
            }
            case GameConstants.ElementType.Bomb:
                await _deps.EffectSystem.PlayBombEffect(pos);
                break;
            case GameConstants.ElementType.SpiralBomb:
            {
                var affected = _deps.PowerupSystem.GetAffectedPositions(powerupType, pos);
                var targetPos = affected.Count > 0 ? affected[affected.Count - 1] : pos;
                await _deps.EffectSystem.PlaySpiralBombEffect(pos, targetPos);
                break;
            }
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

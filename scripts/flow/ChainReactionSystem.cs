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

                // 收集所有消除位置（去重）
                var eliminatedSet = new HashSet<GridPosition>();
                foreach (var match in matches)
                {
                    foreach (var pos in match.Positions)
                    {
                        eliminatedSet.Add(pos);
                    }
                }

                // 如果有道具要生成，道具位置先不消除（该位置将被道具占据）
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

                // 触发同行/同列目标（只有非行李箱消除才能触发行李箱）
                var triggered = _deps.TargetTrigger.FindTriggeredTargets(nonLuggageEliminated);
                if (triggered.Count > 0)
                {
                    await _deps.EffectSystem.PlayCollectionAnimation(triggered);
                    _deps.TargetTrigger.CollectTargets(triggered);
                }

                // 重力 + 填充
                var gravityResult = _deps.GravityFill.ApplyGravityAndFill();
                if (gravityResult.Moves.Count > 0)
                {
                    await _deps.EffectSystem.PlayGravityAnimation(gravityResult.Moves);
                }
                if (gravityResult.NewItems.Count > 0)
                {
                    await _deps.EffectSystem.PlayFillAnimation(gravityResult.NewItems);
                }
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

        if (aIsPowerup && bIsPowerup)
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

            await PlayPowerupEffect(typeA, posA);
            await PlayPowerupEffect(typeB, posB);

            var affectedList = new List<GridPosition>(allAffected);
            var nonLuggageAffected = new List<GridPosition>();
            foreach (var pos in affectedList)
            {
                var item = _deps.Board.GetElement(pos.Row, pos.Col);
                if (item == null || item.ElementType != GameConstants.ElementType.Suitcase)
                {
                    nonLuggageAffected.Add(pos);
                }
            }

            var removedA = _deps.PowerupSystem.ExecutePowerupEffect(typeA, posA);
            var removedB = _deps.PowerupSystem.ExecutePowerupEffect(typeB, posB);

            var triggerPositions = new HashSet<GridPosition>(removedA);
            foreach (var pos in removedB) triggerPositions.Add(pos);
            var triggerList = triggerPositions.Count > 0 ? new List<GridPosition>(triggerPositions) : nonLuggageAffected;

            var triggered = _deps.TargetTrigger.FindTriggeredTargets(triggerList);
            if (triggered.Count > 0)
            {
                await _deps.EffectSystem.PlayCollectionAnimation(triggered);
                _deps.TargetTrigger.CollectTargets(triggered);
            }

            var gravityResult = _deps.GravityFill.ApplyGravityAndFill();
            if (gravityResult.Moves.Count > 0)
            {
                await _deps.EffectSystem.PlayGravityAnimation(gravityResult.Moves);
            }
            if (gravityResult.NewItems.Count > 0)
            {
                await _deps.EffectSystem.PlayFillAnimation(gravityResult.NewItems);
            }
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
    /// </summary>
    private async Task ExecuteSinglePowerup(GameConstants.ElementType powerupType, GridPosition powerupPos)
    {
        GD.Print($"[ChainReactionSystem] 触发单个道具: {powerupType} 位置({powerupPos.Row},{powerupPos.Col})");

        var affected = _deps.PowerupSystem.GetAffectedPositions(powerupType, powerupPos);

        await PlayPowerupEffect(powerupType, powerupPos);

        var nonLuggageAffected = new List<GridPosition>();
        foreach (var pos in affected)
        {
            var item = _deps.Board.GetElement(pos.Row, pos.Col);
            if (item == null || item.ElementType != GameConstants.ElementType.Suitcase)
            {
                nonLuggageAffected.Add(pos);
            }
        }

        var removed = _deps.PowerupSystem.ExecutePowerupEffect(powerupType, powerupPos);

        var triggerPositions = removed.Count > 0 ? removed : nonLuggageAffected;
        var triggered = _deps.TargetTrigger.FindTriggeredTargets(triggerPositions);
        if (triggered.Count > 0)
        {
            await _deps.EffectSystem.PlayCollectionAnimation(triggered);
            _deps.TargetTrigger.CollectTargets(triggered);
        }

        var gravityResult = _deps.GravityFill.ApplyGravityAndFill();
        if (gravityResult.Moves.Count > 0)
        {
            await _deps.EffectSystem.PlayGravityAnimation(gravityResult.Moves);
        }
        if (gravityResult.NewItems.Count > 0)
        {
            await _deps.EffectSystem.PlayFillAnimation(gravityResult.NewItems);
        }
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
                var positions = _deps.PowerupSystem.GetAffectedPositions(powerupType, pos);
                await _deps.EffectSystem.PlaySpiralBombEffect(positions);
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

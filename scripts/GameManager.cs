using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;


/// <summary>
/// 游戏管理器。全局流程控制器，管理游戏生命周期和状态流转。
/// 协调各子系统的初始化顺序，驱动游戏主循环。
/// 挂载在场景根节点上。
/// </summary>
public partial class GameManager : Node2D
{
    private GameConstants.GameState _state = GameConstants.GameState.Loading;

    // 核心子系统引用
    private LevelConfig _levelConfig;
    private BoardManager _boardManager;
    private ElementFactory _elementFactory;
    private TargetTracker _targetTracker;
    private LevelData _levelData;

    // 关卡追踪
    private int _currentLevelId;
    private const int MaxLevel = 3;

    // 步数追踪
    private int _remainingSteps;

    // 玩法层
    private MatchDetector _matchDetector;
    private TargetTriggerSystem _targetTrigger;
    private PowerupSystem _powerupSystem;
    private GravityFillSystem _gravityFill;

    // 流程层
    private ChainReactionSystem _chainReaction;

    // 交换控制
    private SwapController _swapController;

    // 呈现层
    private BoardView _boardView;
    private EffectSystem _effectSystem;
    private UIManager _uiManager;
    private TopBarUI _topBarUI;

    /// <summary>当前游戏状态（只读）。</summary>
    public GameConstants.GameState State => _state;

    /// <summary>剩余步数。</summary>
    public int RemainingSteps => _remainingSteps;

    public override void _Ready()
    {
        GD.Print("[GameManager] 游戏启动");
        SetState(GameConstants.GameState.Loading);

        // 1. 获取核心子系统引用
        _levelConfig = GetNode<LevelConfig>("LevelConfig");
        var cameraRig = GetNode<Node2D>("CameraRig");
        var boardNode = GetNode<Node2D>("CameraRig/BoardNode");
        boardNode.Position = new Vector2(-225, -175);

        // 调试输出位置信息
        GD.Print("===== POSITION DEBUG =====");
        GD.Print("CameraRig position: ", cameraRig.Position);
        GD.Print("CameraRig global: ", cameraRig.GlobalPosition);
        GD.Print("BoardNode position: ", boardNode.Position);
        GD.Print("BoardNode global: ", boardNode.GlobalPosition);
        var cam = GetNodeOrNull<Camera2D>("CameraRig/Camera2D");
        GD.Print("Camera2D exists: ", cam != null);
        if (cam != null) GD.Print("Camera2D current: ", cam.IsCurrent());
        if (cam != null) GD.Print("Camera2D global: ", cam.GlobalPosition);
        GD.Print("Viewport size: ", GetViewportRect().Size);
        _boardManager = boardNode.GetNode<BoardManager>("BoardManager");
        _elementFactory = boardNode.GetNode<ElementFactory>("ElementFactory");
        _targetTracker = GetNode<TargetTracker>("UINode/TargetTracker");

        // 2. 加载关卡数据
        _currentLevelId = 1;
        _levelData = _levelConfig.LoadLevel(_currentLevelId);
        if (_levelData == null)
        {
            GD.PrintErr("[GameManager] 关卡加载失败，中止启动");
            return;
        }

        _remainingSteps = _levelData.MaxSteps;

        // 2.5 初始化目标追踪器
        if (_targetTracker != null)
        {
            _targetTracker.SetTotal(_levelData.TargetCount);
            GD.Print($"[GameManager] 目标追踪器已初始化 (目标数: {_levelData.TargetCount})");
        }

        // 3. 初始化棋盘
        SetState(GameConstants.GameState.Initializing);
        _boardManager.Init(_levelData, _elementFactory);

        // 4. 初始化呈现层
        _boardView = boardNode.GetNode<BoardView>("BoardView");
        _effectSystem = boardNode.GetNode<EffectSystem>("EffectSystem");

        var tileTexture = GD.Load<Texture2D>("res://assets/textures/ui/tileA.png");
        _boardView.Init(_boardManager, tileTexture);

        var topBarTarget = GetNode<Sprite2D>("UINode/TargetBarBg");
        _effectSystem.Init(_boardView, topBarTarget);

        // 5. 初始化玩法层系统
        _matchDetector = new MatchDetector();
        _matchDetector.Init(_boardManager);

        _targetTrigger = new TargetTriggerSystem();
        _targetTrigger.Init(_boardManager);

        _powerupSystem = new PowerupSystem();
        _powerupSystem.Init(_boardManager);

        _gravityFill = new GravityFillSystem();
        _gravityFill.Init(_boardManager, _elementFactory);

        // 6. 初始化交换控制器
        _swapController = boardNode.GetNode<SwapController>("SwapController");
        _swapController.Init(_boardManager, _matchDetector, _effectSystem, _powerupSystem, _elementFactory);

        // 7. 初始化连锁反应系统
        _chainReaction = new ChainReactionSystem();
        _chainReaction.Init(new ChainDeps
        {
            MatchDetector = _matchDetector,
            TargetTrigger = _targetTrigger,
            PowerupSystem = _powerupSystem,
            GravityFill = _gravityFill,
            Board = _boardManager,
            EffectSystem = _effectSystem,
            Factory = _elementFactory
        });

        // 设置交换回调
        _swapController.SetOnValidSwap(OnSwapResult);

        // 8. 初始化 UI 系统
        var uiNode = GetNode("UINode");
        var winPanel = uiNode.GetNode<WinPanel>("WinPanel");
        var pauseMenu = uiNode.GetNode<PauseMenu>("PauseMenu");
        var feedbackUI = uiNode.GetNode<FeedbackUI>("FeedbackUI");
        _uiManager = uiNode.GetNode<UIManager>("UIManager");
        _topBarUI = uiNode.GetNode<TopBarUI>("TopBarUI");

        var targetLabel = uiNode.GetNode<Label>("TargetTracker/TargetLabel");
        var stepsLabel = uiNode.GetNode<Label>("StepsLabel");
        _topBarUI.Init(targetLabel, stepsLabel, _levelData.TargetCount);

        // FeedbackUI 的 ComboLabel 子节点
        var comboLabel = uiNode.GetNode<Label>("FeedbackUI/ComboLabel");
        feedbackUI.Init(comboLabel);

        var losePanel = uiNode.GetNode<LosePanel>("LosePanel");
        _uiManager.Init(winPanel, pauseMenu, feedbackUI, losePanel);

        // 设置面板按钮回调
        winPanel.OnRestartRequested = () => { _uiManager.HideWinPanel(); ResetLevel(); };
        winPanel.OnNextLevelRequested = () => { _uiManager.HideWinPanel(); NextLevel(); };
        losePanel.OnRestartRequested = () => { _uiManager.HideLosePanel(); ResetLevel(); };
        pauseMenu.OnResumeRequested = () => { _uiManager.HidePauseMenu(); Resume(); };
        pauseMenu.OnRestartRequested = () => { _uiManager.HidePauseMenu(); ResetLevel(); };

        // 9. 初始匹配检测 → 如有匹配则重新随机化
        ResolveInitialMatches();

        // 10. 进入空闲状态
        SetState(GameConstants.GameState.Idle);
        GD.Print("[GameManager] 初始化完成，进入 Idle 状态");

        // 11. 启用交换控制
        _swapController.Enable();
    }

    /// <summary>
    /// 初始匹配检测。如果棋盘上已有三消匹配，重新随机化可匹配行（排除行李箱所在行）。
    /// </summary>
    private void ResolveInitialMatches()
    {
        int maxRetries = 50;

        // 构建可随机化行集合（排除包含行李箱的行）
        var randomizableRows = new HashSet<int>();
        for (int row = 0; row < _boardManager.Rows; row++)
        {
            bool hasLuggage = false;
            for (int col = 0; col < _boardManager.Cols; col++)
            {
                var item = _boardManager.GetElement(row, col);
                if (item != null && item.ElementType == GameConstants.ElementType.Suitcase)
                {
                    hasLuggage = true;
                    break;
                }
            }
            if (!hasLuggage)
            {
                randomizableRows.Add(row);
            }
        }

        for (int i = 0; i < maxRetries; i++)
        {
            var matches = _matchDetector.DetectAllMatches();
            if (matches.Count == 0)
            {
                GD.Print("[GameManager] 初始棋盘无匹配，就绪");
                return;
            }

            GD.Print($"[GameManager] 初始匹配 {matches.Count} 个，重新随机化 (第 {i + 1} 次)");

            // 随机化所有可随机化行中的可匹配元素
            foreach (int row in randomizableRows)
            {
                for (int col = 0; col < _boardManager.Cols; col++)
                {
                    var item = _boardManager.GetElement(row, col);
                    if (item != null && GameConstants.IsMatchable(item.ElementType))
                    {
                        // 先移除旧元素，再使用防匹配方法生成新类型
                        _elementFactory.ReturnItemToPool(item);
                        _boardManager.SetElement(row, col, null);
                        var newType = _boardManager.GetRandomNormalTypeAvoidingMatch(row, col);
                        var newItem = _elementFactory.CreateItem(newType, row, col, _boardManager.ElementContainer);
                        _boardManager.SetElement(row, col, newItem);
                    }
                }
            }
        }
        GD.PrintErr("[GameManager] 初始匹配检测重试次数已达上限");
    }

    /// <summary>
    /// 交换结果回调。由 SwapController 在检测到有效交换时调用。
    /// 签名: Action&lt;GridPosition, GridPosition, bool&gt; (posA, posB, isPowerupCombo)
    /// </summary>
    private async Task OnSwapResult(GridPosition posA, GridPosition posB, bool isPowerupCombo)
    {
        if (_state != GameConstants.GameState.Idle) return;

        SetState(GameConstants.GameState.Processing);

        try
        {
            // 所有交换/触发都消耗 1 步
            _remainingSteps--;

            GD.Print($"[GameManager] 有效交换 ({posA.Row},{posA.Col}) <-> ({posB.Row},{posB.Col}), isPowerupCombo={isPowerupCombo}, 剩余步数: {_remainingSteps}");

            int chainCount = await _chainReaction.ProcessEliminationFlow(posA, posB);

            _boardView.RefreshBoard();

            // 更新 UI
            _topBarUI.UpdateCount(_targetTrigger.GetCollectedCount(), _remainingSteps);
            _uiManager.ShowFeedback(chainCount);

            // 检查胜利/失败
            OnEliminationComplete(chainCount);
        }
        catch (System.Exception ex)
        {
            GD.PrintErr($"[GameManager] 消除流程异常: {ex.Message}\n{ex.StackTrace}");
            _boardView.RefreshBoard();
            _topBarUI.UpdateCount(_targetTrigger.GetCollectedCount(), _remainingSteps);
            OnEliminationComplete(0);
        }
    }

    /// <summary>
    /// 消除流程完成回调。检查胜利/失败条件。
    /// </summary>
    private void OnEliminationComplete(int chainCount)
    {
        if (chainCount > 0)
        {
            GD.Print($"[GameManager] 消除完成，连锁次数: {chainCount}");
        }

        // 检查胜利条件
        if (_targetTrigger.GetCollectedCount() >= _levelData.TargetCount)
        {
            SetState(GameConstants.GameState.Win);
            _swapController.Disable();
            bool isLastLevel = _currentLevelId >= MaxLevel;
            _uiManager.ShowWinPanel(_levelData.MaxSteps - _remainingSteps, chainCount, isLastLevel);
            return;
        }

        // 检查失败条件
        if (_remainingSteps <= 0)
        {
            SetState(GameConstants.GameState.Lose);
            _swapController.Disable();
            _uiManager.ShowLosePanel();
            return;
        }

        SetState(GameConstants.GameState.Idle);
    }

    /// <summary>暂停游戏。</summary>
    public void Pause()
    {
        if (_state != GameConstants.GameState.Idle) return;
        SetState(GameConstants.GameState.Paused);
        _swapController.Disable();
        GD.Print("[GameManager] 游戏暂停");
    }

    /// <summary>恢复游戏。</summary>
    public void Resume()
    {
        if (_state != GameConstants.GameState.Paused) return;
        SetState(GameConstants.GameState.Idle);
        _swapController.Enable();
        GD.Print("[GameManager] 游戏恢复");
    }

    /// <summary>重置关卡。</summary>
    public void ResetLevel()
    {
        GD.Print("[GameManager] 重置关卡");
        SetState(GameConstants.GameState.Loading);

        _remainingSteps = _levelData.MaxSteps;
        _targetTrigger.ResetCollectedCount();
        _boardManager.Init(_levelData, _elementFactory);
        _boardView.RefreshBoard();
        _topBarUI.UpdateCount(0, _remainingSteps);

        ResolveInitialMatches();

        SetState(GameConstants.GameState.Idle);
        _swapController.Enable();
    }

    /// <summary>进入下一关。</summary>
    public void NextLevel()
    {
        _currentLevelId++;
        if (_currentLevelId > MaxLevel)
        {
            GD.Print("[GameManager] 没有更多关卡");
            ResetLevel();
            return;
        }

        GD.Print($"[GameManager] 进入下一关: {_currentLevelId}");
        SetState(GameConstants.GameState.Loading);

        _levelData = _levelConfig.LoadLevel(_currentLevelId);
        if (_levelData == null)
        {
            GD.PrintErr("[GameManager] 下一关加载失败");
            ResetLevel();
            return;
        }

        _remainingSteps = _levelData.MaxSteps;
        _targetTrigger.ResetCollectedCount();
        _targetTracker.SetTotal(_levelData.TargetCount);
        _boardManager.Init(_levelData, _elementFactory);
        _boardView.RefreshBoard();
        _topBarUI.SetTotalCount(_levelData.TargetCount);
        _topBarUI.UpdateCount(0, _remainingSteps);

        ResolveInitialMatches();

        SetState(GameConstants.GameState.Idle);
        _swapController.Enable();
    }

    private void SetState(GameConstants.GameState newState)
    {
        var oldState = _state;
        _state = newState;
        if (oldState != newState)
        {
            GD.Print($"[GameManager] 状态转换: {oldState} → {newState}");
        }
    }

}

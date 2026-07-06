using Godot;

/// <summary>
/// UI 面板管理器：控制 WinPanel、PauseMenu、FeedbackUI 的显示/隐藏。
/// </summary>
public partial class UIManager : Node
{
    private WinPanel _winPanel;
    private PauseMenu _pauseMenu;
    private FeedbackUI _feedbackUI;
    private LosePanel _losePanel;

    /// <summary>
    /// 初始化，注入依赖的 UI 组件。
    /// </summary>
    public void Init(WinPanel winPanel, PauseMenu pauseMenu, FeedbackUI feedbackUI, LosePanel losePanel)
    {
        _winPanel = winPanel;
        _pauseMenu = pauseMenu;
        _feedbackUI = feedbackUI;
        _losePanel = losePanel;
        GD.Print("[UIManager] 初始化完成");
    }

    /// <summary>
    /// 显示胜利面板。
    /// </summary>
    public void ShowWinPanel(int totalSteps, int chainCount, bool isGameComplete = false)
    {
        if (_winPanel == null) return;
        _winPanel.Show(totalSteps, chainCount, isGameComplete);
        GD.Print($"[UIManager] 显示胜利面板 ({(isGameComplete ? "通关" : "关卡完成")})");
    }

    /// <summary>
    /// 隐藏胜利面板。
    /// </summary>
    public void HideWinPanel()
    {
        if (_winPanel == null) return;
        _winPanel.Hide();
        GD.Print("[UIManager] 隐藏胜利面板");
    }

    /// <summary>
    /// 显示暂停菜单。
    /// </summary>
    public void ShowPauseMenu()
    {
        if (_pauseMenu == null) return;
        _pauseMenu.Show();
        GD.Print("[UIManager] 显示暂停菜单");
    }

    /// <summary>
    /// 隐藏暂停菜单。
    /// </summary>
    public void HidePauseMenu()
    {
        if (_pauseMenu == null) return;
        _pauseMenu.Hide();
        GD.Print("[UIManager] 隐藏暂停菜单");
    }

    /// <summary>
    /// 显示反馈效果。chainCount >= 2 时显示 Combo 浮动文字。
    /// </summary>
    public void ShowFeedback(int chainCount)
    {
        if (_feedbackUI == null) return;
        if (chainCount >= 2)
        {
            _feedbackUI.ShowCombo(chainCount);
        }
    }

    /// <summary>
    /// 显示失败面板。
    /// </summary>
    public void ShowLosePanel()
    {
        if (_losePanel == null) return;
        _losePanel.ShowPanel();
        GD.Print("[UIManager] 显示失败面板");
    }

    /// <summary>
    /// 隐藏失败面板。
    /// </summary>
    public void HideLosePanel()
    {
        if (_losePanel == null) return;
        _losePanel.Hide();
        GD.Print("[UIManager] 隐藏失败面板");
    }
}

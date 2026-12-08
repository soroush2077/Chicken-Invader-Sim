using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Button = UnityEngine.UI.Button;
using Image = UnityEngine.UI.Image;
using Slider = UnityEngine.UI.Slider;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-50)]
    public sealed class GameplayUI : MonoBehaviour
    {
        [Header("HUD")]
        [SerializeField] private TMP_Text statsText;
        [SerializeField] private TMP_Text foodText;
        [SerializeField] private Slider foodBar;
        [SerializeField] private Slider bossBar;
        [SerializeField] private Image[] lifeHearts = System.Array.Empty<Image>();
        [SerializeField] private Sprite fullHeart;
        [SerializeField] private Sprite emptyHeart;
        [SerializeField] private TMP_Text missileCount;

        [Header("Pause")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseMenuButton;

        [Header("Game Over")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private TMP_Text gameOverScore;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button gameOverMenuButton;

        [Header("Level Results")]
        [SerializeField] private GameObject levelClearedPanel;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private TMP_Text victoryScore;
        [SerializeField] private Button victoryMenuButton;

        private GameManager manager;
        private RoundManager rounds;
        private Health bossHealth;
        private bool connected;
        private Button[] buttons;

        private void OnEnable()
        {
            manager = GameManager.Instance;
            rounds = FindAnyObjectByType<RoundManager>();
            if (manager == null || rounds == null || rounds.gameObject.scene != gameObject.scene ||
                statsText == null || foodText == null || foodBar == null || bossBar == null ||
                pausePanel == null || resumeButton == null || pauseMenuButton == null ||
                gameOverPanel == null || gameOverScore == null || retryButton == null || gameOverMenuButton == null ||
                levelClearedPanel == null || victoryPanel == null || victoryScore == null || victoryMenuButton == null)
            {
                Debug.LogError("Gameplay UI needs GameManager, a RoundManager in this scene, and all UI references.", this);
                enabled = false;
                return;
            }

            connected = true;
            manager.State.Changed += RefreshHud;
            manager.FlowChanged += ShowFlow;
            rounds.ActiveBossChanged += BindBoss;
            buttons = new[] { resumeButton, pauseMenuButton, retryButton, gameOverMenuButton, victoryMenuButton };
            foreach (var button in buttons) button.onClick.AddListener(PlayButtonSound);
            resumeButton.onClick.AddListener(manager.Resume);
            pauseMenuButton.onClick.AddListener(manager.ReturnToMenu);
            retryButton.onClick.AddListener(Retry);
            gameOverMenuButton.onClick.AddListener(manager.ReturnToMenu);
            victoryMenuButton.onClick.AddListener(manager.ReturnToMenu);
            BindBoss(rounds.ActiveBoss);
            RefreshHud();
            ShowFlow(manager.Flow);
        }

        private void OnDisable()
        {
            if (!connected) return;
            connected = false;
            if (manager != null)
            {
                manager.State.Changed -= RefreshHud;
                manager.FlowChanged -= ShowFlow;
                resumeButton.onClick.RemoveListener(manager.Resume);
                pauseMenuButton.onClick.RemoveListener(manager.ReturnToMenu);
                gameOverMenuButton.onClick.RemoveListener(manager.ReturnToMenu);
                victoryMenuButton.onClick.RemoveListener(manager.ReturnToMenu);
            }
            retryButton.onClick.RemoveListener(Retry);
            foreach (var button in buttons) button.onClick.RemoveListener(PlayButtonSound);
            if (rounds != null) rounds.ActiveBossChanged -= BindBoss;
            if (bossHealth != null) bossHealth.Damaged -= RefreshBossBar;
            bossHealth = null;
        }

        private void Retry() => manager.RetryLevel();
        private static void PlayButtonSound() => GameAudio.Play(AudioCue.MenuButton);

        private void RefreshHud()
        {
            if (rounds.Level == null) return;
            RunState state = manager.State;
            var level = rounds.Level;
            bool isCurrentLevel = manager.CurrentLevel == level;
            int round = isCurrentLevel ? state.RoundIndex + 1 : 1;
            statsText.text = $"<color=#A9C0D6><size=18>LEVEL {level.LevelNumber}  /  ROUND {round} OF {level.Rounds.Length}</size></color>\n" +
                $"<b>Score {state.Score:N0}</b>\n<color=#F6D17B><size=18>Best {manager.HighScore:N0}</size></color>";
            for (int i = 0; i < lifeHearts.Length; i++)
            {
                if (lifeHearts[i] != null)
                    lifeHearts[i].sprite = i < state.Lives ? fullHeart : emptyHeart;
            }
            if (missileCount != null) missileCount.text = $"×{state.Bombs}";
            foodText.text = $"Food   {state.FoodProgress} / {manager.FoodForBomb}";
            foodBar.maxValue = manager.FoodForBomb;
            foodBar.SetValueWithoutNotify(state.FoodProgress);
        }

        private void ShowFlow(GameFlow flow)
        {
            if (flow == GameFlow.GameOver) gameOverScore.text = ResultScoreText();
            if (flow == GameFlow.Victory) victoryScore.text = ResultScoreText();
            pausePanel.SetActive(flow == GameFlow.Paused);
            gameOverPanel.SetActive(flow == GameFlow.GameOver);
            levelClearedPanel.SetActive(flow == GameFlow.LevelCleared);
            victoryPanel.SetActive(flow == GameFlow.Victory);
            Button focus = flow switch
            {
                GameFlow.Paused => resumeButton,
                GameFlow.GameOver => retryButton,
                GameFlow.Victory => victoryMenuButton,
                _ => null
            };
            EventSystem.current?.SetSelectedGameObject(focus != null ? focus.gameObject : null);
        }

        private string ResultScoreText() =>
            $"Run score {manager.State.Score:N0}   <color=#F6D17B>Best {manager.HighScore:N0}</color>";

        private void BindBoss(BossController boss)
        {
            if (bossHealth != null) bossHealth.Damaged -= RefreshBossBar;
            bossHealth = boss != null ? boss.Health : null;
            if (bossHealth != null) bossHealth.Damaged += RefreshBossBar;
            RefreshBossBar();
        }

        private void RefreshBossBar()
        {
            bossBar.gameObject.SetActive(bossHealth != null);
            if (bossHealth == null) return;
            bossBar.maxValue = bossHealth.MaxHealth;
            bossBar.SetValueWithoutNotify(bossHealth.CurrentHealth);
        }
    }
}

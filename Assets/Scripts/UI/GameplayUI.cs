using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using Button = UnityEngine.UI.Button;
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

        [Header("Pause")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button pauseMenuButton;

        [Header("Game Over")]
        [SerializeField] private GameObject gameOverPanel;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button gameOverMenuButton;

        [Header("Level Results")]
        [SerializeField] private GameObject levelClearedPanel;
        [SerializeField] private GameObject victoryPanel;
        [SerializeField] private Button victoryMenuButton;

        private GameManager manager;
        private RoundManager rounds;
        private Health bossHealth;
        private bool connected;

        private void OnEnable()
        {
            manager = GameManager.Instance;
            rounds = FindAnyObjectByType<RoundManager>();
            if (manager == null || rounds == null || rounds.gameObject.scene != gameObject.scene ||
                statsText == null || foodText == null || foodBar == null || bossBar == null ||
                pausePanel == null || resumeButton == null || pauseMenuButton == null ||
                gameOverPanel == null || retryButton == null || gameOverMenuButton == null ||
                levelClearedPanel == null || victoryPanel == null || victoryMenuButton == null)
            {
                Debug.LogError("Gameplay UI needs GameManager, a RoundManager in this scene, and all UI references.", this);
                enabled = false;
                return;
            }

            connected = true;
            manager.State.Changed += RefreshHud;
            manager.FlowChanged += ShowFlow;
            rounds.ActiveBossChanged += BindBoss;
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
            if (rounds != null) rounds.ActiveBossChanged -= BindBoss;
            if (bossHealth != null) bossHealth.Damaged -= RefreshBossBar;
            bossHealth = null;
        }

        private void Update()
        {
            if (Keyboard.current?.escapeKey.wasPressedThisFrame != true &&
                Gamepad.current?.startButton.wasPressedThisFrame != true) return;
            if (manager.Flow == GameFlow.Paused) manager.Resume();
            else manager.Pause();
        }

        private void Retry() => manager.RetryLevel();

        private void RefreshHud()
        {
            if (rounds.Level == null) return;
            RunState state = manager.State;
            var level = rounds.Level;
            bool isCurrentLevel = manager.CurrentLevel == level;
            int round = isCurrentLevel ? state.RoundIndex + 1 : 1;
            statsText.text = $"Level {level.LevelNumber}   Round {round}/{level.Rounds.Length}\n" +
                $"Lives {state.Lives}   Score {state.Score:N0}   Bombs {state.Bombs}";
            foodText.text = $"Food {state.FoodProgress}/{manager.FoodForBomb}";
            foodBar.maxValue = manager.FoodForBomb;
            foodBar.SetValueWithoutNotify(state.FoodProgress);
        }

        private void ShowFlow(GameFlow flow)
        {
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

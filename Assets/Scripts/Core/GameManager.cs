using System;
using System.IO;
using System.Runtime.Serialization;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ChickenInvader
{
    public enum GameFlow { MainMenu, Playing, Paused, LevelCleared, GameOver, Victory, Loading }

    [DefaultExecutionOrder(-100)]
    public sealed class GameManager : MonoBehaviour
    {
        private const string MainMenuScene = "MainMenu";
        private const string HighScoreKey = "HighScore";
        private const string CompletedRunsKey = "CompletedRunCount";
        private const string RunScorePrefix = "RunScore.";
        [SerializeField] private LevelDataSO[] levels = Array.Empty<LevelDataSO>();
        [SerializeField] private InputActionAsset inputActions;
        [SerializeField, Min(1)] private int foodForBomb = 100;
        [SerializeField] private RunState state = new RunState();
        private SaveSystem saves;
        private SaveData retryCheckpoint;
        private InputActionMap playerMap;
        private InputActionMap pauseMap;
        private InputAction pauseAction;
        private int completedRuns;
        private bool highScorePending;

        public static GameManager Instance { get; private set; }
        public RunState State => state;
        public int LevelCount => levels.Length;
        public int FoodForBomb => Mathf.Max(1, foodForBomb);
        public int HighScore { get; private set; }
        public int LastRunScore { get; private set; }
        public LevelDataSO CurrentLevel => GetLevel(state.LevelIndex);
        public event Action Defeated;
        public event Action RunStarted;
        public event Action<GameFlow> FlowChanged;
        public GameFlow Flow { get; private set; }
        public bool IsLoading => Flow == GameFlow.Loading;
        public bool AllowsGameplay => Flow == GameFlow.Playing && !state.IsGameOver;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            // Domain reload is disabled in this project's Play Mode settings.
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            state = new RunState();
            string saveDirectory = Application.persistentDataPath;
#if UNITY_EDITOR
            saveDirectory = Path.Combine(saveDirectory, "EditorSaves");
#endif
            saves = new SaveSystem(saveDirectory);
            HighScore = Mathf.Max(0, PlayerPrefs.GetInt(HighScoreKey, 0));
            completedRuns = Mathf.Max(0, PlayerPrefs.GetInt(CompletedRunsKey, 0));
            LastRunScore = completedRuns > 0 ? PlayerPrefs.GetInt(RunScorePrefix + completedRuns, -1) : -1;
            if (TryReadCheckpoint(out var checkpoint, out _)) TrackHighScore(checkpoint.score);
            state.Changed += OnRunStateChanged;
            playerMap = inputActions?.FindActionMap("Player");
            pauseMap = inputActions?.FindActionMap("Game Menu");
            pauseAction = pauseMap?.FindAction("Pause");
            if (pauseAction != null) pauseAction.performed += OnPausePerformed;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            Debug.Log($"Checkpoint path: {saves.SavePath}", this);
#endif
            SetFlow(FlowForScene(gameObject.scene.name));
            transform.SetParent(null);
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (Instance != this) return;
            state.Changed -= OnRunStateChanged;
            if (pauseAction != null) pauseAction.performed -= OnPausePerformed;
            pauseMap?.Disable();
            playerMap?.Disable();
            SaveHighScore();
            Instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (!IsLoading) return;
            SetFlow(FlowForScene(scene.name));
        }

        private static GameFlow FlowForScene(string sceneName) =>
            sceneName == MainMenuScene ? GameFlow.MainMenu : GameFlow.Playing;

        private void SetFlow(GameFlow next)
        {
            bool changed = Flow != next;
            Flow = next;
            Time.timeScale = RunsSimulation(next) ? 1f : 0f;
            if (next == GameFlow.Playing) playerMap?.Enable();
            else playerMap?.Disable();
            if (next == GameFlow.Playing || next == GameFlow.Paused) pauseMap?.Enable();
            else pauseMap?.Disable();
            if (changed) FlowChanged?.Invoke(next);
        }

        private void OnPausePerformed(InputAction.CallbackContext _)
        {
            if (Flow == GameFlow.Paused) Resume();
            else Pause();
        }

        internal static bool RunsSimulation(GameFlow flow) =>
            flow == GameFlow.MainMenu || flow == GameFlow.Playing;

        public void Pause()
        {
            if (AllowsGameplay) SetFlow(GameFlow.Paused);
        }

        public void Resume()
        {
            if (Flow == GameFlow.Paused) SetFlow(GameFlow.Playing);
        }

        public void ReturnToMenu()
        {
            if (Flow != GameFlow.Paused && Flow != GameFlow.GameOver &&
                Flow != GameFlow.Victory && Flow != GameFlow.LevelCleared) return;
            if (!Application.CanStreamedLevelBeLoaded(MainMenuScene))
                throw new InvalidOperationException("Enable MainMenu in the Build Profiles Scene List.");
            SaveHighScore();
            LoadScene(MainMenuScene);
        }

        internal void ShowLevelResult(bool isVictory)
        {
            if (!AllowsGameplay) return;
            if (isVictory) RecordRunResult();
            SetFlow(isVictory ? GameFlow.Victory : GameFlow.LevelCleared);
        }

        internal void LoadLevel(int index)
        {
            var checkpoint = state.CaptureCheckpoint();
            checkpoint.levelIndex = index;
            checkpoint.roundIndex = 0;
            LoadCheckpoint(checkpoint, writeSave: false);
        }

        private string GetLoadableSceneName(int index, int round)
        {
            ValidateProgress(index, round);
            string sceneName = GetLevel(index).SceneName;
            if (string.IsNullOrWhiteSpace(sceneName) || !Application.CanStreamedLevelBeLoaded(sceneName))
                throw new InvalidOperationException($"Scene '{sceneName}' is not available. Check LevelData's Scene Name and the enabled Build Profiles Scene List.");
            return sceneName;
        }

        private void LoadCheckpoint(SaveData checkpoint, bool writeSave)
        {
            string sceneName = GetLoadableSceneName(checkpoint.levelIndex, checkpoint.roundIndex);
            LoadScene(sceneName, checkpoint);
            retryCheckpoint = null;
            if (writeSave) WriteCheckpoint(checkpoint);
        }

        private void LoadScene(string sceneName, SaveData checkpoint = null)
        {
            if (IsLoading) throw new InvalidOperationException("A scene load is already in progress.");
            SaveData previous = checkpoint != null ? state.CaptureCheckpoint() : null;
            GameFlow previousFlow = Flow;
            try
            {
                SetFlow(GameFlow.Loading);
                if (checkpoint != null) state.RestoreCheckpoint(checkpoint);
                SceneManager.LoadScene(sceneName, LoadSceneMode.Single);
            }
            catch
            {
                if (previous != null) state.RestoreCheckpoint(previous);
                SetFlow(previousFlow);
                throw;
            }
        }

        public static int NextLevelIndex(int current, int count)
        {
            if (count < 1 || current < 0 || current >= count)
                throw new ArgumentOutOfRangeException(nameof(current));
            return current + 1 < count ? current + 1 : -1;
        }

        public LevelDataSO GetLevel(int index)
        {
            if (index < 0 || index >= levels.Length)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (levels[index] == null)
                throw new InvalidOperationException($"Level catalog entry {index} is unassigned.");
            return levels[index];
        }

#if UNITY_EDITOR
        [ContextMenu("Start New Run (Play Mode)")]
        private void TestStartNewRun()
        {
            if (Application.isPlaying && Instance == this && !IsLoading) StartNewRun();
        }

        [ContextMenu("Continue Run (Play Mode)")]
        private void TestContinueRun()
        {
            if (Application.isPlaying && Instance == this) ContinueRun();
        }

        [ContextMenu("Retry Level (Play Mode)")]
        private void TestRetryLevel()
        {
            if (Application.isPlaying && Instance == this && !RetryLevel())
                Debug.LogWarning("Retry is available after defeat.", this);
        }
#endif
        public void StartNewRun()
        {
            if (IsLoading) throw new InvalidOperationException("Wait for the scene load before starting a new run.");
            string firstScene = GetLoadableSceneName(0, 0);
            if (SceneManager.GetActiveScene().name != firstScene)
            {
                LoadCheckpoint(new RunState().CaptureCheckpoint(), writeSave: true);
                return;
            }
            state.Reset();
            retryCheckpoint = null;
            WriteCheckpoint(state.CaptureCheckpoint());
            SetFlow(GameFlow.Playing);
            RunStarted?.Invoke();
        }

        public bool CanContinue() => !IsLoading && TryReadCheckpoint(out _, out _);

        public bool ContinueRun()
        {
            if (TryContinueRun(out string error)) return true;
            Debug.LogWarning(error ?? "No saved checkpoint is available.", this);
            return false;
        }

        private bool TryContinueRun(out string error)
        {
            if (IsLoading)
            {
                error = "Wait for the scene load before continuing.";
                return false;
            }
            if (!TryReadCheckpoint(out var checkpoint, out error)) return false;
            LoadCheckpoint(checkpoint, writeSave: false);
            return true;
        }

        private bool TryReadCheckpoint(out SaveData checkpoint, out string error)
        {
            if (!saves.TryRead(out checkpoint, out error)) return false;
            if (!checkpoint.HasValidValues(FoodForBomb))
            {
                error = "Checkpoint has an unsupported version or invalid values.";
                return false;
            }
            try
            {
                GetLoadableSceneName(checkpoint.levelIndex, checkpoint.roundIndex);
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException)
            {
                error = $"Checkpoint cannot load: {ex.Message}";
                return false;
            }
        }

        public bool RetryLevel()
        {
            if (IsLoading || !state.IsGameOver || retryCheckpoint == null) return false;
            LoadCheckpoint(retryCheckpoint, writeSave: true);
            return true;
        }

        public void SetProgress(int levelIndex, int roundIndex)
        {
            ValidateProgress(levelIndex, roundIndex);
            state.SetProgress(levelIndex, roundIndex);
        }

        internal void BeginRound(int levelIndex, int roundIndex)
        {
            SetProgress(levelIndex, roundIndex);
            WriteCheckpoint(state.CaptureCheckpoint());
        }

        internal void SaveAfterLevel(int nextLevel)
        {
            if (nextLevel >= 0)
            {
                GetLoadableSceneName(nextLevel, 0);
                var checkpoint = state.CaptureCheckpoint();
                checkpoint.levelIndex = nextLevel;
                checkpoint.roundIndex = 0;
                WriteCheckpoint(checkpoint);
                return;
            }
            try { saves.Clear(); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Debug.LogError($"Could not clear the completed checkpoint: {ex.Message}", this);
            }
        }

        private void WriteCheckpoint(SaveData checkpoint)
        {
            SaveHighScore();
            try { saves.Write(checkpoint); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SerializationException)
            {
                Debug.LogError($"Could not save the checkpoint: {ex.Message}", this);
            }
        }

        public void AddScore(int amount) => state.AddScore(amount);

        private void OnRunStateChanged() => TrackHighScore(state.Score);

        private void TrackHighScore(int score)
        {
            if (score <= HighScore) return;
            HighScore = score;
            PlayerPrefs.SetInt(HighScoreKey, score);
            highScorePending = true;
        }

        private void SaveHighScore()
        {
            if (!highScorePending) return;
            PlayerPrefs.Save();
            highScorePending = false;
        }

        private void RecordRunResult()
        {
            LastRunScore = state.Score;
            completedRuns++;
            PlayerPrefs.SetInt(RunScorePrefix + completedRuns, LastRunScore);
            PlayerPrefs.SetInt(CompletedRunsKey, completedRuns);
            PlayerPrefs.Save();
            highScorePending = false;
        }

        public bool UpgradeWeapon() => state.UpgradeWeapon();
        public bool SpendBomb() => state.SpendBomb();
        internal void CollectFood(int points, int progress) => state.CollectFood(points, progress, FoodForBomb);

        public bool TakePlayerHit()
        {
            if (!AllowsGameplay || !state.TakePlayerHit()) return false;
            if (state.IsGameOver)
            {
                RecordRunResult();
                retryCheckpoint = state.CaptureCheckpoint();
                retryCheckpoint.roundIndex = 0;
                retryCheckpoint.lives = 3;
                WriteCheckpoint(retryCheckpoint);
                SetFlow(GameFlow.GameOver);
                Defeated?.Invoke();
                Debug.Log("Run defeated. Retry starts round 1 of this level.", this);
            }
            return true;
        }

#if UNITY_EDITOR
        [ContextMenu("Check Damage Rules")]
        private void CheckDamageRules() => RunState.CheckDamageRules();

        [ContextMenu("Check Weapon Rules")]
        private void CheckWeaponRules() => RunState.CheckWeaponRules();

        [ContextMenu("Check Scene Progress Rules")]
        private void CheckSceneProgressRules()
        {
            Debug.Assert(NextLevelIndex(0, 3) == 1 && NextLevelIndex(1, 3) == 2 && NextLevelIndex(2, 3) == -1);
            RunState.CheckScenePersistence();
        }
#endif

        private void ValidateProgress(int levelIndex, int roundIndex)
        {
            LevelDataSO level = GetLevel(levelIndex);
            if (level.Rounds == null || roundIndex < 0 || roundIndex >= level.Rounds.Length)
                throw new ArgumentOutOfRangeException(nameof(roundIndex));
            if (level.Rounds[roundIndex] == null || level.Rounds[roundIndex].Wave == null)
                throw new InvalidOperationException($"Round {roundIndex} in {level.name} has no wave.");
        }
    }
}

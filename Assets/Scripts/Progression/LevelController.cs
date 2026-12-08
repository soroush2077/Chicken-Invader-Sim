using System;
using System.Collections;
using UnityEngine;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(RoundManager))]
    public sealed class LevelController : MonoBehaviour
    {
        [SerializeField, Min(0f)] private float transitionDelay = 1.5f;
        private RoundManager rounds;
        private GameManager manager;
        private Coroutine transition;
        private bool completing;

        private void Awake() => rounds = GetComponent<RoundManager>();

        private void OnEnable()
        {
            manager = GameManager.Instance;
            if (manager == null)
            {
                Debug.LogError("LevelController needs an active GameManager in this scene.", this);
                enabled = false;
                return;
            }
            rounds.BossDefeated += OnBossDefeated;
            manager.RunStarted += ResetCompletion;
        }

        private void OnDisable()
        {
            rounds.BossDefeated -= OnBossDefeated;
            if (manager != null) manager.RunStarted -= ResetCompletion;
            ResetCompletion();
        }

        private void OnBossDefeated(LevelDataSO level)
        {
            if (!Application.isPlaying || manager == null || completing || !manager.AllowsGameplay) return;
            if (rounds.Phase != RoundPhase.Cleared || manager.CurrentLevel != level) return;
            completing = true;
            int next = GameManager.NextLevelIndex(manager.State.LevelIndex, manager.LevelCount);
            try { manager.SaveAfterLevel(next); }
            catch (Exception exception) { Debug.LogException(exception, this); }
            transition = StartCoroutine(FinishLevel(next));
        }

        private IEnumerator FinishLevel(int next)
        {
            yield return rounds.WaitForPickupWindow(0.65f);
            if (!manager.AllowsGameplay)
            {
                transition = null;
                yield break;
            }
            // Refresh the next-level checkpoint with the rewards collected during the grace period.
            if (next >= 0)
            {
                try { manager.SaveAfterLevel(next); }
                catch (Exception exception) { Debug.LogException(exception, this); }
            }
            rounds.ClearTransientObjects();
            manager.ShowLevelResult(next < 0);
            if (next < 0)
            {
                transition = null;
                yield break;
            }
            yield return new WaitForSecondsRealtime(transitionDelay);
            while (GameAudio.IsLevelWinPlaying) yield return null;
            transition = null;
            try
            {
                manager.LoadLevel(next);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
                manager.ReturnToMenu();
            }
        }

        private void ResetCompletion()
        {
            if (transition != null) StopCoroutine(transition);
            transition = null;
            completing = false;
        }
    }
}

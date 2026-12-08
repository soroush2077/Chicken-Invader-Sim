using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using Button = UnityEngine.UI.Button;
using Slider = UnityEngine.UI.Slider;

namespace ChickenInvader
{
    [DisallowMultipleComponent]
    public sealed class MainMenuUI : MonoBehaviour
    {
        [SerializeField] private Button newGameButton;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button quitButton;
        [SerializeField] private Slider musicVolume;
        [SerializeField] private Slider effectsVolume;
        [SerializeField] private TMP_Text scoreSummary;
        private GameManager manager;
        private bool volumeChanged;

        private void OnEnable()
        {
            manager = GameManager.Instance;
            if (manager == null || newGameButton == null || continueButton == null || quitButton == null)
            {
                Debug.LogError("Main Menu UI needs GameManager and all three button references.", this);
                enabled = false;
                return;
            }
            newGameButton.onClick.AddListener(NewGame);
            continueButton.onClick.AddListener(ContinueGame);
            quitButton.onClick.AddListener(Quit);
            if (musicVolume != null)
            {
                musicVolume.SetValueWithoutNotify(VolumePreferences.Music);
                musicVolume.onValueChanged.AddListener(SetMusic);
            }
            if (effectsVolume != null)
            {
                effectsVolume.SetValueWithoutNotify(VolumePreferences.Effects);
                effectsVolume.onValueChanged.AddListener(SetEffects);
            }
            manager.FlowChanged += Refresh;
            Refresh(manager.Flow);
        }

        private void Start()
        {
            if (manager.Flow == GameFlow.MainMenu)
                EventSystem.current?.SetSelectedGameObject(
                    continueButton.interactable ? continueButton.gameObject : newGameButton.gameObject);
        }

        private void OnDisable()
        {
            if (manager != null) manager.FlowChanged -= Refresh;
            if (newGameButton != null) newGameButton.onClick.RemoveListener(NewGame);
            if (continueButton != null) continueButton.onClick.RemoveListener(ContinueGame);
            if (quitButton != null) quitButton.onClick.RemoveListener(Quit);
            if (musicVolume != null) musicVolume.onValueChanged.RemoveListener(SetMusic);
            if (effectsVolume != null) effectsVolume.onValueChanged.RemoveListener(SetEffects);
            if (volumeChanged)
            {
                PlayerPrefs.Save();
                volumeChanged = false;
            }
        }

        private void Refresh(GameFlow flow)
        {
            bool ready = flow == GameFlow.MainMenu;
            if (scoreSummary != null && ready)
            {
                string best = $"<color=#F6D17B>Best score {manager.HighScore:N0}</color>";
                scoreSummary.text = manager.LastRunScore >= 0 ? $"{best}   ·   Last run {manager.LastRunScore:N0}" : best;
            }
            newGameButton.interactable = ready;
            quitButton.interactable = ready;
            continueButton.interactable = ready && manager.CanContinue();
            if (musicVolume != null) musicVolume.interactable = ready;
            if (effectsVolume != null) effectsVolume.interactable = ready;
        }

        private void NewGame()
        {
            if (manager.Flow != GameFlow.MainMenu) return;
            GameAudio.Play(AudioCue.MenuButton);
            manager.StartNewRun();
        }

        private void ContinueGame()
        {
            if (manager.Flow == GameFlow.MainMenu)
            {
                GameAudio.Play(AudioCue.MenuButton);
                if (manager.ContinueRun()) return;
                continueButton.interactable = false;
                EventSystem.current?.SetSelectedGameObject(newGameButton.gameObject);
            }
        }

        private void Quit() => Application.Quit();

        private void SetMusic(float value)
        {
            VolumePreferences.Music = value;
            GameAudio.RefreshVolumes();
            volumeChanged = true;
        }

        private void SetEffects(float value)
        {
            VolumePreferences.Effects = value;
            GameAudio.RefreshVolumes();
            volumeChanged = true;
        }
    }

    internal static class VolumePreferences
    {
        private const string MusicKey = "MusicVolume";
        private const string EffectsKey = "EffectsVolume";
        internal static float Music
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(MusicKey, 1f));
            set => PlayerPrefs.SetFloat(MusicKey, Mathf.Clamp01(value));
        }
        internal static float Effects
        {
            get => Mathf.Clamp01(PlayerPrefs.GetFloat(EffectsKey, 1f));
            set => PlayerPrefs.SetFloat(EffectsKey, Mathf.Clamp01(value));
        }
    }
}

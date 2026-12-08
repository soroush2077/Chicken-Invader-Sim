using UnityEngine;
using UnityEngine.Audio;

namespace ChickenInvader
{
    internal enum AudioCue
    {
        LaserSmall, LaserMedium, LaserLarge, LayEgg, EggCrack, ChickenDeath, MeteorExplosion,
        Drumstick, LaserUpgrade, NewNuke, PlayerHit, NukeExplosion, MenuButton, GameOver, BossDeath
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(GameManager))]
    [DefaultExecutionOrder(-75)]
    public sealed class GameAudio : MonoBehaviour
    {
        private enum Channel { Laser, Egg, Death, Pickup, PlayerHit, Nuke, Interface }
        private const float MusicGain = 0.34f;
        private const float EffectsGain = 1.5f;

        [SerializeField] private AudioMixerGroup musicGroup;
        [SerializeField] private AudioMixerGroup effectsGroup;
        [SerializeField] private AudioMixerGroup engineGroup;
        [SerializeField] private AudioClip menuMusic;
        [SerializeField] private AudioClip engineLoop;
        [SerializeField] private AudioClip laserSmall;
        [SerializeField] private AudioClip laserMedium;
        [SerializeField] private AudioClip laserLarge;
        [SerializeField] private AudioClip layEgg;
        [SerializeField] private AudioClip eggCrack;
        [SerializeField] private AudioClip chickenDeath;
        [SerializeField] private AudioClip meteorExplosion;
        [SerializeField] private AudioClip drumstick;
        [SerializeField] private AudioClip laserUpgrade;
        [SerializeField] private AudioClip newNuke;
        [SerializeField] private AudioClip playerHit;
        [SerializeField] private AudioClip nukeExplosion;
        [SerializeField] private AudioClip menuButton;
        [SerializeField] private AudioClip gameOver;
        [SerializeField] private AudioClip levelWin;

        private static GameAudio active;
        private readonly AudioSource[] channels = new AudioSource[(int)Channel.Interface + 1];
        private readonly double[] readyAt = new double[(int)Channel.Interface + 1];
        private GameManager manager;
        private AudioSource music;
        private AudioSource engine;
        private bool loopsPaused;
        private double quietEnemiesUntil;
        private int nukeFrame = -1;
        private bool playedDeathForNuke;

        internal static bool IsLevelWinPlaying
        {
            get
            {
                if (active == null || active.levelWin == null) return false;
                var source = active.channels[(int)Channel.Interface];
                return source.clip == active.levelWin && source.isPlaying;
            }
        }

        private void Start()
        {
            manager = GetComponent<GameManager>();
            if (manager != GameManager.Instance) return;
            if (musicGroup == null || effectsGroup == null || engineGroup == null)
            {
                Debug.LogError("Game Audio needs the Music, SFX and Engine mixer groups.", this);
                return;
            }

            music = AddSource(musicGroup, true, MusicGain);
            engine = AddSource(engineGroup, true, 0.045f);
            engine.clip = engineLoop;
            for (int i = 0; i < channels.Length; i++) channels[i] = AddSource(effectsGroup, false, 1f);
            ApplyVolumes();
            Connect();
        }

        private void OnEnable()
        {
            if (music != null) Connect();
        }

        private void Connect()
        {
            active = this;
            manager.FlowChanged += OnFlowChanged;
            OnFlowChanged(manager.Flow);
        }

        private void OnDisable()
        {
            if (active != this) return;
            active = null;
            manager.FlowChanged -= OnFlowChanged;
            StopLoops();
            StopGameplaySounds();
            channels[(int)Channel.Interface].Stop();
        }

        private AudioSource AddSource(AudioMixerGroup group, bool loop, float gain)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.outputAudioMixerGroup = group;
            source.spatialBlend = 0f;
            source.loop = loop;
            source.volume = gain;
            return source;
        }

        internal static void RefreshVolumes()
        {
            if (active != null) active.ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            var mixer = musicGroup.audioMixer;
            mixer.SetFloat("MusicVol", ToDecibels(VolumePreferences.Music));
            mixer.SetFloat("SFXVol", ToDecibels(VolumePreferences.Effects * EffectsGain));
        }

        private static float ToDecibels(float gain) => 20f * Mathf.Log10(Mathf.Max(gain, 0.0001f));

        private void OnFlowChanged(GameFlow flow)
        {
            switch (flow)
            {
                case GameFlow.MainMenu:
                    ResumeLoop(music, menuMusic);
                    engine.Stop();
                    loopsPaused = false;
                    break;
                case GameFlow.Playing:
                    var rounds = FindAnyObjectByType<RoundManager>();
                    ResumeLoop(music, (rounds != null ? rounds.Level : manager.CurrentLevel)?.Music);
                    ResumeLoop(engine, engineLoop);
                    loopsPaused = false;
                    break;
                case GameFlow.Paused:
                    music.Pause();
                    engine.Pause();
                    loopsPaused = true;
                    StopGameplaySounds();
                    break;
                case GameFlow.Loading:
                    StopLoops();
                    StopGameplaySounds();
                    break;
                case GameFlow.GameOver:
                    StopLoops();
                    StopGameplaySounds();
                    PlayCue(AudioCue.GameOver);
                    break;
                case GameFlow.LevelCleared:
                case GameFlow.Victory:
                    StopLoops();
                    Emit(Channel.Interface, levelWin, 0.36f, interrupt: true);
                    break;
            }
        }

        private void ResumeLoop(AudioSource source, AudioClip clip)
        {
            if (source.clip != clip)
            {
                source.Stop();
                source.clip = clip;
                if (clip != null) source.Play();
            }
            else if (clip != null)
            {
                if (loopsPaused) source.UnPause();
                else if (!source.isPlaying) source.Play();
            }
        }

        private void StopLoops()
        {
            music.Stop();
            engine.Stop();
            loopsPaused = false;
        }

        private void StopGameplaySounds()
        {
            for (int i = 0; i < (int)Channel.Interface; i++)
            {
                channels[i].Stop();
                readyAt[i] = 0;
            }
            quietEnemiesUntil = 0;
            nukeFrame = -1;
        }

        internal static void Play(AudioCue cue)
        {
            if (active != null) active.PlayCue(cue);
        }

        private void PlayCue(AudioCue cue)
        {
            if (!manager.AllowsGameplay && cue != AudioCue.MenuButton && cue != AudioCue.GameOver) return;
            double now = AudioSettings.dspTime;
            switch (cue)
            {
                case AudioCue.LaserSmall: Emit(Channel.Laser, laserSmall, 0.15f); break;
                case AudioCue.LaserMedium: Emit(Channel.Laser, laserMedium, 0.112f); break;
                case AudioCue.LaserLarge: Emit(Channel.Laser, laserLarge, 0.1785f); break;
                case AudioCue.LayEgg: EmitEnemy(Channel.Egg, layEgg, 0.09f, 0.24f); break;
                case AudioCue.EggCrack: EmitEnemy(Channel.Egg, eggCrack, 0.13f, 0.15f); break;
                case AudioCue.ChickenDeath:
                case AudioCue.BossDeath:
                    if (Time.frameCount == nukeFrame)
                    {
                        if (playedDeathForNuke) break;
                        playedDeathForNuke = true;
                        Emit(Channel.Death, chickenDeath, 0.16f, 0.20f, interrupt: true);
                    }
                    else Emit(Channel.Death, chickenDeath, 0.16f, 0.20f, interrupt: cue == AudioCue.BossDeath);
                    break;
                case AudioCue.MeteorExplosion: EmitEnemy(Channel.Death, meteorExplosion, 0.285f, 0.20f); break;
                case AudioCue.Drumstick: Emit(Channel.Pickup, drumstick, 0.22f, 0.09f); break;
                case AudioCue.LaserUpgrade: Emit(Channel.Pickup, laserUpgrade, 0.28f, 0.24f, interrupt: true); break;
                case AudioCue.NewNuke: Emit(Channel.Pickup, newNuke, 0.33f, 0.35f, interrupt: true); break;
                case AudioCue.PlayerHit: Emit(Channel.PlayerHit, playerHit, 0.31f); break;
                case AudioCue.NukeExplosion:
                    // Its damage events follow on the same frame and would otherwise stack dozens of bursts.
                    quietEnemiesUntil = now + 0.35;
                    nukeFrame = Time.frameCount;
                    playedDeathForNuke = false;
                    channels[(int)Channel.Egg].Stop();
                    channels[(int)Channel.Death].Stop();
                    Emit(Channel.Nuke, nukeExplosion, 0.43f);
                    break;
                case AudioCue.MenuButton: Emit(Channel.Interface, menuButton, 0.24f); break;
                case AudioCue.GameOver: Emit(Channel.Interface, gameOver, 0.42f, interrupt: true); break;
            }
        }

        private void EmitEnemy(Channel channel, AudioClip clip, float gain, float spacing)
        {
            if (AudioSettings.dspTime >= quietEnemiesUntil) Emit(channel, clip, gain, spacing);
        }

        private void Emit(Channel channel, AudioClip clip, float gain, float spacing = 0f, bool interrupt = false)
        {
            if (clip == null) return;
            int index = (int)channel;
            double now = AudioSettings.dspTime;
            if (!interrupt && now < readyAt[index]) return;
            var source = channels[index];
            source.clip = clip;
            source.volume = gain;
            source.Play();
            readyAt[index] = now + spacing;
        }
    }
}

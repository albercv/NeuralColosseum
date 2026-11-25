using System;
using ArenaDecision.Storage;
using UnityEngine;

namespace ArenaDecision.Live
{
    public sealed class AudioView : MonoBehaviour
    {
        public const string ClipFolder = "Arena/Audio/";
        private const int VoiceCount = 12;
        private const float MusicGain = 0.45f;
        private readonly AudioClip[] _clips = new AudioClip[(int)AudioClipId.RoundStart + 1];
        private readonly AudioSource[] _voices = new AudioSource[VoiceCount];
        private readonly float[] _gains = new float[VoiceCount];
        private readonly AudioVoicePool _pool = new AudioVoicePool(VoiceCount);

        private AudioSource _menu, _match, _victory;
        private AudioClipId _music;
        private float _menuLevel, _matchLevel;
        private string _db;
        private bool _ready, _dirty;
        private float _saveAt;

        public AudioPreferences Preferences { get; private set; } = AudioPreferences.Defaults;

        public void Configure(string db, Camera camera, bool silent)
        {
            _db = db;
            try { using (var settings = new SqliteSettings(db)) Preferences = AudioPreferences.Load(settings); }
            catch (Exception e) { Debug.LogWarning("Arena: no se pudo leer el sonido guardado: " + e.Message); }
            if (silent || camera == null) return;

            foreach (AudioClipId id in Enum.GetValues(typeof(AudioClipId)))
            {
                if (id == AudioClipId.None) continue;
                _clips[(int)id] = Resources.Load<AudioClip>(ClipFolder + id);
                if (_clips[(int)id] == null) Debug.LogWarning("Arena: falta el audio " + id);
            }
            if (!camera.TryGetComponent<AudioListener>(out _)) camera.gameObject.AddComponent<AudioListener>();
            _menu = AddSource(AudioClipId.MenuMusic, true);
            _match = AddSource(AudioClipId.MatchMusic, true);
            _victory = AddSource(AudioClipId.Victory);
            for (int i = 0; i < _voices.Length; i++) _voices[i] = AddSource();
            _ready = true;
            ApplyPreferences();
        }

        private AudioSource AddSource(AudioClipId clip = AudioClipId.None, bool loop = false)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.clip = _clips[(int)clip];
            source.loop = loop;
            source.spatialBlend = 0f;
            source.volume = 0f;
            return source;
        }

        public void SetPreferences(AudioPreferences value)
        {
            Preferences = value;
            _dirty = true;
            _saveAt = Time.unscaledTime + 0.4f; // coalesce slider drags into one write
            ApplyPreferences();
        }

        public void ToggleMute() => SetPreferences(new AudioPreferences(Preferences.Music, Preferences.Effects, !Preferences.Muted));

        private void ApplyPreferences()
        {
            if (!_ready) return;
            _menu.mute = _match.mute = _victory.mute = Preferences.Muted;
            _victory.volume = 0.75f * Preferences.Music / 100f;
            for (int i = 0; i < _voices.Length; i++)
            {
                _voices[i].mute = Preferences.Muted;
                _voices[i].volume = _gains[i] * Preferences.Effects / 100f;
            }
            SetMusicVolumes();
        }

        public void Music(AudioClipId track)
        {
            if (!_ready) return;
            _music = track;
            _victory.Stop();
            if (track != AudioClipId.MenuMusic && _menuLevel == 0f) _menu.Stop();
            if (track != AudioClipId.MatchMusic && _matchLevel == 0f) _match.Stop();
            var next = track == AudioClipId.MenuMusic ? _menu : track == AudioClipId.MatchMusic ? _match : null;
            if (next != null && next.clip != null && !next.isPlaying) next.Play();
        }

        public void FinishMatch(bool victory)
        {
            Music(AudioClipId.None);
            if (_ready && victory && _victory.clip != null) _victory.Play();
        }

        private void SetMusicVolumes()
        {
            float gain = MusicGain * Preferences.Music / 100f;
            _menu.volume = _menuLevel * gain;
            _match.volume = _matchLevel * gain;
        }

        public void Play(AudioCue cue, float delay = 0f)
        {
            if (!_ready || Preferences.Muted || Preferences.Effects == 0 || cue.Clip == AudioClipId.None) return;
            var clip = _clips[(int)cue.Clip];
            if (clip == null) return;
            float pitch = UnityEngine.Random.Range(cue.MinPitch, cue.MaxPitch);
            int i = _pool.Take(UnityEngine.AudioSettings.dspTime, delay + clip.length / pitch);
            var source = _voices[i];
            source.Stop();
            source.clip = clip;
            source.pitch = pitch;
            source.volume = (_gains[i] = cue.Volume) * Preferences.Effects / 100f;
            if (delay > 0f) source.PlayDelayed(delay);
            else source.Play();
        }

        public void ClearMatchSounds()
        {
            if (!_ready) return;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (_voices[i].clip == _clips[(int)AudioClipId.UiClick]) continue;
                _voices[i].Stop();
                _pool.Release(i);
            }
        }

        private void Update()
        {
            if (_dirty && Time.unscaledTime >= _saveAt) SavePreferences();
            if (!_ready) return;
            float menu = Fade(_menu, _menuLevel, _music == AudioClipId.MenuMusic);
            float match = Fade(_match, _matchLevel, _music == AudioClipId.MatchMusic);
            if (menu == _menuLevel && match == _matchLevel) return;
            _menuLevel = menu; _matchLevel = match;
            SetMusicVolumes();
        }

        private static float Fade(AudioSource source, float level, bool active)
        {
            float next = Mathf.MoveTowards(level, active ? 1f : 0f, Time.unscaledDeltaTime); // one second for a full fade
            if (!active && next == 0f && level > 0f) source.Stop();
            return next;
        }

        private void OnDisable() => SavePreferences();

        private void SavePreferences()
        {
            if (!_dirty) return;
            _dirty = false;
            try { using (var settings = new SqliteSettings(_db)) Preferences.Save(settings); }
            catch (Exception e) { Debug.LogWarning("Arena: no se pudo guardar el sonido: " + e.Message); }
        }
    }

    /// <summary>Fixed voice reservations, including effects waiting for their scheduled start.</summary>
    public sealed class AudioVoicePool
    {
        private readonly double[] _ends;

        public AudioVoicePool(int capacity) => _ends = new double[capacity];
        public int Capacity => _ends.Length;

        public int Take(double now, double duration)
        {
            int first = 0;
            for (int i = 0; i < _ends.Length; i++)
            {
                if (_ends[i] <= now) { first = i; break; }
                if (_ends[i] < _ends[first]) first = i;
            }
            _ends[first] = now + duration;
            return first;
        }

        public void Release(int index) => _ends[index] = 0;
    }
}

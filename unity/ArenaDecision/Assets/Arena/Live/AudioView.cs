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
        private readonly AudioClip[] _clips = new AudioClip[Enum.GetValues(typeof(AudioClipId)).Length];
        private readonly AudioSource[] _voices = new AudioSource[VoiceCount];
        private readonly float[] _gains = new float[VoiceCount];
        private readonly AudioVoicePool _pool = new AudioVoicePool(VoiceCount);
        private readonly Voice[] _timing = new Voice[VoiceCount];

        private struct Voice
        {
            public bool Match;
            public float Due, Duration; // scaled cue time, real clip duration
            public double Start, End, PausedRemaining; // DSP time
        }

        private AudioSource _menu, _match, _victory;
        private AudioClipId _music;
        private float _menuLevel, _matchLevel;
        private string _db;
        private bool _ready, _dirty;
        private float _saveAt;
        private float _playbackScale = 1f;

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
            bool match = cue.Clip != AudioClipId.UiClick;
            if (clip == null || (match && _playbackScale == 0f)) return;
            float pitch = UnityEngine.Random.Range(cue.MinPitch, cue.MaxPitch);
            double now = AudioSettings.dspTime;
            float realDelay = match ? delay / _playbackScale : delay;
            int i = _pool.Take(now, realDelay + clip.length / pitch);
            var source = _voices[i];
            source.Stop();
            source.clip = clip;
            source.pitch = pitch;
            source.volume = (_gains[i] = cue.Volume) * Preferences.Effects / 100f;
            _timing[i] = new Voice { Match = match, Due = Time.time + delay, Duration = clip.length / pitch };
            Schedule(i, now, realDelay);
        }

        private void Schedule(int i, double now, float delay)
        {
            ref var voice = ref _timing[i];
            voice.Start = now + delay;
            voice.End = voice.Start + voice.Duration;
            _pool.Reserve(i, voice.End);
            if (delay > 0f) _voices[i].PlayDelayed(delay);
            else _voices[i].Play();
        }

        public void SetPlaybackScale(float scale)
        {
            if (_playbackScale == scale) return;
            _playbackScale = scale;
            if (!_ready) return;
            double now = AudioSettings.dspTime;
            for (int i = 0; i < _voices.Length; i++)
            {
                ref var voice = ref _timing[i];
                if (!voice.Match || voice.End <= now) continue;
                var source = _voices[i];
                if (voice.Start > now)
                {
                    // Re-time a pending PlayDelayed cue on a speed change, or hold it during pause.
                    source.Stop();
                    if (scale > 0f) Schedule(i, now, Mathf.Max(0f, voice.Due - Time.time) / scale);
                    else { voice.Start = voice.End = double.PositiveInfinity; _pool.Reserve(i, voice.End); }
                }
                else if (scale == 0f)
                {
                    source.Pause();
                    voice.PausedRemaining = voice.End - now;
                    voice.End = double.PositiveInfinity;
                    _pool.Reserve(i, voice.End);
                }
                else if (voice.PausedRemaining > 0)
                {
                    source.UnPause();
                    voice.End = now + voice.PausedRemaining;
                    voice.PausedRemaining = 0;
                    _pool.Reserve(i, voice.End);
                }
            }
        }

        public void ClearMatchSounds()
        {
            if (!_ready) return;
            for (int i = 0; i < _voices.Length; i++)
            {
                if (!_timing[i].Match) continue;
                _voices[i].Stop();
                _pool.Release(i);
                _timing[i] = default;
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
        public void Reserve(int index, double end) => _ends[index] = end;
    }
}

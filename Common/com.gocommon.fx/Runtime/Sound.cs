using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace GoCommon.Fx
{
    /// <summary>
    /// 効果音と BGM を鳴らす。音は Resources/Audio/SE と Resources/Audio/BGM から名前で読み込む。
    /// ファイルがない音は鳴らさない（素材がそろう前でも動くように）。
    /// 音のオン・オフはブラウザに保存する。
    /// ブラウザは最初にクリックするまで音を出せないが、Unity が最初の操作で自動的に鳴らせるようにする。
    /// </summary>
    public sealed class Sound : MonoBehaviour
    {
        /// <summary>
        /// ブラウザに保存する時のキーの頭に付ける文字。ゲームごとに変える（Create より前に設定する）。
        /// 例: "GoReel." → "GoReel.Mute"。ハイパー詰碁（go-slot）は "GoSlot." を使っていた。
        /// </summary>
        public static string KeyPrefix = "GoCommon.";

        private static string MuteKey => KeyPrefix + "Mute";
        private static string BgmUserKey => KeyPrefix + "BgmVolume";
        private static string SeUserKey => KeyPrefix + "SeVolume";
        private const int Voices = 8;
        // 効果音全体の大きさ（BGM との釣り合い）。試遊で、音量のバーの効果音を約6割にした時がちょうど良かったので 0.8 → 0.48
        private const float SeVolume = 0.48f;
        private const float BgmVolume = 0.5f;

        // 同じ音が短い間に重なりすぎないようにする（数え上げなど）
        private const float MinInterval = 0.03f;

        private static Sound _instance;

        private readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        private readonly Dictionary<string, float> _lastPlayed = new Dictionary<string, float>();

        // 効果音ごとの音量の倍率（Resources/Audio/se_volumes.json。Tools/SoundVolumes/measure_volumes.py で作る）
        private readonly Dictionary<string, float> _gains = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _bgmGains = new Dictionary<string, float>();

        [System.Serializable]
        private sealed class VolumeTable
        {
            public VolumeItem[] items = new VolumeItem[0];
        }

        [System.Serializable]
        private sealed class VolumeItem
        {
            public string name = "";
            public float gain = 1f;
        }
        private readonly AudioSource[] _voices = new AudioSource[Voices];
        private AudioSource _bgm;
        private Coroutine _fade;
        private int _next;

        public static bool Muted { get; private set; }

        /// <summary>プレイヤーが決める BGM の音量（0〜1）。ブラウザに保存する。</summary>
        public static float BgmUserVolume { get; private set; } = 1f;

        /// <summary>プレイヤーが決める効果音の音量（0〜1）。ブラウザに保存する。</summary>
        public static float SeUserVolume { get; private set; } = 1f;

        // 今の BGM の音量（プレイヤーの音量をかける前）
        private float _bgmBase = BgmVolume;

        // 場面ごとの BGM の大きさ（0〜1。効果音を聞かせる間だけ小さくするなど）と、その目標と変わる速さ
        private float _bgmLevel = 1f;
        private float _bgmLevelTarget = 1f;
        private float _bgmLevelFade = 0.4f;

        private float BgmTargetVolume
        {
            get { return _bgmBase * BgmUserVolume * _bgmLevel; }
        }

        public static void Create(Transform parent)
        {
            if (_instance != null)
            {
                return;
            }

            var go = new GameObject("Sound");
            go.transform.SetParent(parent, false);
            _instance = go.AddComponent<Sound>();
        }

        private void Awake()
        {
            for (int i = 0; i < Voices; i++)
            {
                _voices[i] = gameObject.AddComponent<AudioSource>();
                _voices[i].playOnAwake = false;
            }

            _bgm = gameObject.AddComponent<AudioSource>();
            _bgm.playOnAwake = false;
            _bgm.loop = true;
            _bgm.volume = BgmVolume;

            LoadVolumes();
            BgmUserVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(BgmUserKey, 1f));
            SeUserVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(SeUserKey, 1f));
            _bgm.volume = BgmTargetVolume;
            Muted = PlayerPrefs.GetInt(MuteKey, 0) != 0;
            AudioListener.volume = Muted ? 0f : 1f;
        }

        /// <summary>効果音を鳴らす。pitch で高さを変えられる（1 が元の高さ）。</summary>
        public static void Play(string name, float volume = 1f, float pitch = 1f)
        {
            if (_instance == null)
            {
                return;
            }

            _instance.PlayInternal(name, volume, pitch);
        }

        /// <summary>効果音を鳴らす。name の音がなければ、代わりに fallback の音を鳴らす（素材がそろうまでの代わり）。</summary>
        public static void PlayOr(string name, string fallback, float volume = 1f, float pitch = 1f, float fallbackPitch = 1f)
        {
            if (_instance == null)
            {
                return;
            }

            if (_instance.Load("Audio/SE/" + name) != null)
            {
                _instance.PlayInternal(name, volume, pitch);
            }
            else
            {
                _instance.PlayInternal(fallback, volume, fallbackPitch);
            }
        }

        /// <summary>
        /// 効果音の長さ（秒）。ファイルがない時は 0。音を消していても長さは返す（演出の待ち時間を音に合わせるため）。
        /// 高さ（pitch）を変えて鳴らす時の長さは Length / pitch。
        /// </summary>
        public static float Length(string name)
        {
            if (_instance == null || string.IsNullOrEmpty(name))
            {
                return 0f;
            }

            var clip = _instance.Load("Audio/SE/" + name);
            return clip != null ? clip.length : 0f;
        }

        /// <summary>その名前の BGM のファイルがあるか。</summary>
        public static bool HasBgm(string name)
        {
            return _instance != null && _instance.Load("Audio/BGM/" + name) != null;
        }

        /// <summary>鳴っている効果音を止める（暗転の音を、明けた時に止めるなど）。</summary>
        public static void Stop(string name)
        {
            if (_instance != null)
            {
                _instance.StopInternal(name);
            }
        }

        /// <summary>
        /// 場面ごとの BGM の大きさ（0〜1。1 がふつう）を、fade 秒かけて変える。プレイヤーの音量とは別にかける。
        /// 効果音を続けて聞かせる間だけ小さくする（ダッキング）、静かな場面で小さくする、などに使う。
        /// </summary>
        public static void SetBgmLevel(float level, float fade = 0.4f)
        {
            if (_instance == null)
            {
                return;
            }

            _instance._bgmLevelTarget = Mathf.Clamp01(level);
            _instance._bgmLevelFade = Mathf.Max(0.01f, fade);
        }

        private void Update()
        {
            if (Mathf.Approximately(_bgmLevel, _bgmLevelTarget))
            {
                return;
            }

            _bgmLevel = Mathf.MoveTowards(_bgmLevel, _bgmLevelTarget, Time.unscaledDeltaTime / _bgmLevelFade);
            if (_fade == null)
            {
                _bgm.volume = BgmTargetVolume;
            }
        }

        /// <summary>BGM を切り替える（null か空で止める）。同じ曲なら何もしない。</summary>
        public static void PlayBgm(string name, float fade = 0.5f)
        {
            if (_instance != null)
            {
                _instance.PlayBgmInternal(name, fade);
            }
        }

        /// <summary>音のオン・オフを切り替える。</summary>
        public static void ToggleMute()
        {
            Muted = !Muted;
            AudioListener.volume = Muted ? 0f : 1f;
            PlayerPrefs.SetInt(MuteKey, Muted ? 1 : 0);
            PlayerPrefs.Save();
        }

        /// <summary>BGM の音量（0〜1）を変えて保存する。鳴っている曲にもすぐ反映する。</summary>
        public static void SetBgmVolume(float value)
        {
            BgmUserVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(BgmUserKey, BgmUserVolume);
            PlayerPrefs.Save();
            if (_instance != null && _instance._fade == null)
            {
                _instance._bgm.volume = _instance.BgmTargetVolume;
            }
        }

        /// <summary>効果音の音量（0〜1）を変えて保存する。</summary>
        public static void SetSeVolume(float value)
        {
            SeUserVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(SeUserKey, SeUserVolume);
            PlayerPrefs.Save();
        }

        private void LoadVolumes()
        {
            LoadVolumeTable("Audio/se_volumes", _gains);
            LoadVolumeTable("Audio/bgm_volumes", _bgmGains);
        }

        private static void LoadVolumeTable(string path, Dictionary<string, float> gains)
        {
            var text = Resources.Load<TextAsset>(path);
            if (text == null)
            {
                return;
            }

            var table = JsonUtility.FromJson<VolumeTable>(text.text);
            if (table == null || table.items == null)
            {
                return;
            }

            foreach (var item in table.items)
            {
                gains[item.name] = Mathf.Clamp01(item.gain);
            }
        }

        private void PlayInternal(string name, float volume, float pitch)
        {
            var clip = Load("Audio/SE/" + name);
            if (clip == null)
            {
                return;
            }

            float last;
            if (_lastPlayed.TryGetValue(name, out last) && Time.unscaledTime - last < MinInterval)
            {
                return;
            }

            _lastPlayed[name] = Time.unscaledTime;
            var source = _voices[_next];
            _next = (_next + 1) % Voices;
            source.pitch = pitch;
            source.clip = clip;
            float gain;
            source.volume = SeVolume * SeUserVolume * volume * (_gains.TryGetValue(name, out gain) ? gain : 1f);
            source.Play();
        }

        private void StopInternal(string name)
        {
            var clip = Load("Audio/SE/" + name);
            if (clip == null)
            {
                return;
            }

            foreach (var voice in _voices)
            {
                if (voice.clip == clip && voice.isPlaying)
                {
                    voice.Stop();
                }
            }
        }

        private void PlayBgmInternal(string name, float fade)
        {
            var clip = string.IsNullOrEmpty(name) ? null : Load("Audio/BGM/" + name);
            if (clip != null && _bgm.clip == clip && _bgm.isPlaying)
            {
                return;
            }

            if (_fade != null)
            {
                StopCoroutine(_fade);
            }

            float gain;
            _bgmBase = BgmVolume * (clip != null && _bgmGains.TryGetValue(name, out gain) ? gain : 1f);
            _fade = StartCoroutine(SwitchBgm(clip, fade));
        }

        private IEnumerator SwitchBgm(AudioClip clip, float fade)
        {
            // 途中で音量のバーを動かしても反映されるよう、目標の音量は毎回計算する
            float start = _bgm.volume;
            if (_bgm.isPlaying)
            {
                for (float t = 0f; t < fade; t += Time.unscaledDeltaTime)
                {
                    _bgm.volume = Mathf.Lerp(start, 0f, t / fade);
                    yield return null;
                }

                _bgm.Stop();
            }

            _bgm.clip = clip;
            if (clip != null)
            {
                // 新しい曲は少しフェードインする
                _bgm.volume = 0f;
                _bgm.Play();
                float fadeIn = Mathf.Max(0.01f, fade * 0.5f);
                for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
                {
                    _bgm.volume = Mathf.Lerp(0f, BgmTargetVolume, t / fadeIn);
                    yield return null;
                }
            }

            _bgm.volume = BgmTargetVolume;
            _fade = null;
        }

        private AudioClip Load(string path)
        {
            AudioClip clip;
            if (!_clips.TryGetValue(path, out clip))
            {
                clip = Resources.Load<AudioClip>(path);
                _clips[path] = clip;
            }

            return clip;
        }
    }
}

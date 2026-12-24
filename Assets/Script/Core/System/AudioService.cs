using System.Collections.Generic;
using UnityEngine;

namespace GoldJump
{
    /// <summary>
    /// 音频服务：背景音乐循环播放，音效（按压棋子、起跳、普通得分、中心得分、死亡）单次播放。
    /// 资源放在 Resources/Audio 下，资源名由 ConstConfig 的 bgmPath / chargeSfxPath / jumpSfxPath /
    /// scoreSfxPath / centerScoreSfxPath / deathSfxPath 配置；为空或找不到资源时静默跳过（只打一次日志）。
    /// 音乐 / 音效开关保存在玩家存档里（PlayerSaveData.musicEnabled / sfxEnabled）。
    /// 使用 AudioSource，不受 Time.timeScale 影响（暂停、死亡面板时背景音乐继续）。
    /// </summary>
    public class AudioService : MonoBehaviour
    {
        const string ResourceFolder = "Audio/";

        ConstConfig config;
        PlayerDataStore playerData;
        AudioSource bgmSource;
        AudioSource sfxSource;
        AudioSource chargeSource;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly HashSet<string> missing = new HashSet<string>();

        public bool MusicEnabled
        {
            get { return playerData == null || playerData.Data.musicEnabled; }
        }

        public bool SfxEnabled
        {
            get { return playerData == null || playerData.Data.sfxEnabled; }
        }

        public void Init(ConstConfig constConfig, PlayerDataStore store)
        {
            config = constConfig;
            playerData = store;

            bgmSource = gameObject.AddComponent<AudioSource>();
            bgmSource.loop = true;
            bgmSource.playOnAwake = false;
            bgmSource.spatialBlend = 0f;

            sfxSource = gameObject.AddComponent<AudioSource>();
            sfxSource.playOnAwake = false;
            sfxSource.spatialBlend = 0f;

            // 按压音效单独一个声道：长按期间播放，松手 / 取消时立即停掉。
            chargeSource = gameObject.AddComponent<AudioSource>();
            chargeSource.playOnAwake = false;
            chargeSource.spatialBlend = 0f;

            ApplyVolumes();
            PreloadSfx();
            RefreshBgm();
        }

        /// <summary>
        /// 开局前把所有音效加载并解码好。音效资源默认“首次播放时才加载”，第一次播放会明显滞后，
        /// 落地得分这种需要和画面卡点的音效尤其明显。
        /// </summary>
        void PreloadSfx()
        {
            if (config == null)
            {
                return;
            }

            string[] paths =
            {
                config.chargeSfxPath, config.jumpSfxPath, config.scoreSfxPath, config.centerScoreSfxPath,
                config.deathSfxPath,
            };
            foreach (string path in paths)
            {
                AudioClip clip = GetClip(path);
                if (clip != null && clip.loadState == AudioDataLoadState.Unloaded)
                {
                    clip.LoadAudioData();
                }
            }
        }

        // ---------------------------------------------------------------- 开关

        public void SetMusicEnabled(bool enabled)
        {
            if (playerData != null)
            {
                playerData.SetAudioSettings(enabled, SfxEnabled);
            }

            RefreshBgm();
        }

        public void SetSfxEnabled(bool enabled)
        {
            if (playerData != null)
            {
                playerData.SetAudioSettings(MusicEnabled, enabled);
            }

            if (!enabled)
            {
                sfxSource.Stop();
                chargeSource.Stop();
            }
        }

        // ---------------------------------------------------------------- 音乐

        void RefreshBgm()
        {
            if (!MusicEnabled)
            {
                bgmSource.Stop();
                return;
            }

            AudioClip clip = GetClip(config.bgmPath);
            if (clip == null)
            {
                return;
            }

            if (bgmSource.clip != clip)
            {
                bgmSource.clip = clip;
            }

            if (!bgmSource.isPlaying)
            {
                bgmSource.Play();
            }
        }

        // ---------------------------------------------------------------- 音效

        /// <summary>按压棋子（开始蓄力）。</summary>
        public void PlayCharge()
        {
            if (!SfxEnabled)
            {
                return;
            }

            AudioClip clip = GetClip(config.chargeSfxPath);
            if (clip == null)
            {
                return;
            }

            chargeSource.clip = clip;
            chargeSource.Play();
        }

        /// <summary>松手起跳或取消蓄力时停掉按压音效。</summary>
        public void StopCharge()
        {
            if (chargeSource != null && chargeSource.isPlaying)
            {
                chargeSource.Stop();
            }
        }

        /// <summary>起跳。</summary>
        public void PlayJump()
        {
            PlaySfx(config.jumpSfxPath);
        }

        /// <summary>落地得分：跳到中心圈播放中心得分音效，否则播放普通得分音效。</summary>
        public void PlayScore(bool center)
        {
            if (config == null)
            {
                return;
            }

            PlaySfx(center ? config.centerScoreSfxPath : config.scoreSfxPath);
        }

        /// <summary>死亡（没跳上台子，开始坠落）。</summary>
        public void PlayDeath()
        {
            StopCharge();
            PlaySfx(config.deathSfxPath);
        }

        void PlaySfx(string path)
        {
            if (!SfxEnabled)
            {
                return;
            }

            AudioClip clip = GetClip(path);
            if (clip != null)
            {
                sfxSource.PlayOneShot(clip);
            }
        }

        void ApplyVolumes()
        {
            float bgm = config.bgmVolume;
            float sfx = config.sfxVolume;
            bgmSource.volume = bgm;
            sfxSource.volume = sfx;
            chargeSource.volume = sfx;
        }

        AudioClip GetClip(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return null;
            }

            string key = path.Trim();
            AudioClip clip;
            if (clips.TryGetValue(key, out clip))
            {
                return clip;
            }

            if (missing.Contains(key))
            {
                return null;
            }

            clip = Resources.Load<AudioClip>(ResourceFolder + key);
            if (clip == null)
            {
                missing.Add(key);
                Debug.LogWarning("[Audio] 未找到音频 Resources/" + ResourceFolder + key + "，跳过播放。");
                return null;
            }

            clips[key] = clip;
            return clip;
        }
    }
}

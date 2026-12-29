using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace BaseballDynasty
{
    // App-level music preferences intentionally live outside the per-club save.
    public sealed partial class BaseballDynastyApp
    {
        private const string BgmClipPath = "BaseballDynastyTheme";
        private const string BgmVolumeKey = "BaseballDynasty.Audio.BgmVolume";
        private const string BgmMuteKey = "BaseballDynasty.Audio.BgmMute";
        private const int DefaultBgmVolume = 30;
        private AudioSource _bgm;
        private int _bgmVolume;
        private bool _bgmMuted;
        private bool _bgmPausedForApplication;
        private Coroutine _bgmRecovery;
        private const string RetirementClipPath = "LegendsNeverFade";
        private AudioSource _retirementMusic;
        private bool _retirementMusicActive, _resumeBgmAfterRetirement;
        private bool _retirementPausedForApplication, _audioApplicationPaused;

        private void InitializeBgm()
        {
            if (_bgm != null) return;
            _bgmVolume = Mathf.Clamp(PlayerPrefs.GetInt(BgmVolumeKey, DefaultBgmVolume), 0, 100);
            _bgmMuted = PlayerPrefs.GetInt(BgmMuteKey, 0) != 0;

            EnsureBgmListener();

            // Keep the source on the existing persistent application root, not on a
            // screen or modal which is destroyed whenever the user navigates.
            _bgm = gameObject.AddComponent<AudioSource>();
            _bgm.playOnAwake = false;
            _bgm.loop = true;
            _bgm.spatialBlend = 0f;
            _bgm.dopplerLevel = 0f;
            _bgm.clip = Resources.Load<AudioClip>(BgmClipPath);
            ApplyBgmPreferences(false);
            EnsureBgmPlayback();
        }

        private bool HasActiveAudioListener()
        {
            foreach (var listener in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (listener.isActiveAndEnabled) return true;
            return false;
        }

        private void EnsureBgmListener()
        {
            // A disabled listener is not sufficient. Do not add a duplicate if
            // another active scene listener already provides output.
            if (HasActiveAudioListener()) return;
            var listener=GetComponent<AudioListener>();
            if (listener == null) listener=gameObject.AddComponent<AudioListener>();
            listener.enabled=true;
        }

        private void EnsureBgmPlayback()
        {
            if (_bgm == null || _audioApplicationPaused || _retirementMusicActive) return;
            EnsureBgmListener();
            if (!_bgm.enabled) _bgm.enabled=true;
            if (_bgm.isPlaying || _bgmRecovery != null) return;
            _bgmRecovery=StartCoroutine(RecoverBgmPlayback());
        }

        private IEnumerator RecoverBgmPlayback()
        {
            // Resources are imported as background-loaded streaming clips. Wait
            // for a usable clip and retry a stopped source instead of relying on
            // a single Play() call in Awake or UnPause() after application pause.
            yield return null;
            float deadline=Time.realtimeSinceStartup+8f;
            bool requestedLoad=false;
            while (_bgm != null && !_audioApplicationPaused && !_retirementMusicActive &&
                   Time.realtimeSinceStartup<deadline)
            {
                if (_bgm.isPlaying) break;
                if (_bgm.clip==null) _bgm.clip=Resources.Load<AudioClip>(BgmClipPath);
                var clip=_bgm.clip;
                if (clip==null || clip.loadState==AudioDataLoadState.Failed) break;
                if (clip.loadState==AudioDataLoadState.Unloaded && !requestedLoad)
                {
                    requestedLoad=true;
                    clip.LoadAudioData();
                }
                if (clip.loadState!=AudioDataLoadState.Loading)
                {
                    _bgm.UnPause();
                    if (!_bgm.isPlaying) _bgm.Play();
                }
                yield return new WaitForSecondsRealtime(.5f);
            }
            _bgmRecovery=null;
            if (_bgm!=null && !_audioApplicationPaused && !_retirementMusicActive && !_bgm.isPlaying)
                Debug.LogWarning("Baseball Dynasty: BGM not playing. "+BgmPlaybackStatus());
        }

        private string BgmPlaybackStatus()
        {
            if (_bgm==null || _bgm.clip==null) return "음원 파일을 불러오지 못했습니다.";
            if (_bgm.clip.loadState==AudioDataLoadState.Failed) return "음원 데이터 로드 실패";
            if (_bgmMuted) return "음소거 설정이 켜져 있습니다.";
            if (_bgmVolume==0) return "게임 내 음량 0%";
            if (AudioListener.pause) return "전체 오디오가 일시 정지되어 있습니다.";
            if (AudioListener.volume<=0f) return "전체 오디오 음량 0%";
            if (!HasActiveAudioListener()) return "활성 오디오 리스너 없음";
            if (_audioApplicationPaused) return "앱 일시 정지";
            if (_retirementMusicActive) return "은퇴식 음악 재생 모드";
            if (_bgm.isPlaying) return "재생 중 · 기기에서 소리가 들리지 않으면 출력 장치와 시스템 음량을 확인하세요.";
            if (_bgm.clip.loadState==AudioDataLoadState.Loading || _bgmRecovery!=null) return "음원 재생 준비 중…";
            return "음원이 연결되어 있으나 재생이 중단되었습니다.";
        }

        private void RestoreBgmOutput()
        {
            // Explicit recovery action; never silently override a saved mute or
            // an intentional zero volume during automatic retry.
            InitializeBgm();
            _bgmMuted=false;
            if (_bgmVolume==0) _bgmVolume=DefaultBgmVolume;
            AudioListener.pause=false;
            if (AudioListener.volume<=0f) AudioListener.volume=1f;
            ApplyBgmPreferences(true);
            EnsureBgmPlayback();
        }

        private void ApplyBgmPreferences(bool persist)
        {
            _bgmVolume = Mathf.Clamp(_bgmVolume, 0, 100);
            if (_bgm != null)
            {
                _bgm.volume = _bgmVolume / 100f;
                _bgm.mute = _bgmMuted;
            }
            if (_retirementMusic != null)
            {
                _retirementMusic.volume = _bgmVolume / 100f;
                _retirementMusic.mute = _bgmMuted;
            }
            if (!persist) return;
            PlayerPrefs.SetInt(BgmVolumeKey, _bgmVolume);
            PlayerPrefs.SetInt(BgmMuteKey, _bgmMuted ? 1 : 0);
            PlayerPrefs.Save();
        }

        // The primary loop remains paused at its current playback position while
        // the ceremony has its own one-shot source.
        private void BeginRetirementMusic()
        {
            if (_retirementMusicActive) return;
            if (_retirementMusic == null)
            {
                _retirementMusic = gameObject.AddComponent<AudioSource>();
                _retirementMusic.playOnAwake = false;
                _retirementMusic.loop = false;
                _retirementMusic.spatialBlend = 0f;
                _retirementMusic.dopplerLevel = 0f;
                _retirementMusic.clip = Resources.Load<AudioClip>(RetirementClipPath);
            }
            if (_retirementMusic.clip == null)
            {
                Debug.LogWarning("Baseball Dynasty: retirement music asset is missing (" + RetirementClipPath + ").");
                return;
            }
            _resumeBgmAfterRetirement = _bgm != null && (_bgm.isPlaying || _bgmPausedForApplication);
            if (_bgm != null && _bgm.isPlaying) _bgm.Pause();
            _bgmPausedForApplication = false;
            _retirementMusicActive = true;
            _retirementPausedForApplication = false;
            ApplyBgmPreferences(false);
            _retirementMusic.Play();
        }

        private void ReplayRetirementMusic()
        {
            if (!_retirementMusicActive || _retirementMusic == null || _retirementMusic.clip == null) return;
            _retirementMusic.Stop();
            _retirementMusic.Play();
        }

        private void EndRetirementMusic()
        {
            if (!_retirementMusicActive) return;
            _retirementMusicActive = false;
            _retirementPausedForApplication = false;
            if (_retirementMusic != null) _retirementMusic.Stop();
            if (_resumeBgmAfterRetirement && _bgm != null && _bgm.clip != null)
            {
                if (_audioApplicationPaused) _bgmPausedForApplication = true;
                else _bgm.UnPause();
            }
            _resumeBgmAfterRetirement = false;
            if (!_audioApplicationPaused) EnsureBgmPlayback();
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) FlushPendingOnApplicationExit();
            _audioApplicationPaused = paused;
            if (_retirementMusicActive)
            {
                if (_retirementMusic == null || _retirementMusic.clip == null) return;
                if (paused && _retirementMusic.isPlaying)
                {
                    _retirementMusic.Pause();
                    _retirementPausedForApplication = true;
                }
                else if (!paused && _retirementPausedForApplication)
                {
                    _retirementPausedForApplication = false;
                    _retirementMusic.UnPause();
                }
                return;
            }
            if (_bgm == null) return;
            if (paused)
            {
                if (_bgmRecovery!=null)
                {
                    StopCoroutine(_bgmRecovery);
                    _bgmRecovery=null;
                }
                if (_bgm.isPlaying)
                {
                    _bgm.Pause();
                    _bgmPausedForApplication = true;
                }
            }
            else
            {
                if (_bgmPausedForApplication)
                {
                    _bgmPausedForApplication = false;
                    _bgm.UnPause();
                }
                EnsureBgmPlayback();
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (focused && _bgm != null) EnsureBgmPlayback();
        }

        private void ShowBgmSettings()
        {
            var dialog = RosterDialog("BgmSettings", .27f, .23f);
            TradeLabel(dialog.transform, "음악 설정", 38, _white, .06f, .85f, .94f, .96f, true);
            TradeLabel(dialog.transform, "Baseball Dynasty", 28, _white, .06f, .70f, .94f, .82f, true);
            var status=TradeLabel(dialog.transform,BgmPlaybackStatus(),
                20,_muted,.06f,.59f,.94f,.70f);
            var volumeText = RuntimeUI.Label(dialog.transform, "", 27, _white, TextAnchor.MiddleCenter, FontStyle.Bold,
                new Vector2(.32f, .45f), new Vector2(.68f, .58f), Vector2.zero, Vector2.zero);
            var bar = RuntimeUI.Panel(dialog.transform, "BgmVolumeBar", _panel2,
                new Vector2(.13f, .38f), new Vector2(.87f, .425f), Vector2.zero, Vector2.zero);
            bar.GetComponent<Image>().raycastTarget = false;
            var fill = RuntimeUI.Panel(bar.transform, "BgmVolumeFill", _accent,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            fill.GetComponent<Image>().raycastTarget = false;
            Button minus = null, plus = null, mute = null;
            void Refresh()
            {
                volumeText.text = _bgmVolume + "%";
                RuntimeUI.Rect(fill).anchorMax = new Vector2(_bgmVolume / 100f, 1f);
                minus.interactable = _bgmVolume > 0;
                plus.interactable = _bgmVolume < 100;
                mute.GetComponentInChildren<Text>().text = _bgmMuted ? "음소거 해제" : "음소거";
                status.text=BgmPlaybackStatus();
            }
            minus = RuntimeUI.Button(dialog.transform, "-10%", _panel2, _white,
                new Vector2(.13f, .45f), new Vector2(.31f, .58f), Vector2.zero, Vector2.zero, () =>
                {
                    _bgmVolume -= 10; ApplyBgmPreferences(true); EnsureBgmPlayback(); Refresh();
                });
            plus = RuntimeUI.Button(dialog.transform, "+10%", _panel2, _white,
                new Vector2(.69f, .45f), new Vector2(.87f, .58f), Vector2.zero, Vector2.zero, () =>
                {
                    _bgmVolume += 10; ApplyBgmPreferences(true); EnsureBgmPlayback(); Refresh();
                });
            mute = RuntimeUI.Button(dialog.transform, "음소거", _panel2, _white,
                new Vector2(.07f,.18f),new Vector2(.34f,.33f),Vector2.zero,Vector2.zero,()=>{
                    _bgmMuted = !_bgmMuted; ApplyBgmPreferences(true); EnsureBgmPlayback(); Refresh();
                });
            RuntimeUI.Button(dialog.transform,"재생 복구",_panel2,_white,
                new Vector2(.365f,.18f),new Vector2(.635f,.33f),Vector2.zero,Vector2.zero,()=>{
                    RestoreBgmOutput();Refresh();
                });
            RuntimeUI.Button(dialog.transform, "닫기", _accent, _white,
                new Vector2(.66f,.18f),new Vector2(.93f,.33f),Vector2.zero,Vector2.zero,CloseModal);
            TradeLabel(dialog.transform, "음량과 음소거 설정은 자동 저장됩니다.", 18, _muted, .06f, .05f, .94f, .14f);
            Refresh();
            IEnumerator RefreshStatus()
            {
                while(status!=null && status.gameObject.activeInHierarchy)
                {
                    status.text=BgmPlaybackStatus();
                    yield return new WaitForSecondsRealtime(.5f);
                }
            }
            StartCoroutine(RefreshStatus());
        }
    }
}

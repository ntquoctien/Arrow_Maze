using System.Collections;
using DG.Tweening;
using ArrowMaze.Levels;
using ArrowMaze.Gameplay;
using RippleGame.Scenes;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowMaze.Foundation
{
    public enum ScreenKind { Loading, Home, Gameplay, Test }

    public sealed class SceneScreen : MonoBehaviour
    {
#if UNITY_EDITOR
        // LevelTest.unity reads the level to play from this SessionState key. Nothing on that path touches Progress.
        public const string TestLevelKey = "ArrowMaze.TestLevel";
#endif
        [SerializeField] private ScreenKind screen;
        [SerializeField] private LevelConfigSO config;
        [SerializeField] private LevelService levelService;
        [SerializeField] private Text status;
        [SerializeField] private Button navigationButton;
        [SerializeField] private Image loadingFill;
        [SerializeField] private RectTransform loadingHead;
        [SerializeField, Min(.1f), Tooltip("Fastest time the bar may take from 0 to 100%.")] private float fillSeconds = .8f;
        [SerializeField, Min(0), Tooltip("Blue fill left showing behind the arrow at 0%, in canvas units.")] private float startTail = 44;
        private float shownProgress;
        [SerializeField] private LevelManager gameplay;
        private static bool booted;
        private bool transitioning;
        [SerializeField] private Text actionLabel;
        [SerializeField] private Image[] hearts;
        [SerializeField] private Sprite heartFull, heartEmpty, heartBroken;
        private int shownHearts;
        [Header("Counters"), Tooltip("To hide a counter, turn off its pill in the HUD.")]
        [SerializeField] private Text remainingText;
        [SerializeField] private Text availableText;
        [SerializeField] private Text difficultyText;
        [Header("Super Hard warning"), Tooltip("Red edge of the screen. Its color is the peak of each pulse.")]
        [SerializeField] private Image warningBorder;
        [SerializeField, Min(.1f)] private float warningSeconds = 2.5f;
        [SerializeField, Min(1)] private int warningPulses = 3;
        [Header("Tutorial")]
        [SerializeField] private GameObject hint;
        [SerializeField] private RectTransform marker;
        [Header("Popups")]
        [SerializeField] private GameObject settingsPopup;
        [SerializeField] private GameObject revivePopup, losePopup, winPopup, campaignPopup;
        [SerializeField] private Image reviveRing;
        [SerializeField] private Text reviveSeconds, reviveLabel, campaignSubtitle;

        private void Awake()
        {
            if (navigationButton)
                navigationButton.onClick.AddListener(screen == ScreenKind.Home ? Play : GoHome);
        }

        private void OnEnable()
        {
            if (!gameplay) return;
            gameplay.HeartsChanged += UpdateHearts;
            gameplay.ArrowFreed += OnFreed;
            gameplay.ArrowEscaped += ShowCounters;
            gameplay.BoardReady += OnLoaded;
            gameplay.ReviveOffered += OnReviveOffered;
            gameplay.Revived += HidePopups;
            gameplay.LevelWon += OnWon;
            gameplay.LevelLost += OnLost;
        }

        private void OnDisable()
        {
            if (!gameplay) return;
            gameplay.HeartsChanged -= UpdateHearts;
            gameplay.ArrowFreed -= OnFreed;
            gameplay.ArrowEscaped -= ShowCounters;
            gameplay.BoardReady -= OnLoaded;
            gameplay.ReviveOffered -= OnReviveOffered;
            gameplay.Revived -= HidePopups;
            gameplay.LevelWon -= OnWon;
            gameplay.LevelLost -= OnLost;
        }

        private void ShowHearts(int count)
        {
            shownHearts = count;
            for (int i = 0; i < hearts.Length; i++)
            {
                hearts[i].DOKill();
                hearts[i].transform.localScale = Vector3.one;
                hearts[i].sprite = i < count ? heartFull : heartEmpty;
            }
        }

        private void UpdateHearts(int count)
        {
            int before = shownHearts;
            ShowHearts(count);
            for (int i = Mathf.Min(before, count); i < Mathf.Max(before, count); i++)
            {
                var heart = hearts[i];
                bool lost = count < before;
                if (lost) heart.sprite = heartBroken;
                DOTween.Sequence()
                    .Append(heart.transform.DOPunchScale(Vector3.one * .35f, .35f, 6))
                    .AppendCallback(() => { if (lost) heart.sprite = heartEmpty; })
                    .SetTarget(heart).SetUpdate(true).SetLink(heart.gameObject);
            }
        }

        private void OnLoaded(int index, LevelData data)
        {
            HidePopups();
            status.text = index < 0 ? "TEST" : "LEVEL " + (index + 1);
            ShowHearts(gameplay.Hearts);
            ShowCounters();
            // Campaign levels use the type set in LevelConfig. A test level has none, so the analyzer decides.
            var type = levelService.CurrentLevelType ?? LevelTypeOf(LevelAnalyzer.Analyze(data).DifficultyTier);
            difficultyText.transform.parent.gameObject.SetActive(type.HasValue); // null for an unsolvable test level
            difficultyText.text = type switch
            {
                LevelType.VeryEasy => "VERY\u00A0EASY",
                LevelType.SuperHard => "SUPER\u00A0HARD",
                _ => type.ToString().ToUpperInvariant(),
            };
            ShowTutorial(gameplay.InTutorial);
            ShowWarning(type == LevelType.SuperHard);
        }

        private static LevelType? LevelTypeOf(DifficultyTier? tier) => tier switch
        {
            DifficultyTier.Easy => LevelType.Easy,
            DifficultyTier.Normal => LevelType.Normal,
            DifficultyTier.Hard => LevelType.Hard,
            DifficultyTier.SuperHard => LevelType.SuperHard,
            _ => null,
        };

        private void ShowWarning(bool on)
        {
            warningBorder.DOKill();
            warningBorder.gameObject.SetActive(on);
            if (!on) return;
            DOVirtual.Float(0, warningPulses, warningSeconds,
                    t => warningBorder.canvasRenderer.SetAlpha(.5f - .5f * Mathf.Cos(t * 2 * Mathf.PI)))
                .SetEase(Ease.Linear).SetTarget(warningBorder).SetLink(warningBorder.gameObject)
                .OnComplete(() => warningBorder.gameObject.SetActive(false));
        }

        private void ShowTutorial(bool on)
        {
            hint.SetActive(on);
            marker.gameObject.SetActive(on);
        }

        // A freed arrow opens paths at the tap, but stays in the remaining count until it is gone.
        private void OnFreed(ArrowUnit unit)
        {
            ShowTutorial(false);
            ShowCounters();
        }

        private void ShowCounters()
        {
            remainingText.text = gameplay.Remaining.ToString();
            availableText.text = gameplay.AvailableMoves.ToString();
        }

        private void Update()
        {
            // Android Back closes Settings only. Revive and result popups need a real choice.
            if (settingsPopup && settingsPopup.activeSelf && Input.GetKeyDown(KeyCode.Escape)) settingsPopup.SetActive(false);
            if (gameplay && gameplay.State == GameplayState.ReviveOffer) ShowCountdown();
        }

        private void LateUpdate()
        {
            if (!gameplay || !hint.activeSelf) return;
            bool visible = gameplay.TryHint(out var point);
            marker.gameObject.SetActive(visible);
            if (!visible) return;
            marker.position = point;
            marker.localScale = Vector3.one * (1 + .065f * Mathf.Sin(Time.unscaledTime * 5));
        }

        private void ShowCountdown()
        {
            float left = gameplay.ReviveSecondsLeft;
            reviveRing.fillAmount = left / gameplay.ReviveSeconds;
            reviveSeconds.text = Mathf.CeilToInt(left).ToString();
        }

        private void OnReviveOffered()
        {
            reviveLabel.text = "REVIVE +" + gameplay.ReviveHearts; // a heart icon follows the label
            ShowCountdown();
            ShowPopup(revivePopup);
        }

        private void OnWon()
        {
            bool last = levelService.IsCampaignComplete;
            if (last) campaignSubtitle.text = "ALL " + config.LevelCount + " LEVELS CLEARED";
            gameplay.PlayWinWave(() => ShowPopup(last ? campaignPopup : winPopup));
        }

        private void OnLost() => ShowPopup(losePopup);

        private void HidePopups() => ShowPopup(null);

        // One popup at a time. Settings closes too, so it can never cover a result.
        private void ShowPopup(GameObject popup)
        {
            settingsPopup.SetActive(false);
            foreach (var other in new[] { revivePopup, losePopup, winPopup, campaignPopup }) other.SetActive(other == popup);
        }

        // Called by the buttons in Gameplay.unity.
        public void Restart()
        {
            if (!transitioning) gameplay.Replay();
        }

        public void Revive()
        {
            if (!transitioning) gameplay.Revive();
        }

        public void Continue()
        {
            // Loading the next board leaves Won at once, so a double click cannot skip a level.
            if (transitioning || gameplay.State != GameplayState.Won) return;
            if (levelService.IsCampaignComplete)
            {
                // Clear first: loading level 1 writes its new board save.
                Progress.RestartCampaign();
                levelService.LoadLevel(0);
            }
            else levelService.NextLevel();
        }

        private IEnumerator Start()
        {
            if (!status || !config || config.LevelCount == 0)
            {
                Debug.LogError("Scene UI or level configuration is missing.", this);
                yield break;
            }
#if UNITY_EDITOR
            if (screen == ScreenKind.Test)
            {
                var test = UnityEditor.EditorUtility.InstanceIDToObject(UnityEditor.SessionState.GetInt(TestLevelKey, 0)) as LevelData;
                if (!levelService.LoadLevel(test)) status.text = "NO TEST LEVEL";
                yield break;
            }
#endif
            if (screen != ScreenKind.Loading && !booted)
            {
                // Scene opened directly in the Editor: go through Loading and Home first.
                Navigate("Loading");
                yield break;
            }
            if (screen == ScreenKind.Loading) Progress.Initialize(config);
            int index = Progress.GetIndex(config);
            if (screen == ScreenKind.Loading)
            {
                Application.targetFrameRate = 60; // Android defaults to 30
                booted = true;
                yield return LoadHome();
            }
            else if (screen == ScreenKind.Home)
            {
                bool complete = Progress.IsCampaignComplete;
                status.text = complete ? "PLAY AGAIN" : "LEVEL " + (index + 1);
                var level = config.GetLevelByIndex(index).levelDefinition;
                bool started = !complete && level && Progress.LoadBoard(level) is { HasMoves: true };
                if (actionLabel) actionLabel.text = complete ? "CAMPAIGN COMPLETE" : started ? "CONTINUE" : "PLAY";
            }
            // The board is built here, once every listener subscribed in OnEnable.
            else if (!levelService || !levelService.LoadLevel(Progress.IsCampaignComplete ? 0 : index) || gameplay.State == GameplayState.Loading)
                status.text = "Unable to load level";
        }

        private IEnumerator LoadHome()
        {
            float actual = 0;
            ShowProgress(0);
            var routine = SceneLoader.LoadRoutine("Home", onProgress: p => actual = p);
            while (routine.MoveNext())
            {
                // The routine yields the operation once Home is ready. Hold activation until the bar catches up.
                if (routine.Current is AsyncOperation ready)
                {
                    ready.allowSceneActivation = false;
                    while (shownProgress < 1)
                    {
                        ShowProgress(1);
                        yield return null;
                    }
                    ready.allowSceneActivation = true;
                    yield return ready;
                }
                else
                {
                    ShowProgress(actual);
                    yield return null;
                }
            }
        }

        private void ShowProgress(float actual)
        {
            // Capped so a startup hitch cannot jump the bar.
            float step = Mathf.Min(Time.unscaledDeltaTime, 1 / 30f) / fillSeconds;
            shownProgress = Mathf.MoveTowards(shownProgress, Mathf.Max(shownProgress, actual), step);
            status.text = "LOADING  " + Mathf.FloorToInt(shownProgress * 100) + "%";
            if (!loadingFill || !loadingHead) return;
            // Inset by half the head, so the head stays on the track at both ends.
            float inset = loadingHead.rect.width / 2 / loadingFill.rectTransform.rect.width;
            float start = inset + startTail / loadingFill.rectTransform.rect.width;
            float edge = Mathf.Lerp(start, 1 - inset, shownProgress);
            loadingFill.fillAmount = edge;
            loadingHead.anchorMin = new Vector2(edge, .5f);
            loadingHead.anchorMax = new Vector2(edge, .5f);
        }

        public void Play()
        {
            if(Progress.IsCampaignComplete) Progress.RestartCampaign();
            Navigate("Gameplay");
        }
        public void GoHome() => Navigate("Home");

        private void Navigate(string scene)
        {
#if UNITY_EDITOR
            if (screen == ScreenKind.Test)
            {
                UnityEditor.EditorApplication.ExitPlaymode();
                return;
            }
#endif
            if (transitioning) return;
            transitioning = true;
            SceneLoader.Load(scene);
        }
    }
}



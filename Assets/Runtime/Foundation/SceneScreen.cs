using System.Collections;
using ArrowMaze.Levels;
using ArrowMaze.Gameplay;
using RippleGame.Scenes;
using UnityEngine;
using UnityEngine.UI;

namespace ArrowMaze.Foundation
{
    public enum ScreenKind { Loading, Home, Gameplay }

    public sealed class SceneScreen : MonoBehaviour
    {
        [SerializeField] private ScreenKind screen;
        [SerializeField] private LevelConfigSO config;
        [SerializeField] private LevelService levelService;
        [SerializeField] private Text status;
        [SerializeField] private Button navigationButton;
        [SerializeField] private Image loadingFill;
        [SerializeField] private LevelManager gameplay;
        [SerializeField] private Button replayButton;
        private bool transitioning;
        [SerializeField] private Image[] hearts;
        [SerializeField] private GameObject result;
        [SerializeField] private Text heading, actionLabel, hint;
        [SerializeField] private Button actionButton, resultHome;
        [SerializeField] private RectTransform marker;

        private void Awake()
        {
            if (screen == ScreenKind.Gameplay && levelService && config && config.LevelCount > 0)
                levelService.LoadLevel(Progress.IsCampaignComplete ? 0 : Progress.GetIndex(config.LevelCount));
            if (navigationButton)
                navigationButton.onClick.AddListener(screen == ScreenKind.Home ? Play : GoHome);
            if (replayButton && gameplay)
                replayButton.onClick.AddListener(gameplay.Replay);
            if(actionButton) actionButton.onClick.AddListener(Continue);
            if(resultHome) resultHome.onClick.AddListener(GoHome);
        }

        private void OnEnable()
        {
            if (!gameplay) return;
            gameplay.HeartsChanged += UpdateHearts;
            gameplay.ArrowBlocked += OnBlocked;
            gameplay.ArrowFreed += OnFreed;
            levelService.LevelLoaded += OnLoaded;
            gameplay.LevelWon += OnWon;
            gameplay.LevelLost += OnLost;
        }

        private void OnDisable()
        {
            if (!gameplay) return;
            gameplay.HeartsChanged -= UpdateHearts;
            gameplay.ArrowBlocked -= OnBlocked;
            gameplay.ArrowFreed -= OnFreed;
            levelService.LevelLoaded -= OnLoaded;
            gameplay.LevelWon -= OnWon;
            gameplay.LevelLost -= OnLost;
        }

        private void UpdateHearts(int count)
        {
            for(int i=0;i<hearts.Length;i++)
                hearts[i].color=i<count ? new Color32(255,48,66,255) : new Color32(111,123,148,105);
        }

        private void OnLoaded(int index, LevelData data)
        {
            result.SetActive(false);
            status.text = "LEVEL  " + (index+1) + " / " + config.LevelCount;
            UpdateHearts(gameplay.Hearts);
            hint.gameObject.SetActive(index==0);
            marker.gameObject.SetActive(index==0);
        }

        private void LateUpdate()
        {
            if(!gameplay || !hint.gameObject.activeSelf)return;
            bool visible=gameplay.TryHint(out var point);
            marker.gameObject.SetActive(visible);
            if(!visible)return;
            marker.position=point;
            marker.localScale=Vector3.one*(1+.065f*Mathf.Sin(Time.unscaledTime*5));
        }

        private void OnBlocked(ArrowUnit unit)
        {
            if(gameplay.Hearts<=0) return;
            var heart=hearts[gameplay.Hearts-1];
            heart.CrossFadeAlpha(.5f,0,true);
            heart.CrossFadeAlpha(1,.25f,true);
        }

        private void OnFreed(ArrowUnit unit)
        {
            hint.gameObject.SetActive(false);
            marker.gameObject.SetActive(false);
        }

        private void OnWon()
        {
            bool last=levelService.IsCampaignComplete;
            ShowResult(last ? "CAMPAIGN COMPLETE" : "LEVEL COMPLETE", last ? "PLAY AGAIN" : "NEXT LEVEL");
        }

        private void OnLost() => ShowResult("OUT OF HEARTS","REPLAY");

        private void ShowResult(string title,string label)
        {
            heading.text=title;
            actionLabel.text=label;
            result.SetActive(true);
        }

        private void Continue()
        {
            if(transitioning || !result.activeSelf)return;
            if(gameplay.State==GameplayState.Lost) gameplay.Replay();
            else if(levelService.IsCampaignComplete)
            {
                if(levelService.LoadLevel(0)) Progress.RestartCampaign();
            }
            else if(levelService.IsLevelComplete) levelService.NextLevel();
        }
        private IEnumerator Start()
        {
            if (!status || !config || config.LevelCount == 0)
            {
                Debug.LogError("Scene UI or level configuration is missing.", this);
                yield break;
            }
            int index = Progress.GetIndex(config.LevelCount);
            if (screen == ScreenKind.Loading)
                yield return SceneLoader.LoadRoutine("Home", onProgress: p =>
                {
                    status.text = "Loading  " + Mathf.RoundToInt(p * 100) + "%";
                    if (loadingFill) loadingFill.fillAmount = p;
                });
            else if (screen == ScreenKind.Home)
                status.text = Progress.IsCampaignComplete ? "CAMPAIGN COMPLETE" : "LEVEL  " + (index + 1) + " / " + config.LevelCount;
            else if (!levelService || !levelService.CurrentLevel)
                status.text = "Unable to load level";
            else if (gameplay)
                OnLoaded(levelService.CurrentLevelIndex,levelService.CurrentLevel);
        }

        public void Play()
        {
            if(Progress.IsCampaignComplete) Progress.RestartCampaign();
            Navigate("Gameplay");
        }
        public void GoHome() => Navigate("Home");

        private void Navigate(string scene)
        {
            if (transitioning) return;
            transitioning = true;
            SceneLoader.Load(scene);
        }
    }
}



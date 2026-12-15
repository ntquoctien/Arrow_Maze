using System;
using ArrowMaze.Foundation;
using ArrowMaze.Levels;
using DG.Tweening;
using UnityEngine;

namespace ArrowMaze.Gameplay
{
    // Turns gameplay events into sound and vibration. Removing it changes no rule.
    public sealed class GameplayFeedback : MonoBehaviour
    {
        [Serializable]
        private struct Pulse
        {
            [Min(1)] public int milliseconds;
            [Range(1, 255)] public int amplitude;
            public void Play() => Haptics.Vibrate(milliseconds, amplitude);
        }

        [SerializeField] private LevelManager gameplay;
        [SerializeField] private LevelService levelService;
        [Tooltip("Keeps the heart sound from landing on top of the hit.")]
        [SerializeField, Min(0)] private float heartLostDelay = .12f;
        [SerializeField, Min(0)] private int tickLastSeconds = 3;
        [Header("Vibration")]
        [SerializeField] private Pulse blocked = new() { milliseconds = 20, amplitude = 70 };
        [SerializeField] private Pulse heartLost = new() { milliseconds = 40, amplitude = 140 };
        [SerializeField] private Pulse win = new() { milliseconds = 30, amplitude = 90 };
        private int lastSecond;

        private void OnEnable()
        {
            gameplay.BoardReady += OnBoardReady;
            gameplay.ArrowFreed += OnFreed;
            gameplay.ArrowHit += OnHit;
            gameplay.ReviveOffered += OnReviveOffered;
            gameplay.Revived += OnRevived;
            gameplay.LevelWon += OnWon;
            gameplay.LevelLost += OnLost;
        }

        private void OnDisable()
        {
            gameplay.BoardReady -= OnBoardReady;
            gameplay.ArrowFreed -= OnFreed;
            gameplay.ArrowHit -= OnHit;
            gameplay.ReviveOffered -= OnReviveOffered;
            gameplay.Revived -= OnRevived;
            gameplay.LevelWon -= OnWon;
            gameplay.LevelLost -= OnLost;
            Silence();
        }

        private void Silence()
        {
            this.DOKill();
            AudioManager.StopGameSounds();
        }

        private void OnBoardReady(int index, LevelData data) => Silence();

        private void OnFreed(ArrowUnit unit) => AudioManager.Play(Sfx.ArrowEscape);

        private void OnHit(bool costsHeart)
        {
            AudioManager.Play(Sfx.ArrowBlocked);
            (costsHeart ? heartLost : blocked).Play();
            if (costsHeart)
                DOVirtual.DelayedCall(heartLostDelay, () => AudioManager.Play(Sfx.HeartLost)).SetTarget(this);
        }

        // A restored offer starts from its current second, so ticks already heard stay silent.
        private void OnReviveOffered() => lastSecond = SecondsLeft;

        private int SecondsLeft => Mathf.CeilToInt(gameplay.ReviveSecondsLeft);

        private void Update()
        {
            if (gameplay.State != GameplayState.ReviveOffer) return;
            int second = SecondsLeft;
            if (second >= lastSecond) return;
            lastSecond = second;
            if (second > 0 && second <= tickLastSeconds) AudioManager.Play(Sfx.CountdownTick);
        }

        private void OnRevived() => AudioManager.Play(Sfx.HeartRestore);

        private void OnWon()
        {
            AudioManager.Play(levelService.IsCampaignComplete ? Sfx.CampaignComplete : Sfx.LevelWin);
            win.Play();
        }

        private void OnLost()
        {
            this.DOKill(); // the lose jingle replaces a heart sound still waiting
            // Reopening an attempt that was already lost shows the popup without the sound.
            if (!gameplay.Restoring) AudioManager.Play(Sfx.LevelLose);
        }
    }
}

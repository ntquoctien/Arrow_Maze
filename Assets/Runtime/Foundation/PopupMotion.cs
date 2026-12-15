using DG.Tweening;
using UnityEngine;

namespace ArrowMaze.Foundation
{
    // Short opening motion. Buttons work from the first frame.
    public sealed class PopupMotion : MonoBehaviour
    {
        [SerializeField] private RectTransform panel;
        [SerializeField, Min(0)] private float openSeconds = .22f;
        [Tooltip("Emblem and effects that pop in after the panel.")]
        [SerializeField] private RectTransform[] accents;
        [Tooltip("Off for result popups, which have their own sound.")]
        [SerializeField] private bool openSound = true;

        private void OnEnable()
        {
            if (openSound) AudioManager.Play(Sfx.PopupOpen);
            Pop(panel, .85f, 0);
            for (int i = 0; i < accents.Length; i++) Pop(accents[i], 0, openSeconds * (.5f + .3f * i));
        }

        private void Pop(RectTransform target, float from, float delay)
        {
            target.DOKill();
            target.localScale = Vector3.one * from;
            target.DOScale(1, openSeconds).SetDelay(delay).SetEase(Ease.OutBack).SetUpdate(true).SetLink(target.gameObject);
        }
    }
}
